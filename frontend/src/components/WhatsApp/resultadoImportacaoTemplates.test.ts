/// <reference types="node" />

import assert from 'node:assert/strict';
import { test } from 'node:test';
import { formatarResultadoImportacaoTemplates } from './resultadoImportacaoTemplates.ts';

test('mostra os três contadores da importação', () => {
  assert.equal(formatarResultadoImportacaoTemplates({ inseridos: 40, atualizados: 0, ignorados: 84 }),
    '40 inseridos, 0 atualizados e 84 ignorados.');
});

test('acrescenta a mensagem do backend após os contadores', () => {
  const resultado = { inseridos: 0, atualizados: 0, ignorados: 84, mensagem: ' O CSV não contém modelos deste canal. ' };
  assert.equal(formatarResultadoImportacaoTemplates(resultado),
    '0 inseridos, 0 atualizados e 84 ignorados. O CSV não contém modelos deste canal.');
});

test('ignora mensagem vazia e formata milhares em português', () => {
  const resultado = { inseridos: 1240, atualizados: 0, ignorados: 0, mensagem: ' ' };
  assert.equal(formatarResultadoImportacaoTemplates(resultado), '1.240 inseridos, 0 atualizados e 0 ignorados.');
});
