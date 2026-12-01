import { History } from 'lucide-react';
import { formatarDataVersao, historicoVersoes, rotulosCategorias, type Versao } from '../data/historicoVersoes';

function VersaoCard({ versao, data, titulo, itens }: Versao) {
  const dataFormatada = formatarDataVersao(data);

  return (
    <article className="space-y-4 rounded-2xl border border-slate-200 bg-white p-4 shadow-2xs sm:p-5 dark:border-slate-800 dark:bg-slate-900">
      <div className="space-y-1 wrap-break-word">
        <h2 className="font-display text-lg font-bold text-slate-900 dark:text-slate-100">
          {versao ? `v${versao}` : <time dateTime={data}>{dataFormatada}</time>}
        </h2>
        {versao && (
          <time dateTime={data} className="block text-xs text-slate-600 dark:text-slate-400">
            {dataFormatada}
          </time>
        )}
        {titulo && <p className="text-sm font-semibold text-slate-800 dark:text-slate-200">{titulo}</p>}
      </div>

      {Object.entries(rotulosCategorias).map(([categoria, rotulo]) => {
        const itensDaCategoria = itens.filter((item) => item.categoria === categoria);
        if (itensDaCategoria.length === 0) return null;

        const coresSelo = categoria === 'outros'
          ? 'bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-300'
          : 'bg-indigo-50 text-indigo-700 dark:bg-indigo-950/60 dark:text-indigo-300';

        return (
          <div key={categoria} className="space-y-2 border-t border-slate-100 pt-4 dark:border-slate-800">
            <h3 className={`w-fit rounded-full px-2.5 py-1 text-xs font-semibold ${coresSelo}`}>
              {rotulo}
            </h3>
            <ul className="list-disc space-y-1 pl-5 text-sm wrap-break-word text-slate-700 dark:text-slate-300">
              {itensDaCategoria.map(({ texto }, indice) => <li key={indice}>{texto}</li>)}
            </ul>
          </div>
        );
      })}
    </article>
  );
}

export function HistoricoVersoesPage() {
  return (
    <div className="mx-auto w-full max-w-6xl space-y-5">
      <div className="flex flex-wrap items-start gap-3 sm:flex-nowrap">
        <span className="flex h-11 w-11 shrink-0 items-center justify-center rounded-2xl bg-indigo-100 text-indigo-700 dark:bg-indigo-950 dark:text-indigo-300">
          <History aria-hidden="true" className="h-5 w-5" />
        </span>
        <div className="min-w-0">
          <h1 className="font-display text-2xl font-bold tracking-tight wrap-break-word text-slate-900 dark:text-slate-100">
            Histórico de versões
          </h1>
          <p className="mt-0.5 text-xs text-slate-600 dark:text-slate-400">
            Novidades, melhorias e correções do CRM Progrid+.
          </p>
        </div>
      </div>

      {historicoVersoes.length === 0 ? (
        <div className="rounded-2xl border border-slate-200 bg-white p-4 shadow-2xs sm:p-5 dark:border-slate-800 dark:bg-slate-900">
          <p className="text-sm font-semibold text-slate-900 dark:text-slate-100">Ainda não há versões registradas.</p>
          <p className="mt-1 text-sm text-slate-600 dark:text-slate-400">As atualizações aparecerão aqui.</p>
        </div>
      ) : (
        historicoVersoes.map((versao) => <VersaoCard key={versao.versao ?? versao.data} {...versao} />)
      )}
    </div>
  );
}
