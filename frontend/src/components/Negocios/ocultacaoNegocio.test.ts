/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { NegocioDto } from '../../services/negociosService';
import { computeIndicators, filterNegocios, resolverFiltrosNegocios } from './negociosIndicators.ts';
import { acaoOcultacaoNegocio, avisoNegocioOculto, opcoesParaOcultar, resumirNegociosParaOcultar } from './ocultacaoNegocio.ts';

const negocioDeDezembro: NegocioDto = {
  publicId: 'dezembro',
  clientePublicId: 'cliente-ficticio',
  nomeCliente: 'Cliente fictício',
  valor: 60.28,
  mesesCobranca: ['2026-12'],
  competenciaAno: 2026,
  competenciaMes: 10,
  dataFimCobranca: null,
  etapaCodigo: 'nova_posicao',
  atividadesCount: 0,
};

test('resume valor e cobrança do negócio e soma toda a carteira ativa, inclusive fora do mês atual', () => {
  const novembro = {
    ...negocioDeDezembro,
    publicId: 'novembro',
    mesesCobranca: ['2026-11'],
    oculto: true,
  };
  assert.deepEqual(resumirNegociosParaOcultar(negocioDeDezembro, [novembro, negocioDeDezembro]), {
    este: 'R$\u00a060,28 · Cobrança 12/2026',
    grupo: { periodosOutros: 'Cobrança 11/2026', valorTotal: 'R$\u00a0120,56', quantidade: 2 },
  });
});

test('mostra competência quando falta mês de cobrança e dispensa total para um negócio só', () => {
  const semCobranca = { ...negocioDeDezembro, mesesCobranca: [] };
  assert.deepEqual(resumirNegociosParaOcultar(semCobranca, [semCobranca]), {
    este: 'R$\u00a060,28 · Competência 10/2026 (sem mês de cobrança)',
    grupo: null,
  });
});

test('distingue cobranças de competências no resumo e lista meses repetidos uma vez', () => {
  const outros = [
    { ...negocioDeDezembro, publicId: 'varios', valor: 10, mesesCobranca: ['2026-12', '2026-11'] },
    { ...negocioDeDezembro, publicId: 'novembro', valor: 15, mesesCobranca: ['2026-11'] },
    { ...negocioDeDezembro, publicId: 'sem-mes', valor: 20, mesesCobranca: [] },
  ];
  assert.deepEqual(resumirNegociosParaOcultar(negocioDeDezembro, [negocioDeDezembro, ...outros]).grupo, {
    periodosOutros: 'Cobrança 11/2026, 12/2026 · Competência 10/2026 (sem mês de cobrança)',
    valorTotal: 'R$\u00a0105,28',
    quantidade: 4,
  });
});

test('só administrador pode ocultar ou reexibir pela ficha', () => {
  assert.equal(acaoOcultacaoNegocio(false, false), null);
  assert.equal(acaoOcultacaoNegocio(false, true), null);
  assert.equal(acaoOcultacaoNegocio(true, false), 'Ocultar');
  assert.equal(acaoOcultacaoNegocio(true, true), 'Reexibir');
});

test('oferece ocultação em grupo somente quando há outros negócios ativos', () => {
  assert.deepEqual(opcoesParaOcultar(1), [{ todosDoCliente: false, rotulo: 'Ocultar só este' }]);
  assert.deepEqual(opcoesParaOcultar(3), [
    { todosDoCliente: false, rotulo: 'Ocultar só este' },
    { todosDoCliente: true, rotulo: 'Ocultar todos os 3 negócios ativos deste cliente' },
  ]);
});

test('a ficha diferencia ocultação manual de encerramento de carga', () => {
  assert.equal(avisoNegocioOculto({ oculto: false }), null);
  assert.match(avisoNegocioOculto({ oculto: true })!, /fora de qualquer carga ativa/);
  assert.match(avisoNegocioOculto({ oculto: true, ocultadoManualmente: true })!, /ocultado manualmente/);
});

test('negócio ocultado manualmente fica fora do mês e dos totais mesmo após revínculo, até reexibir', () => {
  const meses = ['2026-12'];
  const negocio = {
    publicId: 'negocio-ficticio',
    mesesCobranca: meses,
    valor: 350,
    etapaCodigo: 'nova_posicao',
    oculto: true,
    ocultadoManualmente: true,
  } as NegocioDto;
  const recorte = (mesCobranca: string) => resolverFiltrosNegocios(meses, { mesCobranca });

  assert.deepEqual(filterNegocios([negocio], recorte('Todos')), []);
  assert.deepEqual(filterNegocios([negocio], recorte('2026-12')), []);
  const ocultos = filterNegocios([negocio], recorte('Ocultos'));
  assert.deepEqual(ocultos, [negocio]);
  assert.equal(computeIndicators(ocultos).openAmount, 350);

  const reexibido = { ...negocio, oculto: false, ocultadoManualmente: false };
  assert.deepEqual(filterNegocios([reexibido], recorte('Ocultos')), []);
  assert.equal(computeIndicators(filterNegocios([reexibido], recorte('2026-12'))).openAmount, 350);
});
