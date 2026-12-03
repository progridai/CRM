import { useEffect, useRef, useState } from 'react';
import { History, X } from 'lucide-react';
import { formatarDataVersao, historicoVersoes, rotulosCategorias, type ImagemVersao, type ItemVersao, type Versao } from '../data/historicoVersoes';

function PrintAmpliado({ imagem, alt, fechar }: { imagem: ImagemVersao; alt: string; fechar: () => void }) {
  const dialogoRef = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    const dialogo = dialogoRef.current;
    dialogo?.showModal();
    return () => dialogo?.close();
  }, []);

  const fecharDialogo = () => {
    dialogoRef.current?.close();
    fechar();
  };

  return (
    <dialog
      ref={dialogoRef}
      aria-label="Print ampliado"
      onCancel={(evento) => {
        evento.preventDefault();
        fecharDialogo();
      }}
      onClick={(evento) => {
        if (evento.target === evento.currentTarget) fecharDialogo();
      }}
      className="m-auto max-h-[90dvh] w-max max-w-[calc(100%-2rem)] overflow-y-auto rounded-xl border border-slate-200 bg-white p-3 text-slate-700 shadow-xl backdrop:bg-slate-950/75 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200"
    >
      <div className="mb-2 flex justify-end">
        <button
          type="button"
          aria-label="Fechar print ampliado"
          onClick={fecharDialogo}
          className="cursor-pointer rounded-lg p-2 hover:bg-slate-100 focus-visible:outline-2 focus-visible:outline-indigo-500 dark:hover:bg-slate-800"
        >
          <X aria-hidden="true" className="size-4" />
        </button>
      </div>
      <figure>
        <img src={imagem.src} alt={alt} className="mx-auto max-h-[75dvh] max-w-full rounded-lg object-contain" />
        {imagem.legenda && <figcaption className="mt-2 wrap-break-word text-sm">{imagem.legenda}</figcaption>}
      </figure>
    </dialog>
  );
}

function NotaVersao({ titulo, texto, imagens }: ItemVersao) {
  const [imagemAberta, setImagemAberta] = useState<ImagemVersao | null>(null);
  const resumo = titulo || texto;
  const descricao = resumo.length > 72 ? `${resumo.slice(0, 69).trimEnd()}…` : resumo;

  return (
    <li>
      {titulo ? (
        <div className="space-y-1">
          <p className="font-semibold text-slate-800 dark:text-slate-200">{titulo}</p>
          <p>{texto}</p>
        </div>
      ) : texto}
      {imagens && imagens.length > 0 && (
        <div className="mt-2 mb-3 flex flex-wrap gap-2">
          {imagens.map((imagem, indice) => {
            const alt = imagem.legenda || descricao;
            const numero = imagens.length > 1 ? ` ${indice + 1} de ${imagens.length}` : '';

            return (
              <button
                key={`${imagem.src}-${indice}`}
                type="button"
                aria-label={`Ampliar print${numero}: ${alt}`}
                onClick={() => setImagemAberta(imagem)}
                className="flex h-24 w-40 max-w-full cursor-zoom-in items-center justify-center overflow-hidden rounded-lg border border-slate-200 bg-slate-50 p-1 hover:border-indigo-400 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-500 dark:border-slate-700 dark:bg-slate-950 dark:hover:border-indigo-500"
              >
                <img src={imagem.src} alt={alt} loading="lazy" decoding="async" className="size-full object-contain" />
              </button>
            );
          })}
        </div>
      )}
      {imagemAberta && (
        <PrintAmpliado imagem={imagemAberta} alt={imagemAberta.legenda || descricao} fechar={() => setImagemAberta(null)} />
      )}
    </li>
  );
}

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
            <ul className="list-disc space-y-3 pl-5 text-sm wrap-break-word text-slate-700 dark:text-slate-300">
              {itensDaCategoria.map((item, indice) => <NotaVersao key={indice} {...item} />)}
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
        historicoVersoes.map((versao, indice) => <VersaoCard key={versao.versao ?? `${versao.data}-${versao.titulo ?? indice}`} {...versao} />)
      )}
    </div>
  );
}
