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

export interface SisnetsulOperador {
  usuarioId: number;
  nome: string;
  login: string;
  agenteId: number | null;
  agenteNome: string | null;
  filaId: number | null;
}

export interface SisnetsulAcessoDisparo {
  ativo: boolean;
  agenteVinculado: boolean;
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

export const ROTA_OPERADORES_SISNETSUL = `${ROTA_SISNETSUL}/operadores`;
export const ROTA_ACESSO_DISPARO = `${ROTA_SISNETSUL}/acesso-disparo`;
export const AVISO_SEM_AGENTE = 'Seu usuário ainda não está vinculado a um agente Sisnetsul. Peça ao administrador para fazer o vínculo em Integrações → Sisnetsul.';

export async function listarOperadoresSisnetsul(signal: AbortSignal) {
  const { data } = await api.get<SisnetsulOperador[]>(ROTA_OPERADORES_SISNETSUL, { signal });
  return data;
}

export async function obterAcessoDisparoSisnetsul(signal: AbortSignal) {
  const { data } = await api.get<SisnetsulAcessoDisparo>(ROTA_ACESSO_DISPARO, { signal });
  return data;
}

export async function salvarVinculoSisnetsul(operadorId: number, agenteId: number | null, filaId: number | null) {
  await api.put(`${ROTA_OPERADORES_SISNETSUL}/${operadorId}`, { agenteId, filaId });
}
