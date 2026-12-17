/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import { bloqueioDestinatarioRapido, telefonesMarcados, tituloEnvioRapido } from './whatsappEnvioRapido.ts';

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

const principal = { id: 1, tipo: 'CELULAR' as const, valor: '(55) 90000-0001', principal: true, numero: '5555900000001' };
const outro = { ...principal, id: 2, principal: false, numero: '5555900000002' };
const invalido = { ...principal, numero: null, motivo: 'Número inválido.' };

test('marca só o principal apto por padrão e aceita mais de um telefone', () => {
  const escolha = [principal, outro].map(({ id, numero }) => ({ id, numero }));
  assert.deepEqual(telefonesMarcados([principal, outro], null), escolha.slice(0, 1));
  assert.deepEqual(telefonesMarcados([principal, outro], escolha), escolha);
  assert.deepEqual(telefonesMarcados([invalido, outro], null), []);
  assert.deepEqual(telefonesMarcados([principal, outro], []), []);
  assert.deepEqual(telefonesMarcados([invalido, outro], escolha), escolha.slice(1));
  assert.deepEqual(telefonesMarcados([{ ...principal, numero: '5555900000003' }], escolha), []);
});

test('envio rápido exige ao menos um número marcado e explica quando não há telefone válido', () => {
  assert.equal(bloqueioDestinatarioRapido([principal, outro], 2), undefined);
  assert.match(bloqueioDestinatarioRapido([], 0) ?? '', /não tem telefone cadastrado/);
  assert.match(bloqueioDestinatarioRapido([invalido], 0) ?? '', /não tem um número válido/);
  assert.match(bloqueioDestinatarioRapido([principal], 0) ?? '', /Marque pelo menos um número/);
  assert.match(bloqueioDestinatarioRapido([principal], 11) ?? '', /até 10 números/);
});

test('o atalho seleciona somente o telefone clicado depois de normalizar DDI e DDD', () => {
  assert.deepEqual(telefonesMarcados([principal, outro], null, '(55) 90000-0002'), [{ id: 2, numero: outro.numero }]);
  assert.deepEqual(telefonesMarcados([principal, outro], null, '+55 55 90000-0002'), [{ id: 2, numero: outro.numero }]);
});

test('o atalho não substitui um número ausente ou impedido de receber pelo principal', () => {
  assert.deepEqual(telefonesMarcados([principal], null, outro.numero), []);
  assert.deepEqual(telefonesMarcados([principal, { ...outro, motivo: 'Indisponível' }], null, outro.numero), []);
});
