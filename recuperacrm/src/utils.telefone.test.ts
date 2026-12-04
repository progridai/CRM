/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import { getWhatsAppLink, normalizarTelefoneWhatsApp } from './utils.ts';

test('prefixa o DDI em telefones com DDD 55', () => {
  assert.equal(normalizarTelefoneWhatsApp('(55) 99144-2151'), '5555991442151');
  assert.equal(normalizarTelefoneWhatsApp('5532221234'), '555532221234');
  assert.equal(getWhatsAppLink('55991442151'), 'https://wa.me/5555991442151');
});

test('preserva os dígitos de telefones fora dos tamanhos nacionais', () => {
  assert.equal(normalizarTelefoneWhatsApp('+55 (51) 99144-2151'), '5551991442151');
  assert.equal(normalizarTelefoneWhatsApp('5155991442151'), '5155991442151');
  assert.equal(normalizarTelefoneWhatsApp('3222-1234'), '32221234');
});
