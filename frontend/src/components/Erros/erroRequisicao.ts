import { isAxiosError } from 'axios';

export interface ErroRequisicao {
  mensagem: string;
  endpoint: string;
  metodo: 'GET' | 'POST' | 'PUT' | 'DELETE';
  status?: number;
  codigo?: string;
  mensagemBackend?: string;
  traceId?: string;
  detalhesIntegracao?: string;
  tipoExcecao?: string;
  mensagemExcecao?: string;
  pontoFalha?: string;
  stackTrace?: string;
  horario: string;
}

interface CorpoErroApi {
  title?: unknown;
  detail?: unknown;
  message?: unknown;
  traceId?: unknown;
  detalhes?: unknown;
  rota?: unknown;
  horario?: unknown;
  tipoExcecao?: unknown;
  mensagemExcecao?: unknown;
  pontoFalha?: unknown;
  stackTrace?: unknown;
}

function textoSeguro(valor: unknown, limite = 1500) {
  if (typeof valor !== 'string' || !valor.trim()) return undefined;
  return valor.trim()
    .replace(/\b(?:authorization|x-api-key|x-webhook-token|cookie|set-cookie)["']?\s*[:=][^\r\n]*/gi, '[credencial omitida]')
    .replace(/\b(?:bearer|basic)\s+[\w./+=-]+/gi, '[credencial omitida]')
    .replace(/\b(?:access_token|refresh_token|id_token|token|api[_-]?key|password|senha|secret)\s*[=:]\s*[^\s&,;]+/gi,
      '[credencial omitida]')
    .replace(/\beyJ[\w-]+\.[\w-]+\.[\w-]+\b/g, '[credencial omitida]')
    .slice(0, limite);
}

const camposIntegracao = [
  'integracao', 'operacao', 'metodo', 'urlExterna', 'statusHttpExterno', 'tempoMs',
  'corpoEnviado', 'trechoResposta', 'tipo', 'tipoExcecao', 'mensagem', 'caminhoJson', 'traceId',
];

function limparDetalhe(valor: unknown, nivel = 0): unknown {
  if (nivel > 7) return undefined;
  if (typeof valor === 'string') return textoSeguro(valor, 2000);
  if (typeof valor === 'number' || typeof valor === 'boolean' || valor === null) return valor;
  if (Array.isArray(valor)) return valor.slice(0, 20).map(item => limparDetalhe(item, nivel + 1));
  if (!valor || typeof valor !== 'object') return undefined;
  return Object.fromEntries(Object.entries(valor).filter(([chave]) => {
    const normalizada = chave.toLowerCase().replace(/[^a-z0-9]/g, '');
    return !/authorization|apikey|authkey|headers|cabecalhos|cookie|token|senha|password|secret|username|usuario/.test(normalizada);
  }).map(([chave, item]) => [chave, limparDetalhe(item, nivel + 1)]));
}

export function formatarDetalhesIntegracao(valor: unknown): string | undefined {
  const lista = Array.isArray(valor) ? valor : [valor];
  const detalhes = lista.slice(0, 20).flatMap(item => {
    if (!item || typeof item !== 'object' || !('integracao' in item) || typeof item.integracao !== 'string') return [];
    const origem = item as Record<string, unknown>;
    return [Object.fromEntries(camposIntegracao.map(campo => {
      const texto = origem[campo];
      const dado = campo === 'urlExterna' && typeof texto === 'string' ? texto.split(/[?#]/, 1)[0] : texto;
      if (campo === 'trechoResposta' && typeof dado === 'string') {
        try { return [campo, limparDetalhe(JSON.parse(dado))]; } catch { /* O trecho pode estar cortado. */ }
      }
      return [campo, limparDetalhe(dado)];
    }))];
  });
  return detalhes.length ? JSON.stringify(detalhes.length === 1 ? detalhes[0] : detalhes, null, 2) : undefined;
}

export function detalharErroRequisicao(
  erro: unknown, mensagem: string, endpoint?: string, metodo?: ErroRequisicao['metodo'],
): ErroRequisicao {
  const falha = isAxiosError<CorpoErroApi>(erro) ? erro : undefined;
  const corpo = falha?.response?.data;
  const metodoCliente = falha?.config?.method?.toUpperCase();
  const rotaCliente = falha?.config?.url;
  const rotaServidor = typeof corpo?.rota === 'string' && corpo.rota.startsWith('/api/') ? corpo.rota : undefined;
  const rota = rotaServidor ?? endpoint ?? (rotaCliente?.startsWith('/api/') ? rotaCliente : undefined) ?? '/api';
  const textos = [textoSeguro(corpo?.title), textoSeguro(corpo?.detail)].filter(Boolean);
  const mensagemBackend = [...new Set(textos)].join('\n') || textoSeguro(corpo?.message);
  const id = corpo?.traceId;
  const traceId = typeof id === 'string' && /^[a-z\d-]{1,100}(?::[a-z\d-]{1,24})?$/i.test(id) ? id : undefined;
  const horario = typeof corpo?.horario === 'string' && Number.isFinite(Date.parse(corpo.horario))
    ? corpo.horario : new Date().toISOString();
  // O handler global já sanitiza estes campos. Preserve a mensagem e a pilha completas.
  const diagnostico = falha?.response?.status === 500 && typeof corpo?.tipoExcecao === 'string' ? {
    tipoExcecao: corpo.tipoExcecao,
    mensagemExcecao: typeof corpo.mensagemExcecao === 'string' ? corpo.mensagemExcecao : undefined,
    pontoFalha: typeof corpo.pontoFalha === 'string' ? corpo.pontoFalha : undefined,
    stackTrace: typeof corpo.stackTrace === 'string' ? corpo.stackTrace : undefined,
  } : {};
  return {
    mensagem, endpoint: rota.split(/[?#]/, 1)[0],
    metodo: metodo ?? (metodoCliente === 'POST' || metodoCliente === 'PUT' || metodoCliente === 'DELETE' ? metodoCliente : 'GET'),
    status: falha?.response?.status, codigo: falha?.code?.match(/^[A-Z_0-9]{1,40}$/)?.[0],
    mensagemBackend, traceId, detalhesIntegracao: formatarDetalhesIntegracao(corpo?.detalhes), horario,
    ...diagnostico,
  };
}
