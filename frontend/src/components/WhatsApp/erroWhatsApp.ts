import { isAxiosError } from 'axios';
import { detalharErroRequisicao, type ErroRequisicao } from '../Erros/erroRequisicao.ts';

export type ErroWhatsApp = ErroRequisicao;

export function detalharErroWhatsApp(
  erro: unknown, acao: string, endpoint: string, metodo: ErroWhatsApp['metodo'],
  confirmarNoHistorico = false,
): ErroWhatsApp {
  const detalhes = detalharErroRequisicao(erro, '', endpoint, metodo);
  const { status, codigo, mensagemBackend } = detalhes;
  const inicio = `Não foi possível ${acao}.`;
  let mensagem = inicio;

  if (status && status < 500 && mensagemBackend) {
    mensagem = mensagemBackend;
  } else if (codigo === 'ECONNABORTED' || codigo === 'ETIMEDOUT' || status === 504) {
    mensagem = `${inicio} O servidor demorou para responder.`;
  } else if (isAxiosError(erro) && !status) {
    mensagem = `${inicio} Não houve resposta do servidor. Confira a conexão e tente novamente.`;
  } else if (status && status >= 500) {
    mensagem = `${inicio} O servidor apresentou uma falha. Tente novamente em instantes.`;
  }

  if (confirmarNoHistorico && (!status || status >= 500)) {
    mensagem = `${inicio} Consulte o histórico antes de tentar novamente.`;
  }

  return { ...detalhes, mensagem };
}
