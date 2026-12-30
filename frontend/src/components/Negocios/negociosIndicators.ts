import type { EtapaDto, NegocioDto } from '../../services/negociosService';
import { correspondeFiltroEtiqueta } from './etiquetasNegocio.ts';

export interface NegociosFilters {
  search: string;
  mesCobranca: string;
  fimCobranca: string;
  competence: string;
  origins: string[];
  etapas: string[];
  owner: string;
  etiqueta: string;
  responderam: boolean;
}

export const NEGOCIOS_OCULTOS = 'Ocultos';
export const NEGOCIOS_SEM_MES = 'Sem mês';

export const DEFAULT_NEGOCIOS_FILTERS: NegociosFilters = {
  search: '',
  mesCobranca: 'Todos',
  fimCobranca: 'Todas',
  competence: 'Todas',
  origins: [],
  etapas: [],
  owner: 'Todos',
  etiqueta: '',
  responderam: false,
};

export function resolverMesCobranca(meses: string[], escolha?: string) {
  return escolha && meses.includes(escolha) ? escolha : meses[0];
}

export function resolverFiltrosNegocios(
  meses: string[],
  escolhas: Partial<NegociosFilters> = {},
): NegociosFilters {
  const mesEscolhido = escolhas.mesCobranca;
  const todos = DEFAULT_NEGOCIOS_FILTERS.mesCobranca;
  return {
    ...DEFAULT_NEGOCIOS_FILTERS,
    ...escolhas,
    mesCobranca: mesEscolhido === todos || mesEscolhido === NEGOCIOS_OCULTOS
      ? mesEscolhido
      : resolverMesCobranca(meses, mesEscolhido) ?? NEGOCIOS_SEM_MES,
  };
}

export function parametrosCarteira(mes: string): {
  mesCobranca?: string;
  incluirOcultos?: boolean;
  recorte?: 'ocultos' | 'sem-mes' | 'todos';
} {
  switch (mes) {
    case 'Todos': return { recorte: 'todos' };
    case NEGOCIOS_OCULTOS: return { incluirOcultos: true, recorte: 'ocultos' };
    case NEGOCIOS_SEM_MES: return { recorte: 'sem-mes' };
    default: return { mesCobranca: mes };
  }
}

export function manterOrigensDoRecorte(origens: string[], negocios: NegocioDto[]): string[] {
  if (!origens.length) return origens;
  const disponiveis = new Set(negocios.map(negocio => negocio.origem));
  const mantidas = origens.filter(origem => disponiveis.has(origem));
  return mantidas.length === origens.length ? origens : mantidas;
}

const normalizeSearchValue = (value?: string | null) =>
  (value ?? '')
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLocaleLowerCase('pt-BR');

export const getCompetenceValue = (negocio: NegocioDto) =>
  `${negocio.competenciaAno}-${String(negocio.competenciaMes).padStart(2, '0')}`;

export function formatarPeriodo(periodo: string) {
  const [ano, mes] = periodo.split('-');
  return `${mes}/${ano}`;
}

