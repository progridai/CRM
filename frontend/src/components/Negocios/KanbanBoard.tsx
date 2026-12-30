import { isAxiosError } from 'axios';
import { useAuth } from '../../auth/AuthProvider';
import React, { useEffect, useId, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { Loader2, X, MessageCircle, MessageSquare, Plus, FileText, ChevronDown, ChevronLeft, Trash2, Bell, History, Phone } from 'lucide-react';
import { listarAtividades, registrarAtividadeLote, type AtividadeDto, type EtapaDto, type NegocioDto } from '../../services/negociosService';
import { FiltroTipoAtividade, IconeTipoAtividade, SeletorTipoAtividade } from './TipoAtividadeCampos';
import { apresentacaoAtividade, resolverTipoSelecionado, tiposParaRegistro } from './tiposAtividade';
import type { useTiposAtividade } from '../../hooks/useTiposAtividade';
import type { QuickActivityTemplates } from '../../hooks/useQuickActivityTemplates';
import { useWhatsAppLink } from '../../hooks/useWhatsAppLink';
import { normalizarTelefoneWhatsApp } from '../../utils';
import { CobradorAvatar } from './CobradorAvatar';
import type { NegociosSort } from '../../types';
import { BotaoEtiquetaGrupo, BotaoEtiquetaNegocio } from './EtiquetaNegocioChip';
import { agruparAtividades } from './agrupamentoAtividades';
import { ExcluirAtividadeModal } from './ExcluirAtividadeModal';
import { alertaMaisRecenteDoGrupo, compararRespostasSisnetsul, detalhesRespostaSisnetsul, linkConversaSisnetsul } from './alertasSisnetsul';
import type { SisnetsulAlerta } from '../../services/sisnetsulAlertasService';

import { AbasAtividadesCiclo, HistoricoAtividadesAnteriores, type AbaAtividadesCiclo } from './HistoricoAtividadesPorCiclo';
import { mesDoNegocio, formatarPeriodo } from './negociosIndicators';
import { resumirContagemAtividades } from './atividadesPorCiclo';

interface KanbanBoardProps {
  etapas: EtapaDto[];
  mesCobranca?: string;
  mostrarMes: boolean;
  alertasPorNegocio: ReadonlyMap<string, SisnetsulAlerta>;
  onAlertaVisto: (id: string) => void;
  atalhos: QuickActivityTemplates;
  catalogoAtividades: ReturnType<typeof useTiposAtividade>;
  negocios: NegocioDto[];
  onCardClick: (negocio: NegocioDto, abrirVoip?: boolean) => void;
  onGerenciarEtiqueta: (negocios: NegocioDto[]) => void;
  etiquetaGrupoAberta?: NegocioDto;
  onDropCard: (negocioPublicIds: string[], novaEtapaCodigo: string) => void;
  onOpenWhatsApp: (negocio: NegocioDto) => void;
  onAtividadeRegistrada?: () => void;
  sortMode: NegociosSort;
}

const LIMITE_NEGOCIOS_ATIVIDADE = 50;
const CARTOES_POR_VEZ = 40;
const estiloCheckboxDestino = 'size-4 shrink-0 cursor-pointer accent-indigo-600 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-500 disabled:cursor-not-allowed dark:accent-indigo-400';

const formatCurrency = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' }).format;
const compararNomes = new Intl.Collator('pt-BR', { sensitivity: 'base', numeric: true }).compare;
const calendarioCobranca = new Intl.DateTimeFormat('pt-BR', {
  timeZone: 'America/Sao_Paulo', year: 'numeric', month: 'numeric',
});
const MESES_ABREV = ['Jan', 'Fev', 'Mar', 'Abr', 'Mai', 'Jun', 'Jul', 'Ago', 'Set', 'Out', 'Nov', 'Dez'];

function resumirCompetenciasAntigas(grupo: NegocioDto[], primeiroMesRecente: number) {
  const competencias = new Set<number>();
  let maisAntiga = primeiroMesRecente;
  for (const { competenciaMes, competenciaAno } of grupo) {
    if (!competenciaAno || competenciaMes < 1 || competenciaMes > 12) continue;
    const periodo = competenciaAno * 12 + competenciaMes - 1;
    if (periodo >= primeiroMesRecente) continue;
    competencias.add(periodo);
    maisAntiga = Math.min(maisAntiga, periodo);
  }
  return { quantidade: competencias.size, maisAntiga };
}

function SeloAtividadeAgrupada({ grupo, destinos }: { grupo: NegocioDto[]; destinos: string[] }) {
  const referencias = grupo.filter(item => destinos.includes(item.publicId)).map(item => {
    const competencia = `${String(item.competenciaMes).padStart(2, '0')}/${item.competenciaAno}`;
    return item.referencia ? `${competencia} · ${item.referencia}` : competencia;
  }).join(', ');

  return (
    <span
      role="img"
      aria-label={`Lançada em ${destinos.length} negócios: ${referencias}`}
      title={referencias}
      className="relative z-10 shrink-0 rounded bg-indigo-50 px-1 py-0.5 text-[10px] font-semibold leading-none tabular-nums text-indigo-700 dark:bg-indigo-950 dark:text-indigo-300"
    >
      ×{destinos.length}
    </span>
  );
}

function DescricaoAtividade({ descricao, titulo }: { descricao: string; titulo: string }) {
  const texto = useRef<HTMLParagraphElement>(null);
  const descricaoId = useId();
  const [expandida, setExpandida] = useState(false);
  const [truncada, setTruncada] = useState(false);
  const podeExpandir = truncada || /[\r\n]/.test(descricao.trim());

  useLayoutEffect(() => {
    const elemento = texto.current;
    if (!elemento || expandida) return;

    const medir = () => setTruncada(elemento.scrollWidth > elemento.clientWidth);
    medir();
    const observer = new ResizeObserver(medir);
    observer.observe(elemento);
    document.fonts.addEventListener('loadingdone', medir);
    return () => {
      observer.disconnect();
      document.fonts.removeEventListener('loadingdone', medir);
    };
  }, [descricao, expandida]);

  return (
    <>
      <p
        id={descricaoId}
        ref={texto}
        className={`mt-0.5 text-[11px] leading-4 text-slate-500 dark:text-slate-400 ${
          expandida ? 'whitespace-pre-wrap wrap-anywhere' : 'truncate'
        }`}
      >
        {descricao}
      </p>
      {(podeExpandir || expandida) && (
        <button
          type="button"
          aria-controls={descricaoId}
          aria-expanded={expandida}
          aria-label={`${expandida ? 'Ver menos' : 'Ver mais'} sobre ${titulo}`}
          onClick={event => {
            event.stopPropagation();
            setExpandida(atual => !atual);
          }}
          className="mt-0.5 inline-flex cursor-pointer items-center gap-0.5 rounded text-[10px] font-medium text-indigo-600 hover:underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-500 after:absolute after:inset-0 dark:text-indigo-400"
        >
          {expandida ? 'Ver menos' : 'Ver mais'}
          <ChevronDown aria-hidden="true" className={`size-3 ${expandida ? 'rotate-180' : ''}`} />
        </button>
      )}
    </>
  );
}

export const KanbanBoard: React.FC<KanbanBoardProps> = ({ etapas, mesCobranca, mostrarMes, negocios, atalhos, catalogoAtividades, alertasPorNegocio, onAlertaVisto, onCardClick, onGerenciarEtiqueta, etiquetaGrupoAberta, onDropCard, onOpenWhatsApp, onAtividadeRegistrada, sortMode }) => {
  const { user } = useAuth();
  const { getWhatsAppLink } = useWhatsAppLink();
  const [limitesPorEtapa, setLimitesPorEtapa] = useState<Record<string, number>>({});
  const [openGroup, setOpenGroup] = useState<string | null>(null);
  const [abaAtividades, setAbaAtividades] = useState<AbaAtividadesCiclo>('atual');
  const [groupAtividades, setGroupAtividades] = useState<AtividadeDto[] | null>(null);
  const [atividadeParaExcluir, setAtividadeParaExcluir] = useState<AtividadeDto | null>(null);
  const [loadingAtividades, setLoadingAtividades] = useState(false);
  const consultaAtividades = useRef<AbortController | null>(null);
  const [panelMode, setPanelMode] = useState<'history' | 'menu' | 'create' | 'quick'>('history');
  const [selectedNegocioIds, setSelectedNegocioIds] = useState<Set<string>>(() => new Set());
  const [destinoListaAberta, setDestinoListaAberta] = useState(false);
  const destinoListaId = useId();
  const [submittingAtividade, setSubmittingAtividade] = useState(false);
  const [submittingShortcutId, setSubmittingShortcutId] = useState<string | null>(null);
  const [tipoEscolhido, setNewActivityType] = useState('');
  const [filtroTipo, setFiltroTipo] = useState<string | null>(null);
  const { tipos, erro: erroTipos } = catalogoAtividades;
  const tiposManuais = tiposParaRegistro(tipos);
  const newActivityType = resolverTipoSelecionado(tiposManuais, tipoEscolhido);
  const [newActivityTitle, setNewActivityTitle] = useState('');
  const [newActivityDescription, setNewActivityDescription] = useState('');
  const [activityError, setActivityError] = useState<string | null>(null);
  const activityPanelRef = useRef<HTMLDivElement>(null);
  const enviandoAtividade = useRef(false);

  let primeiroMesRecente = 0;
  if (sortMode === 'competencias-antigas-desc') {
    const partes = calendarioCobranca.formatToParts(new Date());
    const ano = Number(partes.find(parte => parte.type === 'year')?.value);
    const mes = Number(partes.find(parte => parte.type === 'month')?.value);
    primeiroMesRecente = ano * 12 + mes - 1 - 2;
  }

  const alertasParaOrdenar = sortMode === 'respostas-desc' ? alertasPorNegocio : null;
  const colunas = useMemo(() => {
    const porEtapa = new Map<string, { clientes: Map<string, NegocioDto[]>; totalValor: number; quantidade: number }>();
    for (const negocio of negocios) {
      const { etapaCodigo, clientePublicId } = negocio;
      const coluna = porEtapa.get(etapaCodigo) ?? { clientes: new Map<string, NegocioDto[]>(), totalValor: 0, quantidade: 0 };
      const chave = mostrarMes ? `${clientePublicId}|${mesDoNegocio(negocio) ?? ""}` : clientePublicId;
      const grupo = coluna.clientes.get(chave) ?? [];
      grupo.push(negocio);
      coluna.clientes.set(chave, grupo);
      coluna.totalValor += negocio.valor;
      coluna.quantidade++;
      porEtapa.set(etapaCodigo, coluna);
    }

    const ordenarPorValor = sortMode === 'value-asc' || sortMode === 'value-desc';
    const direcao = sortMode === 'value-desc' || sortMode === 'name-desc' ? -1 : 1;
    return new Map([...porEtapa].map(([codigo, coluna]) => {
      const ordenarPorCompetencias = sortMode === 'competencias-antigas-desc' &&
        etapas.some(etapa => etapa.codigo === codigo && etapa.classificacao === 'aberta');
      const grupos = [...coluna.clientes].map(([cliente, grupo]) => ({
        chave: `${codigo}|${cliente}`,
        grupo: grupo.sort((a, b) => a.competenciaAno - b.competenciaAno || a.competenciaMes - b.competenciaMes),
        totalGrupo: grupo.reduce((total, item) => total + item.valor, 0),
        alertaParaOrdenacao: alertasParaOrdenar ? alertaMaisRecenteDoGrupo(grupo, alertasParaOrdenar) : undefined,
        competenciasAntigas: ordenarPorCompetencias ? resumirCompetenciasAntigas(grupo, primeiroMesRecente) : null,
      }));
      grupos.sort((a, b) => {
        if (ordenarPorValor) return direcao * (a.totalGrupo - b.totalGrupo);
        if (a.competenciasAntigas && b.competenciasAntigas) {
          const porCompetencias = b.competenciasAntigas.quantidade - a.competenciasAntigas.quantidade ||
            a.competenciasAntigas.maisAntiga - b.competenciasAntigas.maisAntiga;
          if (porCompetencias) return porCompetencias;
        }
        const porQuantidade = sortMode === 'parcelas-desc' ? b.grupo.length - a.grupo.length : 0;
        const porResposta = compararRespostasSisnetsul(a.alertaParaOrdenacao, b.alertaParaOrdenacao);
        return porResposta || porQuantidade || direcao * compararNomes(a.grupo[0].nomeCliente, b.grupo[0].nomeCliente);
      });
      return [codigo, { grupos, totalValor: coluna.totalValor, quantidade: coluna.quantidade }] as const;
    }));
  }, [negocios, etapas, sortMode, primeiroMesRecente, alertasParaOrdenar, mostrarMes]);

  const atividadesAgrupadas = useMemo(() => groupAtividades ? agruparAtividades(groupAtividades) : null, [groupAtividades]);
  const atividadesVisiveis = filtroTipo === null
    ? atividadesAgrupadas
    : atividadesAgrupadas?.filter(({ atividade }) => atividade.tipo === filtroTipo);
  useEffect(() => () => consultaAtividades.current?.abort(), []);

  const [panelAnchor, setPanelAnchor] = useState({ x: 0, y: 0 });

  const anchorAtClick = (event: React.MouseEvent) => {
    const rect = event.currentTarget.getBoundingClientRect();
    setPanelAnchor(event.detail === 0
      ? { x: rect.right, y: rect.top }
      : { x: event.clientX, y: event.clientY });
  };

  const keepPanelPosition = () => {
    const rect = activityPanelRef.current?.getBoundingClientRect();
    if (rect) setPanelAnchor({ x: rect.left, y: rect.top });
  };

  useLayoutEffect(() => {
    const panel = activityPanelRef.current;
    if (!openGroup || !panel) return;

    const positionPanel = () => {
      const margin = 12;
      panel.style.maxHeight = `${Math.min(500, window.innerHeight - margin * 2)}px`;
      const { width, height } = panel.getBoundingClientRect();
      // Prefer the click position; shift only as far as necessary to stay on screen.
      panel.style.left = `${Math.max(margin, Math.min(panelAnchor.x, window.innerWidth - width - margin))}px`;
      panel.style.top = `${Math.max(margin, Math.min(panelAnchor.y, window.innerHeight - height - margin))}px`;
    };

    positionPanel();
    const observer = new ResizeObserver(positionPanel);
    observer.observe(panel);
    window.addEventListener('resize', positionPanel);
    return () => {
      observer.disconnect();
      window.removeEventListener('resize', positionPanel);
    };
  }, [openGroup, panelMode, panelAnchor]);

  const { templates: shortcuts, loading: loadingShortcuts, erro: erroAtalhos } = atalhos;

  useEffect(() => {
    if (!openGroup) return;

    const closeOnOutsideClick = (event: PointerEvent) => {
      const target = event.target as HTMLElement;
      if (atividadeParaExcluir || enviandoAtividade.current || activityPanelRef.current?.contains(target) || target.closest('[data-activity-trigger]')) return;
      setOpenGroup(null);
    };

    const closeOnEscape = (event: KeyboardEvent) => {
      if (event.key === 'Escape' && !atividadeParaExcluir && !enviandoAtividade.current) setOpenGroup(null);
    };

    document.addEventListener('pointerdown', closeOnOutsideClick);
    document.addEventListener('keydown', closeOnEscape);

    return () => {
      document.removeEventListener('pointerdown', closeOnOutsideClick);
      document.removeEventListener('keydown', closeOnEscape);
    };
  }, [openGroup, atividadeParaExcluir]);

  const handleOpenActivitiesPanel = async (
    e: React.MouseEvent,
    chave: string,
    idsStr: string,
    mode: 'history' | 'menu',
    aba: AbaAtividadesCiclo = 'atual',
  ) => {
    e.stopPropagation();
    if (enviandoAtividade.current) return;
    consultaAtividades.current?.abort();
    if (openGroup === chave && panelMode === mode && (mode !== 'history' || abaAtividades === aba)) {
      setOpenGroup(null);
      return;
    }

    anchorAtClick(e);
    setOpenGroup(chave);
    setPanelMode(mode);
    setDestinoListaAberta(false);

    const ids = idsStr.split(',');

    if (mode === 'menu') {
      setNewActivityType('');
      setNewActivityTitle('');
      setNewActivityDescription('');
      setActivityError(null);
      setSubmittingShortcutId(null);
      return;
    }

    const consulta = new AbortController();
    consultaAtividades.current = consulta;
    setAbaAtividades(aba);
    setFiltroTipo(null);
    setGroupAtividades(null);
    setLoadingAtividades(true);
    try {
      const data = await listarAtividades(ids, consulta.signal, mesCobranca);
      if (!consulta.signal.aborted) setGroupAtividades(data);
    } catch (err) {
      if (!consulta.signal.aborted) console.error(err);
    } finally {
      if (!consulta.signal.aborted) setLoadingAtividades(false);
    }
  };

  const handleCreateActivity = async (
    destinos: string[],
    tipo: string,
    titulo: string,
    descricao: string,
    shortcutId: string | null = null,
  ) => {
    if (enviandoAtividade.current || destinos.length === 0 || destinos.length > LIMITE_NEGOCIOS_ATIVIDADE) return;

    enviandoAtividade.current = true;
    setSubmittingAtividade(true);
    setSubmittingShortcutId(shortcutId);
    setActivityError(null);
    try {
      await registrarAtividadeLote(destinos, { tipo, titulo, descricao });
    } catch (erro) {
      const mensagem = isAxiosError<{ message?: string }>(erro) ? erro.response?.data?.message : undefined;
      setActivityError(mensagem || 'Não foi possível registrar a atividade. Tente novamente.');
      return;
    } finally {
      enviandoAtividade.current = false;
      setSubmittingAtividade(false);
      setSubmittingShortcutId(null);
    }

    setNewActivityTitle('');
    setNewActivityDescription('');
    setOpenGroup(null);
    onAtividadeRegistrada?.();
  };

  const handleDragStart = (e: React.DragEvent<HTMLDivElement>, payload: string) => {
    e.dataTransfer.setData('text/plain', payload);
  };

  const handleDragOver = (e: React.DragEvent<HTMLElement>) => {
    e.preventDefault();
  };

  const handleDrop = (e: React.DragEvent<HTMLElement>, etapaCodigo: string) => {
    e.preventDefault();
    const ids = e.dataTransfer.getData('text/plain').split(',').map(id => id.trim()).filter(Boolean);
    if (ids.length) onDropCard(ids, etapaCodigo);
  };

  return (
    <div
      id="kanban-columns"
      role="region"
      tabIndex={0}
      aria-label="Colunas do Kanban"
      className="kanban-horizontal-scrollbar -mx-4 min-h-64 min-w-0 flex-1 overflow-x-auto overflow-y-hidden px-4 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-indigo-500 sm:mx-0 sm:px-0"
    >
      <div className="-ml-2 flex h-full w-max min-w-full items-stretch">
        {etapas.map((etapa) => {
          const { grupos, totalValor, quantidade } = colunas.get(etapa.codigo) ?? { grupos: [], totalValor: 0, quantidade: 0 };

          const limite = limitesPorEtapa[etapa.codigo] ?? CARTOES_POR_VEZ;

          // Fallback para cor_hex vazio
          const color = etapa.corHex || '#94a3b8';
          
          // Adiciona opacidade de ~8% via hexadecimal (ex: #6366f1 -> #6366f115)
          const fallbackBgColor = color + '15';

          return (
            <div
              key={etapa.codigo}
              className="flex w-[346px] shrink-0 px-2"
              onDragOver={handleDragOver}
              onDrop={(e) => handleDrop(e, etapa.codigo)}
              aria-label={`Área de destino da etapa ${etapa.nome}`}
            >
              <section
                style={{ backgroundColor: `var(--kanban-${etapa.codigo}-bg, ${fallbackBgColor})` }}
                className="flex w-full flex-col gap-3 rounded-2xl border border-slate-200/60 p-2 transition-colors dark:border-slate-800/80"
              >
              {/* Column Header */}
              <div className="flex shrink-0 items-center justify-between gap-2 px-2 py-1.5">
                <div className="flex items-center gap-1.5 min-w-0">
                  <h2
                    className="font-display text-xs font-bold text-slate-800 dark:text-slate-200 tracking-tight whitespace-nowrap"
                    title={etapa.nome}
                  >
                    {etapa.nome}
                  </h2>
                  <span className="min-w-4 h-4 px-1.5 rounded-full bg-slate-200/90 dark:bg-slate-800 text-slate-700 dark:text-slate-300 text-[10px] font-bold flex items-center justify-center leading-none shrink-0 border border-transparent dark:border-slate-700/60">
                    {quantidade}
                  </span>
                </div>

                <div className="flex items-center justify-end shrink-0">
                  <span className="px-2 py-0.5 rounded-md bg-white/85 dark:bg-slate-800/90 border border-slate-200/70 dark:border-slate-700 text-[11px] font-semibold text-slate-600 dark:text-slate-300 tracking-tight tabular-nums shadow-2xs">
                    {formatCurrency(totalValor)}
                  </span>
                </div>
              </div>

              {/* Área de Cards */}
              <div
                role="region"
                aria-label={`Negócios em ${etapa.nome}`}
                tabIndex={quantidade > 0 ? 0 : undefined}
                className="custom-scrollbar flex min-h-0 flex-1 flex-col gap-2.5 overflow-y-auto overscroll-y-contain rounded-xl focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-indigo-500"
              >
                {quantidade === 0 ? (
                  <div className="flex h-36 shrink-0 items-center justify-center rounded-xl border-2 border-dashed border-slate-300/50 bg-white/30 dark:border-slate-700/50 dark:bg-slate-900/20">
                    <span className="text-xs font-medium text-slate-400 dark:text-slate-500">
                      Nenhum negócio
                    </span>
                  </div>
                ) : grupos.slice(0, limite).map(({ chave, grupo, totalGrupo, alertaParaOrdenacao }) => {
                      const { desteMes: totalAtividades, anteriores } = resumirContagemAtividades(grupo);
                      const resumoAtividades = `${totalAtividades} atividades neste mês de cobrança · ${anteriores} em meses anteriores`;
                      const primeiro = grupo[0];
                      const mesGrupo = mostrarMes ? mesDoNegocio(primeiro) : undefined;
                      const alerta = alertasParaOrdenar ? alertaParaOrdenacao : alertaMaisRecenteDoGrupo(grupo, alertasPorNegocio);
                      const telefonePrincipal = primeiro.telefonePrincipal;
                      const telefoneDoCartao = alerta && alerta.numero !== normalizarTelefoneWhatsApp(telefonePrincipal ?? '')
                        ? alerta.numero.slice(2) : telefonePrincipal;
                      const conversaAlerta = alerta ? linkConversaSisnetsul(alerta) : undefined;
                      const detalhesAlerta = alerta ? detalhesRespostaSisnetsul(alerta) : undefined;
                      const marcarAlertaVisto = (event: React.MouseEvent<HTMLAnchorElement>) => {
                        event.stopPropagation();
                        if (alerta) onAlertaVisto(alerta.id);
                      };
                      const ids = grupo.map(negocio => negocio.publicId);
                      const idsGrupo = ids.join(',');
                      const destinos = ids.length === 1 ? ids : ids.filter(id => selectedNegocioIds.has(id));
                      const todosSelecionados = destinos.length === ids.length;
                      const destinoInvalido = destinos.length === 0 || destinos.length > LIMITE_NEGOCIOS_ATIVIDADE;
                      const seletorDestino = openGroup === chave && grupo.length > 1 && (
                        <div className="min-w-0">
                          <button
                            type="button"
                            aria-expanded={destinoListaAberta}
                            aria-controls={destinoListaId}
                            disabled={submittingAtividade}
                            onClick={() => setDestinoListaAberta(aberta => !aberta)}
                            className={`flex w-full cursor-pointer items-center justify-between gap-2 rounded-md border border-slate-200 px-2 py-1.5 text-left text-xs font-medium tabular-nums hover:bg-slate-50 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-500 disabled:cursor-not-allowed disabled:opacity-60 dark:border-slate-700 dark:hover:bg-slate-800/60 ${
                              destinos.length === 0 ? 'text-rose-600 dark:text-rose-400' : 'text-slate-700 dark:text-slate-200'
                            }`}
                          >
                            <span>
                              Negócios de destino: {todosSelecionados
                                ? `Todos (${ids.length})`
                                : destinos.length === 0
                                  ? 'Nenhum selecionado'
                                  : `${destinos.length} de ${ids.length} selecionados`}
                            </span>
                            <ChevronDown
                              aria-hidden="true"
                              className={`size-3.5 shrink-0 motion-safe:transition-transform ${destinoListaAberta ? 'rotate-180' : ''}`}
                            />
                          </button>
                          {destinoInvalido && (
                            <p className="mt-1 text-[10px] text-rose-600 dark:text-rose-400">
                              {destinos.length === 0 ? 'Marque ao menos um negócio' : 'Marque no máximo 50 negócios'}
                            </p>
                          )}
                          <div id={destinoListaId} hidden={!destinoListaAberta}>
                            {destinoListaAberta && (
                              <fieldset
                                disabled={submittingAtividade}
                                className="mt-1 min-w-0 rounded-md border border-slate-200 px-2 pb-1 dark:border-slate-700"
                              >
                                <legend className="sr-only">Negócios de destino</legend>
                                <div className="py-1.5">
                                  <label className="flex cursor-pointer items-center gap-2 text-xs font-semibold text-slate-700 dark:text-slate-200">
                                    <input
                                      type="checkbox"
                                      checked={todosSelecionados}
                                      ref={input => {
                                        if (input) input.indeterminate = destinos.length > 0 && !todosSelecionados;
                                      }}
                                      onChange={event => setSelectedNegocioIds(new Set(event.target.checked ? ids : []))}
                                      className={estiloCheckboxDestino}
                                    />
                                    Selecionar todos
                                  </label>
                                </div>
                                <div className="max-h-36 space-y-1 overflow-y-auto overscroll-contain px-1 py-1">
                                  {grupo.map(negocio => (
                                    <label
                                      key={negocio.publicId}
                                      className="flex cursor-pointer items-center gap-2 rounded px-1 py-1 text-xs text-slate-700 hover:bg-slate-100 dark:text-slate-200 dark:hover:bg-slate-800"
                                    >
                                      <input
                                        type="checkbox"
                                        checked={selectedNegocioIds.has(negocio.publicId)}
                                        onChange={event => {
                                          const marcado = event.target.checked;
                                          setSelectedNegocioIds(atuais => {
                                            const proximos = new Set(atuais);
                                            if (marcado) proximos.add(negocio.publicId);
                                            else proximos.delete(negocio.publicId);
                                            return proximos;
                                          });
                                        }}
                                        className={estiloCheckboxDestino}
                                      />
                                      {negocio.competenciaAno && negocio.competenciaMes
                                        ? `${negocio.competenciaMes}/${negocio.competenciaAno}`
                                        : 'Sem competência'} · {formatCurrency(negocio.valor)}
                                    </label>
                                  ))}
                                </div>
                              </fieldset>
                            )}
                          </div>
                        </div>
                      );

                      const agrupado = grupo.length > 1;
                      const acoesCabecalho = (
                        <div className={`relative ml-2 flex shrink-0 items-center gap-1 ${agrupado ? 'h-4' : ''}`}>
                          <button
                            type="button"
                            data-activity-trigger
                            onClick={(e) => handleOpenActivitiesPanel(e, chave, idsGrupo, 'history')}
                            className={`inline-flex ${agrupado ? 'h-5' : 'h-6'} items-center gap-1 rounded-md border px-1.5 text-[10px] font-semibold transition-colors ${openGroup === chave && panelMode === 'history' ? 'border-indigo-300 bg-indigo-50 text-indigo-600 dark:border-indigo-800 dark:bg-indigo-900/30 dark:text-indigo-400' : 'border-slate-200/70 bg-slate-50 text-slate-400 hover:bg-slate-100 hover:text-slate-600 dark:border-slate-700/80 dark:bg-slate-800/80 dark:text-slate-500 dark:hover:bg-slate-800 dark:hover:text-slate-300'}`}
                            title={mesCobranca ? resumoAtividades : `Ver histórico de atividades (${totalAtividades})`}
                            aria-label={`Ver histórico de atividades de ${primeiro.nomeCliente}`}
                          >
                            <svg xmlns="http://www.w3.org/2000/svg" width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" className="w-3 h-3"><path d="M7.9 20A9 9 0 1 0 4 16.1L2 22Z"/></svg>
                            <span>{totalAtividades}</span>
                          </button>
                          {mesCobranca && anteriores > 0 && (
                            <button type="button" data-activity-trigger
                              onClick={event => void handleOpenActivitiesPanel(event, chave, idsGrupo, 'history', 'anteriores')}
                              title={resumoAtividades} aria-label={`Ver ${anteriores} atividades de meses anteriores`}
                              className="inline-flex h-5 items-center gap-1 rounded-md border border-slate-200 px-1.5 text-[10px] text-slate-600 dark:border-slate-700 dark:text-slate-300">
                              <History aria-hidden="true" className="size-3" /> {anteriores}
                            </button>
                          )}
                          <button
                            type="button"
                            data-activity-trigger
                            onClick={(e) => handleOpenActivitiesPanel(e, chave, idsGrupo, 'menu')}
                            className={`inline-flex ${agrupado ? 'h-5' : 'h-6'} w-6 items-center justify-center rounded-md border transition-colors ${openGroup === chave && panelMode !== 'history' ? 'border-indigo-300 bg-indigo-50 text-indigo-600 dark:border-indigo-800 dark:bg-indigo-900/30 dark:text-indigo-400' : 'border-slate-200/70 bg-slate-50 text-slate-400 hover:border-indigo-200 hover:bg-indigo-50 hover:text-indigo-600 dark:border-slate-700/80 dark:bg-slate-800/80 dark:text-slate-500 dark:hover:border-indigo-800 dark:hover:bg-indigo-950/40 dark:hover:text-indigo-400'}`}
                            title="Adicionar atividade"
                            aria-label={`Adicionar atividade para ${primeiro.nomeCliente}`}
                          >
                            <Plus className="h-3.5 w-3.5" strokeWidth={2.5} />
                          </button>
                        </div>
                      );

                      return (
                        <div
                          key={chave}
                          draggable
                          onDragStart={(e) => handleDragStart(e, idsGrupo)}
                          className={`group/card relative shrink-0 gap-2 rounded-xl border border-slate-200/80 bg-white p-3 shadow-2xs transition-all duration-150 hover:border-slate-300 hover:shadow-md active:cursor-grabbing cursor-grab dark:border-slate-800/90 dark:bg-slate-900/90 dark:hover:border-slate-700 ${agrupado
                            ? 'grid grid-cols-[minmax(7.25rem,max-content)_minmax(0,1fr)_max-content]'
                            : 'flex flex-col'}`}
                        >
                          {/* Cabeçalho do Grupo */}
                          <div
                            role="button"
                            tabIndex={0}
                            title={`Abrir primeiro negócio de ${primeiro.nomeCliente}`}
                            onClick={() => onCardClick(primeiro)}
                            onKeyDown={(event) => {
                              if (event.target !== event.currentTarget) return;
                              if (event.key === 'Enter' || event.key === ' ') {
                                event.preventDefault();
                                onCardClick(primeiro);
                              }
                            }}
                            className={`cursor-pointer items-start rounded-md outline-none focus-visible:ring-2 focus-visible:ring-indigo-500/60 ${agrupado
                              ? 'col-span-full grid grid-cols-subgrid'
                              : 'flex justify-between'}`}
                          >
                            <div className={agrupado ? 'contents' : 'min-w-0 flex-1'}>
                              <div className={agrupado ? 'col-span-full flex min-w-0 items-start justify-between' : 'contents'}>
                                <h3 className="min-w-0 truncate font-display text-xs font-semibold tracking-tight text-slate-900 dark:text-slate-100">
                                  {primeiro.nomeCliente}
                                  {mostrarMes && <span className="ml-1 text-[10px] font-normal">
                                    {mesGrupo ? formatarPeriodo(mesGrupo) : 'Sem mês'}
                                  </span>}
                                </h3>
                                {agrupado && acoesCabecalho}
                              </div>
                              <div className={agrupado ? 'col-span-full grid min-w-0 grid-cols-subgrid items-center' : 'contents'}>
                                <div className="flex min-w-0 items-center gap-1">
                                  {telefoneDoCartao && !primeiro.oculto ? (
                                    <a
                                      href={conversaAlerta ?? getWhatsAppLink(telefoneDoCartao)}
                                      target="_blank"
                                      rel="noopener noreferrer"
                                      onClick={marcarAlertaVisto}
                                      onAuxClick={event => { if (event.button === 1) marcarAlertaVisto(event); }}
                                      className="group/phone mt-0.5 inline-flex min-w-0 max-w-full items-center gap-1.5 rounded px-1 py-0.5 -ml-1 text-[11px] font-medium tracking-tight text-slate-500 transition-all hover:bg-emerald-50/80 hover:text-emerald-600 dark:text-slate-400 dark:hover:bg-emerald-950/40 dark:hover:text-emerald-400"
                                      title="Conversar no WhatsApp"
                                      aria-label={`Conversar com ${primeiro.nomeCliente} no WhatsApp pelo número ${telefoneDoCartao}`}
                                    >
                                      <span className={agrupado ? 'whitespace-nowrap' : 'truncate'}>{telefoneDoCartao}</span>
                                      <span className={`inline-flex h-[18px] w-[18px] shrink-0 items-center justify-center rounded-full bg-[#25D366] text-white shadow-2xs transition-all duration-150 group-hover/phone:scale-110 group-hover/phone:bg-[#20bd5a] group-hover/phone:opacity-100 group-focus-visible/phone:opacity-100 ${alerta ? "opacity-100" : "opacity-0"}`}>
                                        <MessageCircle className="h-2.5 w-2.5 fill-white/30 text-white" strokeWidth={2.4} />
                                      </span>
                                    </a>
                                  ) : (
                                    <div className={`mt-0.5 text-[11px] font-medium tracking-tight text-slate-500 dark:text-slate-400 ${agrupado ? 'whitespace-nowrap' : 'truncate'}`}>
                                      {primeiro.telefonePrincipal || 'Telefone não informado'}
                                    </div>
                                  )}
                                  {alerta && !primeiro.oculto && (
                                    <a href={conversaAlerta} target="_blank" rel="noopener noreferrer"
                                      onClick={marcarAlertaVisto}
                                      onAuxClick={event => { if (event.button === 1) marcarAlertaVisto(event); }}
                                      title={detalhesAlerta} aria-label={detalhesAlerta}
                                      className="relative mt-0.5 inline-flex size-5 shrink-0 items-center justify-center rounded-full text-orange-600 hover:bg-orange-100 focus-visible:outline-2 focus-visible:outline-orange-500 dark:text-orange-400 dark:hover:bg-orange-950/60">
                                      <Bell aria-hidden="true" className="size-3.5" />
                                      <span aria-hidden="true" className="absolute right-0 top-0 size-1.5 rounded-full bg-orange-500 motion-safe:animate-pulse" />
                                    </a>
                                  )}
                                </div>
                                {agrupado && (
                                  <BotaoEtiquetaGrupo
                                    aberto={etiquetaGrupoAberta?.clientePublicId === primeiro.clientePublicId &&
                                      etiquetaGrupoAberta?.etapaCodigo === primeiro.etapaCodigo &&
                                      (!mostrarMes || mesDoNegocio(etiquetaGrupoAberta) === mesGrupo)}
                                    aoClicar={() => onGerenciarEtiqueta(grupo)}
                                  />
                                )}
                              </div>
                            </div>
                            {!agrupado && acoesCabecalho}
                          </div>

                          {/* Popover de Atividades */}
                          {openGroup === chave && createPortal(
                            <div
                              ref={activityPanelRef}
                              className={`fixed z-50 flex max-w-[calc(100vw-24px)] flex-col overflow-hidden border border-slate-200 bg-white shadow-2xl dark:border-slate-700 dark:bg-slate-900 ${
                                panelMode === 'menu'
                                  ? 'w-[250px] rounded-lg p-1.5'
                                  : 'w-[320px] rounded-xl'
                              }`}
                              onClick={(e) => e.stopPropagation()}
                              onDragStart={(e) => { e.preventDefault(); e.stopPropagation(); }}
                              draggable={true}
                              style={{ left: panelAnchor.x, top: panelAnchor.y }}
                            >

                              {panelMode !== 'menu' && (
                                <div className="flex items-center justify-between px-4 py-3 border-b border-slate-100 dark:border-slate-800">
                                  <div className="flex items-center gap-2">
                                    <div className="w-6 h-6 rounded-md bg-indigo-50 dark:bg-indigo-900/30 flex items-center justify-center text-indigo-600 dark:text-indigo-400">
                                      {panelMode === 'history' ? <MessageSquare className="w-3.5 h-3.5" /> : <Plus className="w-3.5 h-3.5" />}
                                    </div>
                                    <span className="font-bold text-[13px] text-slate-800 dark:text-slate-100">
                                      {panelMode === 'history'
                                        ? 'Histórico de atividades'
                                        : panelMode === 'quick'
                                          ? 'Registrar atividade rápida'
                                          : 'Cadastrar atividade'}
                                    </span>
                                    {panelMode === 'history' && (
                                      <span className="bg-indigo-50 dark:bg-indigo-900/50 text-indigo-600 dark:text-indigo-400 px-1.5 py-0.5 rounded-full text-[10px] font-bold border border-indigo-100 dark:border-indigo-800/60">{totalAtividades}</span>
                                    )}
                                  </div>
                                  <div className="flex items-center">
                                    <button
                                      onClick={(e) => { e.stopPropagation(); setOpenGroup(null); }}
                                      disabled={submittingAtividade}
                                      className="text-slate-400 hover:text-slate-600 dark:hover:text-slate-200 p-1.5 rounded-md hover:bg-slate-100 dark:hover:bg-slate-800 transition-colors cursor-pointer"
                                      title="Fechar"
                                      aria-label="Fechar painel de atividades"
                                    >
                                      <X className="w-3.5 h-3.5" />
                                    </button>
                                  </div>
                                </div>
                              )}

                              <div className={panelMode === 'menu' ? 'overflow-y-auto' : 'flex min-h-0 flex-1 flex-col gap-3 overflow-y-auto p-3'}>
                                {activityError && (panelMode === 'create' || panelMode === 'quick') && (
                                  <p role="alert" className="text-[11px] font-medium text-rose-600 dark:text-rose-400">
                                    {activityError}
                                  </p>
                                )}
                                {panelMode === 'history' && mesCobranca && (
                                  <AbasAtividadesCiclo aba={abaAtividades} onChange={setAbaAtividades} />
                                )}
                                {panelMode === 'history' && abaAtividades === 'atual' && !!groupAtividades?.length && (
                                  <FiltroTipoAtividade tipos={tipos} atividades={groupAtividades} valor={filtroTipo} onChange={setFiltroTipo} />
                                )}
                                {panelMode === 'history' ? (
                                  abaAtividades === 'anteriores' && mesCobranca ? (
                                    <HistoricoAtividadesAnteriores key={`${primeiro.publicId}-${mesCobranca}`}
                                      negocioId={primeiro.publicId} mesCobranca={mesCobranca} />
                                  ) : loadingAtividades ? (
                                    <div className="flex items-center justify-center py-4">
                                      <Loader2 className="w-5 h-5 animate-spin text-indigo-500" />
                                    </div>
                                  ) : !atividadesVisiveis?.length ? (
                                    <div className="text-center py-4">
                                      <span className="text-xs text-slate-500">{filtroTipo === null ? 'Nenhuma atividade registrada' : 'Nenhuma atividade deste tipo'}</span>
                                    </div>
                                  ) : (
                                    <div className="shrink-0 divide-y divide-slate-100 overflow-hidden rounded-lg border border-slate-100 bg-white dark:divide-slate-800 dark:border-slate-800 dark:bg-slate-900">
                                      {atividadesVisiveis.map(({ atividade: ativ, negocios: destinos }) => {
                                        const visual = apresentacaoAtividade(ativ, tipos);
                                        return (
                                        <div key={ativ.publicId} className="relative flex items-start gap-2.5 px-3 py-2.5">
                                          <IconeTipoAtividade {...visual} className="mt-0.5 size-6" />

                                          <div className="min-w-0 flex-1">
                                            <div className="flex items-start justify-between gap-2">
                                              <div className="flex min-w-0 items-center gap-1.5">
                                                <h4 className="truncate text-xs font-semibold text-slate-800 dark:text-slate-100">{ativ.titulo}</h4>
                                                {destinos.length > 1 && <SeloAtividadeAgrupada grupo={grupo} destinos={destinos} />}
                                              </div>
                                              <div className="flex shrink-0 items-center gap-1">
                                                <time className="shrink-0 text-[9px] font-medium text-slate-400">
                                                  {new Date(ativ.ocorridoEm).toLocaleString('pt-BR', { timeZone: 'America/Sao_Paulo', dateStyle: 'short', timeStyle: 'short' })}
                                                </time>
                                                {ativ.podeExcluir && destinos.length === 1 && (
                                                  <button
                                                    type="button"
                                                    onClick={event => { event.stopPropagation(); setAtividadeParaExcluir(ativ); }}
                                                    aria-label={`Excluir atividade ${ativ.titulo}`}
                                                    title="Excluir atividade"
                                                    className="relative z-10 rounded p-0.5 text-slate-500 hover:bg-rose-50 hover:text-rose-700 focus-visible:outline-rose-500 dark:hover:bg-rose-950 dark:hover:text-rose-300"
                                                  >
                                                    <Trash2 aria-hidden="true" className="size-3" />
                                                  </button>
                                                )}
                                              </div>
                                            </div>
                                            {ativ.descricao && <DescricaoAtividade descricao={ativ.descricao} titulo={ativ.titulo} />}
                                            <p className="mt-1 truncate text-[9px] text-slate-400">
                                              {visual.nome} · {ativ.nomeUsuario}
                                            </p>
                                          </div>
                                        </div>
                                      ); })}
                                    </div>
                                  )
                                ) : panelMode === 'menu' ? (
                                  <div className="flex flex-col gap-1.5">
                                    <button
                                      type="button"
                                      onClick={() => {
                                        keepPanelPosition();
                                        setActivityError(null);
                                        setSelectedNegocioIds(new Set(ids));
                                        setDestinoListaAberta(false);
                                        setPanelMode('quick');
                                      }}
                                      className="flex w-full items-center gap-3 rounded-lg border border-transparent px-2.5 py-2.5 text-left transition-colors hover:border-slate-200 hover:bg-slate-50 dark:hover:border-slate-700 dark:hover:bg-slate-800/60"
                                    >
                                      <span className="flex h-8 w-8 shrink-0 items-center justify-center rounded-lg bg-amber-50 text-amber-600 dark:bg-amber-950/40 dark:text-amber-400">
                                        <MessageSquare className="h-4 w-4" />
                                      </span>
                                      <span className="min-w-0 flex-1">
                                        <span className="block text-xs font-semibold text-slate-800 dark:text-slate-100">Registrar atividade rápida</span>
                                        <span className="mt-0.5 block text-[10px] text-slate-400">Use um atalho e registre com um clique.</span>
                                      </span>
                                    </button>

                                    <button
                                      type="button"
                                      onClick={() => {
                                        keepPanelPosition();
                                        setNewActivityType('');
                                        setNewActivityTitle('');
                                        setNewActivityDescription('');
                                        setActivityError(null);
                                        setSelectedNegocioIds(new Set(ids));
                                        setDestinoListaAberta(false);
                                        setPanelMode('create');
                                      }}
                                      className="flex w-full items-center gap-3 rounded-lg border border-transparent px-2.5 py-2.5 text-left transition-colors hover:border-slate-200 hover:bg-slate-50 dark:hover:border-slate-700 dark:hover:bg-slate-800/60"
                                    >
                                      <span className="flex h-8 w-8 shrink-0 items-center justify-center rounded-lg bg-indigo-50 text-indigo-600 dark:bg-indigo-950/50 dark:text-indigo-400">
                                        <FileText className="h-4 w-4" />
                                      </span>
                                      <span className="min-w-0 flex-1">
                                        <span className="block text-xs font-semibold text-slate-800 dark:text-slate-100">Cadastrar atividade</span>
                                        <span className="mt-0.5 block text-[10px] text-slate-400">Informe o tipo, título e detalhes.</span>
                                      </span>
                                    </button>

                                    {!primeiro.oculto && user?.podeUsarDiscadorVoip && (
                                      <button type="button" onClick={() => {
                                        setOpenGroup(null);
                                        onCardClick(primeiro, true);
                                      }} className="flex w-full items-center gap-3 rounded-lg px-2.5 py-2.5 text-left text-xs font-semibold hover:bg-slate-50 dark:hover:bg-slate-800">
                                        <Phone className="size-4" /> Discador VoIP
                                      </button>
                                    )}
                                    {!primeiro.oculto && (
                                      <button
                                        type="button"
                                        onClick={() => {
                                          setOpenGroup(null);
                                          onOpenWhatsApp(primeiro);
                                        }}
                                        className="flex w-full items-center gap-3 rounded-lg border border-transparent px-2.5 py-2.5 text-left transition-colors hover:border-emerald-200 hover:bg-emerald-50/70 dark:hover:border-emerald-900 dark:hover:bg-emerald-950/30"
                                      >
                                        <span className="flex h-8 w-8 shrink-0 items-center justify-center rounded-lg bg-emerald-100 text-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-300">
                                          <MessageCircle className="h-4 w-4" />
                                        </span>
                                        <span className="min-w-0 flex-1">
                                          <span className="block text-xs font-semibold text-slate-800 dark:text-slate-100">Enviar WhatsApp</span>
                                          <span className="mt-0.5 block text-[10px] text-slate-400">Dispare o template oficial pelo WhatsApp.</span>
                                        </span>
                                      </button>
                                    )}
                                  </div>
                                ) : panelMode === 'quick' ? (
                                  <div className="flex flex-col gap-3">
                                    <button
                                      type="button"
                                      disabled={submittingAtividade}
                                      onClick={() => {
                                        setActivityError(null);
                                        setDestinoListaAberta(false);
                                        setPanelMode('menu');
                                      }}
                                      className="inline-flex w-fit items-center gap-1 text-[10px] font-semibold text-slate-400 hover:text-indigo-600 dark:hover:text-indigo-400"
                                    >
                                      <ChevronLeft className="h-3.5 w-3.5" />
                                      Voltar às ações
                                    </button>

                                    {seletorDestino}

                                    <div>
                                      <h4 className="text-[10px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400">Registro rápido</h4>
                                      <p className="mt-0.5 text-[9px] text-slate-400">Clique em um atalho para registrar.</p>
                                    </div>

                                    {loadingShortcuts ? (
                                      <div className="flex items-center justify-center py-4">
                                        <Loader2 className="h-4 w-4 animate-spin text-indigo-500" />
                                      </div>
                                    ) : shortcuts.length === 0 ? (
                                      <div className="rounded-lg border border-dashed border-slate-200 px-3 py-4 text-center dark:border-slate-700">
                                        <p className="text-[11px] font-medium text-slate-500">
                                          {erroAtalhos ? 'Não foi possível carregar os atalhos.' : 'Nenhum atalho disponível.'}
                                        </p>
                                      </div>
                                    ) : (
                                      <div className="divide-y divide-slate-100 overflow-hidden rounded-lg border border-slate-100 dark:divide-slate-800 dark:border-slate-800">
                                        {shortcuts.map(shortcut => (
                                          <button
                                            key={shortcut.publicId}
                                            type="button"
                                            disabled={submittingAtividade || destinoInvalido}
                                            onClick={() => void handleCreateActivity(
                                              destinos,
                                              shortcut.tipo,
                                              shortcut.tituloPadrao,
                                              shortcut.descricaoPadrao || '',
                                              shortcut.publicId,
                                            )}
                                            className="flex w-full items-center gap-2.5 px-2.5 py-2 text-left transition-colors hover:bg-slate-50 disabled:cursor-not-allowed disabled:opacity-40 dark:hover:bg-slate-800/60"
                                          >
                                            <IconeTipoAtividade {...apresentacaoAtividade(shortcut, tipos)} />
                                            <span className="min-w-0 flex-1">
                                              <span className="block truncate text-[11px] font-semibold text-slate-700 dark:text-slate-200">{shortcut.tituloPadrao}</span>
                                              {shortcut.descricaoPadrao && <span className="mt-0.5 block truncate text-[9px] text-slate-400">{shortcut.descricaoPadrao}</span>}
                                            </span>
                                            {submittingShortcutId === shortcut.publicId && <Loader2 className="h-3.5 w-3.5 shrink-0 animate-spin text-indigo-500" />}
                                          </button>
                                        ))}
                                      </div>
                                    )}

                                  </div>
                                ) : (
                                  <form
                                    className="flex flex-col gap-3"
                                    onSubmit={(event) => {
                                      event.preventDefault();
                                      const title = newActivityTitle.trim();
                                      if (!title || !newActivityType) return;
                                      void handleCreateActivity(destinos, newActivityType, title, newActivityDescription.trim());
                                    }}
                                  >
                                    <button
                                      type="button"
                                      disabled={submittingAtividade}
                                      onClick={() => {
                                        setActivityError(null);
                                        setDestinoListaAberta(false);
                                        setPanelMode('menu');
                                      }}
                                      className="inline-flex w-fit items-center gap-1 text-[10px] font-semibold text-slate-400 hover:text-indigo-600 dark:hover:text-indigo-400"
                                    >
                                      <ChevronLeft className="h-3.5 w-3.5" />
                                      Voltar às ações
                                    </button>

                                    {seletorDestino}

                                    {erroTipos && <p role="alert" className="text-xs text-rose-600">Não foi possível carregar os tipos de atividade.</p>}
                                    <SeletorTipoAtividade tipos={tiposManuais} valor={newActivityType} onChange={setNewActivityType}
                                      desabilitado={submittingAtividade} />

                                    <label className="flex flex-col gap-1 text-[10px] font-semibold text-slate-500 dark:text-slate-400">
                                      Título
                                      <input
                                        autoFocus
                                        type="text"
                                        value={newActivityTitle}
                                        disabled={submittingAtividade}
                                        onChange={event => setNewActivityTitle(event.target.value)}
                                        placeholder="Ex.: Cliente solicitou retorno"
                                        className="h-9 rounded-md border border-slate-200 bg-white px-2.5 text-xs font-normal text-slate-800 outline-none placeholder:text-slate-400 focus:border-indigo-400 focus:ring-2 focus:ring-indigo-100 dark:border-slate-700 dark:bg-slate-800 dark:text-slate-100 dark:focus:ring-indigo-900/40"
                                        required
                                      />
                                    </label>

                                    <label className="flex flex-col gap-1 text-[10px] font-semibold text-slate-500 dark:text-slate-400">
                                      Observação <span className="sr-only">opcional</span>
                                      <textarea
                                        value={newActivityDescription}
                                        disabled={submittingAtividade}
                                        onChange={(event) => setNewActivityDescription(event.target.value)}
                                        placeholder="Detalhes opcionais…"
                                        rows={2}
                                        className="resize-none rounded-md border border-slate-200 bg-white px-2.5 py-2 text-xs font-normal text-slate-800 outline-none placeholder:text-slate-400 focus:border-indigo-400 focus:ring-2 focus:ring-indigo-100 dark:border-slate-700 dark:bg-slate-800 dark:text-slate-100 dark:focus:ring-indigo-900/40"
                                      />
                                    </label>

                                    <div className="flex items-center justify-end gap-2 border-t border-slate-100 pt-2 dark:border-slate-800">
                                      <button
                                        type="button"
                                        disabled={submittingAtividade}
                                        onClick={() => setOpenGroup(null)}
                                        className="h-8 rounded-md px-3 text-[11px] font-semibold text-slate-500 hover:bg-slate-100 dark:text-slate-400 dark:hover:bg-slate-800"
                                      >
                                        Cancelar
                                      </button>
                                      <button
                                        type="submit"
                                        disabled={submittingAtividade || destinoInvalido || !newActivityType || !newActivityTitle.trim()}
                                        className="inline-flex h-8 items-center gap-1.5 rounded-md bg-indigo-600 px-3 text-[11px] font-semibold text-white transition-colors hover:bg-indigo-700 disabled:cursor-not-allowed disabled:opacity-40"
                                      >
                                        {submittingAtividade && <Loader2 className="h-3 w-3 animate-spin" />}
                                        Registrar
                                      </button>
                                    </div>
                                  </form>
                                )}
                              </div>
                            </div>,
                            document.body,
                          )}

                          {/* Lista de Negócios (Linhas) */}
                          <div className={`mt-1 ${agrupado ? 'col-span-full grid grid-cols-subgrid' : 'flex flex-col'}`}>
                            {grupo.map((negocio, idx) => (
                              <div
                                key={negocio.publicId}
                                draggable
                                onDragStart={(e) => {
                                  e.stopPropagation();
                                  handleDragStart(e, negocio.publicId);
                                }}
                                onClick={(e) => {
                                  e.stopPropagation();
                                  onCardClick(negocio);
                                }}
                                className={`items-center py-2 cursor-grab active:cursor-grabbing hover:bg-slate-50 dark:hover:bg-slate-800/50 -mx-1 px-1 rounded transition-colors ${agrupado
                                  ? 'col-span-full grid grid-cols-subgrid'
                                  : 'flex justify-between'} ${idx > 0 ? 'border-t border-slate-100 dark:border-slate-800/80' : ''}`}
                              >
                                <div className="flex items-center gap-2 shrink-0">
                                  <CobradorAvatar
                                    operadorId={negocio.operadorId}
                                    nomeOperador={negocio.nomeOperador}
                                    className="h-5 w-5 text-[10px]"
                                  />
                                  <span className="text-[11px] text-slate-500 dark:text-slate-400 font-medium">
                                    {negocio.dataVencimento
                                      ? new Date(negocio.dataVencimento).toLocaleDateString('pt-BR', { timeZone: 'UTC' })
                                      : negocio.competenciaMes && negocio.competenciaAno 
                                        ? `${MESES_ABREV[negocio.competenciaMes - 1]}/${negocio.competenciaAno}` 
                                        : '—'}
                                  </span>
                                </div>
                                <div className={`flex min-w-0 ${agrupado ? '' : 'mx-2 flex-1 justify-center'}`}>
                                  <BotaoEtiquetaNegocio
                                    etiqueta={negocio.etiqueta}
                                    rotulo={`Gerenciar etiqueta de ${negocio.nomeCliente}, negócio ${idx + 1}`}
                                    aoClicar={() => onGerenciarEtiqueta([negocio])}
                                    noKanban
                                  />
                                </div>
                                <span className="shrink-0 justify-self-end font-display text-[13px] font-bold tracking-tight text-slate-900 dark:text-slate-100">
                                  {formatCurrency(negocio.valor)}
                                </span>
                              </div>
                            ))}
                          </div>

                          {/* Rodapé (Total do Grupo) */}
                          {agrupado && (
                            <div className="col-span-full flex items-center justify-between pt-2.5 mt-0.5 border-t border-slate-100 dark:border-slate-800/80">
                              <span className="text-[10px] font-bold text-slate-400 dark:text-slate-500 uppercase tracking-wider">
                                Total em aberto {grupo.length}
                              </span>
                              <span className="font-display font-bold text-[13px] text-slate-900 dark:text-slate-100">
                                {formatCurrency(totalGrupo)}
                              </span>
                            </div>
                          )}
                        </div>
                      );
                })}
                {limite < grupos.length && (
                  <button
                    type="button"
                    onClick={() => setLimitesPorEtapa(atuais => ({
                      ...atuais,
                      [etapa.codigo]: (atuais[etapa.codigo] ?? CARTOES_POR_VEZ) + CARTOES_POR_VEZ,
                    }))}
                    aria-label={`Carregar mais cartões em ${etapa.nome}`}
                    className="mx-1 my-1 shrink-0 rounded-lg border border-slate-200 bg-white px-3 py-2 text-xs font-semibold text-indigo-700 hover:bg-indigo-50 focus-visible:outline-2 focus-visible:outline-indigo-500 dark:border-slate-700 dark:bg-slate-900 dark:text-indigo-300 dark:hover:bg-slate-800"
                  >
                    Carregar mais ({grupos.length - limite} restantes)
                  </button>
                )}
              </div>
              </section>
            </div>
          );
        })}

        {etapas.length === 0 && (
          <div className="flex-1 flex items-center justify-center">
            <span className="text-slate-500 text-sm">Nenhuma etapa configurada no banco.</span>
          </div>
        )}
      </div>
      {atividadeParaExcluir && (
        <ExcluirAtividadeModal
          atividade={atividadeParaExcluir}
          onClose={() => setAtividadeParaExcluir(null)}
          onExcluida={() => {
            if (filtroTipo === atividadeParaExcluir.tipo) setFiltroTipo(null);
            setGroupAtividades(atuais => atuais?.filter(item => item.publicId !== atividadeParaExcluir.publicId) ?? null);
            setAtividadeParaExcluir(null);
            onAtividadeRegistrada?.();
          }}
        />
      )}
    </div>
  );
};
