import { Plus, Tag } from 'lucide-react';
import { classeEtiqueta, etiquetaComumDosNegocios, type EtiquetaNegocio } from './etiquetasNegocio';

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
        ? 'opacity-0 group-hover/card:opacity-100 focus:opacity-100 [@media(hover:none)]:opacity-100'
        : ''}`}
    >
      {etiqueta ? <EtiquetaNegocioChip etiqueta={etiqueta} /> : (
        <span className="inline-flex items-center gap-0.5 whitespace-nowrap rounded border border-dashed border-slate-300 px-1.5 py-0.5 text-[10px] text-slate-600 dark:border-slate-600 dark:text-slate-300">
          <Tag aria-hidden="true" className="size-2.5" />
          <Plus aria-hidden="true" className="size-2.5" />
          Tag
        </span>
      )}
    </button>
  );
}

export function BotaoEtiquetaGrupo({ negocios, aoClicar }: {
  negocios: readonly { etiqueta?: EtiquetaNegocio | null }[];
  aoClicar: () => void;
}) {
  const etiqueta = etiquetaComumDosNegocios(negocios);
  const titulo = 'Aplicar etiqueta em todas as parcelas deste card';

  return (
    <button
      type="button"
      title={titulo}
      aria-label={etiqueta ? `${titulo}. Etiqueta atual: ${etiqueta.nome}` : titulo}
      aria-haspopup="dialog"
      onMouseDown={event => { event.preventDefault(); event.currentTarget.focus(); }}
      onDragStart={event => { event.preventDefault(); event.stopPropagation(); }}
      onClick={event => { event.stopPropagation(); aoClicar(); }}
      className="inline-flex min-w-0 max-w-full cursor-pointer items-center gap-1 self-start rounded-md border border-indigo-200 bg-indigo-50 px-1.5 py-0.5 text-[10px] font-semibold text-indigo-700 hover:bg-indigo-100 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-500 dark:border-indigo-800 dark:bg-indigo-950/60 dark:text-indigo-300 dark:hover:bg-indigo-900/60"
    >
      <Tag aria-hidden="true" className="size-3 shrink-0" />
      {etiqueta ? <EtiquetaNegocioChip etiqueta={etiqueta} /> : '+ Tag todas'}
    </button>
  );
}
