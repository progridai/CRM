import { Star } from 'lucide-react';
import type { Ref } from 'react';
import type { WhatsAppResultadoNumeroDto, WhatsAppTelefoneDto, WhatsAppTelefoneSelecionado } from '../../services/whatsappService';

export function WhatsAppTelefonesRapido({ telefones, marcados, onChange, disabled }: {
  telefones: WhatsAppTelefoneDto[];
  marcados: WhatsAppTelefoneSelecionado[];
  onChange: (telefone: WhatsAppTelefoneDto, marcar: boolean) => void;
  disabled: boolean;
}) {
  return (
    <fieldset disabled={disabled} className="min-w-0">
      <legend className="mb-1 text-xs font-semibold text-slate-700 dark:text-slate-300">Enviar para</legend>
      {telefones.length > 0 && (
        <div className="max-h-64 divide-y divide-slate-100 overflow-y-auto rounded-xl border border-slate-200 dark:divide-slate-800 dark:border-slate-800">
          {telefones.map(telefone => (
            <label key={telefone.id} className="flex items-start gap-2.5 px-3 py-2">
              <input type="checkbox" disabled={!!telefone.motivo || !telefone.numero}
                checked={marcados.some(item => item.id === telefone.id)}
                onChange={event => onChange(telefone, event.target.checked)}
                className="mt-0.5 h-4 w-4 shrink-0 accent-emerald-600"
              />
              <span className="min-w-0 flex-1 text-xs text-slate-700 dark:text-slate-300">
                <span className="flex flex-wrap items-center gap-x-2 gap-y-1">
                  <span className="text-slate-500 dark:text-slate-400">{telefone.tipo === 'CELULAR' ? 'Celular' : 'Telefone'}</span>
                  <span className="font-semibold">{telefone.valor}</span>
                  {telefone.principal && (
                    <span className="inline-flex items-center gap-1 rounded-full bg-amber-50 px-2 py-0.5 text-[10px] font-semibold text-amber-800 dark:bg-amber-950 dark:text-amber-200">
                      <Star aria-hidden="true" className="h-3 w-3 fill-current" />Principal
                    </span>
                  )}
                </span>
                {telefone.observacao && <span className="mt-1 block whitespace-pre-wrap wrap-anywhere text-slate-500 dark:text-slate-400">{telefone.observacao}</span>}
                {telefone.motivo && <span className="mt-1 block text-amber-800 dark:text-amber-200">{telefone.motivo}</span>}
              </span>
            </label>
          ))}
        </div>
      )}
    </fieldset>
  );
}

const resultadoPorStatus = {
  aceito_fornecedor: { rotulo: 'Aceito para envio', classe: 'text-emerald-700 dark:text-emerald-300' },
  rejeitado: { rotulo: 'Recusado', classe: 'text-rose-700 dark:text-rose-300' },
  resultado_incerto: { rotulo: 'Sem confirmação', classe: 'text-amber-800 dark:text-amber-200' },
};

export function WhatsAppResultadoTelefones({ resultados, tituloRef }: {
  resultados: WhatsAppResultadoNumeroDto[];
  tituloRef: Ref<HTMLHeadingElement>;
}) {
  return (
    <section className="space-y-2">
      <h3 ref={tituloRef} tabIndex={-1} className="text-sm font-semibold text-slate-900 outline-none dark:text-slate-100">Resultado do envio</h3>
      <p className="text-xs text-slate-500 dark:text-slate-400">O aceite confirma a solicitação de envio.</p>
      <ul className="divide-y divide-slate-100 rounded-xl border border-slate-200 dark:divide-slate-800 dark:border-slate-800">
        {resultados.map(item => {
          const status = resultadoPorStatus[item.status];
          return (
            <li key={item.disparoPublicId} className="px-3 py-2 text-xs">
              <div className="flex flex-wrap items-center justify-between gap-2 font-semibold">
                <span className="text-slate-800 dark:text-slate-200">+{item.numero}</span>
                <span className={status.classe}>{status.rotulo}</span>
              </div>
              {item.erro && <p className="mt-1 wrap-anywhere text-slate-500 dark:text-slate-400">{item.erro}</p>}
            </li>
          );
        })}
      </ul>
    </section>
  );
}
