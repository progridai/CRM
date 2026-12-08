/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { WhatsAppTemplateDto, WhatsAppVariavelDeParaDto } from '../../services/whatsappService.ts';
import { escolhaInicial, motivoSalvarMapeamento, trechosDePara } from './whatsappDePara.ts';
import { camposEsvaziados, motivoBloqueioTemplate, trechosPrevia } from './whatsappTemplates.ts';

const campo: WhatsAppVariavelDeParaDto = {
  chave: '2', componentes: ['body'], exemplo: 'Dica', sugestao: 'todas_competencias', configuracao: null,
};

test('sugestão é uma escolha inicial, e confirmação prevalece sobre ela', () => {
  assert.equal(escolhaInicial(campo)?.fonte, 'todas_competencias');
  assert.equal(escolhaInicial({ ...campo, sugestao: null }), undefined);
  assert.equal(escolhaInicial({ ...campo, configuracao: {
    fonte: 'manual', textoFixo: null, confirmadoPor: 1, confirmadoEm: '2026-12-08',
  } })?.fonte, 'manual');
});

test('texto fixo precisa ser preenchido e exemplos não entram no pedido', () => {
  assert.equal(escolhaInicial(campo)?.textoFixo, undefined);
  assert.match(motivoSalvarMapeamento([{ chave: '2', fonte: 'texto_fixo', textoFixo: ' ' }]) ?? '', /texto fixo/);
  assert.equal(motivoSalvarMapeamento([{ chave: '2', fonte: 'manual' }]), undefined);
});

test('prévia do cadastro identifica cada marcador e conserva o texto original', () => {
  const texto = 'Olá, {{1}}. Segue o aviso de {{ 2 }}.';
  const trechos = trechosDePara(texto);
  assert.deepEqual(trechos.filter(trecho => trecho.marcador).map(trecho => trecho.texto), ['{{1}}', '{{ 2 }}']);
  assert.equal(trechos.map(trecho => trecho.texto).join(''), texto);
});

test('modelo com sugestão não confirmada bloqueia massa, inclusive com um apto', () => {
  const modelo = { bloqueioMassa: 'Confirme as variáveis deste modelo.', variaveis: [] } as unknown as WhatsAppTemplateDto;
  assert.equal(motivoBloqueioTemplate(modelo, 1, 'massa'), modelo.bloqueioMassa);
  assert.equal(motivoBloqueioTemplate(modelo, 1, 'individual'), undefined);
});

test('apagar uma sugestão deixa a prévia pendente só quando o campo é editável', () => {
  const edicoes = { '2': '  ', '3': 'Texto' };
  assert.deepEqual(camposEsvaziados(edicoes, true), { '2': '  ' });
  assert.deepEqual(camposEsvaziados(edicoes, false), {});
  assert.deepEqual(trechosPrevia('Parcela {{2}}.', { '2': '10/2026', ...camposEsvaziados(edicoes, true) }),
    ['Parcela ', null, '.']);
});
