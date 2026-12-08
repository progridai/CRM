/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { WhatsAppTemplateDto } from '../../services/whatsappService.ts';
import { filtrarTemplates, limiteVariavel, motivoBloqueioTemplate, obterSobrescritas, renderizarMensagem, rotuloVariavel, trechosPrevia } from './whatsappTemplates.ts';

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
  assert.equal(limiteVariavel(template.variaveis[0]), 60);
  assert.equal(rotuloVariavel({ chave: 'valor_parcela', componente: 'body', exemplo: null, campoPadrao: null }), 'Valor parcela');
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

test('prévia destaca só os marcadores sem valor, sem reler o texto digitado', () => {
  const modelo = 'Olá, {{Nome}}. Referência {{codigo}}. Seguro {{seguro}}.';
  const valores = { '1': 'Ana {{seguro}}', codigo: '   ', seguro: 'Postales' };
  assert.deepEqual(trechosPrevia(modelo, valores, true),
    ['Olá, ', 'Ana {{seguro}}', '. Referência ', null, '. Seguro ', 'Postales', '.']);
  assert.equal(renderizarMensagem(modelo, valores, true),
    'Olá, Ana {{seguro}}. Referência {{codigo}}. Seguro Postales.');
});

test('prévia mantém o modelo sem variáveis como texto simples', () => {
  assert.deepEqual(trechosPrevia('Olá.', {}), ['Olá.']);
});

test('modelo confirmado com variáveis automáticas fica disponível em massa e sem aviso', () => {
  const confirmado: WhatsAppTemplateDto = {
    ...template,
    variaveis: [{ ...template.variaveis[0], fonte: 'todas_competencias', confirmada: true }],
    bloqueioMassa: null,
  };
  assert.equal(motivoBloqueioTemplate(confirmado, 0, 'massa'), undefined);
  assert.equal(motivoBloqueioTemplate(confirmado, 2, 'massa'), undefined);
});

test('modelos sugerido e incompleto recebem o aviso de confirmação e ficam indisponíveis em massa', () => {
  const sugerido: WhatsAppTemplateDto = {
    ...template,
    variaveis: [{ ...template.variaveis[0], fonte: 'todas_competencias', confirmada: false }],
    bloqueioMassa: 'Confirme as variáveis deste modelo antes de usar no envio em massa.',
  };
  const incompleto: WhatsAppTemplateDto = {
    ...template,
    variaveis: [
      { ...template.variaveis[0], fonte: 'todas_competencias', confirmada: true },
      { chave: '3', componente: 'body', exemplo: null, campoPadrao: null, fonte: 'manual', confirmada: false },
    ],
  };
  for (const modelo of [sugerido, incompleto]) {
    const aviso = 'Este modelo ainda não tem todas as variáveis confirmadas. Confirme-as antes de enviar em massa.';
    assert.equal(motivoBloqueioTemplate(modelo, 0, 'massa'), aviso);
    assert.equal(motivoBloqueioTemplate(modelo, 1, 'massa'), aviso);
    assert.equal(motivoBloqueioTemplate(modelo, 2, 'massa'), aviso);
    assert.equal(motivoBloqueioTemplate(modelo, 1, 'individual'), undefined);
  }
});

test('modelo confirmado com preenchimento manual mantém o motivo específico do bloqueio', () => {
  const manual: WhatsAppTemplateDto = {
    ...template,
    variaveis: [{ ...template.variaveis[0], fonte: 'manual', confirmada: true }],
    bloqueioMassa: 'Este modelo exige preenchimento manual e só pode ser usado no envio rápido.',
  };
  assert.equal(motivoBloqueioTemplate(manual, 2, 'massa'), manual.bloqueioMassa);
  assert.equal(motivoBloqueioTemplate(manual, 1, 'individual'), undefined);
});
