import type { FechamentoCobranca } from '../components/Negocios/fechamentoCobranca';
import { cicloAnterior } from '../components/Negocios/atividadesPorCiclo';
import React, { useState, useEffect, useCallback, useDeferredValue, useMemo, useRef } from 'react';
import { AlertCircle } from 'lucide-react';
import { useAuth } from '../auth/AuthProvider';
import { useQuickActivityTemplates } from '../hooks/useQuickActivityTemplates';
import { GerenciarEtiquetaModal } from '../components/Negocios/GerenciarEtiquetaModal';
import { useSearchParams } from 'react-router-dom';
import { listarCarteiraCliente, listarEtapas, listarMesesCobrancaNegocios, listarNegocios, moverEtapa, type EtapaDto, type NegocioDto } from '../services/negociosService';
import { NegociosHeader } from '../components/Negocios/NegociosHeader';
import { KanbanBoard } from '../components/Negocios/KanbanBoard';
import { NegociosListView } from '../components/Negocios/NegociosListView';
import { NovoNegocioModal } from '../components/Negocios/NovoNegocioModal';
import { NegocioDetalhesDrawer } from '../components/Negocios/NegocioDetalhesDrawer';
import { useTiposAtividade } from '../hooks/useTiposAtividade';
import { WhatsAppEnvioRapidoModal } from '../components/WhatsApp/WhatsAppEnvioRapidoModal';
import {
  filterNegocios,
  mesDoNegocio,
  DEFAULT_NEGOCIOS_FILTERS,
  manterOrigensDoRecorte,
  parametrosCarteira,
  resolverFiltrosNegocios,
  type NegociosFilters,
} from '../components/Negocios/negociosIndicators';
import type { NegociosSort, ViewMode } from '../types';
import { useAlertasSisnetsul } from '../hooks/useAlertasSisnetsul';
import { ErroRequisicaoAviso } from '../components/Erros/ErroRequisicaoAviso';
import { agruparAlertasPorNegocio } from '../components/Negocios/alertasSisnetsul';

const SEM_NEGOCIOS: NegocioDto[] = [];

