import assert from 'node:assert/strict';
import test from 'node:test';
import type { NegocioDto } from '../../services/negociosService';
import type { WhatsAppPreviewDto } from '../../services/whatsappService';
import { resumirClientesSelecionados } from '../WhatsApp/clientesSelecionadosWhatsApp.ts';
import { agruparNegociosDisparo, formatarCompetenciasDisparo, negociosDisponiveisParaDisparo, resolverMesCobrancaDisparo } from './gruposDisparo.ts';

const negocio = (publicId: string, dados: Partial<NegocioDto> = {}): NegocioDto => ({
  publicId, clientePublicId: 'cliente-a', nomeCliente: 'Cliente Exemplo', telefonePrincipal: '(55) 90000-0001',
  valor: 100, competenciaMes: 11, competenciaAno: 2026, mesesCobranca: ['2026-12'],
  dataFimCobranca: null, etapaCodigo: 'nova_posicao', atividadesCount: 0, ...dados,
});

test('agrupa por cliente e telefone normalizado, preservando todas as parcelas e referências', () => {
  const grupos = agruparNegociosDisparo([
    negocio('a', { referencia: 'X' }),
    negocio('b', { telefonePrincipal: '+55 (55) 90000-0001', referencia: 'Y' }),
    negocio('c', { telefonePrincipal: '55900000001', competenciaMes: 10 }),
    negocio('d', { clientePublicId: 'cliente-b' }),
    negocio('e', { telefonePrincipal: '(55) 90000-0002' }),
  ]);
  assert.deepEqual(grupos.map(grupo => grupo.negocios.map(item => item.publicId)), [['a', 'b', 'c'], ['d'], ['e']]);
  assert.equal(formatarCompetenciasDisparo(grupos[0].negocios), '10 e 11/2026');
});

test('não mistura clientes sem telefone ou com número inválido', () => {
  const grupos = agruparNegociosDisparo([
    negocio('a', { telefonePrincipal: undefined }),
    negocio('b', { telefonePrincipal: '1234' }),
    negocio('c', { telefonePrincipal: undefined, clientePublicId: 'cliente-b' }),
    negocio('d', { telefonePrincipal: '1234', clientePublicId: 'cliente-c' }),
  ]);
  assert.deepEqual(grupos.map(grupo => grupo.negocios.map(item => item.publicId)), [['a', 'b'], ['c'], ['d']]);
});

test('formata competências únicas em ordem cronológica, inclusive entre anos', () => {
  assert.equal(formatarCompetenciasDisparo([
    negocio('a', { competenciaMes: 1 }),
    negocio('b', { competenciaMes: 12, competenciaAno: 2025 }),
    negocio('c', { competenciaMes: 1 }),
  ]), '12/2025 e 01/2026');
  assert.equal(formatarCompetenciasDisparo([negocio('d')]), '11/2026');
});

test('mantém o mês escolhido ou usa o último mês importado como padrão', () => {
  const catalogo = { meses: ['2026-12', '2026-11'], maisRecente: '2026-12' };
  assert.equal(resolverMesCobrancaDisparo(catalogo), '2026-12');
  assert.equal(resolverMesCobrancaDisparo(catalogo, '2026-11'), '2026-11');
  assert.equal(resolverMesCobrancaDisparo(catalogo, '2025-01'), '2026-12');
  assert.equal(resolverMesCobrancaDisparo(catalogo, ''), '');
  assert.equal(resolverMesCobrancaDisparo({ meses: [], maisRecente: null }), '');
});

test('resume a revisão em uma linha por grupo e preserva os motivos reais de exclusão', () => {
  const grupos = agruparNegociosDisparo([
    negocio('a'), negocio('b'),
    negocio('c', { clientePublicId: 'cliente-b' }),
    negocio('d', { clientePublicId: 'cliente-c', telefonePrincipal: undefined }),
    negocio('e', { clientePublicId: 'cliente-c', telefonePrincipal: undefined }),
  ]);
  const duplicado = 'Telefone repetido na mesma campanha; será enviado apenas uma vez.';
  const preview = {
    destinatarios: [{
      negocioPublicId: 'a', nome: 'Cliente Exemplo', numero: '5555900000001',
      mensagem: 'Mensagem fictícia', parcela: '11/2026', seguro: 'Exemplo', variaveis: {},
    }],
    itensExcluidos: [
      { negocioPublicId: 'b', nome: 'Cliente Exemplo', motivo: duplicado },
      { negocioPublicId: 'c', nome: 'Cliente Exemplo', motivo: duplicado },
      { negocioPublicId: 'd', nome: 'Cliente Exemplo', motivo: 'Telefone ausente ou inválido.' },
      { negocioPublicId: 'e', nome: 'Cliente Exemplo', motivo: 'Telefone ausente ou inválido.' },
    ],
  } satisfies Pick<WhatsAppPreviewDto, 'destinatarios' | 'itensExcluidos'>;
  assert.deepEqual(resumirClientesSelecionados(grupos, preview).map(({ apto, motivos }) => [apto, motivos]), [
    [true, []], [false, ['Telefone compartilhado com outro cliente.']], [false, ['Telefone ausente ou inválido.']],
  ]);
});

test('a seleção de disparo ignora ocultos antes de agrupar inclusive com telefone compartilhado', () => {
  const visivel = negocio('visivel');
  const oculto = negocio('oculto', { oculto: true, origem: 'Origem oculta', nomeOperador: 'Operador oculto' });
  const dados = [oculto, visivel];
  assert.deepEqual(negociosDisponiveisParaDisparo(dados), [visivel]);
  const grupo = agruparNegociosDisparo(negociosDisponiveisParaDisparo(dados));
  assert.deepEqual(grupo.flatMap(item => item.negocios.map(n => n.publicId)), ['visivel']);
  assert.deepEqual(negociosDisponiveisParaDisparo([{ ...oculto, oculto: false }]).map(n => n.publicId), ['oculto']);
});

test('o seletor de disparo só aceita meses do catálogo ou Todos', () => {
  const catalogo = { meses: ['2026-12', '2026-11'], maisRecente: '2026-12' };
  assert.equal(resolverMesCobrancaDisparo(catalogo, 'Ocultos'), '2026-12');
  assert.equal(resolverMesCobrancaDisparo(catalogo, ''), '');
  assert.equal(resolverMesCobrancaDisparo(catalogo, '2026-11'), '2026-11');
});
