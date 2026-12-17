/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import { alterarEtiquetasDosNegocios, correspondeFiltroEtiqueta, etiquetaComumDosNegocios, listarEtiquetasDosNegocios, paletaEtiquetas, SEM_ETIQUETA, type EtiquetaNegocio } from './etiquetasNegocio.ts';

const retorno: EtiquetaNegocio = { publicId: 'retorno', nome: 'Retorno agendado', cor: 'turquesa' };
const comprovante: EtiquetaNegocio = { publicId: 'comprovante', nome: 'Comprovante recebido', cor: 'verde' };

test('só mostra a etiqueta em comum quando todas as parcelas têm a mesma etiqueta', () => {
  assert.equal(etiquetaComumDosNegocios([{ etiqueta: retorno }, { etiqueta: { ...retorno } }]), retorno);
  assert.equal(etiquetaComumDosNegocios([{ etiqueta: retorno }, {}]), null);
  assert.equal(etiquetaComumDosNegocios([{ etiqueta: retorno }, { etiqueta: comprovante }]), null);
  assert.equal(etiquetaComumDosNegocios([{}, {}]), null);
});

test('aplica, troca e remove etiquetas somente nos negócios do cartão', async () => {
  const carteira = new Map<string, EtiquetaNegocio | null>([
    ['parcela-1', null], ['parcela-2', comprovante], ['fora-do-cartao', comprovante],
  ]);
  const idsDoCartao = ['parcela-1', 'parcela-2'];
  for (const etiqueta of [retorno, comprovante, null]) {
    const resultado = await alterarEtiquetasDosNegocios(idsDoCartao, async id => { carteira.set(id, etiqueta); });
    assert.deepEqual(resultado, { total: 2, falhas: 0 });
    assert.deepEqual(idsDoCartao.map(id => carteira.get(id)), [etiqueta, etiqueta]);
    assert.equal(carteira.get('fora-do-cartao'), comprovante);
  }
});

test('limita o paralelismo, não repete IDs e tenta as demais parcelas após uma falha', async () => {
  let simultaneas = 0;
  let maximo = 0;
  const tentativas: string[] = [];
  const resultado = await alterarEtiquetasDosNegocios(['1', '2', '3', '4', '5', '2', '6'], async id => {
    tentativas.push(id);
    simultaneas++;
    maximo = Math.max(maximo, simultaneas);
    await Promise.resolve();
    simultaneas--;
    if (id === '2') throw new Error('Falha simulada');
  });

  assert.deepEqual(resultado, { total: 6, falhas: 1 });
  assert.deepEqual(tentativas, ['1', '2', '3', '4', '5', '6']);
  assert.equal(maximo, 4);
});

test('filtra todas, sem etiqueta ou pela etiqueta marcada', () => {
  assert.equal(correspondeFiltroEtiqueta(null, ''), true);
  assert.equal(correspondeFiltroEtiqueta(retorno, ''), true);
  assert.equal(correspondeFiltroEtiqueta(undefined, SEM_ETIQUETA), true);
  assert.equal(correspondeFiltroEtiqueta(retorno, SEM_ETIQUETA), false);
  assert.equal(correspondeFiltroEtiqueta(retorno, 'retorno'), true);
  assert.equal(correspondeFiltroEtiqueta(retorno, 'comprovante'), false);
});

test('oferece etiquetas usadas em ordem alfabética sem duplicatas', () => {
  assert.deepEqual(
    listarEtiquetasDosNegocios([{ etiqueta: retorno }, {}, { etiqueta: comprovante }, { etiqueta: retorno }]),
    [comprovante, retorno],
  );
});

test('paleta tem oito cores com estilo para os dois temas', () => {
  assert.equal(Object.keys(paletaEtiquetas).length, 8);
  for (const { chip } of Object.values(paletaEtiquetas)) {
    assert.match(chip, /\bbg-/);
    assert.match(chip, /dark:bg-/);
    assert.match(chip, /dark:text-/);
  }
});
