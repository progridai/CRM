/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { NegocioDto } from '../../services/negociosService';
import { computeIndicators, filterNegocios, listarMesesCobranca, resolverFiltrosNegocios } from './negociosIndicators.ts';

const negocios = [
  { publicId: 'anterior', mesesCobranca: ['2026-12', '2026-11'], valor: 200, etapaCodigo: 'nova_posicao' },
  { publicId: 'recente', mesesCobranca: ['2027-01', '2026-12'], valor: 300, etapaCodigo: 'aguardando_pagamento' },
  { publicId: 'sem-mes', mesesCobranca: [], valor: 100, etapaCodigo: 'nova_posicao' },
] as NegocioDto[];

test('abre no mês mais recente a partir das opções únicas de todos os negócios', () => {
  const meses = listarMesesCobranca(negocios);
  assert.deepEqual(meses, ['2027-01', '2026-12', '2026-11']);
  assert.equal(resolverFiltrosNegocios(meses).mesCobranca, '2027-01');
  assert.equal(resolverFiltrosNegocios([]).mesCobranca, 'Todos');
});

test('preserva Todos e meses escolhidos que continuam disponíveis', () => {
  const meses = listarMesesCobranca(negocios);
  assert.equal(resolverFiltrosNegocios(meses, { mesCobranca: 'Todos' }).mesCobranca, 'Todos');
  assert.equal(resolverFiltrosNegocios(meses, { mesCobranca: '2026-12' }).mesCobranca, '2026-12');
  assert.equal(resolverFiltrosNegocios(meses, { mesCobranca: '2026-10' }).mesCobranca, '2027-01');
});

test('aplica o mês padrão ao mesmo conjunto usado nos totais e mantém Todos disponível', () => {
  const meses = listarMesesCobranca(negocios);
  const filtrados = filterNegocios(negocios, resolverFiltrosNegocios(meses));
  assert.deepEqual(filtrados.map(item => item.publicId), ['recente']);
  assert.equal(computeIndicators(filtrados).openAmount, 300);
  assert.equal(computeIndicators(filtrados).waitingPaymentCount, 1);

  const todos = filterNegocios(negocios, resolverFiltrosNegocios(meses, { mesCobranca: 'Todos' }));
  assert.equal(todos.length, 3);
  assert.equal(computeIndicators(todos).openAmount, 600);
});
