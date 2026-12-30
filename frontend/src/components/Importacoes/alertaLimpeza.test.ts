import assert from 'node:assert/strict';
import { test } from 'node:test';
import { confirmacaoImportacao, textosLimpeza } from './alertaLimpeza.ts';

const alertaLimpeza = { negocios: 3605, valorTotal: 712345.67, valorEmAberto: 654321.09 };
const analise = { revisao: 'r1', alertaLimpeza };

test('o alerta e o checkbox identificam o mês, a quantidade e os valores em reais', () => {
  const textos = textosLimpeza('12/2026', alertaLimpeza, false);
  assert.equal(textos.titulo, 'Serão EXCLUÍDOS 3.605 negócios da cobrança 12/2026, com valor total de R$\u00a0712.345,67 (R$\u00a0654.321,09 em aberto).');
  assert.equal(textos.aviso, 'A planilha substituirá os vínculos importados do mês. Os cadastros manuais serão preservados.');
  assert.equal(textos.orientacao, 'Para mexer só nos clientes da planilha, use a opção Substituir.');
  assert.equal(textos.checkbox, 'Entendi que os negócios acima serão excluídos da cobrança 12/2026.');
  assert.match(textosLimpeza('12/2026', alertaLimpeza, true).aviso, /Os demais estipulantes manterão seus vínculos/);
});

test('o botão exige o checkbox da prévia atual, inclusive quando o mês está vazio', () => {
  assert.equal(confirmacaoImportacao('limpar', analise, undefined, undefined).bloqueada, true);
  assert.equal(confirmacaoImportacao('limpar', analise, 'r0', undefined).bloqueada, true);
  assert.equal(confirmacaoImportacao('limpar', { revisao: 'r1' }, 'r1', undefined).bloqueada, true);
  assert.deepEqual(confirmacaoImportacao('limpar', analise, 'r1', undefined), { bloqueada: false, limpezaAceita: 'r1' });
  const vazia = { revisao: 'r2', alertaLimpeza: { negocios: 0, valorTotal: 0, valorEmAberto: 0 } };
  assert.equal(confirmacaoImportacao('limpar', vazia, undefined, undefined).bloqueada, true);
});

test('a virada exige os dois aceites e os demais modos dispensam o da limpeza', () => {
  const virada = { ...analise, mesAFechar: '2026-12' };
  assert.equal(confirmacaoImportacao('limpar', virada, 'r1', undefined).bloqueada, true);
  assert.equal(confirmacaoImportacao('limpar', virada, undefined, '2026-12').bloqueada, true);
  assert.equal(confirmacaoImportacao('limpar', virada, 'r1', '2026-12').bloqueada, false);
  assert.equal(confirmacaoImportacao('substituir', virada, undefined, '2026-12').bloqueada, false);
  assert.equal(confirmacaoImportacao('adicionar', virada, undefined, undefined).bloqueada, true);
  assert.equal(confirmacaoImportacao('pendencias', { revisao: 'r1' }, undefined, undefined).bloqueada, false);
});
