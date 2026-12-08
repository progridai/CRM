import assert from 'node:assert/strict';
import { test } from 'node:test';
import { filtrosDaAba } from './filtrosIndicadores.ts';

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

test('o período da carteira é preservado ao consultar eventos no diário', () => {
  const carteira = { ...filtros, inicio: '2026-10-01', mesCobranca: '2026-10' };
  assert.deepEqual(filtrosDaAba('diario', carteira, { inicio: '', fim: '' }), { ...carteira, inicio: '' });
  assert.deepEqual(filtrosDaAba('estipulantes', carteira, { inicio: '', fim: '' }), carteira);
});
