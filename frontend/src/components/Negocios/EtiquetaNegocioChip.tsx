import { Plus, Tag } from 'lucide-react';
import { classeEtiqueta, type EtiquetaNegocio } from './etiquetasNegocio';

const revelarNoKanban = 'opacity-0 group-hover/card:opacity-100 focus:opacity-100 [@media(hover:none)]:opacity-100';

function MarcadorAdicionarEtiqueta({ emLote = false }: { emLote?: boolean }) {
  return (
    <span className={`inline-flex items-center gap-0.5 whitespace-nowrap rounded border border-dashed px-1.5 py-0.5 text-[10px] text-slate-600 dark:text-slate-300 ${
      emLote ? 'border-indigo-300 dark:border-indigo-600' : 'border-slate-300 dark:border-slate-600'
    }`}>
      <Tag aria-hidden="true" className="size-2.5" />
      <Plus aria-hidden="true" className="size-2.5" />
      {emLote ? 'Tag todas' : 'Tag'}
    </span>
  );
}

export function EtiquetaNegocioChip({ etiqueta }: { etiqueta: EtiquetaNegocio }) {
  return (
    <span title={etiqueta.nome} className={`inline-block min-w-0 max-w-full truncate rounded border px-1.5 py-0.5 text-[10px] font-semibold ${classeEtiqueta(etiqueta)}`}>
      {etiqueta.nome}
    </span>
  );
}

export function BotaoEtiquetaNegocio({ etiqueta, rotulo, aoClicar, noKanban = false }: {
  etiqueta?: EtiquetaNegocio | null;
  rotulo: string;
  aoClicar: () => void;
  noKanban?: boolean;
}) {
  return (
    <button
      type="button"
      title={etiqueta ? etiqueta.nome : 'Adicionar etiqueta'}
      aria-label={rotulo}
      onMouseDown={event => {
        if (!noKanban) return;
        event.preventDefault();
        event.currentTarget.focus();
      }}
      onDragStart={event => { event.preventDefault(); event.stopPropagation(); }}
      onClick={event => { event.stopPropagation(); aoClicar(); }}
      className={`flex min-w-0 max-w-full shrink cursor-pointer items-center gap-0.5 rounded focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-500 ${!etiqueta && noKanban
        ? revelarNoKanban
        : ''}`}
    >
      {etiqueta ? <EtiquetaNegocioChip etiqueta={etiqueta} /> : <MarcadorAdicionarEtiqueta />}
    </button>
  );
}

export function BotaoEtiquetaGrupo({ aberto, aoClicar }: {
  aberto: boolean;
  aoClicar: () => void;
}) {
  const titulo = 'Aplicar etiqueta em todas as parcelas deste card';

  return (
    <button
      type="button"
      title={titulo}
      aria-label={titulo}
      aria-haspopup="dialog"
      aria-expanded={aberto}
      onMouseDown={event => { event.preventDefault(); event.currentTarget.focus(); }}
      onDragStart={event => { event.preventDefault(); event.stopPropagation(); }}
      onClick={event => { event.stopPropagation(); aoClicar(); }}
      className={`absolute -top-[3px] left-1/2 z-10 flex -translate-x-1/2 -translate-y-1/2 cursor-pointer rounded focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-500 ${aberto
        ? 'opacity-100'
        : `${revelarNoKanban} pointer-events-none group-hover/card:pointer-events-auto focus:pointer-events-auto [@media(hover:none)]:pointer-events-auto`}`}
    >
      <MarcadorAdicionarEtiqueta emLote />
    </button>
  );
}
