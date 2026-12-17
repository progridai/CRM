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

export const ROTA_SISNETSUL = '/api/whatsapp/sisnetsul';

export async function obterDiretorioSisnetsul(signal?: AbortSignal) {
  const { data } = await api.get<SisnetsulDiretorio>(ROTA_SISNETSUL, { signal });
  return data;
}

export async function sincronizarSisnetsul() {
  const { data } = await api.post<SisnetsulSincronizacao>(`${ROTA_SISNETSUL}/sincronizar`);
  return data;
}

export async function obterVinculoSisnetsul(operadorId: number, signal: AbortSignal) {
  const { data } = await api.get<{ vinculo: SisnetsulVinculo | null }>(`${ROTA_SISNETSUL}/operadores/${operadorId}`, { signal });
  return data.vinculo;
}

export async function salvarVinculoSisnetsul(operadorId: number, agenteId: number | null, filaId: number | null) {
  await api.put(`${ROTA_SISNETSUL}/operadores/${operadorId}`, { agenteId, filaId });
}
