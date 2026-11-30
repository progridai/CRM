import type { SmsDisparo, SmsStatus } from '../../services/comteleService';

export const campoSms = 'w-full rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm text-slate-900 focus:border-indigo-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100';
export const caixaSms = 'rounded-2xl border border-slate-200 bg-white p-4 dark:border-slate-800 dark:bg-slate-900';
export const botaoSms = 'inline-flex items-center gap-2 rounded-xl bg-indigo-600 px-4 py-2 text-sm font-semibold text-white hover:bg-indigo-700 disabled:opacity-50';
export const botaoSecundarioSms = 'inline-flex items-center gap-2 rounded-xl border border-slate-200 px-3 py-2 text-sm font-semibold text-slate-600 hover:border-indigo-400 dark:border-slate-700 dark:text-slate-300 disabled:opacity-50';

const dataSms = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'short', timeStyle: 'medium', timeZone: 'America/Sao_Paulo',
});
export const formatarDataSms = (data: string) => dataSms.format(new Date(data));

export const statusSms: Record<SmsStatus, string> = {
  pendente: 'Pendente',
  aceito: 'Aceito pela Comtele',
  erro: 'Erro',
  resultado_incerto: 'Resultado incerto',
  ignorado: 'Ignorado',
  nao_enviado: 'Não enviado',
};

export function resumoSms(disparo: SmsDisparo) {
  const totais = [
    [disparo.totalAceitos, 'aceito(s)'], [disparo.totalErros, 'com erro'],
    [disparo.totalIncertos, 'incerto(s)'], [disparo.totalPendentes, 'pendente(s)'],
    [disparo.totalNaoEnviados, 'não enviado(s)'], [disparo.totalIgnorados, 'ignorado(s)'],
  ] as const;
  return totais.filter(([total]) => total > 0).map(([total, rotulo]) => `${total} ${rotulo}`).join(' · ');
}
