/// <reference types="node" />
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { avisarEnvioWhatsAppAceito, observarAlertasSisnetsul } from './atualizacaoAlertasSisnetsul.ts';

class NavegadorDeTeste extends EventTarget {
  private proximoId = 0;
  private consultas = new Map<number, () => void>();

  setInterval(atualizar: () => void, atraso?: number) {
    assert.equal(atraso, 30_000);
    const id = ++this.proximoId;
    this.consultas.set(id, atualizar);
    return id;
  }

  clearInterval(id?: number) {
    if (id !== undefined) this.consultas.delete(id);
  }

  consultar() {
    for (const atualizar of this.consultas.values()) atualizar();
  }
}

test('envio aceito atualiza os dois sinos; rejeição ou resultado incerto mantém o alerta', () => {
  const navegador = new NavegadorDeTeste();
  let pendentes = ['cliente-1'];
  let cabecalho: string[] = [];
  let kanban: string[] = [];
  const pararCabecalho = observarAlertasSisnetsul(() => { cabecalho = pendentes; }, navegador);
  const pararKanban = observarAlertasSisnetsul(() => { kanban = pendentes; }, navegador);

  pendentes = [];
  avisarEnvioWhatsAppAceito('rejeitado', navegador);
  avisarEnvioWhatsAppAceito('resultado_incerto', navegador);
  assert.deepEqual([cabecalho, kanban], [['cliente-1'], ['cliente-1']]);
  avisarEnvioWhatsAppAceito('aceito_fornecedor', navegador);
  assert.deepEqual([cabecalho, kanban], [[], []]);
  pararCabecalho();
  pararKanban();
});

test('polling dos dois sinos reflete a saída pelo webhook e volta a mostrar a resposta seguinte', () => {
  const navegador = new NavegadorDeTeste();
  let pendentes = ['resposta-1'];
  let cabecalho: string[] = [];
  let kanban: string[] = [];
  const pararCabecalho = observarAlertasSisnetsul(() => { cabecalho = pendentes; }, navegador);
  const pararKanban = observarAlertasSisnetsul(() => { kanban = pendentes; }, navegador);

  pendentes = [];
  navegador.consultar();
  assert.deepEqual([cabecalho, kanban], [[], []]);
  pendentes = ['resposta-2'];
  navegador.consultar();
  assert.deepEqual([cabecalho, kanban], [['resposta-2'], ['resposta-2']]);
  pararCabecalho();
  pararKanban();
});
