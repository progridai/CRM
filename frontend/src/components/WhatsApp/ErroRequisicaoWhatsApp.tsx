import { AlertCircle } from 'lucide-react';
import { formatarDataHoraSaoPaulo } from '../../utils';
import type { ErroWhatsApp } from './erroWhatsApp';

export function ErroRequisicaoWhatsApp({ erro }: { erro: ErroWhatsApp }) {
  return (
    <div className="flex items-start gap-2 rounded-xl border border-rose-200 bg-rose-50 p-3 text-xs text-rose-700 dark:border-rose-800 dark:bg-rose-950/30 dark:text-rose-300">
      <AlertCircle aria-hidden="true" className="h-4 w-4 shrink-0" />
      <div className="min-w-0">
        <p role="alert">{erro.mensagem}</p>
        <details className="mt-1">
          <summary className="cursor-pointer font-semibold underline">Ver detalhes</summary>
          <dl className="mt-2 grid grid-cols-[auto_minmax(0,1fr)] gap-x-3 gap-y-1 break-words">
            <dt>Endpoint</dt><dd>{erro.endpoint}</dd>
            <dt>Método</dt><dd>{erro.metodo}</dd>
            <dt>HTTP</dt><dd>{erro.status ?? 'Sem resposta'}</dd>
            <dt>Código Axios</dt><dd>{erro.codigo ?? 'Não informado'}</dd>
            <dt>Horário (Brasília)</dt><dd>{formatarDataHoraSaoPaulo(erro.horario)}</dd>
          </dl>
        </details>
      </div>
    </div>
  );
}
