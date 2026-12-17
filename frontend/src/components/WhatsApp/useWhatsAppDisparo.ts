import { useEffect, useRef, useState } from 'react';
import { isCancel } from 'axios';
import { criarDisparoWhatsApp, listarTemplatesWhatsApp, prepararDisparoWhatsApp,
  type WhatsAppDisparoResumoDto, type WhatsAppPreviewDto, type WhatsAppTemplateDto, type WhatsAppTelefoneSelecionado,
} from '../../services/whatsappService';
import { detalharErroWhatsApp, type ErroWhatsApp } from './erroWhatsApp';
import { camposEsvaziados, motivoBloqueioTemplate, obterSobrescritas, renderizarMensagem } from './whatsappTemplates';

interface OpcoesDisparo {
  negocioIds: string[];
  estipulantes?: string[];
  tipo?: 'individual' | 'massa';
  titulo: string;
  tituloInicial: string;
  selecionarTelefones?: boolean;
  habilitado?: boolean;
  onClose: () => void;
  onCompleted?: (resultado: WhatsAppDisparoResumoDto) => void;
}

export function useWhatsAppDisparo({ negocioIds, estipulantes, tipo, titulo, tituloInicial, selecionarTelefones = false, habilitado = true, onClose, onCompleted }: OpcoesDisparo) {
  const [templates, setTemplates] = useState<WhatsAppTemplateDto[] | null>(null);
  const [template, setTemplate] = useState<WhatsAppTemplateDto | null>(null);
  const [indicePreview, setIndicePreview] = useState(0);
  const [edicoes, setEdicoes] = useState<Record<string, string>>({});
  const [consulta, setConsulta] = useState<{
    negocioIds: string[];
    estipulantes?: string[];
    template: WhatsAppTemplateDto;
    preview?: WhatsAppPreviewDto;
    erro?: ErroWhatsApp;
  } | null>(null);
  const [sending, setSending] = useState(false);
  const [erroModelos, setErroModelos] = useState<ErroWhatsApp | null>(null);
  const [erroEnvio, setErroEnvio] = useState<ErroWhatsApp | null>(null);
  const [resultado, setResultado] = useState<WhatsAppDisparoResumoDto | null>(null);
  const envioEmCurso = useRef(false);

  useEffect(() => {
    if (!habilitado) return;
    const controller = new AbortController();
    listarTemplatesWhatsApp(controller.signal)
      .then((modelos) => {
        if (controller.signal.aborted) return;
        setTemplates(modelos);
        const disponiveis = modelos.filter(item => !motivoBloqueioTemplate(item, 0, tipo));
        setTemplate(disponiveis.find(item => item.padrao) ?? disponiveis[0] ?? modelos[0] ?? null);
      })
      .catch((requestError) => {
        if (!controller.signal.aborted && !isCancel(requestError)) {
          setErroModelos(detalharErroWhatsApp(requestError, 'carregar os modelos de WhatsApp', '/api/whatsapp/templates', 'GET'));
        }
      });
    return () => controller.abort();
  }, [tipo, habilitado]);

  useEffect(() => {
    if (!habilitado || !template || !negocioIds.length) return;
    const controller = new AbortController();
    prepararDisparoWhatsApp({
      titulo: tituloInicial, negocioIds, estipulantes, tipo, templateId: template.publicId ?? undefined,
      telefones: selecionarTelefones ? [] : undefined,
    }, controller.signal)
      .then((data) => {
        if (controller.signal.aborted) return;
        setIndicePreview(0);
        setEdicoes({});
        setConsulta({ negocioIds, estipulantes, template, preview: data });
      })
      .catch((requestError) => {
        if (!controller.signal.aborted && !isCancel(requestError)) {
          setConsulta({ negocioIds, estipulantes, template, erro: detalharErroWhatsApp(requestError,
            'preparar a prévia do disparo', '/api/whatsapp/disparos/preview', 'POST') });
        }
      });
    return () => controller.abort();
  }, [template, negocioIds, estipulantes, tipo, tituloInicial, selecionarTelefones, habilitado]);

  const consultaAtual = consulta?.negocioIds === negocioIds && consulta.estipulantes === estipulantes && consulta.template === template ? consulta : null;
  const preview = consultaAtual?.preview;
  const erroPreparacao = erroModelos ?? consultaAtual?.erro;
  const aptos = preview?.aptos ?? 0;
  const aptosParaEdicao = selecionarTelefones ? Math.min(aptos, 1) : aptos;
  const emMassa = aptosParaEdicao > 1;
  const editavel = aptosParaEdicao === 1;
  const modeloPreview = preview?.template;
  const modeloSelecionado = modeloPreview ?? template;
  const motivoBloqueio = modeloSelecionado ? motivoBloqueioTemplate(modeloSelecionado, aptosParaEdicao, tipo) : undefined;
  const destinatario = !motivoBloqueio ? preview?.destinatarios[indicePreview] : undefined;
  const valoresPadrao = destinatario?.variaveis ?? {};
  const sobrescritas = obterSobrescritas(edicoes, valoresPadrao, aptosParaEdicao);
  const variaveis = modeloPreview?.variaveis.filter((variavel, i, lista) =>
    lista.findIndex((item) => item.chave === variavel.chave) === i) ?? [];
  const vazios = camposEsvaziados(edicoes, editavel);
  const pendentes = variaveis.filter(({ chave }) =>
    Object.hasOwn(vazios, chave) || (preview?.variaveisPendentes.includes(chave) && !Object.hasOwn(sobrescritas, chave)));
  const valoresDaPrevia = { ...valoresPadrao, ...sobrescritas, ...vazios };
  const nomeLegado = modeloPreview?.padrao && modeloPreview.parameterFormat === 'POSITIONAL';
  const mensagem = preview && destinatario && (emMassa ? destinatario.mensagem : renderizarMensagem(
    preview.mensagemTemplate, valoresDaPrevia, nomeLegado,
  ));
  const carregandoPreview = !!template && negocioIds.length > 0 && !consultaAtual;

  const selecionarTemplate = (id: string) => {
    const escolhido = templates?.find((item) => (item.publicId ?? 'padrao') === id);
    if (envioEmCurso.current || !escolhido || escolhido === template || motivoBloqueioTemplate(escolhido, aptosParaEdicao, tipo)) return;
    setTemplate(escolhido);
    setConsulta(null);
    setErroEnvio(null);
    setEdicoes({});
  };

  const enviar = async (telefones?: WhatsAppTelefoneSelecionado[]) => {
    if (envioEmCurso.current || !preview || !preview.aptos || !template || !titulo.trim() ||
        motivoBloqueio || pendentes.length || (tipo === 'individual' && !editavel) ||
        (selecionarTelefones && !telefones?.length)) return;
    envioEmCurso.current = true;
    setSending(true);
    setErroEnvio(null);
    try {
      const data = await criarDisparoWhatsApp({
        titulo: titulo.trim(), negocioIds, estipulantes, tipo,
        templateId: preview.template.publicId ?? undefined, variaveis: editavel ? sobrescritas : undefined,
        telefones: selecionarTelefones ? telefones : undefined,
      });
      setResultado(data);
      onCompleted?.(data);
    } catch (requestError) {
      setErroEnvio(detalharErroWhatsApp(requestError, 'confirmar o disparo', '/api/whatsapp/disparos', 'POST', true));
    } finally {
      envioEmCurso.current = false;
      setSending(false);
    }
  };

  const fechar = () => {
    if (!envioEmCurso.current) onClose();
  };

  return {
    templates, template, selecionarTemplate, preview, erroModelos, erroPreparacao, erroEnvio, carregandoPreview,
    aptos, emMassa, editavel, motivoBloqueio, destinatario, variaveis, pendentes, edicoes, setEdicoes, valoresPadrao,
    valoresDaPrevia, nomeLegado, mensagem, indicePreview, setIndicePreview, sending, resultado, enviar, fechar,
  };
}
