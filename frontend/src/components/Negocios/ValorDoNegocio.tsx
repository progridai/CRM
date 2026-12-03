import { isAxiosError } from 'axios';
import { Pencil } from 'lucide-react';
import { useId, useRef, useState, type FormEvent } from 'react';
import { alterarValor, type NegocioDto } from '../../services/negociosService';
import { formatarMoedaInput, formatCurrency, parseMoeda } from '../../utils';

interface ValorDoNegocioProps {
  negocio: NegocioDto;
  podeAlterar: boolean;
  onAtualizado: () => Promise<void>;
}

export function ValorDoNegocio({ negocio, podeAlterar, onAtualizado }: ValorDoNegocioProps) {
  const [aberto, setAberto] = useState(false);
  const [entrada, setEntrada] = useState('');
  const [erro, setErro] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);
  const enviando = useRef(false);
  const botaoEditar = useRef<HTMLButtonElement>(null);
  const editorId = useId();

  const valor = parseMoeda(entrada);
  const valorValido = valor > 0 && valor <= 999_999_999_999.99;
  const podeConfirmar = valorValido && valor !== negocio.valor;

  const fechar = () => {
    setAberto(false);
    botaoEditar.current?.focus();
  };

  const abrir = () => {
    setEntrada(formatarMoedaInput(negocio.valor.toFixed(2)));
    setErro(null);
    setAberto(true);
  };

  const confirmar = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!podeAlterar || !podeConfirmar || enviando.current) return;

    enviando.current = true;
    setSalvando(true);
    setErro(null);
    try {
      await alterarValor(negocio.publicId, valor);
    } catch (error) {
      const resposta = isAxiosError<{ message?: string }>(error) ? error.response : undefined;
      setErro(resposta?.status === 403
        ? 'Você não tem permissão para alterar o valor.'
        : resposta?.data?.message ?? 'Não foi possível alterar o valor do negócio.');
      return;
    } finally {
      enviando.current = false;
      setSalvando(false);
    }

    fechar();
    await onAtualizado();
  };

  return (
    <div className="min-w-0">
      <span className="block text-xs font-medium text-slate-500 dark:text-slate-400">Valor deste negócio</span>
      <div className="flex items-center gap-1.5">
        <span className="font-display text-3xl font-bold tracking-tight text-[#5A52FF] dark:text-indigo-400">
          {formatCurrency(negocio.valor)}
        </span>
        {podeAlterar && (
          <button
            ref={botaoEditar}
            type="button"
            onClick={aberto ? fechar : abrir}
            disabled={salvando}
            aria-expanded={aberto}
            aria-controls={aberto ? editorId : undefined}
            aria-label="Alterar valor do negócio"
            title="Alterar valor do negócio"
            className="inline-flex size-6 shrink-0 items-center justify-center rounded text-slate-500 transition-colors hover:bg-slate-200 hover:text-slate-800 focus-visible:ring-2 focus-visible:ring-indigo-500 dark:text-slate-400 dark:hover:bg-slate-700 dark:hover:text-slate-100"
          >
            <Pencil aria-hidden="true" className="size-3.5" />
          </button>
        )}
      </div>
      {podeAlterar && aberto && (
        <form
          id={editorId}
          onSubmit={confirmar}
          onKeyDown={event => {
            if (event.key === 'Escape' && !salvando) fechar();
          }}
          className="mt-2 flex w-56 max-w-full flex-col gap-2 rounded-lg border border-slate-200 bg-white p-2 dark:border-slate-700 dark:bg-slate-900"
        >
          <label className="flex flex-col gap-1 text-xs font-medium text-slate-600 dark:text-slate-300">
            Novo valor (R$)
            <input
              autoFocus
              type="text"
              inputMode="numeric"
              disabled={salvando}
              value={entrada}
              onChange={event => {
                setEntrada(formatarMoedaInput(event.target.value));
                setErro(null);
              }}
              placeholder="0,00"
              className="min-w-0 rounded-md border border-slate-200 bg-white p-1.5 text-sm text-slate-800 dark:border-slate-700 dark:bg-slate-800 dark:text-slate-100"
            />
          </label>
          {entrada && !valorValido && (
            <p className="text-xs text-slate-500 dark:text-slate-400">Informe um valor de R$ 0,01 a R$ 999.999.999.999,99.</p>
          )}
          {erro && <p role="alert" className="text-xs text-rose-600 dark:text-rose-400">{erro}</p>}
          <div className="flex justify-end gap-1">
            <button type="button" onClick={fechar} disabled={salvando} className="rounded px-2 py-1 text-xs text-slate-600 dark:text-slate-300">
              Cancelar
            </button>
            <button
              type="submit"
              disabled={!podeConfirmar || salvando}
              className="rounded bg-indigo-600 px-2 py-1 text-xs font-semibold text-white hover:bg-indigo-700 disabled:opacity-50"
            >
              {salvando ? 'Salvando…' : 'Confirmar'}
            </button>
          </div>
        </form>
      )}
    </div>
  );
}
