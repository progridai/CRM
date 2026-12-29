import type { AtividadeCiclo, NegocioDto } from '../../services/negociosService';

export function resumirContagemAtividades(grupo: readonly NegocioDto[]) {
  return {
    desteMes: grupo.reduce((total, negocio) => total + negocio.atividadesCount, 0),
    anteriores: grupo[0]?.atividadesMesesAnterioresCount ?? 0,
  };
}

export function agruparAtividadesPorCiclo(atividades: AtividadeCiclo[]) {
  const meses = new Map<string, AtividadeCiclo[]>();
  for (const atividade of atividades) {
    const itens = meses.get(atividade.mesCobranca) ?? [];
    itens.push(atividade);
    meses.set(atividade.mesCobranca, itens);
  }
  return [...meses].sort(([a], [b]) => b.localeCompare(a));
}

export function cicloAnterior(mes: string | undefined, maisRecente: string | undefined) {
  return Boolean(mes && maisRecente && mes < maisRecente);
}
