/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import { AxiosError } from 'axios';
import { detalharErroRequisicao } from './erroRequisicao.ts';

test('extrai título, detalhe, status e traceId de ProblemDetails', () => {
  const falha = Object.assign(new AxiosError('Falha 503', 'ERR_BAD_RESPONSE'), {
    response: {
      status: 503,
      data: {
        title: 'Estrutura indisponível.',
        detail: 'Verifique as migrations.',
        traceId: '0ABCDEF:00000001',
      },
    },
  });

  const erro = detalharErroRequisicao(falha, 'Não foi possível carregar.', '/api/whatsapp/sisnetsul', 'GET');
  assert.equal(erro.status, 503);
  assert.equal(erro.traceId, '0ABCDEF:00000001');
  assert.equal(erro.mensagemBackend, 'Estrutura indisponível.\nVerifique as migrations.');
  assert.equal(erro.endpoint, '/api/whatsapp/sisnetsul');
  assert.ok(Number.isFinite(Date.parse(erro.horario)));
});

test('omite credenciais, cabeçalhos e o conteúdo bruto da requisição', () => {
  const falha = Object.assign(new AxiosError('Erro interno fictício'), {
    config: { headers: { Authorization: 'Bearer segredo-do-cabecalho' } },
    response: {
      status: 500,
      data: {
        title: 'Falhou',
        detail: 'x-api-key: segredo-do-corpo\nProblema com token=segredo-da-mensagem',
        traceId: 'eyJficticio.valor.assinatura',
        headers: { Authorization: 'Bearer segredo-da-resposta' },
      },
    },
  });
  const erro = detalharErroRequisicao(falha, 'Falhou.', '/api/exemplo?token=segredo-da-url', 'GET');
  assert.equal(erro.endpoint, '/api/exemplo');
  assert.equal(erro.traceId, undefined);
  assert.doesNotMatch(JSON.stringify(erro), /segredo|x-api-key|authorization|interno fictício/i);
});

test('mantém a rota e distingue ausência de resposta de erro com status HTTP', () => {
  const erro = detalharErroRequisicao(new AxiosError('Network Error', 'ERR_NETWORK'), 'Falhou.', '/api/exemplo', 'GET');
  assert.equal(erro.status, undefined);
  assert.equal(erro.mensagemBackend, undefined);
  assert.equal(erro.codigo, 'ERR_NETWORK');
  assert.equal(erro.endpoint, '/api/exemplo');
});
