/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { WhatsAppTemplateDto } from '../../services/whatsappService.ts';
import { filtrarTemplates, limiteVariavel, obterSobrescritas, renderizarMensagem, rotuloVariavel } from './whatsappTemplates.ts';

const template: WhatsAppTemplateDto = {
  publicId: 'modelo-1', nome: 'aviso_parcela', canal: '551100000000', idioma: 'pt_BR',
  categoria: 'UTILITY', parameterFormat: 'POSITIONAL', cabecalho: 'Atenção ao prazo',
  corpo: 'Olá, {{1}}. Sua competência vence em {{2}}.', rodape: 'Central de atendimento',
  variaveis: [{ chave: '2', componente: 'body', exemplo: '12/2026', campoPadrao: 'parcela' }], padrao: true,
};

test('filtra por nome e por conteúdo sem distinguir acentos ou caixa', () => {
  assert.deepEqual(filtrarTemplates([template], ' AVISO atenção competência '), [template]);
  assert.deepEqual(filtrarTemplates([template], 'central'), [template]);
  assert.deepEqual(filtrarTemplates([template], 'outro assunto'), []);
});

test('mapeia rótulos e limites de campos padrão e livres', () => {
  assert.equal(rotuloVariavel(template.variaveis[0]), 'Parcela / competência');
  assert.equal(limiteVariavel(template.variaveis[0]), 7);
  assert.equal(rotuloVariavel({ chave: 'valor_parcela', componente: 'body', exemplo: null, campoPadrao: null }), 'Valor parcela');
});

test('sobrescreve somente valores preenchidos e mantém padrão de massa por destinatário', () => {
  const edicoes = { '1': 'Ana', '2': '\u0085 01/2027 ', '3': '\t' };
  const padrao = { '1': 'Ana', '2': '12/2026' };
  assert.deepEqual(obterSobrescritas(edicoes, padrao, true), { '2': '01/2027' });
  assert.deepEqual(obterSobrescritas(edicoes, padrao, false), { '1': 'Ana', '2': '01/2027' });
});

test('renderiza parâmetros posicionais, nomeados e legado sem reinterpretar valores', () => {
  assert.equal(renderizarMensagem('{{ NoMe }}\n\n{{2}}', { '1': 'Ana {{2}}', '2': '12/2026' }, true),
    'Ana {{2}}\n\n12/2026');
  assert.equal(renderizarMensagem('{{nome_cliente}} | {{ valor_parcela }} | {{constructor}}',
    { nome_cliente: 'Ana', valor_parcela: '' }), 'Ana | {{ valor_parcela }} | {{constructor}}');
});
