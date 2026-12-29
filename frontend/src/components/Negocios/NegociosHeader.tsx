import { rotuloMesCobranca, type FechamentoCobranca } from './fechamentoCobranca';
import React, { useId, useMemo, useRef, useState } from 'react';
import { ChevronDown, Search, Kanban, List, Plus, X } from 'lucide-react';
import { NegociosMultiSelectFilter } from './NegociosMultiSelectFilter';
import { NegociosOriginFilter } from './NegociosOriginFilter';
import { listarEtiquetasDosNegocios, SEM_ETIQUETA } from './etiquetasNegocio';
import type { NegociosSort, ViewMode } from '../../types';
import { formatCurrency, formatarData } from '../../utils';
import type { EtapaDto, NegocioDto } from '../../services/negociosService';
import {
  computeIndicators,
  DEFAULT_NEGOCIOS_FILTERS,
  NEGOCIOS_OCULTOS,
  NEGOCIOS_SEM_MES,
  formatarPeriodo,
  getCompetenceValue,
  type NegociosFilters,
} from './negociosIndicators';

interface NegociosHeaderProps {
  viewMode: ViewMode;
  setViewMode: (mode: ViewMode) => void;
  onNovoNegocio: () => void;
  negocios: NegocioDto[];
  negociosDoRecorte: NegocioDto[];
  etapas: EtapaDto[];
  filters: NegociosFilters;
  mesesCobranca: string[];
  fechamentos?: FechamentoCobranca[];
  estadoMeses: 'carregando' | 'erro' | 'pronto';
  onFiltersChange: (filters: Partial<NegociosFilters>) => void;
  onLimparFiltros: () => void;
  sortMode: NegociosSort;
  onSortModeChange: (sortMode: NegociosSort) => void;
  carregando?: boolean;
}

