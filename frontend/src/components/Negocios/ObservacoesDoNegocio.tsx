import { isAxiosError } from 'axios';
import { FileText, Pencil } from 'lucide-react';
import { useId, useRef, useState, type FormEvent } from 'react';
import { alterarNotas, type NegocioDto } from '../../services/negociosService';

const LIMITE_NOTAS = 2000;

interface ObservacoesDoNegocioProps {
  negocio: NegocioDto;
  somenteLeitura?: boolean;
  onAtualizado: () => Promise<void>;
}

export function ObservacoesDoNegocio({ negocio, onAtualizado, somenteLeitura = false }: ObservacoesDoNegocioProps) {
  const [aberto, setAberto] = useState(false);
  const [entrada, setEntrada] = useState('');
  const [erro, setErro] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);
  const enviando = useRef(false);
  const botaoEditar = useRef<HTMLButtonElement>(null);
  const editorId = useId();

  const notasAtuais = negocio.notas?.trim() || null;
  const novasNotas = entrada.trim() || null;
  const podeSalvar = entrada.length <= LIMITE_NOTAS && novasNotas !== notasAtuais;

  const fechar = () => {
    setAberto(false);
    botaoEditar.current?.focus();
  };

  const abrir = () => {
    setEntrada(negocio.notas ?? '');
    setErro(null);
    setAberto(true);
  };

  const salvar = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!podeSalvar || enviando.current) return;

    enviando.current = true;
    setSalvando(true);
    setErro(null);
    try {
      await alterarNotas(negocio.publicId, novasNotas);
    } catch (error) {
      const resposta = isAxiosError<{ message?: string }>(error) ? error.response : undefined;
      setErro(resposta?.data?.message ?? 'Não foi possível salvar as observações.');
      return;
    } finally {
      enviando.current = false;
      setSalvando(false);
    }

    fechar();
    await onAtualizado();
  };

  return (
    <div className="col-span-2 mt-1 flex flex-col gap-1.5 border-t border-slate-200/70 pt-3 dark:border-slate-700/70">
      <div className="flex items-center gap-1.5 text-slate-500 dark:text-slate-400">
        <FileText className="size-3.5" aria-hidden="true" />
        <span className="text-[11px] font-medium">Observação desta competência</span>
        {!somenteLeitura && <button
          ref={botaoEditar}
          type="button"
          onClick={aberto ? fechar : abrir}
          disabled={salvando}
          aria-expanded={aberto}
          aria-controls={aberto ? editorId : undefined}
          aria-label="Editar observação desta competência"
          title="Editar observação desta competência"
          className="inline-flex size-6 shrink-0 items-center justify-center rounded text-slate-500 transition-colors hover:bg-slate-200 hover:text-slate-800 focus-visible:ring-2 focus-visible:ring-indigo-500 dark:text-slate-400 dark:hover:bg-slate-700 dark:hover:text-slate-100"
        >
          <Pencil aria-hidden="true" className="size-3.5" />
        </button>}
      </div>
      {aberto && !somenteLeitura ? (
        <form
          id={editorId}
          onSubmit={salvar}
          onKeyDown={event => {
            if (event.key === 'Escape' && !salvando) fechar();
          }}
          className="flex flex-col gap-2"
        >
          <textarea
            autoFocus
            aria-label="Observação desta competência"
            rows={4}
            maxLength={LIMITE_NOTAS}
            disabled={salvando}
            value={entrada}
            onChange={event => {
              setEntrada(event.target.value);
              setErro(null);
            }}
            className="w-full resize-y rounded-lg border border-slate-200 bg-white px-3 py-2.5 text-xs leading-relaxed text-slate-700 focus-visible:outline-2 focus-visible:outline-indigo-500 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200"
          />
          <p className={`text-right text-[11px] tabular-nums ${
            entrada.length > LIMITE_NOTAS ? 'text-rose-600 dark:text-rose-400' : 'text-slate-500 dark:text-slate-400'
          }`}>
            {entrada.length}/{LIMITE_NOTAS}
          </p>
          {erro && <p role="alert" className="text-xs text-rose-600 dark:text-rose-400">{erro}</p>}
          <div className="flex justify-end gap-1">
            <button type="button" onClick={fechar} disabled={salvando} className="rounded px-2 py-1 text-xs text-slate-600 dark:text-slate-300">
              Cancelar
            </button>
            <button
              type="submit"
              disabled={!podeSalvar || salvando}
              className="rounded bg-indigo-600 px-2 py-1 text-xs font-semibold text-white hover:bg-indigo-700 disabled:opacity-50"
            >
              {salvando ? 'Salvando…' : 'Salvar'}
            </button>
          </div>
        </form>
      ) : (
        <div className={`min-h-16 rounded-lg border px-3 py-2.5 text-xs leading-relaxed ${
          notasAtuais
            ? 'border-slate-200 bg-white text-slate-700 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200'
            : 'border-dashed border-slate-200 bg-white/60 text-slate-400 dark:border-slate-700 dark:bg-slate-900/50 dark:text-slate-500'
        }`}>
          <p className="whitespace-pre-wrap break-words">{notasAtuais || 'Nenhuma observação informada.'}</p>
        </div>
      )}
    </div>
  );
}
