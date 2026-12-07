import { useEffect, useRef, useState } from 'react';
import type { ClipboardEvent, FormEvent, PointerEvent } from 'react';
import { Camera, Headset, Minus, Paperclip, Plus, Send, X } from 'lucide-react';
import { useLocation } from 'react-router-dom';
import { aceitarAnexos, maxAnexosSuporte, validarAnexos } from '../../services/suporteService';
import { AnexoRascunho } from './AnexosSuporte';
import { capturarTela } from './capturaTela';
import { imagensDaAreaDeTransferencia } from './imagensDaAreaDeTransferencia';
import { INDISPONIVEL } from './useSuporteChat';
import type { EstadoSuporteChat } from './useSuporteChat';
import type { MensagemNaoLidaSuporte } from '../../services/suporteService';
import type { useAvisosSuporte } from './useAvisosSuporte';
import { MensagensSuporte } from './MensagensSuporte';

export type ExibicaoSuporte = 'fechado' | 'minimizado' | 'aberto';

interface SuporteChatProps {
  chat: EstadoSuporteChat;
  avisos: ReturnType<typeof useAvisosSuporte>;
  mensagemEmFoco?: { id: string };
  abrirAviso: (aviso: MensagemNaoLidaSuporte) => void;
  exibicao: ExibicaoSuporte;
  exibir: (exibicao: ExibicaoSuporte) => void;
}

interface Rascunho {
  texto: string;
  arquivos: { id: number; arquivo: File }[];
  erroAnexos: string;
}

const rascunhoVazio: Rascunho = { texto: '', arquivos: [], erroAnexos: '' };

const acaoCabecalho = 'flex size-8 shrink-0 items-center justify-center rounded-md hover:bg-white/15 disabled:opacity-50';
const link = 'font-medium underline underline-offset-2 hover:no-underline';

