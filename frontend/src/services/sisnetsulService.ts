import { isAxiosError } from 'axios';
import { api } from './api';

export interface SisnetsulAgente {
  id: number;
  nome: string;
  filas: string[];
}

export interface SisnetsulFila {
  id: number;
  nome: string;
  canais: string[];
  padrao: boolean;
}

interface Contagem {
  inseridos: number;
  atualizados: number;
  inativados: number;
}

export interface SisnetsulSincronizacao {
  realizadoEm: string;
  templates: Contagem;
  agentes: Contagem;
  filas: Contagem;
}

export interface SisnetsulDiretorio {
  ativo: boolean;
  agentes: SisnetsulAgente[];
  filas: SisnetsulFila[];
  ultimaSincronizacao: SisnetsulSincronizacao | null;
}

interface SisnetsulVinculo {
  agenteId: number;
  agenteNome: string;
  filaId: number | null;
}

const base = '/api/whatsapp/sisnetsul';

export async function obterDiretorioSisnetsul(signal?: AbortSignal) {
  const { data } = await api.get<SisnetsulDiretorio>(base, { signal });
  return data;
}

export async function sincronizarSisnetsul() {
  const { data } = await api.post<SisnetsulSincronizacao>(`${base}/sincronizar`);
  return data;
}

export async function obterVinculoSisnetsul(operadorId: number, signal: AbortSignal) {
  const { data } = await api.get<{ vinculo: SisnetsulVinculo | null }>(`${base}/operadores/${operadorId}`, { signal });
  return data.vinculo;
}

export async function salvarVinculoSisnetsul(operadorId: number, agenteId: number | null, filaId: number | null) {
  await api.put(`${base}/operadores/${operadorId}`, { agenteId, filaId });
}

export function erroSisnetsul(erro: unknown) {
  return isAxiosError<{ message?: string }>(erro) && erro.response?.data?.message
    || 'Não foi possível acessar a integração Sisnetsul.';
}
