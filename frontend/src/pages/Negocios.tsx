import React, { useState, useEffect, useCallback, useDeferredValue, useMemo, useRef } from 'react';
import { AlertCircle } from 'lucide-react';
import { useAuth } from '../auth/AuthProvider';
import { useQuickActivityTemplates } from '../hooks/useQuickActivityTemplates';
import { GerenciarEtiquetaModal } from '../components/Negocios/GerenciarEtiquetaModal';
import { useSearchParams } from 'react-router-dom';
import { listarEtapas, listarNegocios, moverEtapa, type EtapaDto, type NegocioDto } from '../services/negociosService';
import { NegociosHeader } from '../components/Negocios/NegociosHeader';
import { KanbanBoard } from '../components/Negocios/KanbanBoard';
import { NegociosListView } from '../components/Negocios/NegociosListView';
import { NovoNegocioModal } from '../components/Negocios/NovoNegocioModal';
import { NegocioDetalhesDrawer } from '../components/Negocios/NegocioDetalhesDrawer';
import { QuickActivitiesDrawer } from '../components/Negocios/QuickActivitiesDrawer';
import { WhatsAppEnvioRapidoModal } from '../components/WhatsApp/WhatsAppEnvioRapidoModal';
import {
  filterNegocios,
  listarMesesCobranca,
  resolverFiltrosNegocios,
  type NegociosFilters,
} from '../components/Negocios/negociosIndicators';
import type { NegociosSort, ViewMode } from '../types';

