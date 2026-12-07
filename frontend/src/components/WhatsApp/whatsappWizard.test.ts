/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import { bloqueioModelo, bloqueioVariaveis } from './whatsappWizard.ts';

const pronto = { titulo: 'Aviso', carregando: false, falhou: false, temModelo: true, aptos: 1 };

test('passo do modelo aguarda a preparação e informa se a requisição falhar', () => {
  assert.match(bloqueioModelo({ ...pronto, carregando: true }) ?? '', /Aguarde/);
  assert.match(bloqueioModelo({ ...pronto, carregando: true, falhou: true }) ?? '', /erro de preparação/);
});

test('passo do modelo bloqueia seleção sem modelo, sem aptos, incompatível ou com título vazio', () => {
  assert.match(bloqueioModelo({ ...pronto, temModelo: false }) ?? '', /Escolha um modelo/);
  assert.match(bloqueioModelo({ ...pronto, aptos: 0 }) ?? '', /Nenhum destinatário/);
  assert.match(bloqueioModelo({ ...pronto, aptos: 2, restricao: 'Exige preenchimento manual' }) ?? '', /compatível com o envio em massa/);
  assert.match(bloqueioModelo({ ...pronto, titulo: '   ' }) ?? '', /título da campanha/);
});

test('passo do modelo permite avançar com um ou vários destinatários aptos', () => {
  assert.equal(bloqueioModelo(pronto), undefined);
  assert.equal(bloqueioModelo({ ...pronto, aptos: 4 }), undefined);
});

test('variáveis pendentes bloqueiam a revisão final com orientação adequada ao tipo de envio', () => {
  assert.match(bloqueioVariaveis(['Parcela', 'Seguro'], false) ?? '', /Preencha Parcela, Seguro/);
  assert.match(bloqueioVariaveis(['Seguro'], true) ?? '', /Confira os cadastros/);
  assert.equal(bloqueioVariaveis([], false), undefined);
  assert.equal(bloqueioVariaveis([], true), undefined);
});
