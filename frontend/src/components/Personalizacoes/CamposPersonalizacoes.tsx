import { isAxiosError } from 'axios';

export const classePainel = 'rounded-xl border border-slate-200 bg-white p-4 dark:border-slate-800 dark:bg-slate-900';
export const classeAcao = 'rounded-lg border border-slate-200 px-3 py-1.5 text-xs font-semibold hover:bg-slate-50 disabled:opacity-50 dark:border-slate-700 dark:hover:bg-slate-800';
export const classePrincipal = 'rounded-lg bg-indigo-600 px-3 py-2 text-xs font-semibold text-white hover:bg-indigo-700 disabled:opacity-50';

export function mensagemPersonalizacoes(erro: unknown, fallback: string) {
  if (isAxiosError<{ message?: unknown }>(erro) && typeof erro.response?.data?.message === 'string') {
    return erro.response.data.message;
  }
  return fallback;
}