export const NegociosPage: React.FC = () => {
  const { user } = useAuth();
  const atalhos = useQuickActivityTemplates();
  const [negocioEtiquetaId, setNegocioEtiquetaId] = useState<string | null>(null);
  const [searchParams, setSearchParams] = useSearchParams();
  const operadorFiltroInicial = searchParams.get('operador')?.trim();
  const negocioSelecionadoId = searchParams.get('negocio')?.trim();
  const abrirNovoNegocio = searchParams.get('novo') === '1';
  const [viewMode, setViewMode] = useState<ViewMode>('kanban');
  const [sortMode, setSortMode] = useState<NegociosSort>('name-asc');
  const [etapas, setEtapas]     = useState<EtapaDto[]>([]);
  const [negocios, setNegocios] = useState<NegocioDto[]>([]);
  const [loading, setLoading]   = useState(true);
  const [carregandoEtapas, setCarregandoEtapas] = useState(true);
  const consultaAtual = useRef<AbortController | null>(null);
  const [erro, setErro]         = useState<string | null>(null);
  const [modalAberto, setModalAberto] = useState(false);
  const [negocioAberto, setSelectedNegocio] = useState<NegocioDto | null>(null);
  const [quickActivitiesOpen, setQuickActivitiesOpen] = useState(false);
  const [negocioWhatsApp, setNegocioWhatsApp] = useState<NegocioDto | null>(null);
  const [filtrosEscolhidos, setFiltrosEscolhidos] = useState<Partial<NegociosFilters>>(
    () => operadorFiltroInicial ? { owner: operadorFiltroInicial } : {},
  );
  const mesesCobranca = useMemo(() => listarMesesCobranca(negocios), [negocios]);
  const filters = useMemo(
    () => resolverFiltrosNegocios(mesesCobranca, filtrosEscolhidos),
    [mesesCobranca, filtrosEscolhidos],
  );

  const escolhasAplicadas = useDeferredValue(filtrosEscolhidos);
  const filtrosAplicados = useMemo(
    () => resolverFiltrosNegocios(mesesCobranca, escolhasAplicadas),
    [mesesCobranca, escolhasAplicadas],
  );
  const negociosFiltrados = useMemo(() => filterNegocios(negocios, filtrosAplicados), [negocios, filtrosAplicados]);
  const selectedNegocio = negocioAberto
    ? negocios.find(negocio => negocio.publicId === negocioAberto.publicId) ?? negocioAberto
    : null;
  const negocioEtiqueta = negocios.find(negocio => negocio.publicId === negocioEtiquetaId);
  const clienteSelecionadoId = selectedNegocio?.clientePublicId;
  const negocioSelecionadoOculto = Boolean(selectedNegocio?.oculto);
  const negociosCliente = useMemo(() => clienteSelecionadoId
    ? negocios.filter(negocio => negocio.clientePublicId === clienteSelecionadoId && Boolean(negocio.oculto) === negocioSelecionadoOculto)
    : [], [clienteSelecionadoId, negocioSelecionadoOculto, negocios]);
  const ordenacaoDoKanban = sortMode === 'parcelas-desc' || sortMode === 'competencias-antigas-desc';
  const ordenacaoDaVista = viewMode === 'list' && ordenacaoDoKanban ? 'name-asc' : sortMode;
  const chaveVisualizacao = JSON.stringify([filtrosAplicados, ordenacaoDaVista]);

  // ── Carregamento das etapas e negócios ─────────────────────────────────────
  const carregarDados = useCallback(async () => {
    consultaAtual.current?.abort();
    const consulta = new AbortController();
    consultaAtual.current = consulta;
    try {
      setErro(null);
      const dataNegocios = await listarNegocios(consulta.signal, undefined, { incluirOcultos: true });
      if (consulta.signal.aborted) return;
      setNegocios(dataNegocios);
      setSelectedNegocio(atual => atual ? dataNegocios.find(item => item.publicId === atual.publicId) ?? atual : null);
    } catch (err) {
      if (!consulta.signal.aborted) setErro(err instanceof Error ? err.message : 'Erro ao carregar os negócios.');
    } finally {
      if (!consulta.signal.aborted) setLoading(false);
    }
  }, []);

  useEffect(() => {
    const consultaEtapas = new AbortController();
    listarEtapas(consultaEtapas.signal)
      .then(dados => { if (!consultaEtapas.signal.aborted) setEtapas(dados); })
      .catch(() => { if (!consultaEtapas.signal.aborted) setErro('Erro ao carregar as etapas do Kanban.'); })
      .finally(() => { if (!consultaEtapas.signal.aborted) setCarregandoEtapas(false); });
    void carregarDados();
    return () => {
      consultaEtapas.abort();
      consultaAtual.current?.abort();
    };
  }, [carregarDados]);

  useEffect(() => {
    if (loading || !negocioSelecionadoId) return;

    const negocioSelecionado = negocios.find(
      (negocio) => negocio.publicId === negocioSelecionadoId,
    );
    if (negocioSelecionado) setSelectedNegocio(negocioSelecionado);

    const nextParams = new URLSearchParams(searchParams);
    nextParams.delete('negocio');
    setSearchParams(nextParams, { replace: true });
  }, [loading, negocioSelecionadoId, negocios, searchParams, setSearchParams]);

  useEffect(() => {
    if (!abrirNovoNegocio) return;

    setModalAberto(true);
    const nextParams = new URLSearchParams(searchParams);
    nextParams.delete('novo');
    setSearchParams(nextParams, { replace: true });
  }, [abrirNovoNegocio, searchParams, setSearchParams]);

  // ── Callback chamado após criação bem-sucedida do negócio ─────────────────
  const handleNegocioCriado = useCallback(() => {
    // Apenas recarregamos os dados. Se for necessário, podemos otimizar 
    // recarregando apenas a lista de negócios.
    carregarDados();
  }, [carregarDados]);

  const handleDropCards = useCallback(async (negocioPublicIds: string[], novaEtapaCodigo: string) => {
    const novaEtapa = etapas.find(e => e.codigo === novaEtapaCodigo);
    if (!novaEtapa) return false;

    const ids = new Set(negocioPublicIds);
    const movimentos = negocios.filter(n => ids.has(n.publicId) && n.etapaCodigo !== novaEtapaCodigo);
    if (!movimentos.length) return false;

    const etapasAnteriores = new Map(movimentos.map(n => [n.publicId, n.etapaCodigo]));
    setNegocios(prev => prev.map(n => etapasAnteriores.has(n.publicId) ? { ...n, etapaCodigo: novaEtapaCodigo } : n));

    const resultados = await Promise.allSettled(movimentos.map(n => moverEtapa(n.publicId, novaEtapa.publicId)));
    const falharam = new Set(movimentos.filter((_, indice) => resultados[indice].status === 'rejected').map(n => n.publicId));
    if (falharam.size) {
      setNegocios(prev => prev.map(n => falharam.has(n.publicId) && n.etapaCodigo === novaEtapaCodigo
        ? { ...n, etapaCodigo: etapasAnteriores.get(n.publicId) ?? n.etapaCodigo } : n));
    }
    if (falharam.size < movimentos.length) await carregarDados();
    if (falharam.size) setErro(`Não foi possível mover ${falharam.size} negócio(s).`);
    return falharam.size === 0;
  }, [negocios, etapas, carregarDados]);

  return (
    // O AppLayout reserva 5rem acima do conteúdo e 3rem abaixo.
    <div className={`flex w-full flex-col ${viewMode === 'kanban' ? 'h-[calc(100dvh-8rem)]' : 'h-full'}`}>
      <NegociosHeader
        viewMode={viewMode}
        setViewMode={setViewMode}
        onNovoNegocio={() => setModalAberto(true)}
        negocios={negociosFiltrados}
        todosNegocios={negocios}
        filters={filters}
        mesesCobranca={mesesCobranca}
        onFiltersChange={alteracoes => setFiltrosEscolhidos(atuais => ({ ...atuais, ...alteracoes }))}
        onLimparFiltros={() => setFiltrosEscolhidos({})}
        sortMode={ordenacaoDaVista}
        onSortModeChange={setSortMode}
        carregando={loading}
      />

      {erro && (
        <div className="mb-4 p-4 rounded-xl bg-rose-50 border border-rose-200 dark:border-rose-800 text-rose-700 flex items-center gap-3">
          <AlertCircle className="w-5 h-5" />
          <p className="text-sm">{erro}</p>
        </div>
      )}

      {loading || carregandoEtapas ? (
        <div role="status" className="space-y-2 text-xs text-slate-500 dark:text-slate-400">
          <p>Carregando negócios…</p>
          <div className="flex gap-3 overflow-hidden" aria-hidden="true">
            {etapas.map(etapa => <div key={etapa.codigo} className="w-80 shrink-0 rounded-xl bg-slate-100 p-3 dark:bg-slate-900">
              <p className="mb-3 text-xs font-semibold">{etapa.nome}</p>
              <div className="h-24 motion-safe:animate-pulse rounded-lg bg-slate-200 dark:bg-slate-800" />
            </div>)}
          </div>
        </div>
      ) : viewMode === 'kanban' ? (
        <KanbanBoard 
          etapas={etapas} 
          negocios={negociosFiltrados}
          onCardClick={setSelectedNegocio}
          onGerenciarEtiqueta={negocio => setNegocioEtiquetaId(negocio.publicId)}
          onDropCard={handleDropCards}
          atalhos={atalhos}
          onOpenQuickActivitiesManager={() => setQuickActivitiesOpen(true)}
          onOpenWhatsApp={setNegocioWhatsApp}
          onAtividadeRegistrada={carregarDados}
          sortMode={ordenacaoDaVista}
        />
      ) : (
        <NegociosListView
          key={chaveVisualizacao}
          etapas={etapas}
          negocios={negociosFiltrados}
          onSelectNegocio={setSelectedNegocio}
          onUpdateEtapa={(id, etapa) => void handleDropCards([id], etapa)}
          sortMode={ordenacaoDaVista}
        />
      )}

      {/* Modal de Novo Negócio */}
      <NovoNegocioModal
        isOpen={modalAberto}
        etapas={etapas}
        onClose={() => setModalAberto(false)}
        onNegocioCriado={handleNegocioCriado}
      />

      {/* Drawer de Detalhes */}
      {selectedNegocio && (
        <NegocioDetalhesDrawer
          key={selectedNegocio.publicId}
          isOpen
          negocio={selectedNegocio}
          negociosCliente={negociosCliente}
          mesCobrancaDaTela={filtrosAplicados.mesCobranca}
          etapas={etapas}
          onClose={() => setSelectedNegocio(null)}
          onGerenciarEtiqueta={negocio => setNegocioEtiquetaId(negocio.publicId)}
          onUpdateEtapa={(id, etapa) => handleDropCards([id], etapa)}
          onAtividadeRegistrada={carregarDados}
          onTelefonesAtualizados={carregarDados}
          onResponsavelAtualizado={carregarDados}
        />
      )}

      {negocioEtiqueta && (
        <GerenciarEtiquetaModal key={`etiqueta-${negocioEtiqueta.publicId}`} negocio={negocioEtiqueta}
          administrador={user?.isAdmin === true} onClose={() => setNegocioEtiquetaId(null)}
          onAtualizado={carregarDados} />
      )}

      <QuickActivitiesDrawer 
        atalhos={atalhos}
        isOpen={quickActivitiesOpen} 
        onClose={() => setQuickActivitiesOpen(false)} 
      />

      {negocioWhatsApp && (
        <WhatsAppEnvioRapidoModal
          key={negocioWhatsApp.publicId}
          negocio={negocioWhatsApp}
          onClose={() => setNegocioWhatsApp(null)}
          onCompleted={() => void carregarDados()}
        />
      )}
    </div>
  );
};
