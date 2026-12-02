import { useEffect, useId, useRef } from 'react';
import type { ReactNode } from 'react';
import { X } from 'lucide-react';

export function SmsDialog({ titulo, ocupado = false, fechar, children }: {
  titulo: string;
  ocupado?: boolean;
  fechar: () => void;
  children: ReactNode;
}) {
  const elemento = useRef<HTMLDialogElement>(null);
  const tituloId = useId();
  useEffect(() => {
    const dialogo = elemento.current;
    dialogo?.showModal();
    return () => dialogo?.close();
  }, []);

  return (
    <dialog ref={elemento} aria-labelledby={tituloId}
      onCancel={(evento) => { evento.preventDefault(); if (!ocupado) fechar(); }}
      className="m-auto max-h-[88dvh] w-[calc(100%-2rem)] max-w-3xl overflow-y-auto rounded-2xl border border-slate-200 bg-white p-0 text-slate-900 shadow-xl backdrop:bg-slate-950/60 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100">
      <header className="sticky top-0 z-10 flex items-center justify-between border-b border-slate-100 bg-white px-5 py-3 dark:border-slate-800 dark:bg-slate-900">
        <h2 id={tituloId} className="font-display text-base font-bold">{titulo}</h2>
        <button type="button" aria-label="Fechar" onClick={fechar} disabled={ocupado}
          className="rounded-lg p-2 text-slate-500 hover:bg-slate-100 disabled:opacity-50 dark:hover:bg-slate-800">
          <X className="h-4 w-4" />
        </button>
      </header>
      <div className="p-5">{children}</div>
    </dialog>
  );
}
