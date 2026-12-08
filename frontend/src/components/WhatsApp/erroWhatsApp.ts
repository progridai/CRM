import { isAxiosError } from 'axios';

export interface ErroWhatsApp {
  mensagem: string;
  endpoint: string;
  metodo: 'GET' | 'POST' | 'PUT';
  status?: number;
  codigo?: string;
  horario: string;
}

export function detalharErroWhatsApp(
  erro: unknown, acao: string, endpoint: string, metodo: ErroWhatsApp['metodo'],
  confirmarNoHistorico = false,
): ErroWhatsApp {
  const falha = isAxiosError<{ message?: string }>(erro) ? erro : undefined;
  const status = falha?.response?.status;
  const codigo = falha?.code;
  const mensagemApi = falha?.response?.data?.message;
  const inicio = `Não foi possível ${acao}.`;
  let mensagem = inicio;

  if (status && status < 500 && typeof mensagemApi === 'string' && mensagemApi.trim()) {
    mensagem = mensagemApi;
  } else if (codigo === 'ECONNABORTED' || codigo === 'ETIMEDOUT' || status === 504) {
    mensagem = `${inicio} O servidor demorou para responder.`;
  } else if (falha && !status) {
    mensagem = `${inicio} Não houve resposta do servidor. Confira a conexão e tente novamente.`;
  } else if (status && status >= 500) {
    mensagem = `${inicio} O servidor apresentou uma falha. Tente novamente em instantes.`;
  }

  if (confirmarNoHistorico && (!status || status >= 500)) {
    mensagem = `${inicio} Consulte o histórico antes de tentar novamente.`;
  }

  return { mensagem, endpoint, metodo, status, codigo, horario: new Date().toISOString() };
}
