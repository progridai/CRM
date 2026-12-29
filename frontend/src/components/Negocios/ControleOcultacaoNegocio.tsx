import { isAxiosError } from 'axios';
import { Eye, Trash2 } from 'lucide-react';
import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { createPortal } from 'react-dom';
import { listarCarteiraCliente, ocultarNegocio, reexibirNegocio, type NegocioDto } from '../../services/negociosService';
import { opcoesParaOcultar, resumirNegociosParaOcultar } from './ocultacaoNegocio';

interface Props {
  negocio: NegocioDto;
  acao: 'Ocultar' | 'Reexibir';
  onAtualizado: () => Promise<void>;
}

export function ControleOcultacaoNegocio({ negocio, acao, onAtualizado }: Props) {
  const dialog = useRef<HTMLDialogElement>(null);
  const enviando = useRef(false);
  const tituloId = useId();
  const campoId = useId();
  const [aberto, setAberto] = useState(false);
  const [motivo, setMotivo] = useState('');
  const [erro, setErro] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);
  const [negociosAtivos, setNegociosAtivos] = useState<NegocioDto[]>([]);
  const ocultando = acao === 'Ocultar';
  const limiteExcedido = [...motivo.trim()].length > 500;
  const resumo = aberto && ocultando ? resumirNegociosParaOcultar(negocio, negociosAtivos) : null;

  useEffect(() => {
    if (!aberto) return;
    const elemento = dialog.current;
    elemento?.showModal();
    return () => elemento?.close();
  }, [aberto]);

  useEffect(() => {
    if (!aberto || !ocultando) return;
    const consulta = new AbortController();
    listarCarteiraCliente(negocio.publicId, consulta.signal, { todos: true })
      .then(itens => {
        if (!consulta.signal.aborted) setNegociosAtivos(itens);
      })
      .catch(() => {
        if (!consulta.signal.aborted) setErro('Não foi possível consultar os demais negócios do cliente.');
      });
    return () => consulta.abort();
  }, [aberto, ocultando, negocio.publicId]);

  function abrir() {
    setMotivo('');
    setErro(null);
    setNegociosAtivos([]);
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
  const IconeAcao = ocultando ? Trash2 : Eye;

  return (
    <>
      <div className="flex min-w-0 flex-col">
        <span className="text-[11px] text-slate-500 dark:text-slate-400">Visibilidade</span>
        <div className="mt-0.5 flex flex-wrap items-center gap-x-1.5 text-xs">
          {!ocultando && <span className="font-medium text-slate-800 dark:text-slate-200">Ocultado</span>}
          <button
            type="button"
            aria-haspopup="dialog"
            onClick={abrir}
            className={`inline-flex min-h-6 cursor-pointer items-center gap-1.5 rounded px-1 font-medium text-slate-500 transition-colors focus-visible:ring-2 focus-visible:ring-indigo-500 dark:text-slate-400 ${
              ocultando
                ? 'hover:bg-rose-50 hover:text-rose-700 dark:hover:bg-rose-950/50 dark:hover:text-rose-300'
                : 'hover:bg-slate-200 hover:text-slate-800 dark:hover:bg-slate-700 dark:hover:text-slate-100'
            }`}
          >
            <IconeAcao aria-hidden="true" className="size-3.5 shrink-0" />
            {acao}
          </button>
        </div>
      </div>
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
            {resumo && (
              <dl className="max-h-40 space-y-2 overflow-y-auto rounded-lg border border-slate-200 bg-slate-50 p-3 text-xs dark:border-slate-700 dark:bg-slate-800/60">
                <div>
                  <dt className="font-semibold">Este negócio</dt>
                  <dd className="mt-0.5 text-slate-600 dark:text-slate-300">{resumo.este}</dd>
                </div>
                {resumo.grupo && (
                  <>
                    <div>
                      <dt className="font-semibold">
                        {resumo.grupo.quantidade === 2 ? 'Outro negócio ativo deste cliente' : 'Outros negócios ativos deste cliente'}
                      </dt>
                      <dd className="mt-0.5 text-slate-600 dark:text-slate-300">{resumo.grupo.periodosOutros}</dd>
                    </div>
                    <div className="border-t border-slate-200 pt-2 dark:border-slate-700">
                      <dt className="font-semibold">Total dos {resumo.grupo.quantidade} negócios ativos deste cliente</dt>
                      <dd className="mt-0.5 text-slate-600 dark:text-slate-300">{resumo.grupo.valorTotal}</dd>
                    </div>
                  </>
                )}
              </dl>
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
              {ocultando ? opcoesParaOcultar(resumo?.grupo?.quantidade ?? 1).map(opcao => (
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
