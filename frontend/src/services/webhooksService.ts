import { api } from './api';

export const ROTA_TOKENS_WEBHOOK = '/api/integracoes/webhooks/tokens';
export const ROTA_WEBHOOK_CLIENTES = '/api/webhooks/clientes';

export interface WebhookToken {
  id: string;
  nome: string;
  prefixo: string;
  escopo: string;
  ativo: boolean;
  criadoEm: string;
  criadoPorUsuarioId: number;
  ultimoUsoEm: string | null;
  revogadoEm: string | null;
}

export interface WebhookTokenCriado {
  credencial: WebhookToken;
  token: string;
}

export function enderecoWebhookClientes(pagina: string) {
  const endereco = new URL(api.getUri({ url: ROTA_WEBHOOK_CLIENTES }), pagina);
  endereco.username = '';
  endereco.password = '';
  endereco.search = '';
  endereco.hash = '';
  return endereco.href;
}

export async function listarTokensWebhook(signal?: AbortSignal) {
  const { data } = await api.get<WebhookToken[]>(ROTA_TOKENS_WEBHOOK, { signal });
  return data;
}

export async function criarTokenWebhook(nome: string) {
  const { data } = await api.post<WebhookTokenCriado>(ROTA_TOKENS_WEBHOOK, { nome });
  return data;
}

export async function revogarTokenWebhook(id: string) {
  const { data } = await api.delete<WebhookToken>(`${ROTA_TOKENS_WEBHOOK}/${id}`);
  return data;
}
