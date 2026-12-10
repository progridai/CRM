import { isAxiosError } from 'axios';
import { Trash2 } from 'lucide-react';
import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { createPortal } from 'react-dom';
import { excluirAtividade, type AtividadeDto } from '../../services/negociosService';

interface Props {
  atividade: AtividadeDto;
  onClose: () => void;
  onExcluida: () => void;
}

export function ExcluirAtividadeModal({ atividade, onClose, onExcluida }: Props) {
  const dialog = useRef<HTMLDialogElement>(null);
  const enviando = useRef(false);
  const tituloId = useId();
  const campoId = useId();
  const [motivo, setMotivo] = useState('');
  const [erro, setErro] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);
  const motivoNormalizado = motivo.trim();
  const limiteExcedido = [...motivoNormalizado].length > 500;

  useEffect(() => {
    const elemento = dialog.current;
    elemento?.showModal();
    return () => elemento?.close();
  }, []);

  function fechar() {
    if (enviando.current) return;
    dialog.current?.close();
    onClose();
  }

  async function confirmar(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!motivoNormalizado || limiteExcedido || enviando.current) return;

    enviando.current = true;
    setSalvando(true);
    setErro(null);
    try {
      await excluirAtividade(atividade.negocioPublicId, atividade.publicId, motivoNormalizado);
    } catch (falha) {
      const resposta = isAxiosError<{ message?: string }>(falha) ? falha.response : undefined;
      setErro(resposta?.status === 403
        ? 'Você não tem permissão para excluir esta atividade.'
        : resposta?.data?.message ?? 'Não foi possível excluir a atividade.');
      return;
    } finally {
      enviando.current = false;
      setSalvando(false);
    }

    dialog.current?.close();
    onExcluida();
  }

  return createPortal(
    <dialog
      ref={dialog}
      aria-labelledby={tituloId}
      onCancel={event => { event.preventDefault(); fechar(); }}
      onClick={event => { if (event.target === event.currentTarget) fechar(); }}
      className="m-auto max-h-[calc(100dvh-2rem)] w-[min(28rem,calc(100%_-_2rem))] max-w-none overflow-auto rounded-2xl border border-slate-200 bg-white p-0 text-slate-900 shadow-2xl backdrop:bg-slate-950/50 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100"
    >
      <form onSubmit={confirmar} className="space-y-4 p-5">
        <header className="flex items-center gap-3">
          <span className="grid size-9 shrink-0 place-items-center rounded-lg bg-rose-50 text-rose-600 dark:bg-rose-950 dark:text-rose-400">
            <Trash2 className="size-4" aria-hidden="true" />
          </span>
          <div className="min-w-0">
            <h2 id={tituloId} className="text-sm font-bold">Excluir atividade</h2>
            <p className="wrap-anywhere text-xs text-slate-500 dark:text-slate-400">{atividade.titulo}</p>
          </div>
        </header>
        <p className="text-xs leading-relaxed text-slate-600 dark:text-slate-300">
          A atividade será retirada deste negócio. A exclusão e o motivo ficarão registrados no histórico.
        </p>
        <div>
          <label htmlFor={campoId} className="block text-xs font-semibold">Motivo da exclusão</label>
          <textarea
            id={campoId}
            autoFocus
            required
            rows={3}
            disabled={salvando}
            value={motivo}
            aria-invalid={limiteExcedido}
            onChange={event => { setMotivo(event.target.value); setErro(null); }}
            placeholder="Descreva por que a atividade deve ser excluída"
            className="mt-1.5 block w-full resize-y rounded-lg border border-slate-200 bg-white p-2.5 text-sm focus-visible:outline-2 focus-visible:outline-indigo-500 dark:border-slate-700 dark:bg-slate-950"
          />
          {limiteExcedido && <p role="alert" className="mt-1 text-xs text-rose-600 dark:text-rose-400">Use até 500 caracteres.</p>}
          {erro && <p role="alert" className="mt-1 text-xs text-rose-600 dark:text-rose-400">{erro}</p>}
        </div>
        <div className="flex justify-end gap-2">
          <button type="button" disabled={salvando} onClick={fechar}
            className="rounded-lg border border-slate-200 px-3 py-2 text-xs font-semibold dark:border-slate-700">
            Cancelar
          </button>
          <button type="submit" disabled={salvando || !motivoNormalizado || limiteExcedido}
            className="rounded-lg bg-rose-700 px-3 py-2 text-xs font-semibold text-white hover:bg-rose-800 disabled:opacity-50">
            {salvando ? 'Excluindo…' : 'Excluir atividade'}
          </button>
        </div>
      </form>
    </dialog>,
    document.body,
  );
}
