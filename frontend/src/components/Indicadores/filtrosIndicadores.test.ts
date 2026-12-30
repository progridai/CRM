import assert from 'node:assert/strict';
import { test } from 'node:test';
import { filtrosDaAba, mesSelecionadoIndicadores } from './filtrosIndicadores.ts';

const filtros = {
  inicio: '', fim: '', mesCobranca: 'Todos', estipulante: '', apolice: '',
  cobrador: '', competencia: '', etiqueta: '',
};

test('Hoje no diário não esvazia a carteira nas outras abas', () => {
  const hoje = { inicio: '2026-12-08', fim: '2026-12-08' };
  assert.deepEqual(filtrosDaAba('diario', filtros, hoje), { ...filtros, ...hoje });
  assert.deepEqual(filtrosDaAba('visao-geral', filtros, hoje), filtros);
  assert.deepEqual(filtrosDaAba('etiquetas', filtros, hoje), filtros);
});

test('datas antigas da carteira são descartadas em todas as abas enquanto o filtro está oculto', () => {
  const carteira = { ...filtros, inicio: '2026-10-01', fim: '2026-10-15', mesCobranca: '2026-10' };
  const semPeriodo = { inicio: '', fim: '' };
  for (const aba of ['visao-geral', 'estipulantes', 'produtividade', 'etiquetas', 'diario'] as const) {
    assert.deepEqual(filtrosDaAba(aba, carteira, semPeriodo), { ...carteira, ...semPeriodo });
  }
  const eventos = { inicio: '2026-11-01', fim: '2026-11-06' };
  assert.deepEqual(filtrosDaAba('diario', carteira, eventos), { ...carteira, ...eventos });
});

test('o combo de Indicadores usa o ciclo mais recente e mantém a seleção de um ciclo anterior em todas as abas', () => {
  const meses = ['2026-12', '2026-11'];
  assert.equal(mesSelecionadoIndicadores('recente', meses), '2026-12');
  assert.equal(mesSelecionadoIndicadores('recente', meses, '2026-12'), '2026-12');
  assert.equal(mesSelecionadoIndicadores('2026-11', meses, '2026-12'), '2026-11');
  for (const aba of ['visao-geral', 'diario', 'produtividade'] as const) {
    assert.equal(filtrosDaAba(aba, { ...filtros, mesCobranca: '2026-11' }, { inicio: '', fim: '' }).mesCobranca, '2026-11');
  }
});