export function SuporteChat({ chat, avisos, mensagemEmFoco, abrirAviso, exibicao, exibir }: SuporteChatProps) {
  const { pathname } = useLocation();
  const [rascunhos, setRascunhos] = useState<Record<string, Rascunho>>({});
  const conversaId = chat.sessao?.id ?? '';
  const { texto, arquivos, erroAnexos } = rascunhos[conversaId] ?? rascunhoVazio;
  const [capturando, setCapturando] = useState(false);
  const [posicao, setPosicao] = useState<{ left: number; top: number }>();
  const proximoArquivo = useRef(0);
  const input = useRef<HTMLInputElement>(null);
  const painel = useRef<HTMLElement>(null);
  const arrastando = useRef<{ id: number; x: number; y: number } | null>(null);
  const avisoPendente = avisos.naoLidas[0];
  const avisoEmOutraConversa = avisoPendente && avisoPendente.conversaId !== conversaId;
  const temRascunho = !!(texto.trim() || arquivos.length);
  const composerDesabilitado = chat.disponibilidade !== true || chat.carregando || chat.erroHistorico || chat.operacao || chat.aguardando || capturando;

  function atualizarRascunho(alteracoes: Partial<Rascunho>) {
    setRascunhos((atuais) => ({
      ...atuais,
      [conversaId]: { ...(atuais[conversaId] ?? rascunhoVazio), ...alteracoes },
    }));
  }

  function limparRascunho() {
    setRascunhos((atuais) => {
      const novo = { ...atuais };
      delete novo[conversaId];
      return novo;
    });
  }

  useEffect(() => {
    function ajustarPosicao() {
      const rect = painel.current?.getBoundingClientRect();
      if (rect) {
        setPosicao((atual) => atual && {
          left: Math.max(0, Math.min(atual.left, window.innerWidth - rect.width)),
          top: Math.max(0, Math.min(atual.top, window.innerHeight - rect.height)),
        });
      }
    }
    window.addEventListener('resize', ajustarPosicao);
    return () => window.removeEventListener('resize', ajustarPosicao);
  }, []);

  function iniciarArrasto(evento: PointerEvent<HTMLElement>) {
    if (evento.button !== 0 || (evento.target as HTMLElement).closest('button')) return;
    const rect = painel.current?.getBoundingClientRect();
    if (!rect) return;
    arrastando.current = { id: evento.pointerId, x: evento.clientX - rect.left, y: evento.clientY - rect.top };
    evento.currentTarget.setPointerCapture(evento.pointerId);
  }

  function moverPainel(evento: PointerEvent<HTMLElement>) {
    const arrasto = arrastando.current;
    const rect = painel.current?.getBoundingClientRect();
    if (!arrasto || arrasto.id !== evento.pointerId || !rect) return;
    setPosicao({
      left: Math.max(0, Math.min(evento.clientX - arrasto.x, window.innerWidth - rect.width)),
      top: Math.max(0, Math.min(evento.clientY - arrasto.y, window.innerHeight - rect.height)),
    });
  }

  function adicionarArquivos(novos: File[]) {
    if (!novos.length) return;
    const validacao = validarAnexos([...arquivos.map(({ arquivo }) => arquivo), ...novos]);
    if (validacao) {
      atualizarRascunho({ erroAnexos: validacao });
      return;
    }
    const entradas = novos.map((arquivo) => ({ id: ++proximoArquivo.current, arquivo }));
    atualizarRascunho({ arquivos: [...arquivos, ...entradas], erroAnexos: '' });
  }

  function colarImagens(evento: ClipboardEvent<HTMLElement>) {
    if (!chat.sessao || composerDesabilitado) return;
    const imagens = imagensDaAreaDeTransferencia(evento.clipboardData, arquivos.map(({ arquivo }) => arquivo.name), new Date());
    if (!imagens.length) return;
    if (!evento.clipboardData.getData('text/plain')) evento.preventDefault();
    adicionarArquivos(imagens);
  }

  async function adicionarCaptura() {
    if (composerDesabilitado) return;
    if (arquivos.length >= maxAnexosSuporte) {
      atualizarRascunho({ erroAnexos: 'Você pode anexar até 5 arquivos por mensagem.' });
      return;
    }

    atualizarRascunho({ erroAnexos: '' });
    setCapturando(true);
    try {
      adicionarArquivos([await capturarTela()]);
    } catch {
      atualizarRascunho({ erroAnexos: 'Não conseguimos capturar a tela. Tente novamente ou cole um print.' });
    } finally {
      setCapturando(false);
    }
  }

  async function enviar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (composerDesabilitado || (!texto.trim() && !arquivos.length)) return;
    if (await chat.enviar(texto, pathname, arquivos.map(({ arquivo }) => arquivo))) {
      limparRascunho();
    }
  }

  function novaConversa() {
    limparRascunho();
    chat.selecionarConversa(null);
  }

  if (exibicao === 'fechado') return null;
  if (exibicao === 'minimizado') {
    return (
      <button type="button" onClick={() => exibir('aberto')} aria-controls="crm-suporte" data-html2canvas-ignore
        className="fixed right-4 bottom-4 z-50 flex items-center gap-2 rounded-full bg-indigo-700 px-4 py-3 text-sm font-semibold text-white shadow-lg hover:bg-indigo-600">
        <Headset aria-hidden="true" className="size-5" /> Suporte
        {avisoPendente && <span className="rounded bg-amber-200 px-1.5 py-0.5 text-xs text-amber-950">Mensagem nova</span>}
      </button>
    );
  }

  return (
    <section id="crm-suporte" ref={painel} aria-label="Chat de suporte" tabIndex={0} onPaste={colarImagens} data-html2canvas-ignore
      style={posicao ? { ...posicao, right: 'auto', bottom: 'auto' } : undefined}
      className="fixed right-4 bottom-4 z-50 flex h-[min(36rem,calc(100dvh-2rem))] w-[min(25rem,calc(100vw-2rem))] flex-col overflow-hidden rounded-2xl border border-slate-200 bg-white text-slate-800 shadow-2xl dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100">
      <header onPointerDown={iniciarArrasto} onPointerMove={moverPainel} onLostPointerCapture={() => { arrastando.current = null; }}
        className="flex touch-none cursor-move items-center gap-2 bg-indigo-700 px-3 py-2 text-white select-none dark:bg-indigo-800">
        <Headset aria-hidden="true" className="size-5 shrink-0" />
        <h2 className="flex-1 text-sm font-semibold">Suporte</h2>
        {chat.sessao && (
          <button type="button" onClick={novaConversa} disabled={chat.operacao || capturando}
            className="flex items-center gap-1 rounded-md px-2 py-1.5 text-xs font-medium hover:bg-white/15 disabled:opacity-50">
            <Plus aria-hidden="true" className="size-4" /> Nova conversa
          </button>
        )}
        <button type="button" onClick={() => exibir('minimizado')} title="Minimizar" aria-label="Minimizar suporte" className={acaoCabecalho}>
          <Minus className="size-4" />
        </button>
        <button type="button" onClick={() => exibir('fechado')} title="Fechar" aria-label="Fechar suporte" className={acaoCabecalho}>
          <X className="size-4" />
        </button>
      </header>

      {avisoPendente && (
        <div className="border-b border-amber-200 bg-amber-50 px-3 py-2 text-sm text-amber-950 dark:border-amber-800 dark:bg-amber-950/60 dark:text-amber-100">
          <p role="status">{avisoEmOutraConversa ? 'Há uma mensagem nova em outra conversa.' : 'Há uma mensagem nova nesta conversa.'}</p>
          <button type="button" className={`${link} disabled:opacity-50`}
            disabled={!!avisoEmOutraConversa && (temRascunho || chat.operacao || capturando)}
            onClick={() => abrirAviso(avisoPendente)}>
            Ver mensagem nova
          </button>
        </div>
      )}
      {chat.disponibilidade === false && (
        <p role="status" className="border-b border-amber-200 bg-amber-50 p-3 text-sm text-amber-900 dark:border-amber-900 dark:bg-amber-950/50 dark:text-amber-200">
          {INDISPONIVEL}
        </p>
      )}
      {(chat.disponibilidade === 'erro' || chat.erroHistorico) && (
        <div role="status" className="border-b border-slate-200 p-3 text-sm dark:border-slate-700">
          Não conseguimos carregar o suporte.{' '}
          <button type="button" onClick={chat.atualizar} className={link}>Tentar novamente</button>
        </div>
      )}
      {chat.disponibilidade === null && <p role="status" className="p-3 text-sm">Verificando se o suporte está disponível…</p>}

      {!chat.sessao && chat.disponibilidade === true && (
        <div className="space-y-3 p-4">
          <p className="text-sm font-medium">Como podemos ajudar?</p>
          {([
            ['duvida', 'Tirar uma dúvida'],
            ['relato', 'Relatar um problema ou sugerir melhoria'],
          ] as const).map(([modo, rotulo]) => (
            <button key={modo} type="button" disabled={chat.operacao} onClick={() => chat.iniciar(modo)}
              className="block w-full rounded-lg border border-slate-200 p-3 text-left text-sm font-medium hover:border-indigo-400 hover:bg-indigo-50 disabled:opacity-50 dark:border-slate-700 dark:hover:border-indigo-500 dark:hover:bg-indigo-950">
              {rotulo}
            </button>
          ))}
        </div>
      )}

      {chat.sessao && (
        <>
          <MensagensSuporte
            key={chat.sessao.id}
            chat={chat}
            modo={chat.sessao.modo}
            composerDesabilitado={composerDesabilitado}
            abaVisivel={avisos.abaVisivel}
            vistas={avisos.vistas}
            registrarVistas={avisos.registrarVistas}
            mensagemEmFoco={mensagemEmFoco}
          />

          <form onSubmit={enviar} className="border-t border-slate-200 p-3 dark:border-slate-700">
            {arquivos.length > 0 && (
              <ul className="mb-2 grid max-h-32 grid-cols-2 gap-1.5 overflow-auto">
                {arquivos.map(({ id, arquivo }) => <AnexoRascunho key={id} arquivo={arquivo} remover={() => {
                  if (chat.operacao || capturando) return;
                  atualizarRascunho({ arquivos: arquivos.filter((item) => item.id !== id), erroAnexos: '' });
                }} />)}
              </ul>
            )}
            {capturando && <p role="status" className="mb-2 text-xs">Capturando…</p>}
            {erroAnexos && <p role="alert" className="mb-2 text-xs text-rose-700 dark:text-rose-300">{erroAnexos}</p>}
            <div className="flex items-end gap-1">
              <input ref={input} type="file" multiple accept={aceitarAnexos} hidden
                onChange={(evento) => {
                  adicionarArquivos(Array.from(evento.currentTarget.files ?? []));
                  evento.currentTarget.value = '';
                }} />
              <button type="button" disabled={composerDesabilitado} onClick={() => input.current?.click()} title="Anexar arquivos"
                aria-label="Anexar arquivos" aria-describedby="crm-suporte-tipos-anexo"
                className="rounded-lg p-2 hover:bg-slate-100 disabled:opacity-50 dark:hover:bg-slate-800">
                <Paperclip className="size-5" />
              </button>
              <button type="button" disabled={composerDesabilitado} onClick={adicionarCaptura} title="Capturar tela"
                aria-label="Capturar tela" className="shrink-0 rounded-lg p-2 hover:bg-slate-100 disabled:opacity-50 dark:hover:bg-slate-800">
                <Camera aria-hidden="true" className="size-5" />
              </button>
              <textarea value={texto} onChange={(evento) => atualizarRascunho({ texto: evento.currentTarget.value })} rows={2} maxLength={16_000}
                disabled={composerDesabilitado} aria-label="Mensagem" placeholder="Escreva uma mensagem…"
                onKeyDown={(evento) => {
                  if (evento.key === 'Enter' && !evento.shiftKey && !evento.nativeEvent.isComposing) {
                    evento.preventDefault();
                    evento.currentTarget.form?.requestSubmit();
                  }
                }}
                className="min-w-0 flex-1 resize-none rounded-lg border border-slate-300 px-2.5 py-2 text-sm focus:border-indigo-500 focus:outline-none disabled:opacity-70 dark:border-slate-700 dark:bg-slate-800" />
              <button type="submit" title="Enviar mensagem" aria-label="Enviar mensagem"
                disabled={composerDesabilitado || (!texto.trim() && !arquivos.length)}
                className="rounded-lg bg-indigo-700 p-2 text-white hover:bg-indigo-600 disabled:opacity-50">
                <Send className="size-5" />
              </button>
            </div>
            <p id="crm-suporte-tipos-anexo" className="mt-1 text-xs text-slate-600 dark:text-slate-400">
              Imagens, PDF e planilhas (.xlsx, .xls, .csv)
            </p>
          </form>
        </>
      )}
      {chat.erro && chat.erro !== INDISPONIVEL && (
        <p role="alert" className="px-3 pb-3 text-xs text-rose-700 dark:text-rose-300">{chat.erro}</p>
      )}
    </section>
  );
}
