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

test('preserva o diagnóstico completo do servidor para um 500, sem truncar o stack trace', () => {
  const mensagemExcecao = 'Cliente Maria, negócio 42. '.repeat(100);
  const stackTrace = 'at Servico.Registrar() in Servico.cs:line 44\n'.repeat(200);
  const data = {
    tipoExcecao: 'Npgsql.PostgresException', mensagemExcecao, stackTrace,
    pontoFalha: 'Servico.Registrar() in Servico.cs:line 44',
    rota: '/api/whatsapp/disparos', horario: '2026-12-30T12:36:09Z',
  };
  const falha = Object.assign(new AxiosError('Falha'), { response: { status: 500, data } });
  const erro = detalharErroRequisicao(falha, 'Falhou.', '/api/whatsapp', 'POST');
  assert.equal(erro.mensagemExcecao, mensagemExcecao);
  assert.equal(erro.stackTrace, stackTrace);
  assert.equal(erro.tipoExcecao, data.tipoExcecao);
  assert.equal(erro.pontoFalha, data.pontoFalha);
  assert.equal(erro.endpoint, data.rota);
  assert.equal(erro.horario, data.horario);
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

test('formata o diagnóstico de integração de um 422 sem transportar cabeçalhos nem a query', () => {
  const falha = Object.assign(new AxiosError('Falha 422', 'ERR_BAD_REQUEST'), {
    response: {
      status: 422,
      data: {
        title: 'Não foi possível sincronizar com a Sisnetsul.',
        traceId: 'TRACE:0001',
        detalhes: [{
          integracao: 'Sisnetsul',
          operacao: 'Consultar templates',
          metodo: 'POST',
          urlExterna: 'https://sisnetsul.example.test/central/integracao/templates?token=ocultar-url',
          statusHttpExterno: 200,
          tempoMs: 83,
          corpoEnviado: { canal: '550000000000', headers: { Authorization: 'ocultar-cabecalho' } },
          trechoResposta: '{"status": "APPROVED", "x-api-key": "ocultar-resposta"}',
          tipo: 'ContratoJson',
          tipoExcecao: 'RespostaIntegracaoException',
          caminhoJson: '$.templates[0].corpo.texto',
        }],
      },
    },
  });
  const erro = detalharErroRequisicao(falha, 'Falha.', '/api/whatsapp/sisnetsul/sincronizar', 'POST');
  assert.equal(erro.status, 422);
  assert.equal(erro.traceId, 'TRACE:0001');
  assert.match(erro.detalhesIntegracao ?? '', /\n {2}"tempoMs": 83/);
  assert.match(erro.detalhesIntegracao ?? '', /templates\[0\]\.corpo\.texto/);
  assert.doesNotMatch(erro.detalhesIntegracao ?? '', /ocultar|authorization|x-api-key|headers/i);
});

test('detecta a rota e o método do SMS e omite usuário da Comtele', () => {
  const falha = Object.assign(new AxiosError('Falha 502', 'ERR_BAD_RESPONSE'), {
    config: { url: '/api/sms/disparos?segredo=ficticio', method: 'post' },
    response: {
      status: 502,
      data: {
        traceId: 'TRACE-SMS',
        detalhes: [{
          integracao: 'Comtele',
          operacao: 'Enviar lote de SMS',
          corpoEnviado: { sender: '[omitido]', usuario: 'nome-ficticio' },
          trechoResposta: '{"status": 403, "username": "nome-ficticio", "password": "valor-ficticio"}',
        }],
      },
    },
  });
  const erro = detalharErroRequisicao(falha, 'Falha no envio.');
  assert.equal(erro.metodo, 'POST');
  assert.equal(erro.endpoint, '/api/sms/disparos');
  assert.equal(erro.status, 502);
  assert.match(erro.detalhesIntegracao ?? '', /Comtele|403/);
  assert.doesNotMatch(JSON.stringify(erro), /nome-ficticio|valor-ficticio|segredo|username|usuario/i);
});
