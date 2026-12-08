/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import { bloqueioModelo, bloqueioPasso, passosWhatsApp, rotuloClientesSelecionados } from './whatsappWizard.ts';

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

test('o wizard tem dois passos e campos pendentes bloqueiam só a confirmação', () => {
  assert.deepEqual(passosWhatsApp, ['Modelo', 'Variáveis e prévia']);
  assert.equal(bloqueioPasso(1, undefined, ['Seguro'], true), undefined);
  assert.match(bloqueioPasso(2, undefined, ['Seguro'], true) ?? '', /Confira os dados de Seguro/);
  assert.match(bloqueioPasso(2, undefined, ['Parcela', 'Seguro'], false) ?? '', /Preencha Parcela, Seguro para enviar/);
  assert.equal(bloqueioPasso(2, undefined, [], true), undefined);
  const semAptos = bloqueioModelo({ ...pronto, aptos: 0 });
  assert.equal(bloqueioPasso(2, semAptos, ['Seguro'], true), semAptos);
});

test('a lista de selecionados usa singular e plural', () => {
  assert.equal(rotuloClientesSelecionados(0), '0 clientes selecionados');
  assert.equal(rotuloClientesSelecionados(1), '1 cliente selecionado');
  assert.equal(rotuloClientesSelecionados(2), '2 clientes selecionados');
});
