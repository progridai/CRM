import { isAxiosError } from 'axios';
import { useEffect, useState } from 'react';
import {
  consultarStatusSuporte, criarConversaSuporte, enviarMensagemSuporte, listarMensagensSuporte, reenviarMensagemSuporte,
} from '../../services/suporteService';
import type { ConversaSuporte, MensagemSuporte, ModoSuporte } from '../../services/suporteService';

export const INDISPONIVEL = 'O suporte está indisponível no momento. Tente novamente mais tarde.';
const TEMPO_MAXIMO = 5 * 60_000;
const INTERVALO = 3_000;

type Sessao = ConversaSuporte & { ultimoEnvio?: { id: string; em: number; apos?: string } };
type Historico = { id: string; mensagens: MensagemSuporte[] };
const semMensagens: MensagemSuporte[] = [];

function lerSessao(chave: string): Sessao | null {
  try {
    const sessao = JSON.parse(localStorage.getItem(chave) ?? 'null');
    if (sessao && typeof sessao.id === 'string' && /^[\da-f-]{36}$/i.test(sessao.id) &&
        (sessao.modo === 'duvida' || sessao.modo === 'relato')) {
      return sessao;
    }
  } catch {
    // O chat continua quando o navegador bloqueia o armazenamento.
  }
  return null;
}

function mensagemErro(erro: unknown, padrao: string) {
  if (!isAxiosError(erro)) return padrao;
  if (erro.response?.status === 503) return INDISPONIVEL;
  if (erro.response?.status === 413) return 'Os anexos excedem o tamanho permitido.';
  const mensagem = erro.response?.data?.mensagem;
  return typeof mensagem === 'string' ? mensagem : padrao;
}

function obterEspera(mensagens: MensagemSuporte[], ultimoEnvio?: Sessao['ultimoEnvio']) {
  const ultima = mensagens.findLast((m) => m.autor === 'usuario');
  const limite = ultimoEnvio?.apos ? mensagens.findIndex((m) => m.id === ultimoEnvio.apos) : -1;
  const recente = ultimoEnvio && (ultima?.id === ultimoEnvio.id || (ultima && limite >= mensagens.indexOf(ultima)));
  const enviada = recente ? mensagens.find((m) => m.id === ultimoEnvio.id) : undefined;
  const atual = enviada ?? ultima;
  if (!atual || atual.statusEnvio === 'erro') return null;

  const depoisDe = Math.max(mensagens.indexOf(atual), enviada ? limite : -1);
  const houveResposta = mensagens.some((m, indice) => m.autor === 'assistente' && (
    m.emRespostaA === atual.id || (!m.emRespostaA && indice > depoisDe)
  ));
  return houveResposta ? null : {
    id: atual.id,
    ate: (enviada ? ultimoEnvio!.em : Date.parse(atual.criadoEm)) + TEMPO_MAXIMO,
  };
}

