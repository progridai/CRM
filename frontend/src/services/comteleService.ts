import { isAxiosError } from 'axios';
import { api } from './api';

export interface ComteleConfiguracao {
  baseUrl: string;
  sender: string | null;
  incluirPrefixo55: boolean;
  chaveConfigurada: boolean;
}

export type SmsStatus = 'pendente' | 'aceito' | 'erro' | 'resultado_incerto' | 'ignorado' | 'nao_enviado';

export interface SmsDisparo {
  publicId: string;
  conteudo: string;
  criadoEm: string;
  cobrador: string;
  totalAceitos: number;
  totalErros: number;
  totalIncertos: number;
  totalPendentes: number;
  totalIgnorados: number;
  totalNaoEnviados: number;
}

export interface SmsLog {
  id: number;
  nome: string;
  telefone: string | null;
  conteudo: string;
  criadoEm: string;
  cobrador: string;
  origem: 'ficha' | 'massa';
  status: SmsStatus;
  lote: number | null;
  httpStatus: number | null;
  requestUniqueId: string | null;
  resposta: string | null;
}

interface SmsTelefone {
  telefone: string;
  tipo: 'CELULAR' | 'TELEFONE';
  principal: boolean;
}

interface SmsFicha {
  telefones: SmsTelefone[];
  chaveConfigurada: boolean;
}

export interface SmsPrevia {
  destinatarios: { negocioPublicId: string; nome: string; telefone: string | null; motivo: string | null }[];
  totalValidos: number;
  totalLotes: number;
  revisao: string;
  chaveConfigurada: boolean;
}

export interface SmsDisparoDetalhe {
  disparo: SmsDisparo;
  destinatarios: SmsLog[];
}

export const LIMITE_NEGOCIOS_SMS = 500;
export const PAGINA_SMS = 50;
const timeoutEnvio = { timeout: 75_000 };

export function erroSms(error: unknown): string {
  if (isAxiosError<{ message?: string; title?: string }>(error)) {
    return error.response?.data?.message ?? error.response?.data?.title ??
      (error.response ? 'Não foi possível concluir a operação de SMS.' : 'Sem resposta do CRM. Confira o histórico do SMS.');
  }
  return 'Não foi possível concluir a operação de SMS.';
}

export function resultadoSmsComFalha(error: unknown): SmsDisparo | undefined {
  if (!isAxiosError<{ disparo?: SmsDisparo }>(error)) return undefined;
  return error.response?.data?.disparo;
}

export async function obterComtele() {
  return (await api.get<ComteleConfiguracao>('/api/integracoes/comtele')).data;
}

export async function salvarComtele(config: Omit<ComteleConfiguracao, 'chaveConfigurada'> & { chaveApi?: string }) {
  return (await api.put<ComteleConfiguracao>('/api/integracoes/comtele', config)).data;
}

export async function obterTelefonesSms(negocioId: string) {
  return (await api.get<SmsFicha>(`/api/sms/negocios/${negocioId}/telefones`)).data;
}

export async function enviarSmsFicha(negocioId: string, operacaoId: string, telefone: string, conteudo: string) {
  return (await api.post<SmsDisparo>(
    `/api/sms/negocios/${negocioId}/enviar`, { operacaoId, telefone, conteudo }, timeoutEnvio)).data;
}

export async function listarSmsCliente(clienteId: string, pagina = 1) {
  return (await api.get<SmsLog[]>(`/api/sms/clientes/${clienteId}/historico`, { params: { pagina } })).data;
}

export async function prepararSmsMassa(negocioIds: string[], estipulantes: string[]) {
  return (await api.post<SmsPrevia>('/api/sms/disparos/preview', { negocioIds, estipulantes })).data;
}

export async function enviarSmsMassa(operacaoId: string, negocioIds: string[], conteudo: string, revisaoPrevia: string, estipulantes: string[]) {
  return (await api.post<SmsDisparo>('/api/sms/disparos', { operacaoId, negocioIds, conteudo, revisaoPrevia, estipulantes }, timeoutEnvio)).data;
}

export async function listarDisparosSms(pagina = 1) {
  return (await api.get<SmsDisparo[]>('/api/sms/disparos', { params: { pagina } })).data;
}

export async function obterDisparoSms(id: string) {
  return (await api.get<SmsDisparoDetalhe>(`/api/sms/disparos/${id}`)).data;
}
