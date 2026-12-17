import { isAxiosError } from 'axios';
import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { createPortal } from 'react-dom';
import { ocultarNegocio, reexibirNegocio, type NegocioDto } from '../../services/negociosService';
import { opcoesParaOcultar } from './ocultacaoNegocio';

interface Props {
  negocio: NegocioDto;
  totalAtivos: number;
  acao: 'Ocultar' | 'Reexibir';
  onAtualizado: () => Promise<void>;
}

export function ControleOcultacaoNegocio({ negocio, totalAtivos, acao, onAtualizado }: Props) {
  const dialog = useRef<HTMLDialogElement>(null);
  const enviando = useRef(false);
  const tituloId = useId();
  const campoId = useId();
  const [aberto, setAberto] = useState(false);
  const [motivo, setMotivo] = useState('');
  const [erro, setErro] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);
  const ocultando = acao === 'Ocultar';
  const limiteExcedido = [...motivo.trim()].length > 500;
  const outrosAtivos = totalAtivos - 1;

  useEffect(() => {
    if (!aberto) return;
    const elemento = dialog.current;
    elemento?.showModal();
    return () => elemento?.close();
  }, [aberto]);

  function abrir() {
    setMotivo('');
    setErro(null);
    setAberto(true);
  }

  function fechar() {
    if (enviando.current) return;
    dialog.current?.close();
    setAberto(false);
  }

  async function confirmar(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (limiteExcedido || enviando.current) return;
    const submitter = (event.nativeEvent as SubmitEvent).submitter;
    const todosDoCliente = submitter instanceof HTMLButtonElement && submitter.value === 'todos';

    enviando.current = true;
    setSalvando(true);
    setErro(null);
    try {
      if (ocultando) await ocultarNegocio(negocio.publicId, todosDoCliente, motivo.trim() || null);
      else await reexibirNegocio(negocio.publicId);
      await onAtualizado();
      dialog.current?.close();
      setAberto(false);
    } catch (falha) {
      const resposta = isAxiosError<{ message?: string }>(falha) ? falha.response : undefined;
      setErro(resposta?.status === 403
        ? 'Você não tem permissão para alterar a visibilidade deste negócio.'
        : resposta?.data?.message ?? 'Não foi possível alterar a visibilidade do negócio.');
    } finally {
      enviando.current = false;
      setSalvando(false);
    }
  }

  const classeConfirmacao = 'rounded-lg bg-indigo-600 px-3 py-2 text-xs font-semibold text-white hover:bg-indigo-700 focus-visible:outline-2 focus-visible:outline-indigo-500 disabled:opacity-50';

  return (
    <>
      <button
        type="button"
        onClick={abrir}
        className="inline-flex h-8 items-center rounded-lg border border-slate-200 px-3 text-xs font-semibold text-slate-600 hover:bg-slate-50 focus-visible:outline-2 focus-visible:outline-indigo-500 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
      >
        {acao}
      </button>
      {aberto && createPortal(
        <dialog
          ref={dialog}
          aria-labelledby={tituloId}
          onCancel={event => { event.preventDefault(); fechar(); }}
          onClick={event => { if (event.target === event.currentTarget) fechar(); }}
          className="m-auto max-h-[calc(100dvh-2rem)] w-[min(30rem,calc(100%_-_2rem))] max-w-none overflow-auto rounded-2xl border border-slate-200 bg-white p-0 text-slate-900 shadow-2xl backdrop:bg-slate-950/50 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100"
        >
          <form onSubmit={confirmar} aria-busy={salvando} className="space-y-4 p-5">
            <header>
              <h2 id={tituloId} className="text-sm font-bold">{acao} negócio</h2>
              <p className="wrap-anywhere text-xs text-slate-500 dark:text-slate-400">{negocio.nomeCliente}</p>
            </header>
            <p className="text-xs leading-relaxed text-slate-600 dark:text-slate-300">
              {ocultando
                ? 'Os negócios escolhidos ficarão em Ocultos, com o envio de WhatsApp e SMS bloqueado. A ação ficará registrada no histórico.'
                : 'A ocultação manual deste negócio será removida. Se ele também estiver oculto por ter saído de uma carga, continuará em Ocultos.'}
            </p>
            {ocultando && outrosAtivos > 0 && (
              <p className="text-xs font-medium">
                {outrosAtivos === 1
                  ? 'Este cliente tem mais 1 negócio ativo.'
                  : `Este cliente tem mais ${outrosAtivos} negócios ativos.`}
              </p>
            )}
            {ocultando && (
              <div>
                <label htmlFor={campoId} className="block text-xs font-semibold">Motivo (opcional)</label>
                <textarea
                  id={campoId}
                  rows={3}
                  disabled={salvando}
                  value={motivo}
                  aria-invalid={limiteExcedido}
                  onChange={event => { setMotivo(event.target.value); setErro(null); }}
                  className="mt-1.5 block w-full resize-y rounded-lg border border-slate-200 bg-white p-2.5 text-sm focus-visible:outline-2 focus-visible:outline-indigo-500 dark:border-slate-700 dark:bg-slate-950"
                />
                {limiteExcedido && <p role="alert" className="mt-1 text-xs text-rose-600 dark:text-rose-400">Use até 500 caracteres.</p>}
              </div>
            )}
            {erro && <p role="alert" className="text-xs text-rose-600 dark:text-rose-400">{erro}</p>}
            {salvando && <p role="status" className="text-xs">Salvando…</p>}
            <div className="flex flex-wrap justify-end gap-2">
              <button type="button" disabled={salvando} onClick={fechar}
                className="rounded-lg border border-slate-200 px-3 py-2 text-xs font-semibold focus-visible:outline-2 focus-visible:outline-indigo-500 dark:border-slate-700">
                Cancelar
              </button>
              {ocultando ? opcoesParaOcultar(totalAtivos).map(opcao => (
                <button
                  key={opcao.rotulo}
                  type="submit"
                  value={opcao.todosDoCliente ? 'todos' : 'este'}
                  disabled={salvando || limiteExcedido}
                  className={classeConfirmacao}
                >
                  {opcao.rotulo}
                </button>
              )) : (
                <button type="submit" disabled={salvando} className={classeConfirmacao}>Reexibir este negócio</button>
              )}
            </div>
          </form>
        </dialog>,
        document.body,
      )}
    </>
  );
}
