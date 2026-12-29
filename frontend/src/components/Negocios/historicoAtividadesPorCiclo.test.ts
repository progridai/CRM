import assert from 'node:assert/strict';
import { mkdtemp, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { createServer } from 'vite';

test('histórico compartilhado exibe as duas abas, ciclo, responsável e descrição sem truncar', async () => {
  const cacheDir = await mkdtemp(join(tmpdir(), 'crm-historico-ciclos-'));
  const server = await createServer({
    root: fileURLToPath(new URL('../../..', import.meta.url)),
    configFile: false, envDir: false, cacheDir,
    server: { ws: false, watch: null },
    optimizeDeps: { noDiscovery: true, include: [] },
  });

  try {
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
  } finally {
    await server.close();
    await rm(cacheDir, { recursive: true });
  }
});
