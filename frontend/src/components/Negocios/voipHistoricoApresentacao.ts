import type { VoipChamadaStatus } from '../../services/voipService';

export const statusChamada: Record<VoipChamadaStatus, string> = {
  aceito: 'Aceita pela Sisnetsul',
  erro: 'Erro',
  resultado_incerto: 'Resultado incerto',
};

export const tamanhoPagina = 20;
export const botaoPagina = 'rounded-lg border border-slate-200 px-2 py-1 text-xs font-semibold disabled:opacity-50 dark:border-slate-700';
