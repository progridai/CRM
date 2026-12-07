import React, { useMemo } from 'react';
import { ArrowUpDown, Search, Kanban, List, Plus } from 'lucide-react';
import { NegociosOriginFilter } from './NegociosOriginFilter';
import { listarEtiquetasDosNegocios, SEM_ETIQUETA } from './etiquetasNegocio';
import type { NegociosSort, ViewMode } from '../../types';
import { formatCurrency, formatarData } from '../../utils';
import type { NegocioDto } from '../../services/negociosService';
import {
  computeIndicators,
  formatarPeriodo,
  getCompetenceValue,
  type NegociosFilters,
} from './negociosIndicators';

interface NegociosHeaderProps {
  viewMode: ViewMode;
  setViewMode: (mode: ViewMode) => void;
  onNovoNegocio: () => void;
  negocios: NegocioDto[];
  todosNegocios: NegocioDto[];
  filters: NegociosFilters;
  onFiltersChange: (filters: NegociosFilters) => void;
  sortMode: NegociosSort;
  onSortModeChange: (sortMode: NegociosSort) => void;
  carregando?: boolean;
}

export const NegociosHeader: React.FC<NegociosHeaderProps> = ({
  viewMode,
  setViewMode,
  onNovoNegocio,
  negocios,
  todosNegocios,
  filters,
  onFiltersChange,
  sortMode,
  onSortModeChange,
  carregando = false,
}) => {
  const ind = useMemo(() => computeIndicators(negocios), [negocios]);
  const etiquetas = useMemo(() => listarEtiquetasDosNegocios(todosNegocios), [todosNegocios]);

  const competenceOptions = useMemo(
    () => [...new Set(todosNegocios.map(getCompetenceValue))].sort().reverse(),
    [todosNegocios],
  );

  const mesesCobranca = useMemo(
    () => [...new Set(todosNegocios.flatMap((negocio) => negocio.mesesCobranca))].sort().reverse(),
    [todosNegocios],
  );

  const datasFimCobranca = useMemo(
    () => [...new Set(todosNegocios.map(negocio => negocio.dataFimCobranca).filter(data => data != null))].sort().reverse(),
    [todosNegocios],
  );

  const originOptions = useMemo(
    () => [...new Set(todosNegocios.map((negocio) => negocio.origem).filter(Boolean) as string[])]
      .sort((a, b) => a.localeCompare(b, 'pt-BR')),
    [todosNegocios],
  );

  const ownerOptions = useMemo(
    () => [...new Set(todosNegocios.map((negocio) => negocio.nomeOperador).filter(Boolean) as string[])]
      .sort((a, b) => a.localeCompare(b, 'pt-BR')),
    [todosNegocios],
  );

  return (
    <div className="flex flex-col gap-5 w-full mb-6">
      {/* Top Filter & Toolbar Bar */}
      <div className="relative bg-white dark:bg-slate-900/90 p-3 rounded-2xl shadow-2xs border border-slate-200/80 dark:border-slate-800/80 flex flex-wrap items-center justify-between gap-3">
        {/* Left: Search input */}
        <div className="flex flex-wrap items-center gap-2.5">
          <div className="relative">
            <Search className="w-3.5 h-3.5 text-slate-400 absolute left-2.5 top-2.5 pointer-events-none" />
            <input
              type="search"
              value={filters.search}
              onChange={(event) => onFiltersChange({ ...filters, search: event.target.value })}
              placeholder="Filtrar por nome, documento ou referência"
              className="h-8 pl-8 pr-3 w-72 sm:w-80 rounded-lg bg-slate-50 dark:bg-slate-800/80 border border-slate-200/80 dark:border-slate-700/80 text-xs text-slate-800 dark:text-slate-100 placeholder:text-slate-400 dark:placeholder:text-slate-500 outline-none focus:bg-white dark:focus:bg-slate-800 focus:border-indigo-500 transition-all font-medium"
            />
          </div>

          <label className="flex items-center gap-1.5 h-8 px-2.5 rounded-lg bg-slate-50 dark:bg-slate-800/80 border border-slate-200/80 dark:border-slate-700/80">
            <span className="text-xs text-slate-400 whitespace-nowrap">Mês de Cobrança</span>
            <select
              aria-label="Filtrar por mês de cobrança"
              value={filters.mesCobranca}
              onChange={(event) => onFiltersChange({ ...filters, mesCobranca: event.target.value })}
              className="text-xs font-semibold text-slate-800 dark:text-slate-100 bg-transparent outline-none cursor-pointer"
            >
              <option value="Todos">Todos</option>
              {mesesCobranca.map((periodo) => (
                <option key={periodo} value={periodo}>{formatarPeriodo(periodo)}</option>
              ))}
            </select>
          </label>

          <label className="flex items-center gap-1.5 h-8 px-2.5 rounded-lg bg-slate-50 dark:bg-slate-800/80 border border-slate-200/80 dark:border-slate-700/80">
            <span className="text-xs text-slate-400 whitespace-nowrap">Competência</span>
            <select
              aria-label="Filtrar por competência"
              value={filters.competence}
              onChange={(event) => onFiltersChange({ ...filters, competence: event.target.value })}
              className="text-xs font-semibold text-slate-800 dark:text-slate-100 bg-transparent outline-none cursor-pointer"
            >
              <option value="Todas">Todas</option>
              {competenceOptions.map((periodo) => (
                <option key={periodo} value={periodo}>{formatarPeriodo(periodo)}</option>
              ))}
            </select>
          </label>

          <label className="flex items-center gap-1.5 h-8 px-2.5 rounded-lg bg-slate-50 dark:bg-slate-800/80 border border-slate-200/80 dark:border-slate-700/80">
            <span className="text-xs text-slate-400 whitespace-nowrap">Fim da cobrança</span>
            <select
              aria-label="Filtrar por fim da cobrança"
              value={filters.fimCobranca}
              onChange={(event) => onFiltersChange({ ...filters, fimCobranca: event.target.value })}
              className="text-xs font-semibold text-slate-800 dark:text-slate-100 bg-transparent outline-none cursor-pointer"
            >
              <option value="Todas">Todas</option>
              <option value="Sem data">Sem data</option>
              {datasFimCobranca.map(data => <option key={data} value={data}>{formatarData(data)}</option>)}
            </select>
          </label>

          <NegociosOriginFilter
            options={originOptions}
            selected={filters.origins}
            onChange={(origins) => onFiltersChange({ ...filters, origins })}
          />

          <label className="flex items-center gap-1.5 h-8 px-2.5 rounded-lg bg-slate-50 dark:bg-slate-800/80 border border-slate-200/80 dark:border-slate-700/80">
            <span className="text-xs text-slate-400 whitespace-nowrap">Operador:</span>
            <select
              aria-label="Filtrar por operador"
              value={filters.owner}
              onChange={(event) => onFiltersChange({ ...filters, owner: event.target.value })}
              className="max-w-36 text-xs font-semibold text-slate-800 dark:text-slate-100 bg-transparent outline-none cursor-pointer"
            >
              <option value="Todos">Todos</option>
              {ownerOptions.map((owner) => (
                <option key={owner} value={owner}>{owner}</option>
              ))}
            </select>
          </label>

          <label className="flex h-8 items-center gap-1.5 rounded-lg border border-slate-200/80 bg-slate-50 px-2.5 dark:border-slate-700/80 dark:bg-slate-800/80">
            <span className="text-xs text-slate-500 dark:text-slate-400">Etiqueta:</span>
            <select
              aria-label="Filtrar por etiqueta"
              value={filters.etiqueta}
              onChange={(event) => onFiltersChange({ ...filters, etiqueta: event.target.value })}
              className="max-w-36 cursor-pointer bg-transparent text-xs font-semibold text-slate-800 focus-visible:outline-indigo-500 dark:text-slate-100 dark:[color-scheme:dark]"
            >
              <option value="">Todas</option>
              <option value={SEM_ETIQUETA}>Sem etiqueta</option>
              {filters.etiqueta && filters.etiqueta !== SEM_ETIQUETA && !etiquetas.some(item => item.publicId === filters.etiqueta) && (
                <option value={filters.etiqueta}>Sem negócios</option>
              )}
              {etiquetas.map(etiqueta => <option key={etiqueta.publicId} value={etiqueta.publicId}>{etiqueta.nome}</option>)}
            </select>
          </label>

          <label className="flex h-8 items-center gap-1.5 rounded-lg border border-slate-200/80 bg-slate-50 px-2.5 dark:border-slate-700/80 dark:bg-slate-800/80">
            <ArrowUpDown className="h-3.5 w-3.5 shrink-0 text-slate-400" />
            <span className="whitespace-nowrap text-xs text-slate-400">Ordenar:</span>
            <select
              aria-label="Ordenar negócios"
              value={sortMode}
              onChange={(event) => onSortModeChange(event.target.value as NegociosSort)}
              className="max-w-44 cursor-pointer bg-transparent text-xs font-semibold text-slate-800 outline-none dark:text-slate-100"
            >
              <option value="name-asc">Nome A–Z</option>
              <option value="name-desc">Nome Z–A</option>
              <option value="value-desc">Maior valor</option>
              <option value="value-asc">Menor valor</option>
              {viewMode === 'kanban' && <option value="parcelas-desc">Mais parcelas</option>}
              {viewMode === 'kanban' && <option value="competencias-antigas-desc">Prioridade</option>}
            </select>
          </label>
        </div>

        {/* Right: View Mode Toggle & Primary Action */}
        <div className="flex items-center gap-2">
          {/* View Mode Toggle */}
          <div className="flex items-center bg-slate-100 dark:bg-slate-800/80 p-0.5 rounded-lg border border-slate-200 dark:border-slate-700/80">
            <button
              onClick={() => setViewMode('kanban')}
              className={`flex items-center gap-1.5 px-2.5 py-1 rounded-md text-xs font-semibold transition-all ${
                viewMode === 'kanban'
                  ? 'bg-white dark:bg-slate-900 text-slate-800 dark:text-slate-100 shadow-2xs'
                  : 'text-slate-500 dark:text-slate-400 hover:text-slate-800 dark:hover:text-slate-200'
              }`}
            >
              <Kanban className="w-3.5 h-3.5" />
              <span>Kanban</span>
            </button>
            <button
              onClick={() => setViewMode('list')}
              className={`flex items-center gap-1.5 px-2.5 py-1 rounded-md text-xs font-semibold transition-all ${
                viewMode === 'list'
                  ? 'bg-white dark:bg-slate-900 text-slate-800 dark:text-slate-100 shadow-2xs'
                  : 'text-slate-500 dark:text-slate-400 hover:text-slate-800 dark:hover:text-slate-200'
              }`}
            >
              <List className="w-3.5 h-3.5" />
              <span>Lista</span>
            </button>
          </div>

          {/* Create Deal Button */}
          <button
            id="btn-novo-negocio"
            type="button"
            onClick={onNovoNegocio}
            className="flex items-center gap-1.5 px-3.5 py-1.5 rounded-lg bg-indigo-600 hover:bg-indigo-700 active:bg-indigo-800 text-white text-xs font-semibold shadow-sm shadow-indigo-200 dark:shadow-none transition-all"
          >
            <Plus className="w-4 h-4" />
            <span>Novo Negócio</span>
          </button>
        </div>
      </div>

      {/* ── Indicator Cards ──────────────────────────────────────────────────── */}
      {carregando ? (
        <div aria-hidden="true" className="grid grid-cols-2 gap-3 md:grid-cols-3 lg:grid-cols-5">
          {Array.from({ length: 5 }, (_, indice) => (
            <div key={indice} className="h-[84px] rounded-xl border border-slate-200 bg-slate-100 motion-safe:animate-pulse dark:border-slate-800 dark:bg-slate-900" />
          ))}
        </div>
      ) : <div className="grid grid-cols-2 md:grid-cols-3 lg:grid-cols-5 gap-3">

        {/* 1 — Saldo a Recuperar */}
        <div className="bg-white dark:bg-slate-900/90 p-3 px-4 rounded-xl shadow-2xs border border-slate-200/80 dark:border-slate-800/80 flex flex-col gap-1">
          <span className="text-[10px] font-bold text-slate-400 uppercase tracking-wider">Saldo a Recuperar</span>
          <span className="font-display text-lg font-bold tracking-tight text-slate-900 dark:text-slate-100 leading-none">
            {formatCurrency(ind.openAmount)}
          </span>
          <span className="text-[11px] text-slate-500 dark:text-slate-400 font-medium">
            {ind.openCount} {ind.openCount === 1 ? 'posição em aberto' : 'posições em aberto'}
          </span>
        </div>

        {/* 2 — Recuperado no Mês */}
        <div className="bg-white dark:bg-slate-900/90 p-3 px-4 rounded-xl shadow-2xs border border-slate-200/80 dark:border-slate-800/80 flex flex-col gap-1">
          <span className="text-[10px] font-bold text-slate-400 uppercase tracking-wider">Recuperado no Mês</span>
          <span className="font-display text-lg font-bold tracking-tight text-emerald-600 dark:text-emerald-400 leading-none">
            {formatCurrency(ind.recoveredAmount)}
          </span>
          <span className="text-[11px] text-slate-500 dark:text-slate-400 font-medium">
            {ind.recoveredCount} {ind.recoveredCount === 1 ? 'posição recuperada' : 'posições recuperadas'}
          </span>
        </div>

        {/* 3 — Aguardando Pagamento */}
        <div className="bg-white dark:bg-slate-900/90 p-3 px-4 rounded-xl shadow-2xs border border-slate-200/80 dark:border-slate-800/80 flex flex-col gap-1">
          <span className="text-[10px] font-bold text-slate-400 uppercase tracking-wider">Aguardando Pagamento</span>
          <span className="font-display text-lg font-bold tracking-tight text-amber-600 dark:text-amber-400 leading-none">
            {formatCurrency(ind.waitingPaymentAmount)}
          </span>
          <span className="text-[11px] text-slate-500 dark:text-slate-400 font-medium">
            {ind.waitingPaymentCount} {ind.waitingPaymentCount === 1 ? 'posição nessa etapa' : 'posições nessa etapa'}
          </span>
        </div>

        {/* 4 — Sem Contato */}
        <div className="bg-white dark:bg-slate-900/90 p-3 px-4 rounded-xl shadow-2xs border border-slate-200/80 dark:border-slate-800/80 flex flex-col gap-1">
          <span className="text-[10px] font-bold text-slate-400 uppercase tracking-wider">Sem Contato</span>
          <span className="font-display text-lg font-bold tracking-tight text-slate-900 dark:text-slate-100 leading-none">
            {formatCurrency(ind.noContactAmount)}
          </span>
          <span className="text-[11px] text-slate-500 dark:text-slate-400 font-medium">
            {ind.noContactCount} {ind.noContactCount === 1 ? 'posição nessa etapa' : 'posições nessa etapa'}
          </span>
        </div>

        {/* 5 — Progresso da Meta */}
        <div className="bg-white dark:bg-slate-900/90 p-3 px-4 rounded-xl shadow-2xs border border-slate-200/80 dark:border-slate-800/80 flex flex-col gap-1 col-span-2 md:col-span-1 lg:col-span-1">
          <div className="flex items-center justify-between">
            <span className="text-[10px] font-bold text-slate-400 uppercase tracking-wider">Progresso da Meta</span>
            <span className="text-[10px] font-bold text-indigo-600 dark:text-indigo-400">
              {ind.targetPercent}%
            </span>
          </div>
          <div className="flex items-baseline gap-1.5">
            <span className="font-display text-lg font-bold text-slate-900 dark:text-slate-100 tracking-tight leading-none">
              {formatCurrency(ind.recoveredAmount)}
            </span>
            <span className="text-[10px] text-slate-400 font-medium">
              / {formatCurrency(ind.targetAmount)}
            </span>
          </div>
          <div className="w-full bg-slate-100 dark:bg-slate-800/80 rounded-full h-1.5 mt-1 overflow-hidden border border-slate-200/50 dark:border-slate-700/50">
            <div
              className="h-full rounded-full bg-indigo-500 transition-all duration-700 ease-out"
              style={{ width: `${Math.min(100, ind.targetPercent)}%` }}
            />
          </div>
        </div>
      </div>}
    </div>
  );
};
