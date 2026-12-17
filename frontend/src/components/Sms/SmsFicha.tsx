import { ErroRequisicaoAviso } from '../Erros/ErroRequisicaoAviso';
import { detalharErroRequisicao, type ErroRequisicao } from '../Erros/erroRequisicao';
import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { RefreshCw, Send } from 'lucide-react';
import { enviarSmsFicha, erroSms, resultadoSmsComFalha, listarSmsCliente, obterTelefonesSms, PAGINA_SMS, type SmsLog } from '../../services/comteleService';
import { botaoSecundarioSms, botaoSms, caixaSms, campoSms, resumoSms } from './smsApresentacao';
import { SmsHistoricoLista, SmsMensagem } from './SmsComum';

export function SmsFicha({ negocioId, clienteId, envioBloqueado = false }: {
  negocioId: string;
  clienteId: string;
  envioBloqueado?: boolean;
}) {
  const [ficha, setFicha] = useState<Awaited<ReturnType<typeof obterTelefonesSms>> | null>(null);
  const [telefone, setTelefone] = useState('');
  const [texto, setTexto] = useState('');
  const [operacao, setOperacao] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [resultado, setResultado] = useState('');
  const [erro, setErro] = useState<ErroRequisicao | null>(null);
  const [historico, setHistorico] = useState<SmsLog[]>([]);
  const [pagina, setPagina] = useState(1);
  const [mais, setMais] = useState(false);
  const [carregando, setCarregando] = useState(true);
  const [erroHistorico, setErroHistorico] = useState<ErroRequisicao | null>(null);

  useEffect(() => {
    let ativo = true;
    if (!envioBloqueado) {
      obterTelefonesSms(negocioId).then(
        (dados) => {
          if (!ativo) return;
          setFicha(dados);
          setTelefone(dados.telefones[0]?.telefone ?? '');
        },
        (falha: unknown) => { if (ativo) setErro(detalharErroRequisicao(falha, erroSms(falha))); },
      );
    }
    listarSmsCliente(clienteId).then(
      (dados) => {
        if (!ativo) return;
        setHistorico(dados);
        setMais(dados.length === PAGINA_SMS);
        setCarregando(false);
      },
      (falha: unknown) => {
        if (!ativo) return;
        setErroHistorico(detalharErroRequisicao(falha, erroSms(falha)));
        setCarregando(false);
      },
    );
    return () => { ativo = false; };
  }, [negocioId, clienteId, envioBloqueado]);

  async function atualizarHistorico(proximaPagina: number) {
    setCarregando(true);
    setErroHistorico(null);
    try {
      const dados = await listarSmsCliente(clienteId, proximaPagina);
      setHistorico((atuais) => proximaPagina === 1 ? dados
        : [...atuais, ...dados.filter((novo) => !atuais.some((atual) => atual.id === novo.id))]);
      setPagina(proximaPagina);
      setMais(dados.length === PAGINA_SMS);
    } catch (falha) {
      setErroHistorico(detalharErroRequisicao(falha, erroSms(falha)));
    } finally {
      setCarregando(false);
    }
  }

  async function enviar(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (envioBloqueado || !ficha?.chaveConfigurada || enviando || !telefone || !texto.trim()) return;
    const id = operacao ?? crypto.randomUUID();
    setOperacao(id);
    setEnviando(true);
    setErro(null);
    setResultado('');
    try {
      const disparo = await enviarSmsFicha(negocioId, id, telefone, texto);
      setResultado(resumoSms(disparo));
      if (disparo.totalAceitos > 0) setTexto('');
      if (disparo.totalAceitos || disparo.totalErros || disparo.totalNaoEnviados) setOperacao(null);
    } catch (falha) {
      setErro(detalharErroRequisicao(falha, erroSms(falha)));
      const disparo = resultadoSmsComFalha(falha);
      if (disparo) setResultado(resumoSms(disparo));
    } finally {
      await atualizarHistorico(1);
      setEnviando(false);
    }
  }

  return (
    <div className="space-y-4">
      {!envioBloqueado && (
        <section className={caixaSms}>
          <h2 className="mb-3 font-display text-base font-bold">Enviar SMS</h2>
          {erro && <ErroRequisicaoAviso erro={erro} />}
          {!ficha && !erro && <p role="status" className="text-sm text-slate-500">Carregando telefones…</p>}
          {ficha && (
            <form onSubmit={enviar} className="space-y-3">
              {!ficha.chaveConfigurada && <p className="text-sm text-amber-700 dark:text-amber-300">A chave de API da Comtele ainda precisa ser configurada.</p>}
              <label className="block space-y-1 text-sm font-semibold">
                <span>Número de destino</span>
                <select value={telefone} disabled={enviando || ficha.telefones.length === 0} className={campoSms}
                  onChange={(event) => { setTelefone(event.target.value); setOperacao(null); }}>
                  {ficha.telefones.length === 0 && <option value="">Sem telefone ativo e válido</option>}
                  {ficha.telefones.map((item) => <option key={item.telefone} value={item.telefone}>
                    {item.telefone} · {item.tipo === 'CELULAR' ? 'Celular' : 'Telefone'}{item.principal ? ' principal' : ''}
                  </option>)}
                </select>
              </label>
              <SmsMensagem texto={texto} desabilitado={enviando}
                alterar={(valor) => { setTexto(valor); setOperacao(null); }} />
              <button type="submit" disabled={enviando || !ficha.chaveConfigurada || !telefone || !texto.trim()}
                className={botaoSms}><Send className="h-4 w-4" />{enviando ? 'Enviando…' : operacao && (erro || resultado) ? 'Verificar envio' : 'Enviar SMS'}</button>
              {resultado && <p role="status" className="text-sm">{resultado}. O aceite da Comtele se refere ao envio.</p>}
            </form>
          )}
        </section>
      )}
      <section className={caixaSms}>
        <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
          <h2 className="font-display text-base font-bold">Histórico de SMS do cliente</h2>
          <button type="button" className={botaoSecundarioSms} disabled={carregando || enviando}
            onClick={() => void atualizarHistorico(1)}><RefreshCw className="h-4 w-4" />Atualizar</button>
        </div>
        {erroHistorico && <ErroRequisicaoAviso erro={erroHistorico} />}
        {carregando && <p role="status" className="text-sm text-slate-500">Carregando histórico…</p>}
        {(historico.length > 0 || (!carregando && !erroHistorico)) && <SmsHistoricoLista registros={historico} />}
        {mais && <button type="button" className={botaoSecundarioSms} disabled={carregando || enviando}
          onClick={() => void atualizarHistorico(pagina + 1)}>Carregar anteriores</button>}
      </section>
    </div>
  );
}
