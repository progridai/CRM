/// <reference types="node" />
import assert from 'node:assert/strict';
import { test } from 'node:test';
import type { SisnetsulAlerta } from '../../services/sisnetsulAlertasService';
import { agruparAlertasPorNegocio, dataRespostaSisnetsul, detalhesRespostaSisnetsul, linkConversaSisnetsul, linkNegocioDoAlerta } from './alertasSisnetsul.ts';

const alerta: SisnetsulAlerta = {
  id: 'alerta-1',
  negocioId: 'negocio-1',
  nomeCliente: 'Cliente fictício',
  ocorridoEm: '2026-12-17T17:40:26.017Z',
  numero: '5551984740807',
  canal: '551140002908',
  agente: 'Agente Teste',
  fila: 'Cobrança',
  disparoEm: '2026-12-17T17:00:00Z',
};

test('a notificação abre a ficha do negócio e mostra a data de São Paulo', () => {
  assert.equal(linkNegocioDoAlerta(alerta), '/negocios?negocio=negocio-1');
  assert.equal(dataRespostaSisnetsul(alerta.ocorridoEm), '17/12/2026 14:40');
});

test('o alerta do cartão usa número, canal e data do evento', () => {
  assert.equal(linkConversaSisnetsul(alerta), 'https://whats.sisnetsul.com.br:4299/chat/5551984740807/551140002908');
  assert.match(detalhesRespostaSisnetsul(alerta), /17\/12\/2026 14:40\nAgente: Agente Teste\nFila: Cobrança\nresposta ao disparo de 17\/12 14:00/);
  assert.doesNotMatch(detalhesRespostaSisnetsul({ ...alerta, disparoEm: null }), /resposta ao disparo/);
});

test('o alerta mais recente é a referência do cartão', () => {
  const antigo = { ...alerta, id: 'antigo', ocorridoEm: '2026-12-16T17:40:26Z' };
  const outro = { ...alerta, id: 'outro', negocioId: 'negocio-2' };
  assert.deepEqual([...agruparAlertasPorNegocio([antigo, alerta, outro]).values()], [alerta, outro]);
});
