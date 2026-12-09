import assert from 'node:assert/strict';
import test from 'node:test';
import type { AtividadeDto } from '../../services/negociosService';
import { agruparAtividades } from './agrupamentoAtividades.ts';

const atividade = (publicId: string, negocioPublicId: string, dados: Partial<AtividadeDto> = {}): AtividadeDto => ({
  publicId, negocioPublicId, usuarioId: '7', nomeUsuario: 'Pessoa Teste',
  tipo: 'anotacao', titulo: 'Quer cancelar', descricao: 'Mesmo texto.',
  ocorridoEm: '2026-12-07T18:37:11Z', ...dados,
});

test('agrupa atividades de vários negócios no mesmo minuto, mantendo a ordem do histórico', () => {
  const recente = atividade('a', 'dezembro', { ocorridoEm: '2026-12-07T15:37:58-03:00' });
  const outras = [atividade('b', 'novembro'), atividade('c', 'outubro')];
  assert.deepEqual(agruparAtividades([recente, ...outras]), [
    { atividade: recente, negocios: ['dezembro', 'novembro', 'outubro'] },
  ]);
});

test('separa diferenças de texto, usuário, canal, título ou minuto', () => {
  const variantes = [
    { descricao: 'Outro texto.' },
    { usuarioId: '8' },
    { tipo: 'whatsapp' },
    { titulo: 'Outro título' },
    { ocorridoEm: '2026-12-07T18:38:00Z' },
    { usuarioId: undefined },
  ];
  for (const variante of variantes) {
    assert.equal(agruparAtividades([atividade('a', '1'), atividade('b', '2', variante)]).length, 2);
  }
});

test('a lista agrupada preserva lançamentos do mesmo negócio e conta as linhas exibidas', () => {
  const atividades = [atividade('a', '1'), atividade('b', '1'), atividade('c', '2'), atividade('d', '2', { titulo: 'Outra ação' })];
  const linhas = agruparAtividades(atividades);
  assert.deepEqual(linhas.map(linha => linha.negocios), [['1', '2'], ['1'], ['2']]);
  assert.equal(linhas.length, 3);
  assert.equal(agruparAtividades(atividades.filter(item => item.negocioPublicId === '1')).length, 2);
});
