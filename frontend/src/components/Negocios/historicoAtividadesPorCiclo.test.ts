import assert from 'node:assert/strict';
import { mkdtemp, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { createServer } from 'vite';

async function comServidorVite(executar: (server: Awaited<ReturnType<typeof createServer>>) => Promise<void>) {
  const cacheDir = await mkdtemp(join(tmpdir(), 'crm-historico-ciclos-'));
  const server = await createServer({
    root: fileURLToPath(new URL('../../..', import.meta.url)),
    configFile: false, envDir: false, cacheDir,
    server: { ws: false, watch: null },
    optimizeDeps: { noDiscovery: true, include: [] },
  });

  try {
    await executar(server);
  } finally {
    await server.close();
    await rm(cacheDir, { recursive: true });
  }
}

test('o combo da ficha mostra apenas o mês, com ou sem registro de fechamento', () =>
  comServidorVite(async server => {
    const { NegociosDoCliente } = await server.ssrLoadModule('/src/components/Negocios/NegociosDoCliente.tsx');
    const combo = renderToStaticMarkup(createElement(NegociosDoCliente, {
      meses: ['2026-12', '2026-11'], mes: '2026-12', onMesChange: () => {}, negocios: [],
      etapasPorCodigo: new Map(), quantidadeEmAberto: 0, totalEmAberto: 0,
      fechamentos: [{ mes: '2026-12', fechadoPor: 'Fulano', fechadoEm: '2026-12-30T01:30:00Z' }],
      mesMaisRecente: '2027-01',
    }));
    assert.match(combo, /<option [^>]*>12\/2026<\/option>/);
    assert.match(combo, /<option [^>]*>11\/2026<\/option>/);
    assert.doesNotMatch(combo, /Fechado|Fulano/);

  }));

test('histórico compartilhado exibe as duas abas, ciclo, responsável e descrição sem truncar', () =>
  comServidorVite(async server => {
    const { AbasAtividadesCiclo, ListaAtividadesAnteriores } = await server.ssrLoadModule(
      '/src/components/Negocios/HistoricoAtividadesPorCiclo.tsx',
    );
    const aba = (aba: string) => renderToStaticMarkup(createElement(AbasAtividadesCiclo, { aba, onChange: () => {} }));
    assert.match(aba('atual'), /aria-pressed="true"[^>]*>Este mês/);
    assert.match(aba('anteriores'), /aria-pressed="true"[^>]*>Meses anteriores/);

    const html = renderToStaticMarkup(createElement(ListaAtividadesAnteriores, { atividades: [
      { id: '1', mesCobranca: '2026-11', titulo: 'Contato anterior', descricao: 'Primeira linha\nDescrição completa.',
        ocorridoEm: '2026-12-01T18:00:00Z', nomeUsuario: 'Operador Teste', responsavel: 'Responsável Teste' },
    ] }));
    assert.match(html, /nov\/2026/i);
    assert.match(html, /Responsável: Responsável Teste/);
    assert.match(html, /Primeira linha\nDescrição completa\./);
  }));