export function filterNegocios(
  negocios: NegocioDto[],
  filters: NegociosFilters,
  alertasPendentes?: ReadonlySet<string> | ReadonlyMap<string, unknown>,
): NegocioDto[] {
  const search = normalizeSearchValue(filters.search.trim());
  const origins = new Set(filters.origins);
  const etapas = new Set(filters.etapas);

  return negocios.filter((negocio) => {
    const matchesSearch = !search || [
      negocio.nomeCliente,
      negocio.documento,
      negocio.telefonePrincipal,
      negocio.referencia,
    ].some((value) => normalizeSearchValue(value).includes(search));

    const matchesCompetence =
      filters.competence === 'Todas' ||
      getCompetenceValue(negocio) === filters.competence;

    const matchesMesCobranca = filters.mesCobranca === NEGOCIOS_OCULTOS
      ? negocio.oculto === true
      : !negocio.oculto && (filters.mesCobranca === DEFAULT_NEGOCIOS_FILTERS.mesCobranca ||
        (filters.mesCobranca === NEGOCIOS_SEM_MES
          ? negocio.mesesCobranca.length === 0
          : mesDoNegocio(negocio) === filters.mesCobranca));

    const matchesFimCobranca = filters.fimCobranca === 'Todas' ||
      (filters.fimCobranca === 'Sem data' && negocio.dataFimCobranca == null) ||
      negocio.dataFimCobranca === filters.fimCobranca;

    const matchesOrigin =
      origins.size === 0 ||
      (negocio.origem != null && origins.has(negocio.origem));

    const matchesOwner =
      filters.owner === 'Todos' || negocio.nomeOperador === filters.owner;

    const matchesEtapa = etapas.size === 0 || etapas.has(negocio.etapaCodigo);

    return matchesSearch && matchesMesCobranca && matchesFimCobranca && matchesCompetence && matchesOrigin && matchesOwner && matchesEtapa
      && (!filters.responderam || alertasPendentes?.has(negocio.publicId) === true)
      && correspondeFiltroEtiqueta(negocio.etiqueta, filters.etiqueta);
  });
}

export function computeIndicators(
  negocios: NegocioDto[],
) {
  const openDeals = negocios.filter((negocio) => negocio.etapaCodigo !== 'quitado');
  const recoveredDeals = negocios.filter((negocio) => negocio.etapaCodigo === 'quitado');
  const now = new Date();
  const recoveredThisMonthDeals = recoveredDeals.filter((negocio) => {
    if (!negocio.recuperadoEm) return false;
    const recoveredAt = new Date(negocio.recuperadoEm);
    return !Number.isNaN(recoveredAt.getTime()) &&
      recoveredAt.getFullYear() === now.getFullYear() &&
      recoveredAt.getMonth() === now.getMonth();
  });
  const waitingPaymentDeals = negocios.filter(
    (negocio) => negocio.etapaCodigo === 'aguardando_pagamento',
  );
  const noContactDeals = negocios.filter(
    (negocio) => negocio.etapaCodigo === 'nova_posicao',
  );

  const sumAmount = (items: NegocioDto[]) =>
    items.reduce((total, negocio) => total + negocio.valor, 0);

  const recoveredAmount = sumAmount(recoveredThisMonthDeals);
  const targetAmount = sumAmount(negocios);
  const targetPercent = targetAmount > 0
    ? Number(((recoveredAmount / targetAmount) * 100).toFixed(1))
    : 0;

  return {
    openAmount: sumAmount(openDeals),
    openCount: openDeals.length,
    recoveredAmount,
    recoveredCount: recoveredThisMonthDeals.length,
    waitingPaymentAmount: sumAmount(waitingPaymentDeals),
    waitingPaymentCount: waitingPaymentDeals.length,
    noContactAmount: sumAmount(noContactDeals),
    noContactCount: noContactDeals.length,
    targetAmount,
    targetPercent,
  };
}

export function mesDoNegocio(negocio: NegocioDto) {
  return negocio.mesesCobranca.reduce<string | undefined>((ultimo, mes) => !ultimo || mes > ultimo ? mes : ultimo, undefined);
}

export function carteiraClienteDoCiclo(negocios: NegocioDto[], etapas: EtapaDto[], mes?: string) {
  const negociosDoPeriodo = negocios.filter(negocio => mes
    ? negocio.mesesCobranca.includes(mes)
    : negocio.mesesCobranca.length === 0);
  const etapasAbertas = new Set(etapas.filter(etapa => etapa.classificacao === 'aberta').map(etapa => etapa.codigo));
  const abertos = negociosDoPeriodo.filter(negocio => !negocio.oculto && etapasAbertas.has(negocio.etapaCodigo));
  const totalEmAberto = abertos.reduce((total, negocio) => total + negocio.valor, 0);
  return { negociosDoPeriodo, abertos, totalEmAberto };
}
