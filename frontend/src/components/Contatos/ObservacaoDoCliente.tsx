import { isAxiosError } from 'axios';
import { FileText, Pencil } from 'lucide-react';
import { useId, useRef, useState, type FormEvent } from 'react';
import { salvarObservacaoCliente, type ClienteObservacao } from '../../services/contatosService';
import { autoriaDaObservacao, LIMITE_OBSERVACAO_CLIENTE, observacaoPodeSalvar, textoDaObservacao } from './observacaoCliente';

interface Props {
  clienteId: string;
  observacao?: ClienteObservacao | null;
  onSalvo: (observacao: ClienteObservacao | null) => void;
  mostrarEditor?: boolean;
}

export function ObservacaoDoCliente({ clienteId, observacao, onSalvo, mostrarEditor = false }: Props) {
  const campoId = useId();
  const botaoEditar = useRef<HTMLButtonElement>(null);
  const enviando = useRef(false);
  const [rascunho, setRascunho] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);
  const [erro, setErro] = useState<string>();

  const editando = mostrarEditor || rascunho !== null;
  const texto = rascunho ?? observacao?.texto ?? '';
  const podeSalvar = observacaoPodeSalvar(texto, observacao);

  function cancelar() {
    setRascunho(null);
    setErro(undefined);
    botaoEditar.current?.focus();
  }

  async function salvar(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!podeSalvar || enviando.current) return;

    enviando.current = true;
    setSalvando(true);
    setErro(undefined);
    try {
      onSalvo(await salvarObservacaoCliente(clienteId, textoDaObservacao(texto)));
      cancelar();
    } catch (falha) {
      const resposta = isAxiosError<{ message?: string }>(falha) ? falha.response : undefined;
      setErro(resposta?.data?.message ?? 'Não foi possível salvar a observação do cliente.');
    } finally {
      enviando.current = false;
      setSalvando(false);
    }
  }

  return (
    <section className="w-full space-y-1.5 rounded-xl border border-indigo-100 bg-indigo-50/50 p-3 dark:border-indigo-900 dark:bg-indigo-950/30">
      <div className="flex items-center gap-1.5 text-xs font-semibold text-slate-800 dark:text-slate-100">
        <FileText className="size-3.5 shrink-0 text-indigo-600 dark:text-indigo-300" aria-hidden="true" />
        {editando ? <label htmlFor={campoId}>Observação do cliente</label> : <h3>Observação do cliente</h3>}
        {!mostrarEditor && (
          <button ref={botaoEditar} type="button" aria-label="Editar observação do cliente"
            aria-expanded={editando} aria-controls={editando ? campoId : undefined} disabled={salvando}
            onClick={() => editando ? cancelar() : setRascunho(texto)}
            className="rounded p-1 text-slate-500 hover:bg-indigo-100 focus-visible:ring-2 focus-visible:ring-indigo-500 dark:text-slate-400 dark:hover:bg-indigo-900"
          >
            <Pencil className="size-3.5" aria-hidden="true" />
          </button>
        )}
      </div>
      {editando ? (
        <form onSubmit={salvar} className="space-y-2">
          <textarea id={campoId} autoFocus={!mostrarEditor} rows={3} value={texto}
            maxLength={LIMITE_OBSERVACAO_CLIENTE} disabled={salvando}
            onChange={event => { setRascunho(event.target.value); setErro(undefined); }}
            className="block w-full resize-y rounded-lg border border-slate-200 bg-white px-2.5 py-2 text-xs text-slate-800 focus-visible:ring-2 focus-visible:ring-indigo-500 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100"
          />
          {erro && <p role="alert" className="text-xs text-rose-700 dark:text-rose-300">{erro}</p>}
          <div className="flex items-center justify-end gap-2">
            <span className="mr-auto text-[11px] tabular-nums text-slate-500 dark:text-slate-400">{texto.length}/{LIMITE_OBSERVACAO_CLIENTE}</span>
            {!mostrarEditor && (
              <button type="button" onClick={cancelar} disabled={salvando}
                className="rounded px-2 py-1 text-xs text-slate-600 dark:text-slate-300">Cancelar</button>
            )}
            <button type="submit" disabled={!podeSalvar || salvando}
              className="rounded bg-indigo-600 px-2 py-1 text-xs font-semibold text-white hover:bg-indigo-700 disabled:opacity-50">
              {salvando ? 'Salvando…' : 'Salvar'}
            </button>
          </div>
        </form>
      ) : (
        <p className="max-h-24 overflow-y-auto whitespace-pre-wrap wrap-anywhere text-xs text-slate-700 dark:text-slate-200">
          {observacao?.texto ?? 'Nenhuma observação do cliente.'}
        </p>
      )}
      {observacao && <p className="text-[11px] text-slate-500 dark:text-slate-400">{autoriaDaObservacao(observacao)}</p>}
    </section>
  );
}
