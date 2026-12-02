import { useEffect, useRef, useState } from 'react';
import { Download, FileText, X } from 'lucide-react';
import { baixarAnexoSuporte } from '../../services/suporteService';
import type { AnexoSuporte } from '../../services/suporteService';

function temMiniatura(tipo: string) {
  return tipo.startsWith('image/') && tipo !== 'image/svg+xml';
}

function Miniatura({ url, arquivo }: { url?: string; arquivo?: File }) {
  const imagem = useRef<HTMLImageElement>(null);
  const [falhou, setFalhou] = useState(false);
  useEffect(() => {
    if (!arquivo || !imagem.current) return;
    const objectUrl = URL.createObjectURL(arquivo);
    imagem.current.src = objectUrl;
    return () => URL.revokeObjectURL(objectUrl);
  }, [arquivo]);

  return falhou
    ? <FileText aria-hidden="true" className="size-5 shrink-0" />
    : <img ref={imagem} src={url} alt="" className="size-10 shrink-0 rounded object-cover" onError={() => setFalhou(true)} />;
}

export function AnexoRascunho({ arquivo, remover }: { arquivo: File; remover: () => void }) {
  return (
    <li className="flex min-w-0 items-center gap-2 rounded-lg border border-slate-200 p-1.5 dark:border-slate-700">
      {temMiniatura(arquivo.type) ? <Miniatura arquivo={arquivo} /> : <FileText aria-hidden="true" className="size-5 shrink-0" />}
      <span className="flex-1 truncate text-xs" title={arquivo.name}>{arquivo.name}</span>
      <button type="button" onClick={remover} aria-label={`Remover ${arquivo.name}`} className="rounded p-1 hover:bg-slate-200 dark:hover:bg-slate-700">
        <X className="size-4" />
      </button>
    </li>
  );
}

export function AnexoEnviado({ anexo }: { anexo: AnexoSuporte }) {
  const elemento = useRef<HTMLLIElement>(null);
  const download = useRef<AbortController | null>(null);
  const [url, setUrl] = useState('');
  const [baixando, setBaixando] = useState(false);
  const [erro, setErro] = useState(false);

  useEffect(() => {
    const item = elemento.current;
    if (!item || !temMiniatura(anexo.tipo)) return;
    const controller = new AbortController();
    let objectUrl: string | undefined;
    const observer = new IntersectionObserver(([entry]) => {
      if (!entry.isIntersecting) return;
      observer.disconnect();
      baixarAnexoSuporte(anexo.id, controller.signal)
        .then((blob) => {
          if (controller.signal.aborted) return;
          objectUrl = URL.createObjectURL(blob);
          setUrl(objectUrl);
        })
        .catch(() => { /* A opção de baixar continua disponível. */ });
    });
    observer.observe(item);
    return () => {
      observer.disconnect();
      controller.abort();
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [anexo.id, anexo.tipo]);

  useEffect(() => () => download.current?.abort(), []);

  async function baixar() {
    if (baixando) return;
    setErro(false);
    setBaixando(true);
    const controller = new AbortController();
    download.current = controller;
    try {
      const href = url || URL.createObjectURL(await baixarAnexoSuporte(anexo.id, controller.signal));
      const link = document.createElement('a');
      link.href = href;
      link.download = anexo.nome;
      link.click();
      if (!url) window.setTimeout(() => URL.revokeObjectURL(href), 30_000);
    } catch {
      if (!controller.signal.aborted) setErro(true);
    } finally {
      if (!controller.signal.aborted) setBaixando(false);
    }
  }

  return (
    <li ref={elemento}>
      <button type="button" onClick={baixar} disabled={baixando} title={anexo.nome}
        className="flex w-full min-w-0 items-center gap-2 rounded-lg bg-black/5 p-1.5 text-left hover:bg-black/10 dark:bg-white/5 dark:hover:bg-white/10">
        {url ? <Miniatura key={url} url={url} /> : <FileText aria-hidden="true" className="size-5 shrink-0" />}
        <span className="flex-1 truncate text-xs">{baixando ? 'Baixando…' : anexo.nome}</span>
        <Download aria-hidden="true" className="size-4 shrink-0" />
        <span className="sr-only">Baixar anexo</span>
      </button>
      {erro && <p role="alert" className="mt-1 text-xs">Não conseguimos baixar o anexo. Tente novamente.</p>}
    </li>
  );
}
