import { api } from './api';

export interface SisnetsulAlerta {
  id: string;
  negocioId: string;
  nomeCliente: string;
  ocorridoEm: string;
  numero: string;
  canal: string;
  agente?: string | null;
  fila?: string | null;
  disparoEm?: string | null;
}

const rota = '/api/integracoes/sisnetsul/alertas';

export function listarAlertasSisnetsul(kanban: boolean, signal: AbortSignal) {
  return api.get<SisnetsulAlerta[]>(kanban ? `${rota}/kanban` : rota, { signal }).then(resposta => resposta.data);
}

export function marcarAlertaSisnetsulVisto(id: string) {
  return api.post(`${rota}/${encodeURIComponent(id)}/visto`);
}
