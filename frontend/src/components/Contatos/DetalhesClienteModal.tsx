import { X } from 'lucide-react';
import { useEffect, useId, useRef } from 'react';
import { createPortal } from 'react-dom';
import type { ClienteObservacao, ContatoDto } from '../../services/contatosService';
import { ObservacaoDoCliente } from './ObservacaoDoCliente';

interface Props {
  contato: ContatoDto;
  nome: string;
  documento: string;
  onClose: () => void;
  onObservacaoSalva: (observacao: ClienteObservacao | null) => void;
}

export function DetalhesClienteModal({ contato, nome, documento, onClose, onObservacaoSalva }: Props) {
  const dialog = useRef<HTMLDialogElement>(null);
  const titulo = useId();

  useEffect(() => {
    const elemento = dialog.current;
    elemento?.showModal();
    return () => elemento?.close();
  }, []);

  return createPortal(
    <dialog ref={dialog} aria-labelledby={titulo} onCancel={event => { event.preventDefault(); onClose(); }}
      className="m-auto max-h-[calc(100dvh-2rem)] w-[calc(100%-2rem)] max-w-lg overflow-y-auto rounded-2xl border border-slate-200 bg-white p-5 text-slate-900 shadow-xl backdrop:bg-slate-900/45 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100">
      <header className="mb-4 flex items-start justify-between gap-3">
        <div className="min-w-0">
          <h2 id={titulo} className="wrap-anywhere font-display text-lg font-bold">{nome}</h2>
          <p className="text-xs text-slate-500 dark:text-slate-400">{documento}</p>
        </div>
        <button type="button" aria-label="Fechar detalhes do cliente" onClick={onClose}
          className="shrink-0 rounded-lg p-1.5 hover:bg-slate-100 dark:hover:bg-slate-800">
          <X className="size-5" aria-hidden="true" />
        </button>
      </header>
      <ObservacaoDoCliente clienteId={contato.clientePublicId} observacao={contato.observacaoCliente}
        onSalvo={onObservacaoSalva} mostrarEditor />
    </dialog>,
    document.body,
  );
}
