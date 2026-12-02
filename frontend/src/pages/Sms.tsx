import { useEffect, useState } from 'react';
import { Eye, History, MessageSquare, RefreshCw, Send } from 'lucide-react';
import { Navigate } from 'react-router-dom';
import { useAuth } from '../auth/AuthProvider';
import { SelecaoNegociosDisparo } from '../components/Negocios/SelecaoNegociosDisparo';
import { useSelecaoNegociosDisparo } from '../hooks/useSelecaoNegociosDisparo';
import { botaoSecundarioSms, caixaSms, formatarDataSms, resumoSms } from '../components/Sms/smsApresentacao';
import { SmsHistoricoLista } from '../components/Sms/SmsComum';
import { SmsDialog } from '../components/Sms/SmsDialog';
import { SmsDisparoModal } from '../components/Sms/SmsDisparoModal';
import { listarEtapas, listarNegocios, type EtapaDto, type NegocioDto } from '../services/negociosService';
import {
  erroSms, LIMITE_NEGOCIOS_SMS, listarDisparosSms, obterDisparoSms, PAGINA_SMS,
  type SmsDisparo, type SmsDisparoDetalhe,
} from '../services/comteleService';

export function SmsRoute() {
  const { user } = useAuth();
  return user?.podeUsarComtele === true ? <SmsPage /> : <Navigate to="/negocios" replace />;
}

