/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import { bloqueioDestinatarioRapido, tituloEnvioRapido } from './whatsappEnvioRapido.ts';

test('título prefere referência e usa nome ou rótulo de negócio como alternativa', () => {
  assert.equal(tituloEnvioRapido('  EX-01  ', 'Ana'), 'Envio rápido - EX-01');
  assert.equal(tituloEnvioRapido('  ', 'Ana\n Exemplo'), 'Envio rápido - Ana Exemplo');
  assert.equal(tituloEnvioRapido(), 'Envio rápido - Negócio');
});

test('título respeita os 200 caracteres sem cortar um emoji ao meio', () => {
  const prefixo = 'Envio rápido - ';
  assert.equal(tituloEnvioRapido('a'.repeat(240)).length, 200);
  assert.equal(tituloEnvioRapido('a'.repeat(199 - prefixo.length) + '😀'), prefixo + 'a'.repeat(199 - prefixo.length));
});

test('envio rápido exige um destinatário apto e mostra o motivo de exclusão', () => {
  assert.equal(bloqueioDestinatarioRapido(1), undefined);
  assert.equal(bloqueioDestinatarioRapido(0, 'Telefone ausente ou inválido.'), 'Telefone ausente ou inválido.');
  assert.match(bloqueioDestinatarioRapido(0) ?? '', /não está apto/);
  assert.match(bloqueioDestinatarioRapido(2) ?? '', /apenas um/);
});
