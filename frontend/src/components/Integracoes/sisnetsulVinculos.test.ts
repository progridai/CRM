import assert from 'node:assert/strict';
import { test } from 'node:test';
import { filasDoAgente, resolverFilaPadrao } from './sisnetsulVinculos.ts';

const filaPadrao = { id: 1, nome: 'Central Exemplo', canais: [], padrao: true };
const filaAgente = { id: 2, nome: 'Equipe Exemplo', canais: [], padrao: false };
const filas = [filaPadrao, filaAgente];

test('limita a fila personalizada às filas ativas do agente', () => {
  assert.deepEqual(filasDoAgente(filas, { id: 1, nome: 'Agente Exemplo', filas: ['Equipe Exemplo', 'Fila indisponível'] }), [filaAgente]);
  assert.deepEqual(filasDoAgente(filas), []);
});

test('exibe a fila padrão da configuração, inclusive a legada quando tem um nome único', () => {
  assert.equal(resolverFilaPadrao(filas, 1), filaPadrao);
  assert.equal(resolverFilaPadrao(filas, null, filaAgente.nome), filaAgente);
  assert.equal(resolverFilaPadrao(filas, 99, filaAgente.nome), undefined);
  assert.equal(resolverFilaPadrao([filaAgente, { ...filaAgente, id: 3 }], null, filaAgente.nome), undefined);
  assert.equal(resolverFilaPadrao(filas), undefined);
});
