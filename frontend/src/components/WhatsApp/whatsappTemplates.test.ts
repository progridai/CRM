/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { WhatsAppPreviewDestinatarioDto, WhatsAppTemplateDto } from '../../services/whatsappService.ts';
import { filtrarMensagens, filtrarTemplates, formatarAvisoPreviewEmMassa, limiteVariavel, motivoBloqueioTemplate, obterSobrescritas, renderizarMensagem, rotuloVariavel } from './whatsappTemplates.ts';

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

test('busca mensagens por nome, telefone formatado ou texto sem acentos', () => {
  const destinatarios: WhatsAppPreviewDestinatarioDto[] = [
    { negocioPublicId: 'a', nome: 'Lía', numero: '5551990000001', mensagem: 'Parcela 10/2026', parcela: '', seguro: '', variaveis: {} },
    { negocioPublicId: 'b', nome: 'Caio', numero: '5554990000002', mensagem: 'Sua competência é 11/2026', parcela: '', seguro: '', variaveis: {} },
  ];
  assert.deepEqual(filtrarMensagens(destinatarios, ' LIA '), [destinatarios[0]]);
  assert.deepEqual(filtrarMensagens(destinatarios, '+55 (54) 99000-0002'), [destinatarios[1]]);
  assert.deepEqual(filtrarMensagens(destinatarios, 'competencia'), [destinatarios[1]]);
  assert.deepEqual(filtrarMensagens(destinatarios, ''), destinatarios);
  assert.deepEqual(filtrarMensagens(destinatarios, 'inexistente'), []);
});

test('mapeia rótulos e limites de campos padrão e livres', () => {
  assert.equal(rotuloVariavel(template.variaveis[0]), 'Parcela / competência');
  assert.equal(limiteVariavel(template.variaveis[0]), 60);
  assert.equal(rotuloVariavel({ chave: 'valor_parcela', componente: 'body', exemplo: null, campoPadrao: null }), 'Valor parcela');
});

test('aviso da prévia usa a quantidade de aptos e os rótulos do modelo', () => {
  const variaveis: WhatsAppTemplateDto['variaveis'] = [
    ...template.variaveis,
    { chave: '3', componente: 'body', exemplo: null, campoPadrao: 'nome_operador' },
  ];
  assert.equal(formatarAvisoPreviewEmMassa(3, variaveis),
    'Esta prévia é só um exemplo com os dados de um cliente. Cada um dos 3 clientes selecionados vai receber a mensagem com os próprios dados (Parcela / competência, Nome do operador). Use Anterior e Próximo para conferir.');
});

test('aviso da prévia para modelo sem variáveis dispensa a lista de rótulos', () => {
  assert.equal(formatarAvisoPreviewEmMassa(2, []),
    'Esta prévia é só um exemplo da mensagem. Cada um dos 2 clientes selecionados vai receber a mensagem deste modelo. Use Anterior e Próximo para conferir.');
});

test('só sobrescreve valores preenchidos e diferentes do padrão quando há um destinatário apto', () => {
  const edicoes = { '1': 'Ana', '2': '\u0085 01/2027 ', '3': '\t' };
  const padrao = { '1': 'Ana', '2': '12/2026' };
  assert.deepEqual(obterSobrescritas(edicoes, padrao, 1), { '2': '01/2027' });
  assert.deepEqual(obterSobrescritas(edicoes, padrao, 2), {});
  assert.deepEqual(obterSobrescritas(edicoes, padrao, 0), {});
});

test('bloqueia modelos com preenchimento manual apenas para mais de um destinatário apto', () => {
  const manual: WhatsAppTemplateDto = {
    ...template,
    variaveis: [...template.variaveis, { chave: '3', componente: 'body', exemplo: null, campoPadrao: null }],
  };
  assert.equal(motivoBloqueioTemplate(template, 2), undefined);
  assert.equal(motivoBloqueioTemplate(manual, 1), undefined);
  assert.match(motivoBloqueioTemplate(manual, 2) ?? '', /sem preenchimento automático/);
});

test('renderiza parâmetros posicionais, nomeados e legado sem reinterpretar valores', () => {
  assert.equal(renderizarMensagem('{{ NoMe }}\n\n{{2}}', { '1': 'Ana {{2}}', '2': '12/2026' }, true),
    'Ana {{2}}\n\n12/2026');
  assert.equal(renderizarMensagem('{{nome_cliente}} | {{ valor_parcela }} | {{constructor}}',
    { nome_cliente: 'Ana', valor_parcela: '' }), 'Ana | {{ valor_parcela }} | {{constructor}}');
});
