import { isAxiosError } from 'axios';

export interface ErroRequisicao {
  mensagem: string;
  endpoint: string;
  metodo: 'GET' | 'POST' | 'PUT';
  status?: number;
  codigo?: string;
  mensagemBackend?: string;
  traceId?: string;
  horario: string;
}

interface CorpoErroApi {
  title?: unknown;
  detail?: unknown;
  message?: unknown;
  traceId?: unknown;
}

function textoSeguro(valor: unknown) {
  if (typeof valor !== 'string' || !valor.trim()) return undefined;
  return valor.trim()
    .replace(/\b(?:authorization|x-api-key|cookie|set-cookie)["']?\s*[:=][^\r\n]*/gi, '[credencial omitida]')
    .replace(/\b(?:bearer|basic)\s+[\w./+=-]+/gi, '[credencial omitida]')
    .replace(/\b(?:access_token|refresh_token|id_token|token|api[_-]?key|password|senha|secret)\s*[=:]\s*[^\s&,;]+/gi,
      '[credencial omitida]')
    .replace(/\beyJ[\w-]+\.[\w-]+\.[\w-]+\b/g, '[credencial omitida]')
    .slice(0, 1500);
}

export function detalharErroRequisicao(
  erro: unknown, mensagem: string, endpoint: string, metodo: ErroRequisicao['metodo'],
): ErroRequisicao {
  const falha = isAxiosError<CorpoErroApi>(erro) ? erro : undefined;
  const corpo = falha?.response?.data;
  const textos = [textoSeguro(corpo?.title), textoSeguro(corpo?.detail)].filter(Boolean);
  const mensagemBackend = [...new Set(textos)].join('\n') || textoSeguro(corpo?.message);
  const id = corpo?.traceId;
  const traceId = typeof id === 'string' && /^[a-z\d-]{1,100}(?::[a-z\d-]{1,24})?$/i.test(id) ? id : undefined;
  return {
    mensagem, endpoint: endpoint.split(/[?#]/, 1)[0], metodo,
    status: falha?.response?.status, codigo: falha?.code?.match(/^[A-Z_0-9]{1,40}$/)?.[0],
    mensagemBackend, traceId, horario: new Date().toISOString(),
  };
}
