import { api } from './api';

export type ModoSuporte = 'duvida' | 'relato';
export type ConversaSuporte = { id: string; modo: ModoSuporte };

export interface AnexoSuporte {
  id: string;
  nome: string;
  tipo: string;
  tamanho: number;
}

export interface MensagemSuporte {
  id: string;
  autor: 'usuario' | 'assistente';
  texto: string;
  criadoEm: string;
  trelloCardUrl: string | null;
  statusEnvio: 'pendente' | 'enviado' | 'erro' | null;
  detalhes?: { traceId?: string };
  emRespostaA: string | null;
  lidaEm: string | null;
  anexos: AnexoSuporte[];
}

export type MensagemNaoLidaSuporte = Pick<MensagemSuporte,
  'id' | 'texto' | 'criadoEm' | 'trelloCardUrl' | 'emRespostaA' | 'anexos'
> & { conversaId: string; modo: ModoSuporte };

const base = '/api/suporte';

export async function listarNaoLidasSuporte(signal: AbortSignal) {
  const { data } = await api.get<MensagemNaoLidaSuporte[]>(`${base}/nao-lidas`, { signal, timeout: 10_000 });
  return data;
}

export async function marcarLidasSuporte(ids: string[], signal: AbortSignal) {
  await api.post(`${base}/mensagens/marcar-lidas`, { ids }, { signal, timeout: 10_000 });
}

export async function consultarStatusSuporte(signal: AbortSignal) {
  const { data } = await api.get<{ disponivel: boolean }>(`${base}/status`, { signal, timeout: 10_000 });
  return data.disponivel;
}

export async function criarConversaSuporte(modo: ModoSuporte) {
  const { data } = await api.post<ConversaSuporte>(`${base}/conversas`, { modo });
  return { id: data.id, modo: data.modo };
}

export async function listarMensagensSuporte(id: string, signal: AbortSignal) {
  const { data } = await api.get<MensagemSuporte[]>(`${base}/conversas/${id}/mensagens`, { signal, timeout: 10_000 });
  return data;
}

export async function enviarMensagemSuporte(id: string, texto: string, tela: string, arquivos: File[]) {
  const form = new FormData();
  form.append('texto', texto);
  form.append('tela', tela);
  const versao = import.meta.env.VITE_APP_VERSION;
  if (versao) form.append('versao', versao);
  arquivos.forEach((arquivo) => form.append('arquivos', arquivo));
  const { data } = await api.post<MensagemSuporte>(`${base}/conversas/${id}/mensagens`, form, {
    headers: { 'Content-Type': 'multipart/form-data' },
  });
  return data;
}

export async function reenviarMensagemSuporte(id: string) {
  await api.post(`${base}/mensagens/${id}/reenviar`);
}

export async function baixarAnexoSuporte(id: string, signal: AbortSignal) {
  const { data } = await api.get<Blob>(`${base}/anexos/${id}`, { responseType: 'blob', signal, timeout: 30_000 });
  return data;
}

const extensoes: Record<string, string[]> = {
  'image/jpeg': ['jpg', 'jpeg', 'jfif'],
  'image/png': ['png'],
  'image/apng': ['apng'],
  'image/gif': ['gif'],
  'image/webp': ['webp'],
  'image/avif': ['avif'],
  'image/bmp': ['bmp'],
  'image/tiff': ['tif', 'tiff'],
  'image/x-icon': ['ico'],
  'image/vnd.microsoft.icon': ['ico'],
  'image/heic': ['heic'],
  'image/heif': ['heif'],
  'image/svg+xml': ['svg'],
  'application/pdf': ['pdf'],
  'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet': ['xlsx'],
  'application/vnd.ms-excel': ['xls', 'csv'],
  'text/csv': ['csv'],
  'application/csv': ['csv'],
  'application/octet-stream': ['xlsx', 'xls', 'csv'],
  'text/plain': ['csv'],
};

export const aceitarAnexos = [
  'image/*', 'application/pdf', 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
  'application/vnd.ms-excel', 'text/csv', 'application/csv', '.xlsx', '.xls', '.csv',
].join(',');
export const maxAnexosSuporte = 5;

export function validarAnexos(arquivos: File[]) {
  if (arquivos.length > maxAnexosSuporte) return 'Você pode anexar até 5 arquivos por mensagem.';
  for (const arquivo of arquivos) {
    if (arquivo.size > 10 * 1024 * 1024) return 'Cada arquivo pode ter até 10 MB.';
    const ponto = arquivo.name.lastIndexOf('.');
    const extensao = ponto === -1 ? '' : arquivo.name.slice(ponto + 1).toLowerCase();
    const tipo = arquivo.type.toLowerCase() || 'application/octet-stream';
    if (!arquivo.size || !extensoes[tipo]?.includes(extensao)) {
      return 'Escolha um arquivo de imagem, PDF ou planilha (.xlsx, .xls ou .csv) válido.';
    }
  }
  return '';
}
