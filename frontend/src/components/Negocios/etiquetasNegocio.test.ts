/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import { correspondeFiltroEtiqueta, listarEtiquetasDosNegocios, paletaEtiquetas, SEM_ETIQUETA, type EtiquetaNegocio } from './etiquetasNegocio.ts';

const retorno: EtiquetaNegocio = { publicId: 'retorno', nome: 'Retorno agendado', cor: 'turquesa' };
const comprovante: EtiquetaNegocio = { publicId: 'comprovante', nome: 'Comprovante recebido', cor: 'verde' };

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
