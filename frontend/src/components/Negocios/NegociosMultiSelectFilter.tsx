import { useEffect, useId, useRef, useState } from 'react';
import { ChevronDown } from 'lucide-react';

interface NegociosMultiSelectFilterProps {
  options: { value: string; label: string }[];
  selected: string[];
  onChange: (values: string[]) => void;
  label?: string;
  ariaLabel: string;
  title: string;
  emptyMessage: string;
  searchLabel?: string;
  allLabel?: string;
  selectedLabel?: string;
  disparo?: boolean;
}

export function NegociosMultiSelectFilter({
  options, selected, onChange, label, ariaLabel, title, emptyMessage, searchLabel,
  allLabel = 'Todas', selectedLabel = 'selecionadas', disparo = false,
}: NegociosMultiSelectFilterProps) {
  const [open, setOpen] = useState(false);
  const [busca, setBusca] = useState('');
  const campoBusca = useRef<HTMLInputElement>(null);
  const filter = useRef<HTMLDivElement>(null);
  const trigger = useRef<HTMLButtonElement>(null);
  const panelId = useId();
  const summary = selected.length === 0 ? allLabel
    : selected.length === 1 ? options.find(option => option.value === selected[0])?.label ?? selected[0]
    : `${selected.length} ${selectedLabel}`;
  const termo = busca.trim().toLocaleLowerCase('pt-BR');
  const resultados = options.filter(option => option.label.toLocaleLowerCase('pt-BR').includes(termo));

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
        aria-label={`${ariaLabel}: ${summary}`}
        onClick={() => { setBusca(''); setOpen(!open); }}
        className={disparo
          ? 'flex h-9 w-full items-center justify-between gap-2 rounded-xl border border-slate-200 bg-white px-3 text-xs outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950'
          : 'flex h-8 cursor-pointer items-center gap-1.5 rounded-lg border border-slate-200/80 bg-slate-50 px-2.5 text-xs dark:border-slate-700/80 dark:bg-slate-800/80'}
      >
        {label && <span className="text-slate-400">{label}:</span>}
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
            <span className="font-semibold text-slate-800 dark:text-slate-100">{title}</span>
            <button
              type="button"
              onClick={() => { if (selected.length) onChange([]); }}
              className="cursor-pointer font-semibold text-indigo-600 hover:underline dark:text-indigo-400"
            >
              Limpar seleção
            </button>
          </div>
          {searchLabel && (
            <input ref={campoBusca} type="search" value={busca} onChange={event => setBusca(event.target.value)}
              aria-label={searchLabel}
              placeholder={searchLabel}
              className="mb-2 h-8 w-full rounded-lg border border-slate-200 px-2 text-xs outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950"
            />
          )}
          <fieldset className="max-h-64 overflow-y-auto overscroll-contain border-t border-slate-200 pt-1 dark:border-slate-700">
            <legend className="sr-only">{title} disponíveis</legend>
            {resultados.length === 0 && <p className="px-2 py-1.5 text-xs text-slate-500 dark:text-slate-400">
              {emptyMessage}
            </p>}
            {resultados.map(({ value, label: optionLabel }) => (
              <label key={value} className="flex cursor-pointer items-start gap-2 rounded-md px-2 py-1.5 text-xs text-slate-700 hover:bg-slate-100 dark:text-slate-200 dark:hover:bg-slate-800">
                <input
                  type="checkbox"
                  checked={selected.includes(value)}
                  onChange={(event) => onChange(event.target.checked
                    ? [...selected, value]
                    : selected.filter((item) => item !== value))}
                  className="mt-0.5 h-3.5 w-3.5 shrink-0 accent-indigo-600"
                />
                <span className="min-w-0 break-words">{optionLabel}</span>
              </label>
            ))}
          </fieldset>
        </div>
      )}
    </div>
  );
}
