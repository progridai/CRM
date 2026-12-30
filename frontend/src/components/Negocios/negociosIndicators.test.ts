/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { NegocioDto } from '../../services/negociosService';
import { carteiraClienteDoCiclo, computeIndicators, filterNegocios, manterOrigensDoRecorte, mesDoNegocio, parametrosCarteira, resolverFiltrosNegocios, resolverMesCobranca } from './negociosIndicators.ts';

const negocios = [
  { publicId: 'anterior', mesesCobranca: ['2026-12', '2026-11'], valor: 200, etapaCodigo: 'nova_posicao' },
  { publicId: 'recente', mesesCobranca: ['2027-01', '2026-12'], valor: 300, etapaCodigo: 'aguardando_pagamento' },
  { publicId: 'sem-mes', mesesCobranca: [], valor: 100, etapaCodigo: 'nova_posicao' },
] as NegocioDto[];

const catalogoMeses = ['2027-01', '2026-12', '2026-11'];

test('envia o mês mais recente já no primeiro pedido da carteira', () => {
  const padrao = resolverFiltrosNegocios(catalogoMeses).mesCobranca;
  assert.deepEqual(parametrosCarteira(padrao), { mesCobranca: '2027-01' });
  assert.deepEqual(parametrosCarteira(resolverFiltrosNegocios([]).mesCobranca), { recorte: 'sem-mes' });
  assert.deepEqual(parametrosCarteira('Todos'), { recorte: 'todos' });
  assert.deepEqual(parametrosCarteira('Ocultos'), { incluirOcultos: true, recorte: 'ocultos' });
});

test('o cadastro manual usa o mês da carteira ou o último mês importado', () => {
  assert.equal(resolverMesCobranca(catalogoMeses, '2026-12'), '2026-12');
  assert.equal(resolverMesCobranca(catalogoMeses, 'Todos'), '2027-01');
  assert.equal(resolverMesCobranca(catalogoMeses, 'Ocultos'), '2027-01');
  assert.equal(resolverMesCobranca([], 'Todos'), undefined);
});

test('preserva Todos e meses escolhidos que continuam disponíveis', () => {
  const meses = catalogoMeses;
  assert.equal(resolverFiltrosNegocios(meses, { mesCobranca: 'Todos' }).mesCobranca, 'Todos');
  assert.equal(resolverFiltrosNegocios(meses, { mesCobranca: '2026-12' }).mesCobranca, '2026-12');
  assert.equal(resolverFiltrosNegocios(meses, { mesCobranca: '2026-10' }).mesCobranca, '2027-01');
});

test('aplica o mês padrão ao mesmo conjunto usado nos totais e mantém Todos disponível', () => {
  const meses = catalogoMeses;
  const filtrados = filterNegocios(negocios, resolverFiltrosNegocios(meses));
  assert.deepEqual(filtrados.map(item => item.publicId), ['recente']);
  assert.equal(computeIndicators(filtrados).openAmount, 300);
  assert.equal(computeIndicators(filtrados).targetAmount, 300);
  assert.equal(computeIndicators(filtrados).waitingPaymentCount, 1);

  const todos = filterNegocios(negocios, resolverFiltrosNegocios(meses, { mesCobranca: 'Todos' }));
  assert.equal(todos.length, 3);
  assert.equal(computeIndicators(todos).openAmount, 600);
});

test('abre a ficha no último vínculo e exibe cada negócio legado uma vez na carteira mensal', () => {
  assert.equal(mesDoNegocio(negocios[0]), '2026-12');
  assert.equal(mesDoNegocio(negocios[2]), undefined);
  const dezembro = resolverFiltrosNegocios(catalogoMeses, { mesCobranca: '2026-12' });
  assert.deepEqual(filterNegocios(negocios, dezembro).map(item => item.publicId), ['anterior']);
});

test('Todos preserva manuais e legados e Ocultos isola retirados da carteira', () => {
  const base = [
    { ...negocios[0], publicId: 'outro-mes', mesesCobranca: ['2026-11'], valor: 200 },
    { ...negocios[1], publicId: 'retirado', mesesCobranca: [], oculto: true, valor: 300 },
    { ...negocios[2], publicId: 'manual', valor: 100 },
    { ...negocios[2], publicId: 'legado', valor: 400 },
    { ...negocios[1], publicId: 'aguardando', mesesCobranca: ['2026-12'], valor: 500 },
  ];
  const meses = ['2026-12', '2026-11'];
  const recorte = (mesCobranca?: string) => filterNegocios(base, resolverFiltrosNegocios(meses, { mesCobranca }));
  assert.deepEqual(recorte().map(item => item.publicId), ['aguardando']);
  assert.deepEqual(recorte('Todos').map(item => item.publicId), ['outro-mes', 'manual', 'legado', 'aguardando']);
  assert.equal(computeIndicators(recorte('Todos')).openAmount, 1200);
  assert.deepEqual(recorte('Ocultos').map(item => item.publicId), ['retirado']);
  assert.equal(computeIndicators(recorte('Ocultos')).waitingPaymentAmount, 300);
  assert.equal(resolverFiltrosNegocios([], { mesCobranca: 'Ocultos' }).mesCobranca, 'Ocultos');

  const revinculado = base.map(item => item.publicId === 'retirado'
    ? { ...item, oculto: false, mesesCobranca: ['2027-01'] } : item);
  const mesesNovos = catalogoMeses;
  assert.equal(resolverFiltrosNegocios(mesesNovos).mesCobranca, '2027-01');
  assert.equal(filterNegocios(revinculado, resolverFiltrosNegocios(mesesNovos, { mesCobranca: 'Ocultos' })).length, 0);
  assert.equal(filterNegocios(revinculado, resolverFiltrosNegocios(mesesNovos))[0].publicId, 'retirado');
});

