import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { isAxiosError } from 'axios';
import { Loader2, Settings } from 'lucide-react';
import { atualizarEmailCliente, obterEmailCliente, type ContatoEmailDto } from '../../services/contatosService';

export function EmailPrincipal({ clienteId, email, onSaved }: {
  clienteId: string;
  email?: string | null;
  onSaved: () => Promise<void> | void;
}) {
  const [editando, setEditando] = useState(false);
  const botao = useRef<HTMLButtonElement>(null);
  email = email?.trim();
  const separador = email?.lastIndexOf('@') ?? -1;
  const link = email && separador > 0 && separador < email.length - 1
    ? `mailto:${encodeURIComponent(email.slice(0, separador))}@${encodeURIComponent(email.slice(separador + 1))}`
    : null;

  return (
    <div className="col-span-2 flex flex-col">
      <span className="text-[11px] text-slate-500 dark:text-slate-400">E-mail</span>
      <div className="mt-0.5 flex min-w-0 items-center gap-1.5">
        {link ? (
          <a href={link} className="min-w-0 wrap-anywhere text-xs font-semibold text-emerald-600 transition-colors hover:text-emerald-700 dark:text-emerald-400 dark:hover:text-emerald-300">
            {email}
          </a>
        ) : <span className="text-xs font-medium text-slate-800 dark:text-slate-200">—</span>}
        <button ref={botao} type="button" aria-label="Editar e-mail do cliente" title="Editar e-mail do cliente"
          aria-haspopup="dialog" onClick={() => setEditando(true)}
          className="inline-flex size-6 shrink-0 items-center justify-center rounded text-slate-500 transition-colors hover:bg-slate-200 hover:text-slate-800 focus-visible:ring-2 focus-visible:ring-indigo-500 dark:text-slate-400 dark:hover:bg-slate-700 dark:hover:text-slate-100">
          <Settings aria-hidden="true" className="size-3.5" />
        </button>
      </div>
      {editando && <EditorEmail clienteId={clienteId} onSaved={onSaved} onClose={() => {
        setEditando(false);
        botao.current?.focus();
      }} />}
    </div>
  );
}

function EditorEmail({ clienteId, onSaved, onClose }: {
  clienteId: string;
  onSaved: () => Promise<void> | void;
  onClose: () => void;
}) {
  const dialogo = useRef<HTMLDialogElement>(null);
  const tituloId = useId();
  const ajudaId = useId();
  const [dados, setDados] = useState<ContatoEmailDto | null>(null);
  const [email, setEmail] = useState('');
  const [salvando, setSalvando] = useState(false);
  const [erro, setErro] = useState('');

  useEffect(() => {
    const elemento = dialogo.current;
    elemento?.showModal();
    return () => elemento?.close();
  }, []);

  useEffect(() => {
    const consulta = new AbortController();
    obterEmailCliente(clienteId, consulta.signal).then((atual) => {
      if (consulta.signal.aborted) return;
      setDados(atual);
      setEmail(atual.emailCrm ?? '');
    }).catch(() => {
      if (!consulta.signal.aborted) setErro('Não foi possível carregar o e-mail. Feche e tente novamente.');
    });
    return () => consulta.abort();
  }, [clienteId]);

  function fechar() {
    dialogo.current?.close();
    onClose();
  }

  async function salvar(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!dados || salvando) return;

    setSalvando(true);
    setErro('');
    try {
      await atualizarEmailCliente(clienteId, email.trim());
    } catch (error) {
      const mensagem = isAxiosError(error) ? error.response?.data?.message : null;
      setErro(typeof mensagem === 'string' ? mensagem : 'Não foi possível salvar o e-mail. Tente novamente.');
      setSalvando(false);
      return;
    }
    try {
      await onSaved();
    } finally {
      fechar();
    }
  }

  return (
    <dialog ref={dialogo} aria-labelledby={tituloId}
      onCancel={(event) => { event.preventDefault(); if (!salvando) fechar(); }}
      className="m-auto w-[calc(100%-2rem)] max-w-sm rounded-2xl border border-slate-200 bg-white p-5 text-slate-900 shadow-xl backdrop:bg-slate-950/60 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100">
      <h2 id={tituloId} className="font-display text-base font-bold">Editar e-mail do cliente</h2>
      <form onSubmit={(event) => void salvar(event)} className="mt-3 space-y-3 text-sm">
        {!dados && !erro && <p role="status" className="flex items-center gap-2">
          <Loader2 aria-hidden="true" className="size-3.5 animate-spin" /> Carregando e-mail…
        </p>}
        {dados && (
          <>
            <label className="block space-y-1 font-medium">
              <span>E-mail no CRM</span>
              <input type="email" value={email} maxLength={254} disabled={salvando} aria-describedby={ajudaId}
                onChange={(event) => setEmail(event.target.value)}
                className="w-full rounded-lg border border-slate-300 bg-transparent px-3 py-2 focus-visible:ring-2 focus-visible:ring-indigo-500 dark:border-slate-600" />
            </label>
            <p id={ajudaId} className="text-xs text-slate-600 dark:text-slate-300">
              Deixe vazio para remover o e-mail do CRM e usar o e-mail do WebApólice, se houver.
              {!dados.emailCrm && dados.emailPrincipal && (
                <span className="mt-1 block wrap-anywhere">E-mail atual do WebApólice <strong>{dados.emailPrincipal}</strong></span>
              )}
            </p>
          </>
        )}
        {erro && <p role="alert" className="text-rose-700 dark:text-rose-300">{erro}</p>}
        <div className="flex justify-end gap-2">
          <button type="button" onClick={fechar} disabled={salvando}
            className="rounded-lg border border-slate-300 px-3 py-2 font-semibold hover:bg-slate-100 disabled:opacity-50 dark:border-slate-600 dark:hover:bg-slate-800">Cancelar</button>
          <button type="submit" disabled={!dados || salvando}
            className="inline-flex items-center gap-2 rounded-lg bg-indigo-600 px-3 py-2 font-semibold text-white hover:bg-indigo-700 disabled:opacity-50">
            {salvando ? <><Loader2 aria-hidden="true" className="size-3.5 animate-spin" /><span role="status">Salvando…</span></> : 'Salvar'}
          </button>
        </div>
      </form>
    </dialog>
  );
}
