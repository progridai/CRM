/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import { autoriaDaObservacao, observacaoPodeSalvar, textoDaObservacao } from './observacaoCliente.ts';

const observacao = {
  texto: 'Só atende após 18h.',
  atualizadoEm: '2026-12-23T21:05:00.000Z',
  atualizadoPor: 'Operadora Teste',
};

test('normaliza a observação geral e permite apagar uma observação existente', () => {
  assert.equal(textoDaObservacao('  Texto fictício.\nOutra linha.  '), 'Texto fictício.\nOutra linha.');
  assert.equal(textoDaObservacao(' \t '), null);
  assert.equal(observacaoPodeSalvar(' ', observacao), true);
  assert.equal(observacaoPodeSalvar(' ', null), false);
  assert.equal(observacaoPodeSalvar('  Só atende após 18h. ', observacao), false);
});

test('aplica o limite de 2000 caracteres da observação do cliente', () => {
  assert.equal(observacaoPodeSalvar('x'.repeat(2000), null), true);
  assert.equal(observacaoPodeSalvar('x'.repeat(2001), null), false);
});

test('exibe o autor e o horário de São Paulo, inclusive quando falta o nome do autor', () => {
  assert.match(autoriaDaObservacao(observacao), /^Editada por Operadora Teste em .*18:05:00$/);
  assert.match(autoriaDaObservacao({ ...observacao, atualizadoPor: null }), /^Editada em .*18:05:00$/);
});
