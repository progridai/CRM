import { isAxiosError } from 'axios';
import { Check, Loader2, Pencil, Plus, Tag, Trash2, X } from 'lucide-react';
import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { createPortal } from 'react-dom';
import { aplicarEtiqueta, criarEtiqueta, desativarEtiqueta, editarEtiqueta, listarEtiquetas, removerEtiqueta } from '../../services/etiquetasNegocioService';
import type { NegocioDto } from '../../services/negociosService';
import { EtiquetaNegocioChip } from './EtiquetaNegocioChip';
import { alterarEtiquetasDosNegocios, classeEtiqueta, etiquetaComumDosNegocios, paletaEtiquetas, type CorEtiqueta, type EtiquetaNegocio } from './etiquetasNegocio';

interface Props {
  negocios: readonly NegocioDto[];
  administrador: boolean;
  onClose: () => void;
  onAtualizado: () => Promise<void>;
}

const botaoNeutro = 'rounded-lg border border-slate-200 px-3 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-100 dark:border-slate-700 dark:text-slate-200 dark:hover:bg-slate-800';
const botaoRemover = 'inline-flex items-center gap-1.5 text-xs font-semibold text-rose-600 hover:underline disabled:opacity-50 dark:text-rose-400';
const cores = Object.keys(paletaEtiquetas) as CorEtiqueta[];