test('carteira sem mês mostra manuais e legados e reserva retirados para Ocultos', () => {
  const semMes = [
    negocios[2], { ...negocios[2], publicId: 'oculto', oculto: true }, negocios[0],
  ];
  const filtros = resolverFiltrosNegocios([]);
  assert.deepEqual(filterNegocios(semMes, filtros).map(item => item.publicId), ['sem-mes']);
});

test('mantém apenas as origens escolhidas que existem no recorte carregado', () => {
  const selecionadas = ['Aurora', 'Horizonte'];
  const municipio = { ...negocios[0], origem: 'Aurora' };
  const oculto = { ...negocios[1], origem: 'Horizonte', oculto: true };
  assert.equal(manterOrigensDoRecorte(selecionadas, [municipio, oculto]), selecionadas);
  assert.deepEqual(manterOrigensDoRecorte(selecionadas, [municipio]), ['Aurora']);
  assert.deepEqual(manterOrigensDoRecorte(selecionadas, [oculto]), ['Horizonte']);
  assert.deepEqual(manterOrigensDoRecorte(selecionadas, []), []);
});

test('filtra por uma ou mais etapas e mantém os resumos no mesmo recorte', () => {
  const carteira = [
    { ...negocios[0], origem: 'Aurora' },
    { ...negocios[1], origem: 'Aurora' },
    { ...negocios[2], origem: 'Horizonte' },
    { ...negocios[2], publicId: 'oculto', oculto: true, origem: 'Aurora' },
  ];
  const recorte = (escolhas: Parameters<typeof resolverFiltrosNegocios>[1]) =>
    filterNegocios(carteira, resolverFiltrosNegocios(catalogoMeses, { mesCobranca: 'Todos', ...escolhas }));

  assert.deepEqual(recorte({ etapas: [] }).map(item => item.publicId), ['anterior', 'recente', 'sem-mes']);
  assert.deepEqual(recorte({ etapas: ['aguardando_pagamento'] }).map(item => item.publicId), ['recente']);

  const filtrados = recorte({ etapas: ['nova_posicao', 'aguardando_pagamento'], origins: ['Aurora'] });
  assert.deepEqual(filtrados.map(item => item.publicId), ['anterior', 'recente']);
  assert.equal(computeIndicators(filtrados).openAmount, 500);
  assert.equal(computeIndicators(filtrados).waitingPaymentCount, 1);
  assert.deepEqual(recorte({ etapas: ['quitado'] }), []);
});

test('Responderam filtra somente alertas pendentes no recorte atual', () => {
  const filtros = resolverFiltrosNegocios(catalogoMeses, { responderam: true, mesCobranca: '2027-01' });
  assert.deepEqual(filterNegocios(negocios, filtros, new Set(['anterior', 'recente'])).map(item => item.publicId), ['recente']);
  assert.deepEqual(filterNegocios(negocios, filtros, new Set(['anterior'])), []);
  assert.deepEqual(filterNegocios(negocios, { ...filtros, responderam: false }, new Set()).map(item => item.publicId), ['recente']);
});

test('o total da ficha usa somente parcelas abertas e visíveis do ciclo consultado', () => {
  const carteira = [
    { ...negocios[0], mesesCobranca: ['2026-12'] },
    { ...negocios[1], mesesCobranca: ['2027-01'] },
    { ...negocios[1], publicId: 'pago', mesesCobranca: ['2027-01'], etapaCodigo: 'pago', valor: 80 },
    { ...negocios[1], publicId: 'oculto', mesesCobranca: ['2027-01'], oculto: true, valor: 70 },
  ];
  const etapas = [
    { codigo: 'nova_posicao', classificacao: 'aberta' },
    { codigo: 'aguardando_pagamento', classificacao: 'aberta' },
    { codigo: 'pago', classificacao: 'fechada_positiva' },
  ] as Parameters<typeof carteiraClienteDoCiclo>[1];
  const mes = resolverFiltrosNegocios(catalogoMeses).mesCobranca;

  const janeiro = carteiraClienteDoCiclo(carteira, etapas, mes);
  assert.deepEqual(janeiro.abertos.map(item => item.publicId), ['recente']);
  assert.equal(janeiro.totalEmAberto, 300);
  assert.equal(carteiraClienteDoCiclo(carteira, etapas, '2026-12').totalEmAberto, 200);
});
