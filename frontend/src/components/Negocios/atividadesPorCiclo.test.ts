import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { AtividadeCiclo, NegocioDto } from '../../services/negociosService';
import { agruparAtividadesPorCiclo, cicloAnterior, resumirContagemAtividades } from './atividadesPorCiclo.ts';
import { parametrosCarteira, resolverFiltrosNegocios, resolverMesCobranca } from './negociosIndicators.ts';

test('Negócios e Usuários começam no ciclo mais recente e enviam o mês anterior quando escolhido', () => {
  const meses = ['2026-12', '2026-11'];
  assert.equal(resolverMesCobranca(meses), '2026-12');
  assert.equal(resolverMesCobranca(meses, '2026-11'), '2026-11');
  assert.deepEqual(parametrosCarteira(resolverFiltrosNegocios(meses).mesCobranca), { mesCobranca: '2026-12' });
  assert.deepEqual(parametrosCarteira(resolverFiltrosNegocios(meses, { mesCobranca: '2026-11' }).mesCobranca),
    { mesCobranca: '2026-11' });
  assert.equal(cicloAnterior('2026-11', '2026-12'), true);
  assert.equal(cicloAnterior('2026-12', '2026-12'), false);
});

test('soma as atividades exibidas, sem repetir o contador histórico do cliente por parcela', () => {
  const parcelas = [
    { atividadesCount: 4, atividadesMesesAnterioresCount: 5 },
    { atividadesCount: 3, atividadesMesesAnterioresCount: 5 },
  ] as NegocioDto[];
  assert.deepEqual(resumirContagemAtividades(parcelas), { desteMes: 7, anteriores: 5 });
});

test('agrupa por ciclo de importação, preservando a responsável e a descrição', () => {
  const registro: AtividadeCiclo = {
    id: '1', mesCobranca: '2026-11', titulo: 'Contato anterior', descricao: 'Primeira linha\nSegunda linha.',
    ocorridoEm: '2026-12-01T10:00:00Z', responsavel: 'Operadora fictícia',
  };
  const itens = agruparAtividadesPorCiclo([registro, { ...registro, id: '2', mesCobranca: '2026-12' }]);
  assert.deepEqual(itens.map(([mes]) => mes), ['2026-12', '2026-11']);
  assert.deepEqual(itens[1][1], [registro]);
});
