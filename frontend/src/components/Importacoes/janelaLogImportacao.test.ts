import assert from 'node:assert/strict';
import { test } from 'node:test';
import { calcularJanelaLog } from './janelaLogImportacao.ts';

test('a rolagem respeita a altura real de um motivo com várias linhas', () => {
  const posicoes = [0, 56, 280, 336, 392];
  assert.deepEqual(calcularJanelaLog(posicoes, 170, 50, 0), { inicio: 1, fim: 2 });
  assert.deepEqual(calcularJanelaLog(posicoes, 278, 30, 0), { inicio: 1, fim: 3 });
  assert.deepEqual(calcularJanelaLog(posicoes, 278, 30, 1), { inicio: 0, fim: 4 });
});

test('mantém a renderização limitada às linhas próximas da área visível', () => {
  const posicoes = Array.from({ length: 3735 }, (_, indice) => indice * 56);
  assert.deepEqual(calcularJanelaLog(posicoes, 56000, 392, 4), { inicio: 996, fim: 1012 });
  assert.deepEqual(calcularJanelaLog(posicoes, posicoes.at(-1)!, 392, 4), { inicio: 3729, fim: 3734 });
  assert.deepEqual(calcularJanelaLog([0], 0, 392, 4), { inicio: 0, fim: 0 });
});
