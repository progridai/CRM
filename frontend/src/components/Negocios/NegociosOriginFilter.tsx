import { useEffect, useId, useRef, useState } from 'react';
import { ChevronDown } from 'lucide-react';

interface NegociosOriginFilterProps {
  options: string[];
  disparo?: boolean;
  selected: string[];
  onChange: (origins: string[]) => void;
}

export function NegociosOriginFilter({ options, selected, onChange, disparo = false }: NegociosOriginFilterProps) {
  const [open, setOpen] = useState(false);
  const [busca, setBusca] = useState('');
  const campoBusca = useRef<HTMLInputElement>(null);
  const filter = useRef<HTMLDivElement>(null);
  const trigger = useRef<HTMLButtonElement>(null);
  const panelId = useId();
  const summary = selected.length === 0 ? (disparo ? 'Todos os estipulantes' : 'Todas')
    : selected.length === 1 ? selected[0]
    : `${selected.length} ${disparo ? 'selecionados' : 'selecionadas'}`;
  const termo = busca.trim().toLocaleLowerCase('pt-BR');
  const resultados = options.filter(origem => origem.toLocaleLowerCase('pt-BR').includes(termo));

  useEffect(() => {
    if (!open) return;
    campoBusca.current?.focus();

    function closeOnOutsideClick(event: PointerEvent) {
      if (event.target instanceof Node && !filter.current?.contains(event.target)) setOpen(false);
    }

    document.addEventListener('pointerdown', closeOnOutsideClick);
    return () => document.removeEventListener('pointerdown', closeOnOutsideClick);
  }, [open]);

  return (
    <div
      ref={filter}
      className={disparo ? 'relative min-w-0 sm:col-span-2 xl:col-span-1' : '2xl:relative'}
      onBlur={(event) => {
        if (event.relatedTarget && !event.currentTarget.contains(event.relatedTarget)) setOpen(false);
      }}
      onKeyDown={(event) => {
        if (!open || event.key !== 'Escape') return;
        event.stopPropagation();
        setOpen(false);
        trigger.current?.focus();
      }}
    >
      <button
        ref={trigger}
        type="button"
        aria-expanded={open}
        aria-controls={open ? panelId : undefined}
        aria-label={`Filtrar por ${disparo ? 'estipulante' : 'origem'}: ${summary}`}
        onClick={() => { setBusca(''); setOpen(!open); }}
        className={disparo
          ? 'flex h-9 w-full items-center justify-between gap-2 rounded-xl border border-slate-200 bg-white px-3 text-xs outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950'
          : 'flex h-8 cursor-pointer items-center gap-1.5 rounded-lg border border-slate-200/80 bg-slate-50 px-2.5 text-xs dark:border-slate-700/80 dark:bg-slate-800/80'}
      >
        {!disparo && <span className="text-slate-400">Origem:</span>}
        <span className={`min-w-0 truncate text-slate-800 dark:text-slate-100 ${disparo ? '' : 'max-w-36 font-semibold'}`} title={summary}>
          {summary}
        </span>
        <ChevronDown aria-hidden="true" className="h-3.5 w-3.5 shrink-0 text-slate-500 dark:text-slate-400" />
      </button>
      {open && (
        <div id={panelId} className={`absolute top-full z-30 mt-1 rounded-lg border border-slate-200 bg-white p-2 shadow-lg dark:border-slate-700 dark:bg-slate-900 ${disparo
          ? 'right-0 w-full xl:w-md'
          : 'inset-x-3 max-w-md 2xl:inset-x-auto 2xl:left-0 2xl:w-md'}`}>
          <div className="flex items-center justify-between gap-2 px-2 pb-2 text-xs">
            <span className="font-semibold text-slate-800 dark:text-slate-100">{disparo ? 'Estipulantes' : 'Origens'}</span>
            <button
              type="button"
              onClick={() => { if (selected.length) onChange([]); }}
              className="cursor-pointer font-semibold text-indigo-600 hover:underline dark:text-indigo-400"
            >
              Limpar seleção
            </button>
          </div>
          <input ref={campoBusca} type="search" value={busca} onChange={event => setBusca(event.target.value)}
            aria-label={disparo ? 'Buscar estipulante' : 'Buscar origem'}
            placeholder={disparo ? 'Buscar estipulante' : 'Buscar origem'}
            className="mb-2 h-8 w-full rounded-lg border border-slate-200 px-2 text-xs outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950"
          />
          <fieldset className="max-h-64 overflow-y-auto overscroll-contain border-t border-slate-200 pt-1 dark:border-slate-700">
            <legend className="sr-only">{disparo ? 'Estipulantes disponíveis' : 'Origens disponíveis'}</legend>
            {resultados.length === 0 && <p className="px-2 py-1.5 text-xs text-slate-500 dark:text-slate-400">
              {disparo ? 'Nenhum estipulante encontrado.' : 'Nenhuma origem encontrada.'}
            </p>}
            {resultados.map((origin) => (
              <label key={origin} className="flex cursor-pointer items-start gap-2 rounded-md px-2 py-1.5 text-xs text-slate-700 hover:bg-slate-100 dark:text-slate-200 dark:hover:bg-slate-800">
                <input
                  type="checkbox"
                  checked={selected.includes(origin)}
                  onChange={(event) => onChange(event.target.checked
                    ? [...selected, origin]
                    : selected.filter((item) => item !== origin))}
                  className="mt-0.5 h-3.5 w-3.5 shrink-0 accent-indigo-600"
                />
                <span className="min-w-0 break-words">{origin}</span>
              </label>
            ))}
          </fieldset>
        </div>
      )}
    </div>
  );
}
