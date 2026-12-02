import { useEffect, useRef, useState } from 'react';
import type { FormEvent, PointerEvent } from 'react';
import { Camera, Headset, Minus, Paperclip, Plus, Send, X } from 'lucide-react';
import { useLocation } from 'react-router-dom';
import { aceitarAnexos, maxAnexosSuporte, validarAnexos } from '../../services/suporteService';
import { AnexoEnviado, AnexoRascunho } from './AnexosSuporte';
import { capturarTela } from './capturaTela';
import { INDISPONIVEL, useSuporteChat } from './useSuporteChat';

export type ExibicaoSuporte = 'fechado' | 'minimizado' | 'aberto';

interface SuporteChatProps {
  usuarioId: string;
  exibicao: ExibicaoSuporte;
  exibir: (exibicao: ExibicaoSuporte) => void;
}

const boasVindas = {
  duvida: 'Olá! Como posso ajudar? Conte o que você quer entender e em qual tela do CRM está.',
  relato: 'Olá! Em que tela você estava, o que tentou fazer e o que aconteceu? Se puder, envie um print.',
};

const acaoCabecalho = 'flex size-8 shrink-0 items-center justify-center rounded-md hover:bg-white/15 disabled:opacity-50';
const link = 'font-medium underline underline-offset-2 hover:no-underline';

