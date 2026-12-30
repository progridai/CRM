import type { AbaIndicadores, IndicadoresFiltro } from '../../services/indicadoresService.ts';

// Mude para true para reativar o período de entrada da carteira. As datas dos eventos do Diário são independentes.
export const MOSTRAR_DATAS_ENTRADA = false;

export type PeriodoIndicadores = Pick<IndicadoresFiltro, 'inicio' | 'fim'>;

export function filtrosDaAba(aba: AbaIndicadores, carteira: IndicadoresFiltro, periodoDiario: PeriodoIndicadores): IndicadoresFiltro {
  const filtros = aba === 'diario' ? { ...carteira, ...periodoDiario } : filtrosDaCarteira(carteira);
  return aba === 'etiquetas' ? filtros : { ...filtros, etapas: [] };
}

export function filtrosDaCarteira(carteira: IndicadoresFiltro): IndicadoresFiltro {
  return MOSTRAR_DATAS_ENTRADA ? carteira : { ...carteira, inicio: '', fim: '' };
}

export function mesSelecionadoIndicadores(escolha: string, meses?: readonly string[], mesDoRelatorio?: string) {
  return escolha === 'recente' ? (mesDoRelatorio ?? meses?.[0] ?? (meses ? 'Todos' : '')) : escolha;
}
