/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import { AxiosError } from 'axios';
import { detalharErroWhatsApp } from './erroWhatsApp.ts';

test('traduz uma falha sem resposta e apresenta só os metadados permitidos', () => {
  const erro = Object.assign(new AxiosError('Network Error', 'ERR_NETWORK'), {
    config: { url: 'https://exemplo.test/?token=ficticio' },
  });
  const detalhes = detalharErroWhatsApp(erro, 'carregar os negócios', '/api/negocios', 'GET');
  assert.match(detalhes.mensagem, /Não houve resposta do servidor/);
  assert.doesNotMatch(JSON.stringify(detalhes), /ficticio|Network Error|exemplo.test/);
  assert.equal(detalhes.endpoint, '/api/negocios');
  assert.equal(detalhes.metodo, 'GET');
  assert.equal(detalhes.codigo, 'ERR_NETWORK');
  assert.equal(detalhes.status, undefined);
  assert.ok(Number.isFinite(Date.parse(detalhes.horario)));
});

test('apresenta uma mensagem de validação e o status recebido', () => {
  const erro = Object.assign(new AxiosError('Bad Request', 'ERR_BAD_REQUEST'), {
    response: { status: 400, data: { message: 'Escolha outro modelo.' } },
  });
  const detalhes = detalharErroWhatsApp(erro, 'preparar a prévia', '/api/whatsapp/disparos/preview', 'POST');
  assert.equal(detalhes.mensagem, 'Escolha outro modelo.');
  assert.equal(detalhes.status, 400);
});

test('diferencia timeout de um disparo sem confirmação', () => {
  const erro = new AxiosError('Timeout', 'ECONNABORTED');
  assert.match(detalharErroWhatsApp(erro, 'carregar a prévia', '/api/whatsapp/disparos/preview', 'POST').mensagem,
    /demorou para responder/);
  assert.match(detalharErroWhatsApp(erro, 'confirmar o disparo', '/api/whatsapp/disparos', 'POST', true).mensagem,
    /Consulte o histórico/);
});
