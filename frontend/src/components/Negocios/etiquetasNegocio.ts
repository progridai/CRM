export const paletaEtiquetas = {
  indigo: { nome: 'Índigo', amostra: 'bg-indigo-600', chip: 'border-indigo-200 bg-indigo-50 text-indigo-800 dark:border-indigo-700 dark:bg-indigo-950 dark:text-indigo-200' },
  azul: { nome: 'Azul', amostra: 'bg-sky-500', chip: 'border-sky-200 bg-sky-50 text-sky-800 dark:border-sky-700 dark:bg-sky-950 dark:text-sky-200' },
  verde: { nome: 'Verde', amostra: 'bg-emerald-600', chip: 'border-emerald-200 bg-emerald-50 text-emerald-800 dark:border-emerald-700 dark:bg-emerald-950 dark:text-emerald-200' },
  ambar: { nome: 'Laranja', amostra: 'bg-amber-500', chip: 'border-amber-200 bg-amber-50 text-amber-900 dark:border-amber-700 dark:bg-amber-950 dark:text-amber-200' },
  roxo: { nome: 'Roxo', amostra: 'bg-purple-600', chip: 'border-purple-200 bg-purple-50 text-purple-800 dark:border-purple-700 dark:bg-purple-950 dark:text-purple-200' },
  rosa: { nome: 'Rosa', amostra: 'bg-rose-600', chip: 'border-rose-200 bg-rose-50 text-rose-800 dark:border-rose-700 dark:bg-rose-950 dark:text-rose-200' },
  turquesa: { nome: 'Turquesa', amostra: 'bg-teal-600', chip: 'border-teal-200 bg-teal-50 text-teal-800 dark:border-teal-700 dark:bg-teal-950 dark:text-teal-200' },
  cinza: { nome: 'Cinza', amostra: 'bg-slate-500', chip: 'border-slate-200 bg-slate-100 text-slate-800 dark:border-slate-600 dark:bg-slate-800 dark:text-slate-200' },
} as const;

export type CorEtiqueta = keyof typeof paletaEtiquetas;

export interface EtiquetaNegocio {
  publicId: string;
  nome: string;
  cor: CorEtiqueta;
}

export function classeEtiqueta(etiqueta: EtiquetaNegocio): string {
  return (paletaEtiquetas[etiqueta.cor] ?? paletaEtiquetas.cinza).chip;
}

export const SEM_ETIQUETA = 'sem-etiqueta';

export function correspondeFiltroEtiqueta(etiqueta: EtiquetaNegocio | null | undefined, filtro: string): boolean {
  if (!filtro) return true;
  return filtro === SEM_ETIQUETA ? !etiqueta : etiqueta?.publicId === filtro;
}

export function listarEtiquetasDosNegocios(negocios: { etiqueta?: EtiquetaNegocio | null }[]): EtiquetaNegocio[] {
  const unicas = new Map<string, EtiquetaNegocio>();
  for (const { etiqueta } of negocios) {
    if (etiqueta) unicas.set(etiqueta.publicId, etiqueta);
  }
  return [...unicas.values()].sort((a, b) => a.nome.localeCompare(b.nome, 'pt-BR'));
}

export function etiquetaComumDosNegocios(negocios: readonly { etiqueta?: EtiquetaNegocio | null }[]) {
  const etiqueta = negocios[0]?.etiqueta;
  return etiqueta && negocios.every(item => item.etiqueta?.publicId === etiqueta.publicId) ? etiqueta : null;
}

export async function alterarEtiquetasDosNegocios(
  ids: readonly string[],
  alterar: (id: string) => Promise<void>,
) {
  const negocios = [...new Set(ids)];
  const limiteSimultaneo = 4;
  let falhas = 0;
  for (let inicio = 0; inicio < negocios.length; inicio += limiteSimultaneo) {
    const resultados = await Promise.allSettled(negocios.slice(inicio, inicio + limiteSimultaneo).map(async id => alterar(id)));
    falhas += resultados.filter(resultado => resultado.status === 'rejected').length;
  }
  return { total: negocios.length, falhas };
}
