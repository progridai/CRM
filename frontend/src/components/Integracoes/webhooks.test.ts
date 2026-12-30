import assert from 'node:assert/strict';
import { mkdtemp, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import test from 'node:test';
import { fileURLToPath } from 'node:url';
import type { InternalAxiosRequestConfig } from 'axios';
import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { MemoryRouter } from 'react-router-dom';
import { createServer } from 'vite';

test('aba Webhooks, documentação e rotas administrativas', async t => {
  const cacheDir = await mkdtemp(join(tmpdir(), 'crm-webhooks-'));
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
      resolveId: id => /\/AuthProvider$/.test(id) || id === 'virtual:perfil-webhooks' ? '\0perfil-webhooks' : undefined,
      load: id => id === '\0perfil-webhooks'
        ? 'let admin = false; export const definirAdmin = valor => admin = valor; export const useAuth = () => ({ user: { isAdmin: admin } });'
        : undefined,
    }],
  });

  try {
    const { IntegracoesPage } = await server.ssrLoadModule('/src/pages/Integracoes.tsx');
    const { definirAdmin } = await server.ssrLoadModule('virtual:perfil-webhooks');
    const { WebhooksConfiguracao } = await server.ssrLoadModule('/src/components/Integracoes/WebhooksConfiguracao.tsx');
    const { copiarPromptWebhookClientes } = await server.ssrLoadModule('/src/components/Integracoes/promptWebhookClientes.ts');
    const { api, setTokenProvider } = await server.ssrLoadModule('/src/services/api.ts');
    const servico = await server.ssrLoadModule('/src/services/webhooksService.ts');

    await t.test('exibe a aba para administradores', () => {
      const pagina = () => renderToStaticMarkup(createElement(MemoryRouter, null, createElement(IntegracoesPage)));
      assert.doesNotMatch(pagina(), />Webhooks</);
      definirAdmin(true);
      assert.match(pagina(), />Webhooks</);
    });

    await t.test('exibe o endpoint da API e exemplos de cliente individual e lote', () => {
      const pagina = 'https://crm.exemplo.test/integracoes';
      api.defaults.baseURL = 'https://api.exemplo.test/gateway/';
      assert.equal(servico.enderecoWebhookClientes(pagina), 'https://api.exemplo.test/gateway/api/webhooks/clientes');
      const janela = Object.getOwnPropertyDescriptor(globalThis, 'window');
      Object.defineProperty(globalThis, 'window', { configurable: true, value: { location: { href: pagina } } });
      try {
        const html = renderToStaticMarkup(createElement(WebhooksConfiguracao));
        assert.match(html, /POST https:\/\/api\.exemplo\.test\/gateway\/api\/webhooks\/clientes/);
        assert.match(html, /X-Webhook-Token: &lt;seu-token&gt;/);
        assert.match(html, /Authorization: Bearer &lt;seu-token&gt;/);
        assert.match(html, /Um cliente[\s\S]*&quot;tipoPessoa&quot;[\s\S]*Lote de clientes[\s\S]*&quot;clientes&quot;/);
        assert.match(html, /Copiar endereço/);
        assert.match(html, /Copiar prompt para IA/);
        assert.match(html, /Nome do serviço[\s\S]*Gerar token/);
        assert.doesNotMatch(html, /Copiar token/);
      } finally {
        if (janela) Object.defineProperty(globalThis, 'window', janela);
        else Reflect.deleteProperty(globalThis, 'window');
      }

      delete api.defaults.baseURL;
      assert.equal(servico.enderecoWebhookClientes(pagina), 'https://crm.exemplo.test/api/webhooks/clientes');
    });

    await t.test('usa a sessão do CRM e recebe o segredo somente na criação', async () => {
      const credencial = { id: 'id-teste', nome: 'Sincronizador VM Windows', prefixo: '12345678', ativo: true };
      const revogado = { ...credencial, ativo: false };
      const respostaCriacao = { credencial, token: 'segredo-ficticio' };
      const chamadas: Array<{ metodo?: string; url?: string; dados?: unknown }> = [];
      setTokenProvider(async () => 'sessao-ficticia');
      api.defaults.adapter = async (config: InternalAxiosRequestConfig) => {
        assert.equal(config.headers.Authorization, 'Bearer sessao-ficticia');
        chamadas.push({ metodo: config.method, url: config.url, dados: config.data && JSON.parse(config.data) });
        const data = config.method === 'post' ? respostaCriacao : config.method === 'delete' ? revogado : [credencial];
        return { data, status: 200, statusText: 'OK', headers: {}, config };
      };

      assert.deepEqual(await servico.listarTokensWebhook(), [credencial]);
      assert.deepEqual(await servico.criarTokenWebhook(credencial.nome), respostaCriacao);
      assert.deepEqual(await servico.revogarTokenWebhook(credencial.id), revogado);
      assert.deepEqual(chamadas, [
        { metodo: 'get', url: '/api/integracoes/webhooks/tokens', dados: undefined },
        { metodo: 'post', url: '/api/integracoes/webhooks/tokens', dados: { nome: credencial.nome } },
        { metodo: 'delete', url: '/api/integracoes/webhooks/tokens/id-teste', dados: undefined },
      ]);
    });

    await t.test('copia o contrato para o ambiente atual sem token emitido, sessão ou credenciais da URL', async () => {
      const tokenEmitido = 'segredo-ficticio';
      const sessao = 'sessao-ficticia';
      const credencial = 'credencial-ficticia-da-url';
      api.defaults.baseURL = `https://usuario:${credencial}@api.homologacao.test/gateway/`;
      api.defaults.params = { token: tokenEmitido, sessao };
      const pagina = 'https://crm.homologacao.test/integracoes';
      const endereco = servico.enderecoWebhookClientes(pagina);
      assert.equal(endereco, 'https://api.homologacao.test/gateway/api/webhooks/clientes');

      let copiado = '';
      await copiarPromptWebhookClientes(endereco, {
        writeText: async (texto: string) => { copiado = texto; },
      });
      assert.ok(copiado.includes(`POST ${endereco}`));
      assert.match(copiado, /Content-Type: application\/json/);
      assert.match(copiado, /X-Webhook-Token: <seu-token>/);
      assert.match(copiado, /Authorization: Bearer <seu-token>/);
      assert.match(copiado, /ja_existente e não atualiza os dados/);
      assert.match(copiado, /não há limite explícito/i);
      assert.match(copiado, /"clientes": \[/);
      assert.match(copiado, /traceId/);
      for (const segredo of [tokenEmitido, sessao, credencial]) {
        assert.ok(!copiado.includes(segredo));
      }
      delete api.defaults.baseURL;
      delete api.defaults.params;
    });
  } finally {
    await server.close();
    await rm(cacheDir, { recursive: true });
  }
});