export const NegociosHeader: React.FC<NegociosHeaderProps> = ({
  viewMode,
  setViewMode,
  onNovoNegocio,
  negocios,
  negociosDoRecorte,
  etapas,
  filters,
  mesesCobranca,
  fechamentos,
  estadoMeses,
  onFiltersChange,
  onLimparFiltros,
  sortMode,
  onSortModeChange,
  carregando = false,
}) => {
  const [maisFiltrosAberto, setMaisFiltrosAberto] = useState(false);
  const painelId = useId();
  const botaoMaisFiltros = useRef<HTMLButtonElement>(null);
  const ind = useMemo(() => computeIndicators(negocios), [negocios]);
  const etiquetas = useMemo(() => listarEtiquetasDosNegocios(negociosDoRecorte), [negociosDoRecorte]);

  const competenceOptions = useMemo(
    () => [...new Set(negociosDoRecorte.map(getCompetenceValue))].sort().reverse(),
    [negociosDoRecorte],
  );

  const datasFimCobranca = useMemo(
    () => [...new Set(negociosDoRecorte.map(negocio => negocio.dataFimCobranca).filter(data => data != null))].sort().reverse(),
    [negociosDoRecorte],
  );

  const originOptions = useMemo(
    () => [...new Set(negociosDoRecorte.map((negocio) => negocio.origem).filter(Boolean) as string[])]
      .sort((a, b) => a.localeCompare(b, 'pt-BR')),
    [negociosDoRecorte],
  );

  const ownerOptions = useMemo(
    () => [...new Set(negociosDoRecorte.map((negocio) => negocio.nomeOperador).filter(Boolean) as string[])]
      .sort((a, b) => a.localeCompare(b, 'pt-BR')),
    [negociosDoRecorte],
  );

  const filtrosOcultosAtivos: { nome: string; valor: string; limpar: Partial<NegociosFilters> }[] = [];
  const padrao = DEFAULT_NEGOCIOS_FILTERS;
  if (filters.competence !== padrao.competence) {
    filtrosOcultosAtivos.push({ nome: 'Competência', valor: formatarPeriodo(filters.competence), limpar: { competence: padrao.competence } });
  }
  if (filters.fimCobranca !== padrao.fimCobranca) {
    filtrosOcultosAtivos.push({
      nome: 'Fim da cobrança',
      valor: filters.fimCobranca === 'Sem data' ? filters.fimCobranca : formatarData(filters.fimCobranca),
      limpar: { fimCobranca: padrao.fimCobranca },
    });
  }
  if (filters.origins.length) {
    filtrosOcultosAtivos.push({ nome: 'Origem', valor: filters.origins.join(', '), limpar: { origins: padrao.origins } });
  }
  if (filters.etapas.length) {
    const nomes = etapas.filter(etapa => filters.etapas.includes(etapa.codigo)).map(etapa => etapa.nome);
    filtrosOcultosAtivos.push({ nome: 'Etapas', valor: nomes.join(', '), limpar: { etapas: padrao.etapas } });
  }
  if (filters.owner !== padrao.owner) {
    filtrosOcultosAtivos.push({ nome: 'Operador', valor: filters.owner, limpar: { owner: padrao.owner } });
  }
  if (filters.etiqueta !== padrao.etiqueta) {
    const nome = filters.etiqueta === SEM_ETIQUETA
      ? 'Sem etiqueta'
      : etiquetas.find(item => item.publicId === filters.etiqueta)?.nome ?? 'Sem negócios';
    filtrosOcultosAtivos.push({ nome: 'Etiqueta', valor: nome, limpar: { etiqueta: padrao.etiqueta } });
  }
  const podeLimpar = filtrosOcultosAtivos.length > 0 || Boolean(filters.search) || filters.responderam
    || filters.mesCobranca !== (mesesCobranca[0] ?? NEGOCIOS_SEM_MES);

  return (
    <div className="flex flex-col gap-5 w-full mb-6">
      <div className="rounded-2xl border border-slate-200/80 bg-white p-3 shadow-2xs dark:border-slate-800/80 dark:bg-slate-900/90">
        <div className="flex flex-wrap items-center gap-2">
          <div className="relative basis-full sm:min-w-32 sm:flex-[1_1_8rem]">
            <Search className="w-3.5 h-3.5 text-slate-400 absolute left-2.5 top-2.5 pointer-events-none" />
            <input
              type="search"
              aria-label="Filtrar por nome, documento ou referência"
              value={filters.search}
              onChange={(event) => onFiltersChange({ search: event.target.value })}
              title="Filtrar por nome, documento ou referência"
              placeholder="Nome, doc., ref."
              className="h-8 pl-8 pr-2 w-full rounded-lg bg-slate-50 dark:bg-slate-800/80 border border-slate-200/80 dark:border-slate-700/80 text-xs text-slate-800 dark:text-slate-100 placeholder:text-slate-400 dark:placeholder:text-slate-500 outline-none focus:bg-white dark:focus:bg-slate-800 focus:border-indigo-500 transition-all font-medium"
            />
          </div>

          <label className="flex items-center gap-1.5 h-8 px-2 rounded-lg bg-slate-50 dark:bg-slate-800/80 border border-slate-200/80 dark:border-slate-700/80">
            <span className="whitespace-nowrap text-xs text-slate-500 dark:text-slate-400">Mês de Cobrança</span>
            <select
              aria-label="Filtrar por mês de cobrança"
              value={estadoMeses === 'pronto' ? filters.mesCobranca : ''}
              disabled={estadoMeses !== 'pronto'}
              onChange={(event) => onFiltersChange({ mesCobranca: event.target.value })}
              className="text-xs font-semibold text-slate-800 dark:text-slate-100 bg-transparent focus-visible:outline-indigo-500 dark:[color-scheme:dark] cursor-pointer"
            >
              {estadoMeses !== 'pronto' && (
                <option value="">{estadoMeses === 'carregando' ? 'Carregando meses…' : 'Meses indisponíveis'}</option>
              )}
              {estadoMeses === 'pronto' && mesesCobranca.length === 0 && (
                <option value={NEGOCIOS_SEM_MES}>Sem mês de cobrança</option>
              )}
              <option value="Todos">Todos</option>
              {mesesCobranca.map((periodo) => (
                <option key={periodo} value={periodo}>{rotuloMesCobranca(periodo, fechamentos, mesesCobranca[0])}</option>
              ))}
              <option value={NEGOCIOS_OCULTOS}>Ocultos</option>
            </select>
          </label>

          <label className="flex h-8 items-center gap-1.5 rounded-lg border border-slate-200/80 bg-slate-50 px-2 dark:border-slate-700/80 dark:bg-slate-800/80">
            <span className="whitespace-nowrap text-xs text-slate-500 dark:text-slate-400">Ordenar:</span>
            <select
              aria-label="Ordenar negócios"
              value={sortMode}
              onChange={(event) => onSortModeChange(event.target.value as NegociosSort)}
              className={`${sortMode === 'respostas-desc' ? 'w-[8.5rem]' : 'w-[5.75rem]'} cursor-pointer bg-transparent text-xs font-semibold text-slate-800 focus-visible:outline-indigo-500 dark:text-slate-100 dark:[color-scheme:dark]`}
            >
              <option value="name-asc">Nome A–Z</option>
              <option value="name-desc">Nome Z–A</option>
              <option value="value-desc">Maior valor</option>
              <option value="value-asc">Menor valor</option>
              {viewMode === 'kanban' && <option value="parcelas-desc">Mais parcelas</option>}
              {viewMode === 'kanban' && <option value="competencias-antigas-desc">Prioridade</option>}
              {viewMode === 'kanban' && <option value="respostas-desc">Responderam primeiro</option>}
            </select>
          </label>

          <button type="button" aria-pressed={filters.responderam}
            onClick={() => onFiltersChange({ responderam: !filters.responderam })}
            className="flex h-8 shrink-0 items-center rounded-lg border border-slate-200 px-2.5 text-xs font-semibold text-slate-700 hover:bg-orange-50 aria-pressed:border-orange-300 aria-pressed:bg-orange-50 aria-pressed:text-orange-800 focus-visible:outline-2 focus-visible:outline-orange-500 dark:border-slate-700 dark:text-slate-200 dark:hover:bg-orange-950/40 dark:aria-pressed:border-orange-800 dark:aria-pressed:bg-orange-950/40 dark:aria-pressed:text-orange-300">
            Responderam
          </button>

          <button
            ref={botaoMaisFiltros}
            type="button"
            aria-expanded={maisFiltrosAberto}
            aria-controls={maisFiltrosAberto ? painelId : undefined}
            onClick={() => setMaisFiltrosAberto(aberto => !aberto)}
            className="flex h-8 shrink-0 cursor-pointer items-center gap-1.5 rounded-lg border border-slate-200/80 bg-slate-50 px-2.5 text-xs font-semibold text-slate-700 hover:bg-indigo-50 aria-expanded:border-indigo-200 aria-expanded:bg-indigo-50 aria-expanded:text-indigo-700 focus-visible:outline-2 focus-visible:outline-indigo-500 dark:border-slate-700/80 dark:bg-slate-800/80 dark:text-slate-200 dark:hover:bg-slate-800 dark:aria-expanded:border-indigo-800 dark:aria-expanded:bg-indigo-950/70 dark:aria-expanded:text-indigo-300"
          >
            Mais filtros
            {filtrosOcultosAtivos.length > 0 && (
              <span className="rounded-full bg-indigo-100 px-1.5 text-[10px] leading-4 text-indigo-700 dark:bg-indigo-900 dark:text-indigo-200">
                {filtrosOcultosAtivos.length}<span className="sr-only"> filtros ativos</span>
              </span>
            )}
            <ChevronDown aria-hidden="true" className={`size-3.5 ${maisFiltrosAberto ? 'rotate-180' : ''}`} />
          </button>

          <div className="ml-auto flex shrink-0 items-center gap-2">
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

        {maisFiltrosAberto && (
          <div
            id={painelId}
            role="group"
            aria-label="Filtros adicionais"
            className="relative mt-3 flex flex-wrap items-center gap-2 rounded-xl border border-slate-200/80 bg-slate-50/60 p-2 dark:border-slate-800 dark:bg-slate-950/40"
            onKeyDown={event => {
              if (event.key !== 'Escape') return;
              setMaisFiltrosAberto(false);
              botaoMaisFiltros.current?.focus();
            }}
          >
            <label className="flex items-center gap-1.5 h-8 px-2.5 rounded-lg bg-slate-50 dark:bg-slate-800/80 border border-slate-200/80 dark:border-slate-700/80">
              <span className="whitespace-nowrap text-xs text-slate-500 dark:text-slate-400">Competência</span>
              <select
                aria-label="Filtrar por competência"
                value={filters.competence}
                onChange={(event) => onFiltersChange({ competence: event.target.value })}
                className="text-xs font-semibold text-slate-800 dark:text-slate-100 bg-transparent focus-visible:outline-indigo-500 dark:[color-scheme:dark] cursor-pointer"
              >
                <option value="Todas">Todas</option>
                {filters.competence !== padrao.competence && !competenceOptions.includes(filters.competence) && (
                  <option value={filters.competence}>{formatarPeriodo(filters.competence)}</option>
                )}
                {competenceOptions.map((periodo) => (
                  <option key={periodo} value={periodo}>{rotuloMesCobranca(periodo, fechamentos, mesesCobranca[0])}</option>
                ))}
              </select>
            </label>

            <label className="flex items-center gap-1.5 h-8 px-2.5 rounded-lg bg-slate-50 dark:bg-slate-800/80 border border-slate-200/80 dark:border-slate-700/80">
              <span className="whitespace-nowrap text-xs text-slate-500 dark:text-slate-400">Fim da cobrança</span>
              <select
                aria-label="Filtrar por fim da cobrança"
                value={filters.fimCobranca}
                onChange={(event) => onFiltersChange({ fimCobranca: event.target.value })}
                className="text-xs font-semibold text-slate-800 dark:text-slate-100 bg-transparent focus-visible:outline-indigo-500 dark:[color-scheme:dark] cursor-pointer"
              >
                <option value="Todas">Todas</option>
                <option value="Sem data">Sem data</option>
                {filters.fimCobranca !== padrao.fimCobranca && filters.fimCobranca !== 'Sem data'
                  && !datasFimCobranca.includes(filters.fimCobranca) && (
                  <option value={filters.fimCobranca}>{formatarData(filters.fimCobranca)}</option>
                )}
                {datasFimCobranca.map(data => <option key={data} value={data}>{formatarData(data)}</option>)}
              </select>
            </label>

            <NegociosMultiSelectFilter
              options={etapas.map(etapa => ({ value: etapa.codigo, label: etapa.nome }))}
              selected={filters.etapas}
              onChange={selecionadas => onFiltersChange({ etapas: selecionadas })}
              label="Etapas"
              ariaLabel="Filtrar por etapas do pipeline"
              title="Etapas"
              emptyMessage="Nenhuma etapa disponível."
            />

            <NegociosOriginFilter
              options={originOptions}
              selected={filters.origins}
              onChange={(origins) => onFiltersChange({ origins })}
            />

            <label className="flex items-center gap-1.5 h-8 px-2.5 rounded-lg bg-slate-50 dark:bg-slate-800/80 border border-slate-200/80 dark:border-slate-700/80">
              <span className="whitespace-nowrap text-xs text-slate-500 dark:text-slate-400">Operador:</span>
              <select
                aria-label="Filtrar por operador"
                value={filters.owner}
                onChange={(event) => onFiltersChange({ owner: event.target.value })}
                className="max-w-36 text-xs font-semibold text-slate-800 dark:text-slate-100 bg-transparent focus-visible:outline-indigo-500 dark:[color-scheme:dark] cursor-pointer"
              >
                <option value="Todos">Todos</option>
                {filters.owner !== padrao.owner && !ownerOptions.includes(filters.owner) && (
                  <option value={filters.owner}>{filters.owner}</option>
                )}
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
                onChange={(event) => onFiltersChange({ etiqueta: event.target.value })}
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

          </div>
        )}

        {podeLimpar && (
          <div className="mt-2.5 flex flex-wrap items-center gap-1.5" role="group" aria-label="Filtros ativos">
            {filtrosOcultosAtivos.map(({ nome, valor, limpar }) => (
              <button
                key={nome}
                type="button"
                title={`${nome}: ${valor}`}
                aria-label={`Remover filtro ${nome}: ${valor}`}
                onClick={() => onFiltersChange(limpar)}
                className="inline-flex max-w-full cursor-pointer items-center gap-1.5 rounded-full border border-indigo-100 bg-indigo-50 px-2 py-1 text-[11px] leading-none text-indigo-700 hover:bg-indigo-100 focus-visible:outline-2 focus-visible:outline-indigo-500 dark:border-indigo-900 dark:bg-indigo-950/70 dark:text-indigo-200 dark:hover:bg-indigo-900"
              >
                <span className="truncate"><strong>{nome}:</strong> {valor}</span>
                <X aria-hidden="true" className="size-3 shrink-0" />
              </button>
            ))}
            <button
              type="button"
              onClick={onLimparFiltros}
              className="cursor-pointer rounded-md px-2 py-1 text-xs font-medium text-slate-600 hover:text-indigo-700 hover:underline focus-visible:outline-2 focus-visible:outline-indigo-500 dark:text-slate-300 dark:hover:text-indigo-300"
            >
              Limpar filtros
            </button>
          </div>
        )}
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