export function useSuporteChat(usuarioId: string, visivel: boolean) {
  const chave = `crm_suporte_conversa:${usuarioId}`;
  const [sessao, setSessao] = useState(() => lerSessao(chave));
  const [historico, setHistorico] = useState<Historico | null>(null);
  const [disponibilidade, setDisponibilidade] = useState<boolean | 'erro' | null>(null);
  const [operacao, setOperacao] = useState(false);
  const [erro, setErro] = useState('');
  const [erroHistorico, setErroHistorico] = useState(false);
  const [revisao, setRevisao] = useState(0);
  const [expirouId, setExpirouId] = useState<string | null>(null);

  const conversaId = sessao?.id;
  const mensagens = historico?.id === conversaId && historico ? historico.mensagens : semMensagens;
  const carregando = !!conversaId && historico?.id !== conversaId && !erroHistorico;
  const espera = obterEspera(mensagens, sessao?.ultimoEnvio);
  const esperaId = espera?.id;
  const esperaAte = espera?.ate;
  const expirou = !!espera && expirouId === espera.id;
  const aguardando = !!espera && !expirou;

  useEffect(() => {
    try {
      if (sessao) localStorage.setItem(chave, JSON.stringify(sessao));
      else localStorage.removeItem(chave);
    } catch {
      // A conversa permanece ativa no layout.
    }
  }, [sessao, chave]);

  useEffect(() => {
    if (!visivel) return;
    const controller = new AbortController();
    consultarStatusSuporte(controller.signal)
      .then((dados) => { if (!controller.signal.aborted) setDisponibilidade(dados); })
      .catch(() => {
        if (!controller.signal.aborted) setDisponibilidade('erro');
      });
    return () => controller.abort();
  }, [visivel, revisao]);

  useEffect(() => {
    if (!visivel || !conversaId || operacao) return;
    const controller = new AbortController();
    listarMensagensSuporte(conversaId, controller.signal)
      .then((dados) => {
        if (controller.signal.aborted) return;
        setHistorico({ id: conversaId, mensagens: dados });
        setErroHistorico(false);
      })
      .catch((falha: unknown) => {
        if (controller.signal.aborted) return;
        if (isAxiosError(falha) && falha.response?.status === 404) setSessao(null);
        else setErroHistorico(true);
      });
    return () => controller.abort();
  }, [visivel, conversaId, operacao, revisao]);

  useEffect(() => {
    if (!visivel || !conversaId || !esperaId || !esperaAte || operacao || expirou) return;
    const id = conversaId;
    const controller = new AbortController();
    let intervalo: number;
    const fim = window.setTimeout(() => {
      controller.abort();
      window.clearTimeout(intervalo);
      setExpirouId(esperaId);
    }, Math.max(0, esperaAte - Date.now()));

    async function consultar() {
      try {
        const dados = await listarMensagensSuporte(id, controller.signal);
        if (controller.signal.aborted) return;
        setHistorico({ id, mensagens: dados });
        setErroHistorico(false);
      } catch {
        // Uma falha temporária permite outra consulta dentro do prazo.
      }
      if (!controller.signal.aborted) intervalo = window.setTimeout(consultar, INTERVALO);
    }

    intervalo = window.setTimeout(consultar, INTERVALO);
    return () => {
      controller.abort();
      window.clearTimeout(intervalo);
      window.clearTimeout(fim);
    };
  }, [visivel, conversaId, esperaId, esperaAte, expirou, operacao]);

  async function executar<T>(acao: () => Promise<T>, falha: string) {
    setErro('');
    setOperacao(true);
    try {
      return await acao();
    } catch (erro: unknown) {
      if (isAxiosError(erro) && erro.response?.status === 503) setDisponibilidade(false);
      setErro(mensagemErro(erro, falha));
      return null;
    } finally {
      setOperacao(false);
    }
  }

  async function iniciar(modo: ModoSuporte) {
    const conversa = await executar(() => criarConversaSuporte(modo), 'Não conseguimos abrir a conversa. Tente novamente.');
    if (!conversa) return;
    setErroHistorico(false);
    setHistorico({ id: conversa.id, mensagens: [] });
    setSessao(conversa);
  }

  async function enviar(texto: string, tela: string, arquivos: File[]) {
    if (!conversaId || operacao || aguardando || disponibilidade !== true || erroHistorico) return false;
    const mensagem = await executar(() => enviarMensagemSuporte(conversaId, texto, tela, arquivos),
      'Não conseguimos salvar sua mensagem. Tente novamente.');
    if (!mensagem) return false;
    setHistorico({ id: conversaId, mensagens: [...mensagens, mensagem] });
    setSessao((atual) => atual && { ...atual, ultimoEnvio: { id: mensagem.id, em: Date.now() } });
    setExpirouId(null);
    return true;
  }

  async function reenviar(id: string) {
    if (!conversaId || operacao || aguardando || disponibilidade !== true) return;
    const ok = await executar(async () => {
      await reenviarMensagemSuporte(id);
      return true;
    }, 'Não conseguimos reenviar a mensagem. Tente novamente.');
    if (!ok) return;
    setHistorico({ id: conversaId, mensagens: mensagens.map((m) => m.id === id ? { ...m, statusEnvio: 'pendente' } : m) });
    setSessao((atual) => atual && { ...atual, ultimoEnvio: { id, em: Date.now(), apos: mensagens.at(-1)?.id } });
    setExpirouId(null);
  }

  function selecionarConversa(conversa: ConversaSuporte | null) {
    if (conversa && conversa.id === conversaId) return;
    setSessao(conversa);
    setHistorico(null);
    setErroHistorico(false);
    setErro('');
    setExpirouId(null);
  }

  return {
    sessao, mensagens, disponibilidade, carregando, operacao, erro, erroHistorico, aguardando, expirou,
    iniciar, enviar, reenviar, selecionarConversa, atualizar: () => setRevisao((atual) => atual + 1),
  };
}

export type EstadoSuporteChat = ReturnType<typeof useSuporteChat>;
