import { useId } from 'react';
import type { SmsDisparo, SmsLog, SmsStatus } from '../../services/comteleService';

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

export function SmsMensagem({ texto, alterar, desabilitado }: {
  texto: string;
  alterar: (texto: string) => void;
  desabilitado: boolean;
}) {
  const id = useId();
  const total = Array.from(texto.trim()).length;
  const partes = total === 0 ? 0 : total <= 160 ? 1 : 1 + Math.ceil((total - 160) / 153);
  return (
    <div>
      <label htmlFor={id} className="mb-1 block text-sm font-semibold">Mensagem</label>
      <textarea id={id} aria-describedby={`${id}-contador`} className={campoSms} rows={4} required
        value={texto} onChange={(event) => alterar(event.target.value)} disabled={desabilitado} />
      <p id={`${id}-contador`} aria-live="polite"
        className={`mt-1 text-xs ${total > 160 ? 'text-amber-700 dark:text-amber-300' : 'text-slate-500'}`}>
        {total} caractere(s) · {partes} SMS por destinatário
        {total > 160 && ' · A mensagem ultrapassa 160 caracteres.'}
      </p>
    </div>
  );
}

export function SmsHistoricoLista({ registros, detalhe = false }: { registros: SmsLog[]; detalhe?: boolean }) {
  if (registros.length === 0) return <p className="text-sm text-slate-500">Nenhum SMS registrado.</p>;

  return (
    <ul className="divide-y divide-slate-100 dark:divide-slate-800">
      {registros.map((item) => (
        <li key={item.id} className="space-y-1 py-3 text-sm">
          <div className="flex flex-wrap justify-between gap-x-3 gap-y-1">
            <span className="font-semibold">{detalhe && `${item.nome} · `}{item.telefone ?? 'Sem telefone'}</span>
            <span className={item.status === 'aceito' ? 'text-emerald-700 dark:text-emerald-300' : 'text-slate-500'}>
              {statusSms[item.status]}
            </span>
          </div>
          <p className="text-xs text-slate-500 dark:text-slate-400">
            {formatarDataSms(item.criadoEm)} · {item.cobrador} · {item.origem === 'ficha' ? 'Ficha' : 'Disparo em massa'}
            {item.lote !== null && detalhe && ` · Lote ${item.lote}`}
          </p>
          {!detalhe && <p className="whitespace-pre-wrap break-all">{item.conteudo}</p>}
          {item.resposta && <p className="text-xs text-slate-500 dark:text-slate-400">{item.resposta}</p>}
          {(item.requestUniqueId || item.httpStatus) && (
            <p className="break-all font-mono text-xs text-slate-500 dark:text-slate-400">
              {item.httpStatus && `HTTP ${item.httpStatus}`}{item.httpStatus && item.requestUniqueId && ' · '}
              {item.requestUniqueId && `ID Comtele ${item.requestUniqueId}`}
            </p>
          )}
        </li>
      ))}
    </ul>
  );
}
