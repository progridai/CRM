import { useId, useRef, useState } from 'react';
import { AlertCircle } from 'lucide-react';
import { formatarDataHoraSaoPaulo } from '../../utils';
import type { ErroRequisicao } from './erroRequisicao';

export function ErroRequisicaoAviso({ erro }: { erro: ErroRequisicao }) {
  const dialogo = useRef<HTMLDialogElement>(null);
  const id = useId();
  const [feedback, setFeedback] = useState('');
  const detalhes = [
    ['Rota chamada', `${erro.metodo} ${erro.endpoint}`],
    ['Status HTTP', erro.status?.toString() ?? 'Sem resposta / bloqueado pelo navegador'],
    ['Mensagem do backend', erro.mensagemBackend ?? 'Não informada'],
    ['Trace ID', erro.traceId ?? 'Não informado'],
    ['Data e hora (Brasília)', formatarDataHoraSaoPaulo(erro.horario)],
  ];
  if (erro.codigo) detalhes.push(['Código da requisição', erro.codigo]);
  if (erro.tipoExcecao) detalhes.push(['Tipo da exceção', erro.tipoExcecao]);
  if (erro.mensagemExcecao) detalhes.push(['Mensagem da exceção', erro.mensagemExcecao]);
  if (erro.pontoFalha) detalhes.push(['Ponto da falha', erro.pontoFalha]);
  const textoCopiavel = detalhes.map(([rotulo, valor]) => `${rotulo}\n${valor}`);
  if (erro.stackTrace) textoCopiavel.push(`Stack trace\n${erro.stackTrace}`);
  if (erro.detalhesIntegracao) textoCopiavel.push(`Integração externa\n${erro.detalhesIntegracao}`);

  async function copiar() {
    try {
      await navigator.clipboard.writeText(textoCopiavel.join('\n\n'));
      setFeedback('Detalhes copiados.');
    } catch {
      setFeedback('Não foi possível copiar. Você pode selecionar o texto do erro.');
    }
  }

  return (
    <div className="flex items-start gap-2 rounded-xl border border-rose-200 bg-rose-50 p-3 text-xs text-rose-700 dark:border-rose-800 dark:bg-rose-950/30 dark:text-rose-300">
      <AlertCircle aria-hidden="true" className="h-4 w-4 shrink-0" />
      <div className="min-w-0">
        <p role="alert">
          <button type="button" aria-haspopup="dialog" className="cursor-pointer text-left font-semibold underline"
            onClick={() => { setFeedback(''); dialogo.current?.showModal(); }}>
            {erro.mensagem}
          </button>
        </p>
        <dialog ref={dialogo} aria-labelledby={id}
          onKeyDown={event => { if (event.key === 'Escape') event.stopPropagation(); }}
          className={`m-auto w-[calc(100%-2rem)] max-h-[90vh] ${erro.stackTrace ? 'max-w-4xl' : 'max-w-lg'} overflow-y-auto rounded-xl border border-slate-200 bg-white p-5 text-sm text-slate-900 shadow-xl backdrop:bg-slate-950/60 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100`}>
          <h2 id={id} className="text-base font-semibold">Detalhes do erro</h2>
          <dl className="my-4 grid grid-cols-[minmax(0,2fr)_minmax(0,3fr)] gap-x-3 gap-y-2 text-xs">
            {detalhes.map(([rotulo, valor]) => (
              <div key={rotulo} className="contents">
                <dt className="font-semibold">{rotulo}</dt>
                <dd className="whitespace-pre-wrap wrap-anywhere">{valor}</dd>
              </div>
            ))}
          </dl>
          {erro.stackTrace && (
            <section className="mb-4">
              <h3 className="mb-2 text-xs font-semibold">Stack trace</h3>
              <pre className="max-h-80 overflow-auto whitespace-pre-wrap wrap-anywhere rounded-lg bg-slate-100 p-3 text-xs dark:bg-slate-800">
                {erro.stackTrace}
              </pre>
            </section>
          )}
          {erro.detalhesIntegracao && (
            <section className="mb-4">
              <h3 className="mb-2 text-xs font-semibold">Integração externa</h3>
              <pre className="max-h-64 overflow-auto whitespace-pre-wrap wrap-anywhere rounded-lg bg-slate-100 p-3 text-xs dark:bg-slate-800">
                {erro.detalhesIntegracao}
              </pre>
            </section>
          )}
          <p role="status" className="mb-2 text-xs">{feedback}</p>
          <div className="flex justify-end gap-2">
            <button type="button" onClick={() => dialogo.current?.close()}
              className="rounded-lg border border-slate-200 px-4 py-2 dark:border-slate-700">Fechar</button>
            <button type="button" onClick={() => void copiar()}
              className="rounded-lg bg-indigo-600 px-4 py-2 font-semibold text-white">Copiar</button>
          </div>
        </dialog>
      </div>
    </div>
  );
}
