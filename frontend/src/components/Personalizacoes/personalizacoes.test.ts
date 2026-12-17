import assert from 'node:assert/strict';
import { mkdtemp, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import test from 'node:test';
import { fileURLToPath } from 'node:url';
import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { createServer } from 'vite';
import { tiposParaRegistro, type AtividadeTipo } from '../Negocios/tiposAtividade.ts';

function tipo(codigo: string, nome: string, dados: Partial<AtividadeTipo> = {}): AtividadeTipo {
  return { publicId: codigo, codigo, nome, ativo: true, ordem: 100, sistema: false, protegido: false, cor: 'verde', icone: 'email', ...dados };
}

test('tela, menu administrativo e campos de tipos usam os controles esperados', async t => {
  const cacheDir = await mkdtemp(join(tmpdir(), 'crm-personalizacoes-'));
  t.after(() => rm(cacheDir, { recursive: true }));
  const server = await createServer({
    root: fileURLToPath(new URL('../../..', import.meta.url)),
    configFile: false,
    envDir: false,
    cacheDir,
    server: { ws: false, watch: null },
    optimizeDeps: { noDiscovery: true, include: [] },
    plugins: [{
      name: 'perfil-de-teste',
      enforce: 'pre',
      resolveId: id => /\/AuthProvider$/.test(id) || id === 'virtual:perfil-de-teste' ? '\0perfil-de-teste' : undefined,
      load: id => id === '\0perfil-de-teste'
        ? 'let admin = false; export const definirAdmin = valor => admin = valor; export const useAuth = () => ({ user: { isAdmin: admin } });'
        : undefined,
    }],
  });

  try {
    const { SeletorTipoAtividade, FiltroTipoAtividade } = await server.ssrLoadModule('/src/components/Negocios/TipoAtividadeCampos.tsx');
    const { TiposAtividadeAdmin } = await server.ssrLoadModule('/src/components/Personalizacoes/TiposAtividadeAdmin.tsx');
    const { PersonalizacoesPage } = await server.ssrLoadModule('/src/pages/Personalizacoes.tsx');
    const { Sidebar } = await server.ssrLoadModule('/src/components/Sidebar.tsx');
    const { AdminRoute } = await server.ssrLoadModule('/src/auth/AdminRoute.tsx');
    const { definirAdmin } = await server.ssrLoadModule('virtual:perfil-de-teste');

    const sistema = tipo('sistema', 'Sistema', { sistema: true, protegido: true });
    const email = tipo('email', 'E-mail', { protegido: true });
    const sms = tipo('sms', 'SMS');
    const visita = tipo('visita', 'Visita externa', { ativo: false });
    const tipos = [sistema, email, sms, visita];

    const seletor = renderToStaticMarkup(createElement(SeletorTipoAtividade, {
      tipos: tiposParaRegistro(tipos), valor: 'sms', onChange() {},
    }));
    assert.match(seletor, /<option value="sms" selected="">SMS<\/option>/);
    assert.match(seletor, /<option value="email">E-mail<\/option>/);
    assert.doesNotMatch(seletor, /Sistema|Visita externa/);

    const filtro = renderToStaticMarkup(createElement(FiltroTipoAtividade, {
      tipos: [email, sms], atividades: [{ tipo: 'visita', tipoNome: 'Visita externa' }], valor: 'visita', onChange() {},
    }));
    assert.match(filtro, /selected="">Visita externa<\/option>/);

    const catalogo = renderToStaticMarkup(createElement(TiposAtividadeAdmin, { tipos, onAlterar() {}, onExcluir() {} }));
    assert.match(catalogo, /Sistema · Protegido/);
    assert.match(catalogo, /aria-label="Ativar Visita externa"/);
    assert.match(catalogo, /aria-label="Excluir Visita externa"/);
    assert.doesNotMatch(catalogo, /aria-label="(?:Excluir E-mail|Desativar Sistema)"/);

    const renderizarRotaProtegida = () => renderToStaticMarkup(createElement(MemoryRouter, { initialEntries: ['/personalizacoes'] },
      createElement(Sidebar), createElement(Routes, null,
        createElement(Route, { element: createElement(AdminRoute) },
          createElement(Route, { path: '/personalizacoes', element: createElement(PersonalizacoesPage) })))));
    assert.doesNotMatch(renderizarRotaProtegida(), /Personalizações/);
    definirAdmin(true);
    const pagina = renderizarRotaProtegida();
    assert.match(pagina, /nav-integracoes[\s\S]*nav-personalizacoes/);
    assert.match(pagina, /role="tab"[\s\S]*Tipos de atividade/);
    assert.match(pagina, /role="tab"[\s\S]*Atividades rápidas/);
  } finally {
    await server.close();
  }
});
