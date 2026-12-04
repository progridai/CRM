/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import { getWhatsAppLink, normalizarTelefoneWhatsApp } from './utils.ts';

const casos = [
  ['55991442151', '5555991442151'],
  ['5155991442151', '5155991442151'],
  ['51991442151', '5551991442151'],
  ['5532221234', '555532221234'],
  ['555591442151', '555591442151'],
  ['5551991442151', '5551991442151'],
  ['(55) 99144-2151', '5555991442151'],
  ['3222-1234', '32221234'],
];

for (const [entrada, esperado] of casos) {
  test(`normaliza o telefone ${entrada}`, () => {
    assert.equal(normalizarTelefoneWhatsApp(entrada), esperado);
  });
}

test('inclui DDI e DDD 55 no link wa.me', () => {
  assert.equal(getWhatsAppLink('55991442151'), 'https://wa.me/5555991442151');
});

test('inclui DDI e DDD 55 no caminho do link da Sisnet Sul', () => {
  const link = getWhatsAppLink('55991442151', undefined, {
    sisnetsulAtiva: true,
    canalOrigem: '+55 (11) 90000-0000',
  });

  assert.equal(new URL(link).pathname, '/chat/5555991442151/5511900000000');
});
