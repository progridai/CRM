import assert from 'node:assert/strict';
import test from 'node:test';
import { apresentacaoAtividade, opcoesFiltroAtividade, resolverTipoSelecionado, tiposParaRegistro, type AtividadeTipo } from './tiposAtividade.ts';

function tipo(codigo: string, nome: string, dados: Partial<AtividadeTipo> = {}): AtividadeTipo {
  return { publicId: codigo, codigo, nome, icone: 'tarefa', cor: 'roxo', ativo: true, sistema: false, protegido: false, ordem: 100, ...dados };
}

test('formulários oferecem E-mail, SMS e tipos personalizados ativos, sem oferecer Sistema', () => {
  const email = tipo('email', 'E-mail');
  const sms = tipo('sms', 'SMS');
  const ativo = tipo('visita', 'Visita externa');
  const desativado = tipo('ligacao', 'Ligação', { ativo: false });
  const sistema = tipo('sistema', 'Sistema', { sistema: true, protegido: true });
  const opcoes = tiposParaRegistro([email, sms, ativo, desativado, sistema]);
  assert.deepEqual(opcoes, [email, sms, ativo]);
  assert.equal(resolverTipoSelecionado(opcoes, 'visita'), 'visita');
  assert.equal(resolverTipoSelecionado(opcoes, 'ligacao'), 'email');
  assert.equal(resolverTipoSelecionado([], 'sistema'), '');
});

test('histórico usa a aparência cadastrada e preserva a apresentação de tipos inativos', () => {
  const contato = tipo('ligacao', 'Contato por telefone', { cor: 'azul', icone: 'telefone' });
  const antiga = { tipo: 'visita', tipoNome: 'Visita externa', tipoIcone: 'calendario', tipoCor: 'turquesa' };
  assert.deepEqual(apresentacaoAtividade({ tipo: 'ligacao', tipoNome: 'Ligação' }, [contato]), {
    nome: 'Contato por telefone', icone: 'telefone', cor: 'azul',
  });
  assert.deepEqual(apresentacaoAtividade(antiga, []), { nome: 'Visita externa', icone: 'calendario', cor: 'turquesa' });
  assert.equal(apresentacaoAtividade({ tipo: 'email' }, []).nome, 'E-mail');
  assert.deepEqual(apresentacaoAtividade({ tipo: 'legado' }, []), { nome: 'legado', icone: 'anotacao', cor: 'cinza' });
});

test('filtro do histórico inclui tipos em uso mesmo quando inativos ou fora do catálogo', () => {
  const email = tipo('email', 'E-mail');
  const legado = { tipo: 'visita', tipoNome: 'Visita externa' };
  assert.deepEqual(opcoesFiltroAtividade([email], [legado, legado, { tipo: 'sistema' }]), [
    { codigo: 'email', nome: 'E-mail' },
    { codigo: 'visita', nome: 'Visita externa' },
    { codigo: 'sistema', nome: 'Sistema' },
  ]);
});