export const NegociosPage: React.FC = () => {
  const { user } = useAuth();
  const atalhos = useQuickActivityTemplates();
  const catalogoAtividades = useTiposAtividade();
  const { alertas, erro: erroAlertas, marcarVisto } = useAlertasSisnetsul(true);
  const alertasPorNegocio = useMemo(() => agruparAlertasPorNegocio(alertas), [alertas]);
  const [alvosEtiqueta, setAlvosEtiqueta] = useState<NegocioDto[]>([]);
  const [searchParams, setSearchParams] = useSearchParams();
  const operadorFiltroInicial = searchParams.get('operador')?.trim();
  const negocioSelecionadoId = searchParams.get('negocio')?.trim();
  const abrirNovoNegocio = searchParams.get('novo') === '1';
  const [viewMode, setViewMode] = useState<ViewMode>('kanban');
  const [sortMode, setSortMode] = useState<NegociosSort>('name-asc');
  const [etapas, setEtapas]     = useState<EtapaDto[]>([]);
  const [fechamentos, setFechamentos] = useState<FechamentoCobranca[]>([]);
  const [catalogoMeses, setCatalogoMeses] = useState<string[] | null>(null);
  const [erroMeses, setErroMeses] = useState(false);
  const [revisaoCatalogo, setRevisaoCatalogo] = useState(0);
  const [carteira, setCarteira] = useState<{ mes: string; itens: NegocioDto[] }>();
  const atualizarCarteira = useRef<(() => Promise<void>) | null>(null);
  const atualizarFicha = useRef<(() => Promise<void>) | null>(null);
  const [carregandoEtapas, setCarregandoEtapas] = useState(true);
  const [erro, setErro] = useState<string | null>(null);
  const [erroCarteira, setErroCarteira] = useState<{ mes: string; mensagem: string }>();
  const [erroFicha, setErroFicha] = useState<{ id: string; mensagem: string }>();
  const [modalAberto, setModalAberto] = useState(false);
  const [abrirVoip, setAbrirVoip] = useState(false);
  const [negocioAbertoId, setNegocioAbertoId] = useState<string | null>(null);
  const [carteiraCliente, setCarteiraCliente] = useState<{ alvoId: string; itens: NegocioDto[] }>();
  const [mesFichaEscolhido, setMesFichaEscolhido] = useState<{ alvoId: string; mesDaTela: string; mes: string }>();
  const [negocioWhatsApp, setNegocioWhatsApp] = useState<NegocioDto | null>(null);
  const [filtrosEscolhidos, setFiltrosEscolhidos] = useState<Partial<NegociosFilters>>({});
  const filters = resolverFiltrosNegocios(catalogoMeses ?? [], filtrosEscolhidos);
  const mesEscolhido = catalogoMeses ? filters.mesCobranca : null;
  const mesCobranca = filters.mesCobranca;
  const cicloExibido = parametrosCarteira(mesCobranca).mesCobranca;
  const mesAnterior = cicloAnterior(cicloExibido, catalogoMeses?.[0]);
  const escolhasAplicadas = useDeferredValue(filtrosEscolhidos);
  const filtrosAplicados = useMemo(
    () => ({ ...DEFAULT_NEGOCIOS_FILTERS, ...escolhasAplicadas, mesCobranca }),
    [escolhasAplicadas, mesCobranca],
  );
  const negocios = carteira?.mes === mesEscolhido ? carteira.itens : SEM_NEGOCIOS;
  const falhaCarteira = erroCarteira?.mes === mesEscolhido ? erroCarteira.mensagem : null;
  const loading = !erroMeses && carteira?.mes !== mesEscolhido && !falhaCarteira;
  const negociosFiltrados = useMemo(() => filterNegocios(negocios, filtrosAplicados, alertasPorNegocio),
    [negocios, filtrosAplicados, alertasPorNegocio]);
  const etapasSelecionadas = filtrosAplicados.etapas;
  const etapasVisiveis = useMemo(
    () => etapasSelecionadas.length ? etapas.filter(etapa => etapasSelecionadas.includes(etapa.codigo)) : etapas,
    [etapas, etapasSelecionadas],
  );
  const itensCliente = carteiraCliente?.alvoId === negocioAbertoId ? carteiraCliente.itens : SEM_NEGOCIOS;
  const selectedNegocio = itensCliente.find(negocio => negocio.publicId === negocioAbertoId);
  const alvoFicha = selectedNegocio ?? negocios.find(negocio => negocio.publicId === negocioAbertoId);
  const mesPadraoFicha = alvoFicha ? mesDoNegocio(alvoFicha) : cicloExibido ?? catalogoMeses?.[0];
  const mesFicha = mesFichaEscolhido && mesFichaEscolhido.alvoId === negocioAbertoId &&
    mesFichaEscolhido.mesDaTela === mesCobranca ? mesFichaEscolhido.mes : mesPadraoFicha;
  const negociosEtiqueta = useMemo(() => {
    if (!alvosEtiqueta.length) return [];
    const porId = new Map([...itensCliente, ...negocios].map(negocio => [negocio.publicId, negocio]));
    return alvosEtiqueta.map(alvo => porId.get(alvo.publicId) ?? alvo);
  }, [alvosEtiqueta, itensCliente, negocios]);
  const ordenacaoDoKanban = sortMode === 'parcelas-desc' || sortMode === 'competencias-antigas-desc' || sortMode === 'respostas-desc';
  const ordenacaoDaVista = viewMode === 'list' && ordenacaoDoKanban ? 'name-asc' : sortMode;
  const chaveVisualizacao = JSON.stringify([filtrosAplicados, ordenacaoDaVista]);

  useEffect(() => {
    const consulta = new AbortController();
    listarEtapas(consulta.signal)
      .then(dados => { if (!consulta.signal.aborted) setEtapas(dados); })
      .catch(() => { if (!consulta.signal.aborted) setErro('Erro ao carregar as etapas do Kanban.'); })
      .finally(() => { if (!consulta.signal.aborted) setCarregandoEtapas(false); });
    return () => consulta.abort();
  }, []);

  useEffect(() => {
    const consulta = new AbortController();
    listarMesesCobrancaNegocios(consulta.signal)
      .then(({ meses, fechamentos }) => {
        if (consulta.signal.aborted) return;
        setCatalogoMeses(meses);
        setFechamentos(fechamentos ?? []);
      })
      .catch(() => { if (!consulta.signal.aborted) setErroMeses(true); });
    return () => consulta.abort();
  }, [revisaoCatalogo]);

  useEffect(() => {
    if (!mesEscolhido) return;
    const mes = mesEscolhido;
    let pendente: AbortController | undefined;
    const consultar = async () => {
      pendente?.abort();
      const consulta = new AbortController();
      pendente = consulta;
      const { mesCobranca, ...opcoes } = parametrosCarteira(mes);
      try {
        const itens = await listarNegocios(consulta.signal, mesCobranca, opcoes);
        if (consulta.signal.aborted) return;
        setFiltrosEscolhidos(atuais => {
          if (!atuais.origins?.length) return atuais;
          const origins = manterOrigensDoRecorte(atuais.origins, itens);
          return origins === atuais.origins ? atuais : { ...atuais, origins };
        });
        setCarteira({ mes, itens });
        setErroCarteira(undefined);
      } catch {
        if (!consulta.signal.aborted) setErroCarteira({ mes, mensagem: 'Erro ao carregar os negócios.' });
      }
    };
    atualizarCarteira.current = consultar;
    void consultar();
    return () => {
      pendente?.abort();
      atualizarCarteira.current = null;
    };
  }, [mesEscolhido]);

  useEffect(() => {
    if (operadorFiltroInicial) {
      setFiltrosEscolhidos(atuais => ({ ...atuais, owner: operadorFiltroInicial }));
    }
  }, [operadorFiltroInicial]);

  useEffect(() => {
    if (!negocioSelecionadoId && !abrirNovoNegocio) return;
    if (negocioSelecionadoId) setNegocioAbertoId(negocioSelecionadoId);
    if (abrirNovoNegocio) setModalAberto(true);

    const nextParams = new URLSearchParams(searchParams);
    nextParams.delete('negocio');
    nextParams.delete('novo');
    setSearchParams(nextParams, { replace: true });
  }, [negocioSelecionadoId, abrirNovoNegocio, searchParams, setSearchParams]);

  useEffect(() => {
    if (!negocioAbertoId) return;
    const id = negocioAbertoId;
    let pendente: AbortController | undefined;
    const consultar = async () => {
      pendente?.abort();
      const consulta = new AbortController();
      pendente = consulta;
      try {
        const itens = await listarCarteiraCliente(id, consulta.signal, { mesCobranca: mesFicha });
        if (consulta.signal.aborted) return;
        setCarteiraCliente({ alvoId: id, itens });
        setErroFicha(undefined);
      } catch {
        if (!consulta.signal.aborted) {
          setErroFicha({ id, mensagem: 'Não foi possível carregar a ficha do negócio.' });
        }
      }
    };
    atualizarFicha.current = consultar;
    void consultar();
    return () => {
      pendente?.abort();
      atualizarFicha.current = null;
    };
  }, [negocioAbertoId, mesFicha]);

  function abrirFicha(negocio: NegocioDto, voip = false) {
    setAbrirVoip(voip);
    if (negocio.publicId === negocioAbertoId && erroFicha?.id === negocioAbertoId) {
      setErroFicha(undefined);
      void atualizarFicha.current?.();
    }
    setNegocioAbertoId(negocio.publicId);
  }

  const carregarDados = useCallback(async () => {
    await Promise.all([atualizarCarteira.current?.(), atualizarFicha.current?.()]);
  }, []);

  const handleDropCards = useCallback(async (negocioPublicIds: string[], novaEtapaCodigo: string) => {
    const novaEtapa = etapas.find(e => e.codigo === novaEtapaCodigo);
    if (!novaEtapa) return false;

    const ids = new Set(negocioPublicIds);
    const porId = new Map([...negocios, ...itensCliente].map(negocio => [negocio.publicId, negocio]));
    const movimentos = [...ids].flatMap(id => {
      const negocio = porId.get(id);
      return negocio && negocio.etapaCodigo !== novaEtapaCodigo ? [negocio] : [];
    });
    if (!movimentos.length) return false;

    const etapasAnteriores = new Map(movimentos.map(n => [n.publicId, n.etapaCodigo]));
    const atualizarEtapas = (atualizar: (negocio: NegocioDto) => NegocioDto) => {
      setCarteira(atual => atual && { ...atual, itens: atual.itens.map(atualizar) });
      setCarteiraCliente(atual => atual && { ...atual, itens: atual.itens.map(atualizar) });
    };
    atualizarEtapas(n => etapasAnteriores.has(n.publicId) ? { ...n, etapaCodigo: novaEtapaCodigo } : n);

    setErro(null);
    const resultados = await Promise.allSettled(movimentos.map(n => moverEtapa(n.publicId, novaEtapa.publicId)));
    const falharam = new Set(movimentos.filter((_, indice) => resultados[indice].status === 'rejected').map(n => n.publicId));
    if (falharam.size) {
      atualizarEtapas(n => falharam.has(n.publicId) && n.etapaCodigo === novaEtapaCodigo
        ? { ...n, etapaCodigo: etapasAnteriores.get(n.publicId) ?? n.etapaCodigo } : n);
    }
    if (falharam.size < movimentos.length) await carregarDados();
    if (falharam.size) setErro(`Não foi possível mover ${falharam.size} negócio(s).`);
    return falharam.size === 0;
  }, [negocios, itensCliente, etapas, carregarDados]);

  const mensagemErro = erro ?? falhaCarteira
    ?? (erroMeses ? 'Não foi possível carregar os meses de cobrança.' : null)
    ?? (erroFicha?.id === negocioAbertoId ? erroFicha.mensagem : null);
  const carregandoFicha = negocioAbertoId && !selectedNegocio && erroFicha?.id !== negocioAbertoId;

  return (
    // O AppLayout reserva 5rem acima do conteúdo e 3rem abaixo.
    <div className={`flex w-full flex-col ${viewMode === 'kanban' ? 'h-[calc(100dvh-8rem)]' : 'h-full'}`}>
      <NegociosHeader
        viewMode={viewMode}
        setViewMode={setViewMode}
        onNovoNegocio={() => setModalAberto(true)}
        negocios={negociosFiltrados}
        negociosDoRecorte={negocios}
        etapas={etapas}
        filters={filters}
        mesesCobranca={catalogoMeses ?? []}
        estadoMeses={catalogoMeses ? 'pronto' : erroMeses ? 'erro' : 'carregando'}
        onFiltersChange={alteracoes => setFiltrosEscolhidos(atuais => ({ ...atuais, ...alteracoes }))}
        onLimparFiltros={() => setFiltrosEscolhidos({})}
        sortMode={ordenacaoDaVista}
        onSortModeChange={setSortMode}
        carregando={loading}
      />

      {erroAlertas && <ErroRequisicaoAviso erro={erroAlertas} />}

      {mensagemErro && (
        <div role="alert" className="mb-4 p-4 rounded-xl bg-rose-50 border border-rose-200 dark:border-rose-800 text-rose-700 flex items-center gap-3">
          <AlertCircle className="w-5 h-5" />
          <p className="text-sm">{mensagemErro}</p>
          {erroMeses && (
            <button type="button" className="text-sm font-semibold underline" onClick={() => {
              setErroMeses(false);
              setRevisaoCatalogo(revisao => revisao + 1);
            }}>
              Tentar novamente
            </button>
          )}
        </div>
      )}

      {mesCobranca === 'Todos' && (
        <p className="text-xs text-slate-600 dark:text-slate-300">
          Os totais somam os negócios de todos os meses. Uma dívida importada em mais de um mês pode aparecer mais de uma vez.
        </p>
      )}
      {mesAnterior && (
        <p role="status" className="text-xs text-slate-600 dark:text-slate-300">Fechado para importação</p>
      )}
      {loading || carregandoEtapas ? (
        <div role="status" className="space-y-2 text-xs text-slate-500 dark:text-slate-400">
          <p>Carregando negócios…</p>
          <div className="flex gap-3 overflow-hidden" aria-hidden="true">
            {etapasVisiveis.map(etapa => <div key={etapa.codigo} className="w-80 shrink-0 rounded-xl bg-slate-100 p-3 dark:bg-slate-900">
              <p className="mb-3 text-xs font-semibold">{etapa.nome}</p>
              <div className="h-24 motion-safe:animate-pulse rounded-lg bg-slate-200 dark:bg-slate-800" />
            </div>)}
          </div>
        </div>
      ) : viewMode === 'kanban' ? (
        <KanbanBoard
          alertasPorNegocio={alertasPorNegocio}
          onAlertaVisto={marcarVisto}
          etapas={etapasVisiveis}
          negocios={negociosFiltrados}
          onCardClick={abrirFicha}
          onGerenciarEtiqueta={setAlvosEtiqueta}
          etiquetaGrupoAberta={alvosEtiqueta.length > 1 ? alvosEtiqueta[0] : undefined}
          onDropCard={handleDropCards}
          atalhos={atalhos}
          catalogoAtividades={catalogoAtividades}
          mesCobranca={cicloExibido}
          mostrarMes={mesCobranca === 'Todos'}
          onOpenWhatsApp={setNegocioWhatsApp}
          onAtividadeRegistrada={carregarDados}
          sortMode={ordenacaoDaVista}
        />
      ) : (
        <NegociosListView
          key={chaveVisualizacao}
          etapas={etapas}
          negocios={negociosFiltrados}
          mostrarMes={mesCobranca === 'Todos'}
          onSelectNegocio={abrirFicha}
          onUpdateEtapa={(id, etapa) => void handleDropCards([id], etapa)}
          sortMode={ordenacaoDaVista}
        />
      )}

      {/* Modal de Novo Negócio */}
      <NovoNegocioModal
        isOpen={modalAberto}
        etapas={etapas}
        mesesCobranca={catalogoMeses}
        mesDoFiltro={mesCobranca}
        erroMeses={erroMeses}
        onClose={() => setModalAberto(false)}
        onNegocioCriado={carregarDados}
      />

      {carregandoFicha && (
        <p role="status" className="fixed right-6 bottom-6 z-50 rounded-lg bg-slate-900 px-3 py-2 text-sm text-white">
          Carregando ficha…
        </p>
      )}

      {/* Drawer de Detalhes */}
      {selectedNegocio && (
        <NegocioDetalhesDrawer
          key={selectedNegocio.publicId}
          abrirVoip={abrirVoip}
          isOpen
          negocio={selectedNegocio}
          negociosCliente={itensCliente}
          catalogoAtividades={catalogoAtividades}
          mesCobranca={mesDoNegocio(selectedNegocio)}
          mesCarteira={mesFicha}
          fechamentos={fechamentos}
          mesMaisRecente={catalogoMeses?.[0]}
          onMesCobrancaChange={mes => setMesFichaEscolhido({ alvoId: selectedNegocio.publicId, mesDaTela: mesCobranca, mes })}
          etapas={etapas}
          onClose={() => { setAbrirVoip(false); setNegocioAbertoId(null); setCarteiraCliente(undefined); setErroFicha(undefined); setMesFichaEscolhido(undefined); }}
          onGerenciarEtiqueta={negocio => setAlvosEtiqueta([negocio])}
          onOpenWhatsApp={setNegocioWhatsApp}
          onUpdateEtapa={(id, etapa) => handleDropCards([id], etapa)}
          onAtividadeRegistrada={carregarDados}
          onTelefonesAtualizados={carregarDados}
          onObservacaoClienteSalva={observacaoCliente => setCarteiraCliente(atual => atual && ({
            ...atual,
            itens: atual.itens.map(negocio => negocio.publicId === selectedNegocio.publicId
              ? { ...negocio, observacaoCliente }
              : negocio),
          }))}
          onResponsavelAtualizado={carregarDados}
        />
      )}

      {negociosEtiqueta.length > 0 && (
        <GerenciarEtiquetaModal key={alvosEtiqueta.map(alvo => alvo.publicId).join(',')} negocios={negociosEtiqueta}
          administrador={user?.isAdmin === true} onClose={() => setAlvosEtiqueta([])}
          onAtualizado={carregarDados} />
      )}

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