export function GerenciarEtiquetaModal({ negocios, administrador, onClose, onAtualizado }: Props) {
  const dialog = useRef<HTMLDialogElement>(null);
  const enviando = useRef(false);
  const tituloId = useId();
  const [etiquetas, setEtiquetas] = useState<EtiquetaNegocio[] | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [falhaCatalogo, setFalhaCatalogo] = useState(false);
  const [salvando, setSalvando] = useState(false);
  const [editor, setEditor] = useState<'nova' | EtiquetaNegocio | null>(null);
  const [nome, setNome] = useState('');
  const [cor, setCor] = useState<CorEtiqueta>('indigo');
  const [gerenciarCatalogo, setGerenciarCatalogo] = useState(false);
  const [versaoLista, setVersaoLista] = useState(0);
  const [negocio] = negocios;
  const emLote = negocios.length > 1;
  const ativa = etiquetaComumDosNegocios(negocios);
  const temEtiqueta = negocios.some(item => Boolean(item.etiqueta));

  useEffect(() => {
    const elemento = dialog.current;
    elemento?.showModal();
    return () => elemento?.close();
  }, []);

  useEffect(() => {
    const consulta = new AbortController();
    listarEtiquetas(consulta.signal)
      .then(dados => { if (!consulta.signal.aborted) setEtiquetas(dados); })
      .catch(() => {
        if (!consulta.signal.aborted) setFalhaCatalogo(true);
      });
    return () => consulta.abort();
  }, [versaoLista]);

  const fechar = () => {
    if (enviando.current) return;
    dialog.current?.close();
    onClose();
  };

  const executar = async (acao: () => Promise<void>) => {
    if (enviando.current) return;
    enviando.current = true;
    setSalvando(true);
    setErro(null);
    try {
      await acao();
      await onAtualizado();
    } catch (error) {
      setErro(isAxiosError<{ message?: string }>(error)
        ? error.response?.data?.message || 'Não foi possível salvar a etiqueta. Tente novamente.'
        : 'Não foi possível salvar a etiqueta. Tente novamente.');
    } finally {
      enviando.current = false;
      setSalvando(false);
    }
  };

  const abrirEditor = (modo: 'nova' | EtiquetaNegocio) => {
    setEditor(modo);
    setNome(modo === 'nova' ? '' : modo.nome);
    setCor(modo === 'nova' ? 'indigo' : modo.cor);
    setErro(null);
  };

  const alterarVinculo = async (etiquetaId?: string) => {
    const alterar = (negocioId: string) => etiquetaId
      ? aplicarEtiqueta(negocioId, etiquetaId)
      : removerEtiqueta(negocioId);
    if (!emLote) {
      await alterar(negocio.publicId);
      return;
    }

    const { total, falhas } = await alterarEtiquetasDosNegocios(negocios.map(item => item.publicId), alterar);
    if (falhas) {
      setErro(`Não foi possível concluir a ação em ${falhas} de ${total} parcelas. Tente novamente.`);
    }
  };

  const salvar = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!editor || !nome.trim() || (editor !== 'nova' && !administrador)) return;
    void executar(async () => {
      if (editor === 'nova') {
        const criada = await criarEtiqueta(nome.trim(), cor);
        setEtiquetas(lista => [...(lista ?? []), criada]);
        setEditor(null);
        await alterarVinculo(criada.publicId);
      } else {
        const editada = await editarEtiqueta(editor.publicId, nome.trim(), cor);
        setEtiquetas(lista => lista?.map(item => item.publicId === editada.publicId ? editada : item) ?? [editada]);
        setEditor(null);
      }
    });
  };

  const remover = () => void executar(() => alterarVinculo());

  return createPortal(
    <dialog
      ref={dialog}
      aria-labelledby={tituloId}
      onCancel={event => { event.preventDefault(); fechar(); }}
      onClick={event => { if (event.target === event.currentTarget) fechar(); }}
      className="m-auto max-h-[calc(100dvh-2rem)] w-[min(28rem,calc(100%_-_2rem))] max-w-none overflow-auto rounded-2xl border border-slate-200 bg-white p-0 text-slate-900 shadow-2xl backdrop:bg-slate-950/50 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100"
    >
      <div className="divide-y divide-slate-100 dark:divide-slate-800">
        <header className="flex items-center gap-3 px-5 py-4">
          <span className="grid size-8 shrink-0 place-items-center rounded-lg bg-indigo-50 text-indigo-600 dark:bg-indigo-950 dark:text-indigo-300">
            <Tag aria-hidden="true" className="size-4" />
          </span>
          <div className="min-w-0 flex-1">
            <h2 id={tituloId} className="text-sm font-bold">{emLote ? 'Etiqueta do cartão' : 'Gerenciar Etiqueta'}</h2>
            <p className="truncate text-xs text-slate-500 dark:text-slate-400">
              {negocio.nomeCliente}{emLote && ` · ${negocios.length} parcelas deste cartão`}
            </p>
          </div>
          <button type="button" autoFocus disabled={salvando} onClick={fechar} aria-label="Fechar janela" className="rounded-md p-1.5 text-slate-500 hover:bg-slate-100 dark:text-slate-400 dark:hover:bg-slate-800">
            <X aria-hidden="true" className="size-4" />
          </button>
        </header>

        <div className="space-y-4 p-5">
          {ativa ? (
            <div className="flex items-center justify-between gap-3 rounded-xl border border-slate-200 bg-slate-50 px-3 py-2.5 dark:border-slate-700 dark:bg-slate-800/60">
              <div className="flex min-w-0 items-center gap-2 text-xs font-medium text-slate-600 dark:text-slate-300">
                {emLote ? 'Em todas as parcelas' : 'Ativa:'} <EtiquetaNegocioChip etiqueta={ativa} />
              </div>
              {!emLote && (
                <button type="button" disabled={salvando} onClick={remover} className={botaoRemover}>
                  <Trash2 aria-hidden="true" className="size-3.5" /> Remover
                </button>
              )}
            </div>
          ) : (
            <p className="rounded-xl border border-dashed border-slate-200 bg-slate-50 px-3 py-2.5 text-center text-xs text-slate-600 dark:border-slate-700 dark:bg-slate-800/60 dark:text-slate-300">
              {emLote ? 'Sem etiqueta em comum nas parcelas deste cartão' : 'Nenhuma etiqueta selecionada para este negócio'}
            </p>
          )}

          <section aria-label="Escolher etiqueta existente">
            <h3 className="mb-2 text-[11px] font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400">Escolher etiqueta existente</h3>
            {etiquetas === null && !falhaCatalogo && <p role="status" className="text-xs text-slate-500">Carregando etiquetas…</p>}
            {etiquetas?.length === 0 && <p className="text-xs text-slate-500 dark:text-slate-400">Nenhuma etiqueta disponível.</p>}
            <div className="flex max-h-40 flex-wrap gap-2 overflow-y-auto p-0.5">
              {etiquetas?.map(etiqueta => {
                const selecionada = etiqueta.publicId === ativa?.publicId;
                return (
                  <button
                    key={etiqueta.publicId}
                    type="button"
                    aria-pressed={selecionada}
                    disabled={salvando}
                    onClick={() => { if (!selecionada) void executar(() => alterarVinculo(etiqueta.publicId)); }}
                    className={`inline-flex max-w-full items-center gap-1.5 break-all rounded-lg border px-2.5 py-1.5 text-xs font-medium focus-visible:outline-2 focus-visible:outline-indigo-500 disabled:opacity-60 ${classeEtiqueta(etiqueta)} ${selecionada ? 'ring-2 ring-indigo-500 ring-offset-1 dark:ring-offset-slate-900' : 'hover:brightness-95 dark:hover:brightness-125'}`}
                  >
                    {etiqueta.nome}
                    {selecionada && <Check aria-hidden="true" className="size-3.5 shrink-0" />}
                  </button>
                );
              })}
            </div>
          </section>

          {falhaCatalogo && (
            <div role="alert" className="rounded-lg bg-rose-50 px-3 py-2 text-xs text-rose-800 dark:bg-rose-950 dark:text-rose-200">
              Não foi possível carregar as etiquetas.
              <button type="button" className="ml-2 font-semibold underline" onClick={() => { setFalhaCatalogo(false); setVersaoLista(v => v + 1); }}>
                Tentar novamente
              </button>
            </div>
          )}
          {erro && <p role="alert" className="rounded-lg bg-rose-50 px-3 py-2 text-xs text-rose-800 dark:bg-rose-950 dark:text-rose-200">{erro}</p>}

          {editor ? (
            <form onSubmit={salvar} className="space-y-3 rounded-xl border border-slate-200 bg-slate-50 p-3 dark:border-slate-700 dark:bg-slate-800/60">
              <div className="flex items-center justify-between gap-2">
                <h3 className="text-xs font-bold">{editor === 'nova' ? 'Nova Etiqueta' : 'Editar etiqueta'}</h3>
                <button type="button" disabled={salvando} onClick={() => setEditor(null)} className="text-xs text-slate-600 hover:underline dark:text-slate-300">Cancelar</button>
              </div>
              <input
                autoFocus aria-label="Nome da etiqueta" maxLength={60} required disabled={salvando} value={nome}
                onChange={event => setNome(event.target.value)}
                placeholder="Nome da etiqueta (ex: Em cartório, Negociação presencial)"
                className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-xs text-slate-900 focus:border-indigo-500 focus:outline-none focus:ring-1 focus:ring-indigo-500 dark:border-slate-600 dark:bg-slate-900 dark:text-slate-100"
              />
              <fieldset disabled={salvando}>
                <legend className="mb-1 text-xs text-slate-600 dark:text-slate-300">Cor da etiqueta:</legend>
                <div className="flex flex-wrap gap-2">
                  {cores.map(chave => (
                    <label key={chave} title={paletaEtiquetas[chave].nome} className="cursor-pointer">
                      <input className="peer sr-only" type="radio" name={`cor-${tituloId}`} value={chave} checked={cor === chave} onChange={() => setCor(chave)} />
                      <span className={`grid size-6 place-items-center rounded-full border border-white/45 text-white peer-focus-visible:outline-2 peer-focus-visible:outline-offset-2 peer-checked:ring-2 peer-checked:ring-slate-700 peer-checked:ring-offset-2 dark:peer-checked:ring-slate-200 dark:peer-checked:ring-offset-slate-800 ${paletaEtiquetas[chave].amostra}`}>
                        {cor === chave && <Check aria-hidden="true" className="size-4 drop-shadow" />}
                        <span className="sr-only">{paletaEtiquetas[chave].nome}</span>
                      </span>
                    </label>
                  ))}
                </div>
              </fieldset>
              <div className="flex justify-end gap-2">
                <button type="button" disabled={salvando} onClick={() => setEditor(null)} className={botaoNeutro}>Voltar</button>
                <button type="submit" disabled={salvando || !nome.trim()} className="inline-flex items-center gap-1.5 rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-semibold text-white hover:bg-indigo-700 disabled:opacity-50">
                  {editor === 'nova' && <Plus aria-hidden="true" className="size-3.5" />}
                  {editor === 'nova' ? 'Criar e Aplicar' : 'Salvar etiqueta'}
                </button>
              </div>
            </form>
          ) : (
            <button type="button" onClick={() => abrirEditor('nova')} disabled={salvando || etiquetas === null} className="flex w-full items-center justify-center gap-1.5 rounded-xl border border-dashed border-slate-300 px-2 py-2 text-xs font-semibold text-slate-700 hover:bg-slate-50 dark:border-slate-600 dark:text-slate-200 dark:hover:bg-slate-800">
              <Plus aria-hidden="true" className="size-4" /> Criar uma nova etiqueta personalizada
            </button>
          )}

          {administrador && !editor && (
            <section className="space-y-2">
              <button type="button" aria-expanded={gerenciarCatalogo} onClick={() => setGerenciarCatalogo(aberto => !aberto)} disabled={salvando} className="text-[11px] font-semibold text-slate-600 hover:underline dark:text-slate-300">
                Gerenciar catálogo
              </button>
              {gerenciarCatalogo && (
                <ul className="max-h-36 space-y-2 overflow-auto">
                  {etiquetas?.map(etiqueta => (
                    <li key={etiqueta.publicId} className="flex items-center justify-between gap-2">
                      <EtiquetaNegocioChip etiqueta={etiqueta} />
                      <div className="flex shrink-0 gap-2">
                        <button type="button" disabled={salvando} aria-label={`Editar etiqueta ${etiqueta.nome}`} onClick={() => abrirEditor(etiqueta)} className="p-1 text-slate-600 dark:text-slate-300"><Pencil className="size-3.5" /></button>
                        <button type="button" disabled={salvando} aria-label={`Desativar etiqueta ${etiqueta.nome}`} onClick={() => {
                          if (!window.confirm(`Desativar a etiqueta "${etiqueta.nome}" do catálogo?`)) return;
                          void executar(async () => {
                            await desativarEtiqueta(etiqueta.publicId);
                            setEtiquetas(lista => lista?.filter(item => item.publicId !== etiqueta.publicId) ?? []);
                          });
                        }} className={botaoRemover}><Trash2 className="size-3.5" /></button>
                      </div>
                    </li>
                  ))}
                </ul>
              )}
            </section>
          )}
        </div>

        <footer className="flex items-center justify-between gap-3 bg-slate-50 px-5 py-3 dark:bg-slate-900">
          <button type="button" disabled={!temEtiqueta || salvando} onClick={remover} className={botaoRemover}>
            <Trash2 aria-hidden="true" className="size-3.5" /> {emLote ? 'Remover de todas' : 'Remover etiqueta'}
          </button>
          {salvando && <span role="status" className="flex items-center gap-1 text-xs text-slate-600 dark:text-slate-300"><Loader2 className="size-3 animate-spin" /> Salvando…</span>}
          <button type="button" disabled={salvando} onClick={fechar} className={botaoNeutro}>Fechar</button>
        </footer>
      </div>
    </dialog>,
    document.body,
  );
}
