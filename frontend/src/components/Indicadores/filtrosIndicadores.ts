import type { AbaIndicadores, IndicadoresFiltro } from '../../services/indicadoresService.ts';

export type PeriodoIndicadores = Pick<IndicadoresFiltro, 'inicio' | 'fim'>;

export function filtrosDaAba(aba: AbaIndicadores, carteira: IndicadoresFiltro, periodoDiario: PeriodoIndicadores): IndicadoresFiltro {
  return aba === 'diario' ? { ...carteira, ...periodoDiario } : carteira;
}
