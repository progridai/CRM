/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import { chaveCobrador, corDoCobrador, corSemCobrador, hashEstavel, paletaCobradores } from './corCobrador.ts';

function luminancia(hex: string): number {
  const canais = [1, 3, 5].map(i => parseInt(hex.slice(i, i + 2), 16) / 255)
    .map(c => (c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4));
  return 0.2126 * canais[0] + 0.7152 * canais[1] + 0.0722 * canais[2];
}

function contraste(a: string, b: string): number {
  const [claro, escuro] = [luminancia(a), luminancia(b)].sort((x, y) => y - x);
  return (claro + 0.05) / (escuro + 0.05);
}

test('a paleta tem 10 cores distintas', () => {
  assert.equal(paletaCobradores.length, 10);
  assert.equal(new Set(paletaCobradores.map(c => c.chave)).size, 10);
  assert.equal(new Set(paletaCobradores.map(c => c.claro.fundo)).size, 10);
  assert.equal(new Set(paletaCobradores.map(c => c.escuro.fundo)).size, 10);
});

test('letra e fundo têm contraste AA (≥ 4,5:1) nos temas claro e escuro', () => {
  for (const cor of [...paletaCobradores, corSemCobrador]) {
    assert.ok(contraste(cor.claro.fundo, cor.claro.texto) >= 4.5, `${cor.chave} claro`);
    assert.ok(contraste(cor.escuro.fundo, cor.escuro.texto) >= 4.5, `${cor.chave} escuro`);
  }
});

test('o mesmo cobrador recebe sempre a mesma cor', () => {
  const primeira = corDoCobrador(12, 'Helena Exemplo');
  for (let i = 0; i < 5; i++) assert.equal(corDoCobrador(12, 'Helena Exemplo').chave, primeira.chave);
  // O nome não interfere quando há id: mudança de nome mantém a cor.
  assert.equal(corDoCobrador(12, 'Outro Nome').chave, primeira.chave);
});

test('a cor depende do id, não da ordem alfabética do nome', () => {
  assert.equal(chaveCobrador(7, 'Zuleica'), 'id:7');
  assert.equal(corDoCobrador(7, 'Ana').chave, corDoCobrador(7, 'Zuleica').chave);
});

test('cobradores diferentes se espalham pela paleta', () => {
  const usadas = new Set(Array.from({ length: 40 }, (_, i) => corDoCobrador(i + 1).chave));
  assert.ok(usadas.size >= 8, `esperava boa distribuição, veio ${usadas.size}`);
});

test('sem id, usa o nome normalizado; sem responsável, cinza neutro', () => {
  assert.equal(corDoCobrador(undefined, 'Yara  Exemplo').chave, corDoCobrador(null, ' yara exemplo ').chave);
  assert.equal(corDoCobrador(undefined, undefined).chave, corSemCobrador.chave);
  assert.equal(corDoCobrador(null, '   ').chave, corSemCobrador.chave);
});

test('hash FNV-1a é estável', () => {
  assert.equal(hashEstavel(''), 0x811c9dc5);
  assert.equal(hashEstavel('a'), 0xe40c292c);
});
