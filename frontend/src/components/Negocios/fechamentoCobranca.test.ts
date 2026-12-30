import assert from 'node:assert/strict';
import { test } from 'node:test';
import { avisoFechamentoCobranca, mesFechamentoAceito, rotuloMesCobranca } from './fechamentoCobranca.ts';

test('exibe o dia do fechamento em São Paulo e sinaliza meses legados sem registro', () => {
  const fechamentos = [{ mes: '2026-12', fechadoEm: '2026-12-30T01:30:00Z', fechadoPor: 'Fulano' }];
  assert.equal(rotuloMesCobranca('2026-12', fechamentos, '2027-01'), '12/2026 · Fechado para importação em 29/12 por Fulano');
  assert.equal(rotuloMesCobranca('2026-11', fechamentos, '2027-01'), '11/2026 · Fechado para importação (sem registro)');
  assert.equal(rotuloMesCobranca('2027-01', fechamentos, '2027-01'), '01/2027');
});

test('o aceite vale somente para o mês e a revisão apresentados no aviso', () => {
  assert.match(avisoFechamentoCobranca('2027-01', '2026-12'), /registrando atividades, movendo negócios entre etapas, dando baixa, editando a observação e trocando o responsável/);
  assert.match(avisoFechamentoCobranca('2027-01', '2026-12'), /Ao importar o mês 01\/2027, o mês 12\/2026 será fechado para importação/);
  assert.equal(mesFechamentoAceito('2026-12', 'revisao'), undefined);
  assert.equal(mesFechamentoAceito('2026-12', 'nova-revisao', 'revisao'), undefined);
  assert.equal(mesFechamentoAceito('2026-12', 'revisao', 'revisao'), '2026-12');
  assert.equal(mesFechamentoAceito(null, 'revisao', 'revisao'), undefined);
});