function SmsPage() {
  const [aba, setAba] = useState<'novo' | 'historico'>('novo');
  const [negocios, setNegocios] = useState<NegocioDto[]>([]);
  const [etapas, setEtapas] = useState<EtapaDto[]>([]);
  const [disparos, setDisparos] = useState<SmsDisparo[]>([]);
  const [pendentes, setPendentes] = useState<string[] | null>(null);
  const [detalhe, setDetalhe] = useState<SmsDisparoDetalhe | null>(null);
  const [pagina, setPagina] = useState(1);
  const [mais, setMais] = useState(false);
  const [carregando, setCarregando] = useState(true);
  const [abrindo, setAbrindo] = useState(false);
  const [erro, setErro] = useState('');
  const selecao = useSelecaoNegociosDisparo(negocios, etapas);

  useEffect(() => {
    let ativo = true;
    Promise.all([listarNegocios(), listarEtapas()]).then(
      ([lista, filas]) => {
        if (!ativo) return;
        setNegocios(lista);
        setEtapas(filas);
        setCarregando(false);
      },
      (falha: unknown) => {
        if (!ativo) return;
        setErro(erroSms(falha));
        setCarregando(false);
      },
    );
    return () => { ativo = false; };
  }, []);

  async function carregar(novaAba: typeof aba, proximaPagina = 1) {
    setAba(novaAba);
    setCarregando(true);
    setErro('');
    try {
      if (novaAba === 'historico') {
        const dados = await listarDisparosSms(proximaPagina);
        setDisparos((atuais) => proximaPagina === 1 ? dados
          : [...atuais, ...dados.filter((novo) => !atuais.some((atual) => atual.publicId === novo.publicId))]);
        setPagina(proximaPagina);
        setMais(dados.length === PAGINA_SMS);
      } else {
        const [lista, filas] = await Promise.all([listarNegocios(), listarEtapas()]);
        setNegocios(lista);
        setEtapas(filas);
      }
    } catch (falha) {
      setErro(erroSms(falha));
    } finally {
      setCarregando(false);
    }
  }

  async function abrirDetalhe(id: string) {
    setAbrindo(true);
    setErro('');
    try {
      setDetalhe(await obterDisparoSms(id));
    } catch (falha) {
      setErro(erroSms(falha));
    } finally {
      setAbrindo(false);
    }
  }

  return (
    <div className="mx-auto w-full max-w-[1500px] space-y-5">
      <div className="flex items-start justify-between gap-3">
        <div className="flex items-center gap-3">
          <span className="flex h-11 w-11 items-center justify-center rounded-2xl bg-indigo-100 text-indigo-700 dark:bg-indigo-950 dark:text-indigo-300">
            <MessageSquare className="h-5 w-5" />
          </span>
          <h1 className="font-display text-2xl font-bold">SMS</h1>
        </div>
        <button type="button" className={botaoSecundarioSms} disabled={carregando}
          onClick={() => void carregar(aba)}><RefreshCw className="h-4 w-4" />Atualizar</button>
      </div>

      <div className="flex w-fit gap-1 rounded-xl border border-slate-200 bg-slate-100 p-1 dark:border-slate-700 dark:bg-slate-900">
        <button type="button" aria-pressed={aba === 'novo'} disabled={carregando}
          onClick={() => void carregar('novo')}
          className="inline-flex items-center gap-2 rounded-lg px-4 py-2 text-xs font-bold text-slate-500 aria-pressed:bg-white aria-pressed:text-indigo-700 dark:aria-pressed:bg-slate-800 dark:aria-pressed:text-indigo-300">
          <Send className="h-4 w-4" />Novo disparo
        </button>
        <button type="button" aria-pressed={aba === 'historico'} disabled={carregando}
          onClick={() => void carregar('historico')}
          className="inline-flex items-center gap-2 rounded-lg px-4 py-2 text-xs font-bold text-slate-500 aria-pressed:bg-white aria-pressed:text-indigo-700 dark:aria-pressed:bg-slate-800 dark:aria-pressed:text-indigo-300">
          <History className="h-4 w-4" />Histórico
        </button>
      </div>

      {erro && <p role="alert" className="text-sm text-rose-700 dark:text-rose-300">{erro}</p>}
      {carregando && <p role="status" className="text-sm text-slate-500">Carregando…</p>}
      {!carregando && aba === 'novo' && (
        <SelecaoNegociosDisparo selecao={selecao} limite={LIMITE_NEGOCIOS_SMS} onReview={setPendentes} />
      )}
      {!carregando && aba === 'historico' && (
        <section className={caixaSms}>
          <h2 className="font-display text-base font-bold">Histórico de disparos</h2>
          <p className="mt-1 text-xs text-slate-500">O status de aceite se refere à solicitação de envio.</p>
          {disparos.length === 0 && <p className="mt-3 text-sm text-slate-500">Nenhum disparo registrado.</p>}
          <ul className="mt-2 divide-y divide-slate-100 dark:divide-slate-800">
            {disparos.map((item) => (
              <li key={item.publicId} className="flex flex-wrap items-center justify-between gap-3 py-3">
                <div className="min-w-0 flex-1 space-y-1">
                  <p className="truncate text-sm font-semibold">{item.conteudo}</p>
                  <p className="text-xs text-slate-500">{formatarDataSms(item.criadoEm)} · {item.cobrador}</p>
                  <p className="text-xs text-slate-500">{resumoSms(item)}</p>
                </div>
                <button type="button" className={botaoSecundarioSms} disabled={abrindo}
                  onClick={() => void abrirDetalhe(item.publicId)}><Eye className="h-4 w-4" />Detalhes</button>
              </li>
            ))}
          </ul>
          {mais && <button type="button" className={botaoSecundarioSms}
            onClick={() => void carregar('historico', pagina + 1)}>Carregar anteriores</button>}
        </section>
      )}

      {pendentes && <SmsDisparoModal negocioIds={pendentes} fechar={() => setPendentes(null)} concluir={() => {
        selecao.setSelectedIds([]);
        void carregar('historico');
      }} />}
      {detalhe && (
        <SmsDialog titulo="Detalhes do disparo SMS" fechar={() => setDetalhe(null)}>
          <p className="whitespace-pre-wrap break-words text-sm">{detalhe.disparo.conteudo}</p>
          <p className="mb-3 mt-2 text-xs text-slate-500">{resumoSms(detalhe.disparo)}</p>
          <SmsHistoricoLista registros={detalhe.destinatarios} detalhe />
        </SmsDialog>
      )}
    </div>
  );
}
