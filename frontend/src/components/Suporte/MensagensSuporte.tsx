import { ErroRequisicaoAviso } from '../Erros/ErroRequisicaoAviso';
import { formatarDetalhesIntegracao } from '../Erros/erroRequisicao';
import { useEffect, useEffectEvent, useLayoutEffect, useRef, useState } from 'react';
import type { MensagemSuporte, ModoSuporte } from '../../services/suporteService';
import { AnexoEnviado } from './AnexosSuporte';
import type { EstadoSuporteChat } from './useSuporteChat';

const boasVindas = {
  duvida: 'Olá! Como posso ajudar? Conte o que você quer entender e em qual tela do CRM está.',
  relato: 'Olá! Em que tela você estava, o que tentou fazer e o que aconteceu? Se puder, envie um print.',
};
const link = 'font-medium underline underline-offset-2 hover:no-underline';

interface MensagensSuporteProps {
  chat: EstadoSuporteChat;
  modo: ModoSuporte;
  composerDesabilitado: boolean;
  abaVisivel: boolean;
  vistas: ReadonlySet<string>;
  registrarVistas: (ids: string[]) => void;
  mensagemEmFoco?: { id: string };
}

function estaNaoVista(mensagem: MensagemSuporte, vistas: ReadonlySet<string>) {
  return mensagem.autor === 'assistente' && mensagem.lidaEm === null && !vistas.has(mensagem.id);
}

export function MensagensSuporte({
  chat, modo, composerDesabilitado, abaVisivel, vistas, registrarVistas, mensagemEmFoco,
}: MensagensSuporteProps) {
  const lista = useRef<HTMLDivElement>(null);
  const inicio = useRef(true);
  const focoAplicado = useRef<typeof mensagemEmFoco>(undefined);
  const ultimoId = chat.mensagens.at(-1)?.id;
  const buscarPrimeiraNaoVista = useEffectEvent(() => chat.mensagens.find((mensagem) => estaNaoVista(mensagem, vistas))?.id);
  const [destaques, setDestaques] = useState<ReadonlySet<string>>(() => new Set());

  useLayoutEffect(() => {
    const elemento = lista.current;
    if (!elemento || !ultimoId) return;
    const novoFoco = mensagemEmFoco !== focoAplicado.current ? mensagemEmFoco : undefined;
    const id = novoFoco?.id ?? (inicio.current ? buscarPrimeiraNaoVista() : undefined);
    if (id) {
      const mensagem = elemento.querySelector(`[data-mensagem-id="${id}"]`);
      if (!mensagem) return;
      elemento.scrollTop += mensagem.getBoundingClientRect().top - elemento.getBoundingClientRect().top - 12;
    } else {
      elemento.scrollTop = elemento.scrollHeight;
    }
    inicio.current = false;
    focoAplicado.current = mensagemEmFoco;
  }, [ultimoId, mensagemEmFoco, chat.aguardando, chat.expirou]);

  useEffect(() => {
    if (!abaVisivel || !lista.current) return;
    const observer = new IntersectionObserver((entradas) => {
      if (document.visibilityState !== 'visible') return;
      const ids = entradas.filter((entrada) => entrada.isIntersecting && entrada.intersectionRatio >= 0.25)
        .map((entrada) => (entrada.target as HTMLElement).dataset.avisoNaoVisto)
        .filter((id): id is string => !!id);
      if (!ids.length) return;
      setDestaques((atuais) => new Set([...atuais, ...ids]));
      registrarVistas(ids);
    }, { threshold: 0.25 });

    lista.current.querySelectorAll('[data-aviso-nao-visto]').forEach((selo) => observer.observe(selo));
    return () => observer.disconnect();
  }, [abaVisivel, chat.mensagens, vistas, registrarVistas]);

  return (
    <div ref={lista} role="log" aria-label="Mensagens da conversa" className="min-h-0 flex-1 space-y-3 overflow-y-auto px-3 py-4">
      <p className="w-fit max-w-[90%] rounded-xl rounded-tl-sm bg-slate-100 px-3 py-2 text-sm dark:bg-slate-800">
        {boasVindas[modo]}
      </p>
      {chat.carregando && <p className="text-xs">Carregando a conversa…</p>}
      {chat.mensagens.map((mensagem) => {
        const naoVista = estaNaoVista(mensagem, vistas);
        const destacar = naoVista || destaques.has(mensagem.id);
        return (
          <article key={mensagem.id} data-mensagem-id={mensagem.id}
            className={`w-fit max-w-[90%] min-w-0 rounded-xl px-3 py-2 text-sm ${mensagem.autor === 'usuario'
              ? 'ml-auto rounded-tr-sm bg-indigo-100 text-indigo-950 dark:bg-indigo-950 dark:text-indigo-100'
              : 'rounded-tl-sm'} ${destacar
                  ? 'border border-amber-300 bg-amber-50 text-amber-950 dark:border-amber-700 dark:bg-amber-950/60 dark:text-amber-100'
                  : mensagem.autor === 'assistente' ? 'bg-slate-100 dark:bg-slate-800' : ''}`}>
            <span className="sr-only">{mensagem.autor === 'usuario' ? 'Você' : 'Assistente'}</span>
            {destacar && (
              <span data-aviso-nao-visto={naoVista ? mensagem.id : undefined}
                className="mb-1 inline-block rounded bg-amber-200 px-1.5 py-0.5 text-xs font-semibold dark:bg-amber-900">
                {mensagem.emRespostaA === null ? 'Novo aviso do suporte' : 'Nova resposta do suporte'}
              </span>
            )}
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
                {mensagem.detalhes ? <ErroRequisicaoAviso erro={{
                  mensagem: 'Não conseguimos enviar ao assistente',
                  endpoint: `/api/suporte/conversas/${chat.sessao?.id ?? '{id}'}/mensagens`,
                  metodo: 'GET',
                  status: 200,
                  mensagemBackend: 'A mensagem foi registrada, mas o webhook falhou.',
                  traceId: mensagem.detalhes.traceId,
                  horario: mensagem.criadoEm,
                  detalhesIntegracao: formatarDetalhesIntegracao(mensagem.detalhes),
                }} /> : <p>Não conseguimos enviar ao assistente</p>}
                <button type="button" onClick={() => chat.reenviar(mensagem.id)} disabled={composerDesabilitado}
                  className={`mt-1 ${link} disabled:opacity-50`}>Tentar novamente</button>
              </div>
            )}
          </article>
        );
      })}
      {chat.aguardando && <p className="text-xs text-slate-600 dark:text-slate-300">O assistente está analisando sua mensagem...</p>}
      {chat.expirou && (
        <p className="text-xs text-slate-600 dark:text-slate-300">
          O assistente está demorando mais que o esperado.{' '}
          <button type="button" onClick={chat.atualizar} className={link}>Verificar resposta</button>
        </p>
      )}
    </div>
  );
}
