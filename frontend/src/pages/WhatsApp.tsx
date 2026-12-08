import React, { useCallback, useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { isCancel } from 'axios';
import { AlertCircle, CheckCircle2, Clock3, Eye, FileUp, History, Loader2, MessageCircle, RefreshCw, Send, Users, X, XCircle } from 'lucide-react';
import { useAuth } from '../auth/AuthProvider';
import { formatarResultadoImportacaoTemplates } from '../components/WhatsApp/resultadoImportacaoTemplates';
import { listarEtapas, listarMesesCobrancaNegocios, listarNegocios, type EtapaDto, type NegocioDto } from '../services/negociosService';
import { DEFAULT_NEGOCIOS_FILTERS, resolverFiltrosNegocios } from '../components/Negocios/negociosIndicators';
import {
  importarTemplatesWhatsApp,
  listarDisparosWhatsApp,
  obterDisparoWhatsApp,
  type WhatsAppDisparoDetalheDto,
  type WhatsAppDisparoResumoDto,
} from '../services/whatsappService';
import { WhatsAppDisparoModal } from '../components/WhatsApp/WhatsAppDisparoModal';
import { detalharErroWhatsApp, type ErroWhatsApp } from '../components/WhatsApp/erroWhatsApp';
import { ErroRequisicaoWhatsApp } from '../components/WhatsApp/ErroRequisicaoWhatsApp';
import { SelecaoNegociosDisparo } from '../components/Negocios/SelecaoNegociosDisparo';
import { useSelecaoNegociosDisparo } from '../hooks/useSelecaoNegociosDisparo';

const statusMeta: Record<string, { label: string; className: string }> = {
  pendente: { label: 'Pendente', className: 'bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-300' },
  aceito_fornecedor: { label: 'Aceito pela Sisnetsul', className: 'bg-emerald-50 text-emerald-700 dark:bg-emerald-950/50 dark:text-emerald-300' },
  rejeitado: { label: 'Rejeitado', className: 'bg-rose-50 text-rose-700 dark:bg-rose-950/50 dark:text-rose-300' },
  resultado_incerto: { label: 'Resultado incerto', className: 'bg-amber-50 text-amber-700 dark:bg-amber-950/50 dark:text-amber-300' },
  ignorado: { label: 'Ignorado', className: 'bg-amber-50 text-amber-700 dark:bg-amber-950/50 dark:text-amber-300' },
};

export const WhatsAppPage: React.FC = () => {
  const { user } = useAuth();
  const arquivoCsv = useRef<HTMLInputElement>(null);
  const cargaAtual = useRef<AbortController>(null);
  const [importando, setImportando] = useState(false);
  const [avisoImportacao, setAvisoImportacao] = useState<{ texto: string; tipo: 'sucesso' | 'aviso' | 'erro'; detalhes?: ErroWhatsApp } | null>(null);
  const [activeTab, setActiveTab] = useState<'novo' | 'historico'>('novo');
  const [negocios, setNegocios] = useState<NegocioDto[]>([]);
  const [mesesCobranca, setMesesCobranca] = useState<string[] | null>(null);
  const [mesEscolhido, setMesEscolhido] = useState<string>();
  const [mesCobranca, setMesCobranca] = useState('');
  const [etapas, setEtapas] = useState<EtapaDto[]>([]);
  const [disparos, setDisparos] = useState<WhatsAppDisparoResumoDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [erros, setErros] = useState<ErroWhatsApp[]>([]);
  const [modalOpen, setModalOpen] = useState(false);
  const [detail, setDetail] = useState<WhatsAppDisparoDetalheDto | null>(null);
  const [loadingDetail, setLoadingDetail] = useState(false);

  const carregar = useCallback(async (escolha?: string, somenteNegocios = false) => {
    cargaAtual.current?.abort();
    const controller = new AbortController();
    cargaAtual.current = controller;
    const { signal } = controller;
    setLoading(true);
    setNegocios([]);

    const endpointNegocios = '/api/negocios';
    const endpointMeses = '/api/negocios/meses-cobranca';
    setErros((atuais) => somenteNegocios ? atuais.filter((erro) => erro.endpoint !== endpointNegocios) : []);

    const falhas: ErroWhatsApp[] = [];
    async function obter<T>(pedido: Promise<T>, acao: string, endpoint: string) {
      try {
        return await pedido;
      } catch (erro) {
        if (!isCancel(erro)) falhas.push(detalharErroWhatsApp(erro, acao, endpoint, 'GET'));
      }
    }

    async function carregarLista() {
      let mes = escolha ?? '';
      if (!somenteNegocios) {
        const catalogo = await obter(listarMesesCobrancaNegocios(signal), 'carregar os meses de cobrança', endpointMeses);
        if (signal.aborted || !catalogo) return;

        const todos = DEFAULT_NEGOCIOS_FILTERS.mesCobranca;
        const filtros = resolverFiltrosNegocios(catalogo.meses, {
          mesCobranca: escolha === '' ? todos : escolha ?? catalogo.maisRecente ?? undefined,
        });
        mes = filtros.mesCobranca === todos ? '' : filtros.mesCobranca;
        if (escolha !== undefined && escolha !== mes) setMesEscolhido(undefined);
        setMesesCobranca(catalogo.meses);
      }

      setMesCobranca(mes);
      const dados = await obter(listarNegocios(signal, mes), 'carregar os negócios do WhatsApp', endpointNegocios);
      if (!signal.aborted && dados) setNegocios(dados);
    }

    if (somenteNegocios) {
      await carregarLista();
    } else {
      const [, disparosData, etapasData] = await Promise.all([
        carregarLista(),
        obter(listarDisparosWhatsApp(100, signal), 'carregar o histórico de disparos', '/api/whatsapp/disparos'),
        obter(listarEtapas(signal), 'carregar as etapas dos negócios', '/api/negocios/etapas'),
      ]);
      if (signal.aborted) return;
      if (disparosData) setDisparos(disparosData);
      if (etapasData) setEtapas(etapasData);
    }

    if (signal.aborted) return;
    setErros((atuais) => [...atuais, ...falhas]);
    setLoading(false);
  }, []);

  useEffect(() => {
    void carregar();
    return () => cargaAtual.current?.abort();
  }, [carregar]);

  const selecao = useSelecaoNegociosDisparo(negocios, etapas, {
    mesCobranca,
    mesesCobranca: mesesCobranca ?? [],
    onChange: (mes) => {
      setMesEscolhido(mes);
      void carregar(mes, true);
    },
  });

  const importarTemplates = async (event: React.ChangeEvent<HTMLInputElement>) => {
    const arquivo = event.currentTarget.files?.[0];
    event.currentTarget.value = '';
    if (!arquivo || importando || !user?.isAdmin) return;

    if (!/\.csv$/i.test(arquivo.name)) {
      setAvisoImportacao({ tipo: 'erro', texto: 'Selecione um arquivo no formato CSV.' });
      return;
    }

    setAvisoImportacao(null);
    setImportando(true);
    try {
      const resultado = await importarTemplatesWhatsApp(arquivo);
      setAvisoImportacao({
        tipo: resultado.mensagem?.trim() && resultado.inseridos + resultado.atualizados === 0 ? 'aviso' : 'sucesso',
        texto: formatarResultadoImportacaoTemplates(resultado),
      });
    } catch (requestError) {
      const detalhes = detalharErroWhatsApp(requestError,
        'importar os modelos de WhatsApp', '/api/whatsapp/templates/importar', 'POST');
      setAvisoImportacao({ tipo: 'erro', texto: detalhes.mensagem, detalhes });
    } finally {
      setImportando(false);
    }
  };

  const abrirDetalhe = async (publicId: string) => {
    setLoadingDetail(true);
    try {
      setDetail(await obterDisparoWhatsApp(publicId));
    } catch (requestError) {
      setErros((atuais) => [
        ...atuais.filter((erro) => erro.endpoint !== '/api/whatsapp/disparos/{id}'),
        detalharErroWhatsApp(requestError, 'carregar os detalhes do disparo', '/api/whatsapp/disparos/{id}', 'GET'),
      ]);
    } finally {
      setLoadingDetail(false);
    }
  };

  return (
    <div className="mx-auto w-full max-w-[1500px] space-y-5">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div className="flex items-start gap-3">
          <span className="flex h-11 w-11 items-center justify-center rounded-2xl bg-emerald-100 text-emerald-700 dark:bg-emerald-950 dark:text-emerald-300"><MessageCircle className="h-5 w-5" /></span>
          <div><h1 className="font-display text-2xl font-bold tracking-tight text-slate-900 dark:text-slate-100">WhatsApp</h1><p className="mt-0.5 text-xs text-slate-500 dark:text-slate-400">Disparos de mensagens oficiais pela integração Sisnetsul.</p></div>
        </div>
        <button type="button" onClick={() => void carregar(mesEscolhido)} disabled={loading} className="inline-flex h-9 items-center gap-2 self-start rounded-xl border border-slate-200 bg-white px-3 text-xs font-semibold text-slate-600 hover:border-emerald-300 hover:text-emerald-700 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-300"><RefreshCw className={`h-3.5 w-3.5 ${loading ? 'animate-spin' : ''}`} />Atualizar</button>
      </div>

      <div className="flex flex-wrap items-center gap-3">
        <div className="flex w-fit rounded-xl border border-slate-200 bg-slate-100 p-1 dark:border-slate-700 dark:bg-slate-900">
          <button type="button" onClick={() => setActiveTab('novo')} className={`inline-flex items-center gap-2 rounded-lg px-4 py-2 text-xs font-bold transition-colors ${activeTab === 'novo' ? 'bg-white text-emerald-700 shadow-2xs dark:bg-slate-800 dark:text-emerald-300' : 'text-slate-500'}`}><Send className="h-3.5 w-3.5" />Novo disparo</button>
          <button type="button" onClick={() => setActiveTab('historico')} className={`inline-flex items-center gap-2 rounded-lg px-4 py-2 text-xs font-bold transition-colors ${activeTab === 'historico' ? 'bg-white text-indigo-700 shadow-2xs dark:bg-slate-800 dark:text-indigo-300' : 'text-slate-500'}`}><History className="h-3.5 w-3.5" />Histórico</button>
        </div>
        {user?.isAdmin && (
          <>
            <Link to="/whatsapp/variaveis"
              className="inline-flex h-9 items-center rounded-xl border border-slate-200 bg-white px-3 text-xs font-semibold text-slate-700 hover:border-emerald-300 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200"
            >Variáveis dos modelos</Link>
            <input
              ref={arquivoCsv}
              type="file"
              accept=".csv,text/csv"
              hidden
              onChange={(event) => void importarTemplates(event)}
            />
            <button
              type="button"
              onClick={() => arquivoCsv.current?.click()}
              disabled={importando}
              aria-busy={importando}
              className="inline-flex h-9 items-center gap-2 rounded-xl border border-slate-200 bg-white px-3 text-xs font-semibold text-slate-700 hover:border-emerald-300 hover:text-emerald-700 disabled:cursor-not-allowed disabled:opacity-60 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200 dark:hover:border-emerald-700 dark:hover:text-emerald-300"
            >
              {importando ? <Loader2 aria-hidden="true" className="h-4 w-4 animate-spin" /> : <FileUp aria-hidden="true" className="h-4 w-4" />}
              {importando ? 'Importando…' : 'Importar templates (CSV)'}
            </button>
          </>
        )}
      </div>

      {user?.isAdmin && avisoImportacao?.detalhes && <ErroRequisicaoWhatsApp erro={avisoImportacao.detalhes} />}
      {user?.isAdmin && avisoImportacao && !avisoImportacao.detalhes && (
        <div
          role={avisoImportacao.tipo === 'erro' ? 'alert' : 'status'}
          className={`flex items-start gap-2 rounded-xl border p-3 text-xs ${
            avisoImportacao.tipo === 'erro'
              ? 'border-rose-200 bg-rose-50 text-rose-700 dark:border-rose-800 dark:bg-rose-950/30 dark:text-rose-300'
              : avisoImportacao.tipo === 'aviso'
                ? 'border-amber-200 bg-amber-50 text-amber-800 dark:border-amber-800 dark:bg-amber-950/30 dark:text-amber-200'
                : 'border-emerald-200 bg-emerald-50 text-emerald-800 dark:border-emerald-800 dark:bg-emerald-950/30 dark:text-emerald-200'
          }`}
        >
          {avisoImportacao.tipo === 'sucesso' ? <CheckCircle2 aria-hidden="true" className="h-4 w-4 shrink-0" /> : <AlertCircle aria-hidden="true" className="h-4 w-4 shrink-0" />}
          {avisoImportacao.texto}
        </div>
      )}

      {erros.map((erro) => <ErroRequisicaoWhatsApp key={erro.endpoint} erro={erro} />)}

      {loading && mesesCobranca === null ? (
        <div role="status" className="flex min-h-[420px] items-center justify-center gap-2 text-sm text-slate-500"><Loader2 className="h-5 w-5 animate-spin text-emerald-600" />Carregando…</div>
      ) : activeTab === 'novo' ? (
        mesesCobranca !== null && <SelecaoNegociosDisparo selecao={selecao} onReview={() => setModalOpen(true)} bloquearRevisao={importando} carregando={loading} />
      ) : (
        <section className="overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-2xs dark:border-slate-800 dark:bg-slate-900">
          <div className="border-b border-slate-100 p-4 dark:border-slate-800"><h2 className="font-display text-sm font-bold text-slate-900 dark:text-slate-100">Histórico de disparos</h2><p className="mt-0.5 text-[11px] text-slate-500">“Aceito” confirma a criação da campanha, não a entrega da mensagem.</p></div>
          <div className="overflow-auto custom-scrollbar">
            <table className="w-full min-w-[980px] border-collapse text-left text-xs">
              <thead className="bg-slate-50 text-[10px] font-bold uppercase tracking-wider text-slate-500 dark:bg-slate-800"><tr><th className="px-4 py-3">Data</th><th className="px-4 py-3">Campanha</th><th className="px-4 py-3">Operador</th><th className="px-4 py-3">Destinatários</th><th className="px-4 py-3">Status</th><th className="px-4 py-3">ID externo</th><th className="px-4 py-3"></th></tr></thead>
              <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
                {disparos.map((disparo) => {
                  const meta = statusMeta[disparo.status] ?? statusMeta.pendente;
                  return <tr key={disparo.publicId} className="hover:bg-slate-50/70 dark:hover:bg-slate-800/40"><td className="px-4 py-3 text-slate-500">{new Date(disparo.criadoEm).toLocaleString('pt-BR')}</td><td className="px-4 py-3"><p className="font-semibold text-slate-800 dark:text-slate-100">{disparo.titulo}</p><p className="text-[10px] text-slate-400">{disparo.tipo === 'massa' ? 'Em massa' : 'Individual'} · {disparo.template}</p></td><td className="px-4 py-3 text-slate-600 dark:text-slate-300">{disparo.operadorNome}</td><td className="px-4 py-3"><span className="font-semibold text-slate-800 dark:text-slate-100">{disparo.totalDestinatarios}</span>{disparo.totalExcluidos > 0 && <span className="ml-1 text-[10px] text-amber-600">+ {disparo.totalExcluidos} excluído(s)</span>}</td><td className="px-4 py-3"><span className={`inline-flex rounded-full px-2 py-1 text-[10px] font-bold ${meta.className}`}>{meta.label}</span></td><td className="px-4 py-3 font-mono text-[11px] text-slate-500">{disparo.campanhaIdExterno ?? '—'}</td><td className="px-4 py-3 text-right"><button type="button" onClick={() => void abrirDetalhe(disparo.publicId)} className="inline-flex h-8 items-center gap-1.5 rounded-lg border border-slate-200 px-2.5 text-[11px] font-semibold text-slate-600 hover:border-indigo-300 hover:text-indigo-700 dark:border-slate-700 dark:text-slate-300"><Eye className="h-3.5 w-3.5" />Detalhes</button></td></tr>;
                })}
                {disparos.length === 0 && <tr><td colSpan={7} className="px-4 py-14 text-center text-sm text-slate-400">Nenhum disparo registrado.</td></tr>}
              </tbody>
            </table>
          </div>
        </section>
      )}

      <WhatsAppDisparoModal isOpen={modalOpen} negocioIds={selecao.selectedIdsParaDisparo} tipo="massa" onClose={() => setModalOpen(false)} onCompleted={() => { selecao.setSelectedIds([]); void carregar(mesEscolhido); }} />

      {(detail || loadingDetail) && (
        <div className="fixed inset-0 z-[100] flex items-center justify-center bg-slate-950/60 p-4 backdrop-blur-sm" onMouseDown={() => setDetail(null)}>
          <div className="flex max-h-[88vh] w-full max-w-3xl flex-col overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-2xl dark:border-slate-700 dark:bg-slate-900" onMouseDown={(e) => e.stopPropagation()}>
            {loadingDetail && !detail ? <div className="flex min-h-64 items-center justify-center"><Loader2 className="h-6 w-6 animate-spin text-indigo-600" /></div> : detail && <>
              <div className="flex items-center justify-between border-b border-slate-100 px-5 py-4 dark:border-slate-800"><div><h2 className="font-display text-base font-bold text-slate-900 dark:text-slate-100">{detail.disparo.titulo}</h2><p className="text-[11px] text-slate-500">{new Date(detail.disparo.criadoEm).toLocaleString('pt-BR')} · {detail.disparo.operadorNome}</p></div><button type="button" onClick={() => setDetail(null)} className="rounded-lg p-2 text-slate-400 hover:bg-slate-100 dark:hover:bg-slate-800"><X className="h-4 w-4" /></button></div>
              <div className="grid grid-cols-3 gap-3 border-b border-slate-100 p-4 dark:border-slate-800"><div className="rounded-xl bg-slate-50 p-3 dark:bg-slate-950"><Users className="h-4 w-4 text-indigo-500" /><p className="mt-2 text-xl font-extrabold text-slate-900 dark:text-slate-100">{detail.disparo.totalDestinatarios}</p><p className="text-[10px] text-slate-400">destinatários</p></div><div className="rounded-xl bg-slate-50 p-3 dark:bg-slate-950"><Clock3 className="h-4 w-4 text-amber-500" /><p className="mt-2 text-xl font-extrabold text-slate-900 dark:text-slate-100">{detail.disparo.totalExcluidos}</p><p className="text-[10px] text-slate-400">excluídos</p></div><div className="rounded-xl bg-slate-50 p-3 dark:bg-slate-950">{detail.disparo.status === 'aceito_fornecedor' ? <CheckCircle2 className="h-4 w-4 text-emerald-500" /> : <XCircle className="h-4 w-4 text-rose-500" />}<p className="mt-2 truncate text-xs font-bold text-slate-900 dark:text-slate-100">{statusMeta[detail.disparo.status]?.label}</p><p className="text-[10px] text-slate-400">status</p></div></div>
              <div className="mx-4 mt-4 rounded-xl border border-slate-200 bg-slate-50 p-3 text-xs text-slate-600 dark:border-slate-800 dark:bg-slate-950 dark:text-slate-300">
                <p>{detail.disparo.erro || detail.disparo.mensagemRetorno || 'Sem mensagem retornada.'}</p>
                <p className="mt-1 font-mono text-[10px] text-slate-400">{detail.disparo.endpointFornecedor} · HTTP Sisnetsul: {detail.disparo.httpStatusFornecedor ?? 'sem resposta'}</p>
              </div>
              <div className="min-h-0 flex-1 overflow-y-auto p-4 custom-scrollbar"><div className="divide-y divide-slate-100 overflow-hidden rounded-xl border border-slate-200 dark:divide-slate-800 dark:border-slate-800">{detail.destinatarios.map((item, index) => { const meta = statusMeta[item.status] ?? statusMeta.pendente; return <div key={`${item.negocioPublicId}-${index}`} className="flex items-start justify-between gap-3 px-3 py-3"><div className="min-w-0"><p className="truncate text-xs font-semibold text-slate-800 dark:text-slate-100">{item.nome}</p><p className="text-[10px] text-slate-400">{item.numero ? `+${item.numero}` : 'Sem número'}{item.erro ? ` · ${item.erro}` : ''}</p></div><span className={`shrink-0 rounded-full px-2 py-1 text-[9px] font-bold ${meta.className}`}>{meta.label}</span></div>; })}</div></div>
            </>}
          </div>
        </div>
      )}
    </div>
  );
};