export function SuporteChat({ usuarioId, exibicao, exibir }: SuporteChatProps) {
  const { pathname } = useLocation();
  const chat = useSuporteChat(usuarioId, exibicao !== 'fechado');
  const [texto, setTexto] = useState('');
  const [arquivos, setArquivos] = useState<{ id: number; arquivo: File }[]>([]);
  const [erroAnexos, setErroAnexos] = useState('');
  const [capturando, setCapturando] = useState(false);
  const [posicao, setPosicao] = useState<{ left: number; top: number }>();
  const proximoArquivo = useRef(0);
  const input = useRef<HTMLInputElement>(null);
  const painel = useRef<HTMLElement>(null);
  const lista = useRef<HTMLDivElement>(null);
  const arrastando = useRef<{ id: number; x: number; y: number } | null>(null);
  const ultimoId = chat.mensagens.at(-1)?.id;
  const composerDesabilitado = chat.disponibilidade !== true || chat.carregando || chat.erroHistorico || chat.operacao || chat.aguardando || capturando;

  useEffect(() => {
    if (lista.current) lista.current.scrollTop = lista.current.scrollHeight;
  }, [ultimoId, exibicao, chat.aguardando, chat.expirou]);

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
    setErroAnexos(validacao);
    if (validacao) return;
    const entradas = novos.map((arquivo) => ({ id: ++proximoArquivo.current, arquivo }));
    setArquivos((atuais) => [...atuais, ...entradas]);
  }

  async function adicionarCaptura() {
    if (composerDesabilitado) return;
    if (arquivos.length >= maxAnexosSuporte) {
      setErroAnexos('Você pode anexar até 5 arquivos por mensagem.');
      return;
    }

    setErroAnexos('');
    setCapturando(true);
    try {
      adicionarArquivos([await capturarTela()]);
    } catch {
      setErroAnexos('Não conseguimos capturar a tela. Tente novamente ou cole um print.');
    } finally {
      setCapturando(false);
    }
  }

  async function enviar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (composerDesabilitado || (!texto.trim() && !arquivos.length)) return;
    if (await chat.enviar(texto, pathname, arquivos.map(({ arquivo }) => arquivo))) {
      setTexto('');
      setArquivos([]);
      setErroAnexos('');
    }
  }

  function novaConversa() {
    chat.novaConversa();
    setTexto('');
    setArquivos([]);
    setErroAnexos('');
  }

  if (exibicao === 'fechado') return null;
  if (exibicao === 'minimizado') {
    return (
      <button type="button" onClick={() => exibir('aberto')} aria-controls="crm-suporte" data-html2canvas-ignore
        className="fixed right-4 bottom-4 z-50 flex items-center gap-2 rounded-full bg-indigo-700 px-4 py-3 text-sm font-semibold text-white shadow-lg hover:bg-indigo-600">
        <Headset aria-hidden="true" className="size-5" /> Suporte
      </button>
    );
  }

  return (
    <section id="crm-suporte" ref={painel} aria-label="Chat de suporte" data-html2canvas-ignore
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
          <div ref={lista} role="log" aria-label="Mensagens da conversa" className="flex-1 space-y-3 overflow-y-auto px-3 py-4">
            <p className="w-fit max-w-[90%] rounded-xl rounded-tl-sm bg-slate-100 px-3 py-2 text-sm dark:bg-slate-800">
              {boasVindas[chat.sessao.modo]}
            </p>
            {chat.carregando && <p className="text-xs">Carregando a conversa…</p>}
            {chat.mensagens.map((mensagem) => (
              <article key={mensagem.id}
                className={`w-fit max-w-[90%] min-w-0 rounded-xl px-3 py-2 text-sm ${mensagem.autor === 'usuario'
                  ? 'ml-auto rounded-tr-sm bg-indigo-100 text-indigo-950 dark:bg-indigo-950 dark:text-indigo-100'
                  : 'rounded-tl-sm bg-slate-100 dark:bg-slate-800'}`}>
                <span className="sr-only">{mensagem.autor === 'usuario' ? 'Você' : 'Assistente'}</span>
                {mensagem.texto && <p className="whitespace-pre-wrap [overflow-wrap:anywhere]">{mensagem.texto}</p>}
                {mensagem.anexos.length > 0 && (
                  <ul className="my-1 grid w-56 max-w-full gap-1.5">
                    {mensagem.anexos.map((anexo) => <AnexoEnviado key={anexo.id} anexo={anexo} />)}
                  </ul>
                )}
                {mensagem.trelloCardUrl && (
                  <a href={mensagem.trelloCardUrl} target="_blank" rel="noopener noreferrer" className={`mt-2 inline-block ${link}`}>
                    Ver no Trello
                  </a>
                )}
                {mensagem.statusEnvio === 'erro' && (
                  <div className="mt-2 text-xs text-rose-700 dark:text-rose-300">
                    <p>Não conseguimos enviar ao assistente</p>
                    <button type="button" onClick={() => chat.reenviar(mensagem.id)} disabled={composerDesabilitado}
                      className={`mt-1 ${link} disabled:opacity-50`}>Tentar novamente</button>
                  </div>
                )}
              </article>
            ))}
            {chat.aguardando && <p className="text-xs text-slate-600 dark:text-slate-300">O assistente está analisando sua mensagem...</p>}
            {chat.expirou && (
              <p className="text-xs text-slate-600 dark:text-slate-300">
                O assistente está demorando mais que o esperado.{' '}
                <button type="button" onClick={chat.atualizar} className={link}>Verificar resposta</button>
              </p>
            )}
          </div>

          <form onSubmit={enviar} className="border-t border-slate-200 p-3 dark:border-slate-700">
            {arquivos.length > 0 && (
              <ul className="mb-2 grid max-h-32 grid-cols-2 gap-1.5 overflow-auto">
                {arquivos.map(({ id, arquivo }) => <AnexoRascunho key={id} arquivo={arquivo} remover={() => {
                  if (chat.operacao || capturando) return;
                  setArquivos((atuais) => atuais.filter((item) => item.id !== id));
                  setErroAnexos('');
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
                aria-label="Anexar arquivos" className="rounded-lg p-2 hover:bg-slate-100 disabled:opacity-50 dark:hover:bg-slate-800">
                <Paperclip className="size-5" />
              </button>
              <button type="button" disabled={composerDesabilitado} onClick={adicionarCaptura} title="Capturar tela"
                aria-label="Capturar tela" className="shrink-0 rounded-lg p-2 hover:bg-slate-100 disabled:opacity-50 dark:hover:bg-slate-800">
                <Camera aria-hidden="true" className="size-5" />
              </button>
              <textarea value={texto} onChange={(evento) => setTexto(evento.currentTarget.value)} rows={2} maxLength={16_000}
                disabled={composerDesabilitado} aria-label="Mensagem" placeholder="Escreva uma mensagem…"
                onKeyDown={(evento) => {
                  if (evento.key === 'Enter' && !evento.shiftKey && !evento.nativeEvent.isComposing) {
                    evento.preventDefault();
                    evento.currentTarget.form?.requestSubmit();
                  }
                }}
                onPaste={(evento) => {
                  const imagens = Array.from(evento.clipboardData.files).filter((arquivo) => arquivo.type.startsWith('image/'));
                  if (imagens.length) {
                    evento.preventDefault();
                    adicionarArquivos(imagens);
                  }
                }}
                className="min-w-0 flex-1 resize-none rounded-lg border border-slate-300 px-2.5 py-2 text-sm focus:border-indigo-500 focus:outline-none disabled:opacity-70 dark:border-slate-700 dark:bg-slate-800" />
              <button type="submit" title="Enviar mensagem" aria-label="Enviar mensagem"
                disabled={composerDesabilitado || (!texto.trim() && !arquivos.length)}
                className="rounded-lg bg-indigo-700 p-2 text-white hover:bg-indigo-600 disabled:opacity-50">
                <Send className="size-5" />
              </button>
            </div>
          </form>
        </>
      )}
      {chat.erro && chat.erro !== INDISPONIVEL && (
        <p role="alert" className="px-3 pb-3 text-xs text-rose-700 dark:text-rose-300">{chat.erro}</p>
      )}
    </section>
  );
}
