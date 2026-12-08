import React, { useEffect, useId, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { useAuth } from '../../auth/AuthProvider';
import { ChevronDown, Loader2, MessageCircle, Send, X } from 'lucide-react';
import type { WhatsAppDisparoResumoDto, WhatsAppPreviewDto } from '../../services/whatsappService';
import type { GrupoDisparo } from '../Negocios/gruposDisparo';
import { resumirClientesSelecionados } from './clientesSelecionadosWhatsApp';
import { filtrarTemplates, motivoBloqueioTemplate, rotuloVariavel } from './whatsappTemplates';
import { ErroRequisicaoWhatsApp } from './ErroRequisicaoWhatsApp';
import { bloqueioModelo, bloqueioPasso, passosWhatsApp, rotuloClientesSelecionados, type PassoWhatsApp } from './whatsappWizard';
import { useWhatsAppDisparo } from './useWhatsAppDisparo';
import { CamposVariaveisWhatsApp, PreviaTextoWhatsApp, ResultadoDisparoWhatsApp, classeCampo } from './WhatsAppCamposMensagem';

interface WhatsAppDisparoModalProps {
  isOpen: boolean;
  negocioIds: string[];
  gruposSelecionados: GrupoDisparo[];
  tipo?: 'individual' | 'massa';
  tituloInicial?: string;
  onClose: () => void;
  onCompleted?: (resultado: WhatsAppDisparoResumoDto) => void;
}

export const WhatsAppDisparoModal: React.FC<WhatsAppDisparoModalProps> = ({ isOpen, ...props }) =>
  isOpen ? <ModalAberto {...props} /> : null;

const ModalAberto: React.FC<Omit<WhatsAppDisparoModalProps, 'isOpen'>> = ({
  negocioIds,
  gruposSelecionados,
  tipo,
  tituloInicial = 'Aviso de parcela em aberto',
  onClose,
  onCompleted,
}) => {
  const { user } = useAuth();
  const [titulo, setTitulo] = useState(tituloInicial);
  const [busca, setBusca] = useState('');
  const [listaAberta, setListaAberta] = useState(false);
  const idListaClientes = useId();
  const [navegacao, setNavegacao] = useState<{ preview: WhatsAppPreviewDto; passo: PassoWhatsApp } | null>(null);
  const conteudo = useRef<HTMLDivElement>(null);
  const tituloPasso = useRef<HTMLHeadingElement>(null);
  const {
    templates, template, selecionarTemplate, preview, erroModelos, erroPreparacao, erroEnvio, carregandoPreview,
    aptos, emMassa, editavel, motivoBloqueio, destinatario, variaveis, pendentes, edicoes, setEdicoes, valoresPadrao,
    valoresDaPrevia, nomeLegado, mensagem, indicePreview, setIndicePreview, sending, resultado, enviar, fechar,
  } = useWhatsAppDisparo({ negocioIds, tipo, titulo, tituloInicial, onClose, onCompleted });
  const resultadosBusca = filtrarTemplates(templates ?? [], busca);
  const opcoes = template && !resultadosBusca.includes(template) ? [template, ...resultadosBusca] : resultadosBusca;

  const passo = navegacao && navegacao.preview === preview ? navegacao.passo : 1;
  const bloqueioInicial = bloqueioModelo({
    titulo, carregando: !templates || carregandoPreview, falhou: !!erroPreparacao,
    temModelo: !!template, aptos, restricao: motivoBloqueio,
  });
  const bloqueioAtual = bloqueioPasso(passo, bloqueioInicial, pendentes.map(rotuloVariavel), emMassa);
  const modeloSelecionado = preview?.template ?? template;

  useEffect(() => {
    if (conteudo.current) conteudo.current.scrollTop = 0;
    tituloPasso.current?.focus({ preventScroll: true });
  }, [passo, resultado]);

  const irParaPasso = (destino: PassoWhatsApp) => {
    if (!preview || sending || (destino > passo && bloqueioAtual)) return;
    setNavegacao({ preview, passo: destino });
  };

  return (
    <div className="fixed inset-0 z-[100] flex items-center justify-center bg-slate-950/60 p-4 backdrop-blur-sm" onMouseDown={fechar}>
      <div role="dialog" aria-modal="true" aria-labelledby="whatsapp-disparo-title" className="flex h-[min(720px,calc(100dvh-2rem))] w-full max-w-2xl flex-col overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-2xl dark:border-slate-700 dark:bg-slate-900" onMouseDown={(event) => event.stopPropagation()}>
        <div className="flex shrink-0 items-center justify-between border-b border-slate-100 px-5 py-4 dark:border-slate-800">
          <div className="flex items-center gap-3">
            <span className="flex h-10 w-10 items-center justify-center rounded-xl bg-emerald-100 text-emerald-700 dark:bg-emerald-950 dark:text-emerald-300">
              <MessageCircle className="h-5 w-5" />
            </span>
            <div>
              <h2 id="whatsapp-disparo-title" className="font-display text-base font-bold text-slate-900 dark:text-slate-100">Enviar mensagem inicial</h2>
              <p className="text-[11px] text-slate-500 dark:text-slate-400">Confira os destinatários antes de confirmar.</p>
            </div>
          </div>
          <button type="button" onClick={fechar} disabled={sending} className="rounded-lg p-2 text-slate-400 hover:bg-slate-100 hover:text-slate-700 dark:hover:bg-slate-800" aria-label="Fechar">
            <X className="h-4 w-4" />
          </button>
        </div>

        {!resultado && (
          <nav aria-label="Passos do envio" className="shrink-0 border-b border-slate-100 px-3 py-2 dark:border-slate-800 sm:px-5">
            <ol className="grid grid-cols-2 gap-1.5">
              {passosWhatsApp.map((nome, indice) => {
                const numero = indice + 1;
                const atual = numero === passo;
                const concluido = numero < passo;
                return (
                  <li key={nome} aria-current={atual ? 'step' : undefined} className={`flex min-w-0 items-center gap-1.5 rounded-lg px-1.5 py-2 text-xs font-semibold sm:px-2 ${
                    atual ? 'bg-emerald-50 text-emerald-800 dark:bg-emerald-950/60 dark:text-emerald-200'
                      : concluido ? 'text-emerald-700 dark:text-emerald-300' : 'text-slate-500 dark:text-slate-400'
                  }`}>
                    <span className="flex h-5 w-5 shrink-0 items-center justify-center rounded-full border border-current" aria-hidden="true">{numero}</span>
                    <span>{nome}{concluido && <span className="sr-only"> (concluído)</span>}</span>
                  </li>
                );
              })}
            </ol>
          </nav>
        )}

        <div ref={conteudo} className="min-h-0 flex-1 overflow-y-auto p-5 custom-scrollbar">
          {resultado ? (
            <ResultadoDisparoWhatsApp resultado={resultado} tituloRef={tituloPasso} />
          ) : (
            <div className="space-y-4">
              <h3 ref={tituloPasso} tabIndex={-1} className="font-display text-sm font-bold text-slate-900 outline-none dark:text-slate-100">
                {passosWhatsApp[passo - 1]}
              </h3>
              {passo === 1 && (
                <>
                  <label className="block">
                    <span className="mb-1.5 block text-[11px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400">Título da campanha</span>
                    <input value={titulo} onChange={(event) => setTitulo(event.target.value)} maxLength={200} className={classeCampo} />
                  </label>

                  {templates ? (
                    <div className="space-y-2">
                      <label className="block">
                        <span className="mb-1.5 block text-[11px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400">Buscar modelo</span>
                        <input type="search" value={busca} onChange={(event) => setBusca(event.target.value)} placeholder="Nome ou trecho da mensagem" disabled={sending} className={classeCampo} />
                      </label>
                      <label className="block">
                        <span className="mb-1.5 block text-[11px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400">Modelo de mensagem</span>
                        <select value={template ? (template.publicId ?? 'padrao') : ''} onChange={(event) => selecionarTemplate(event.target.value)} disabled={sending || carregandoPreview || !templates.length} className={classeCampo}>
                          <option value="" disabled>{templates.length ? 'Selecione um modelo' : 'Nenhum modelo disponível'}</option>
                          {opcoes.map((item) => {
                            const motivo = motivoBloqueioTemplate(item, aptos, tipo);
                            return (
                              <option key={item.publicId ?? 'padrao'} value={item.publicId ?? 'padrao'} disabled={!!motivo}>
                                {item.nome} ({item.idioma}){item.padrao ? ' · Padrão' : ''}{motivo ? ' · Indisponível' : ''}
                              </option>
                            );
                          })}
                        </select>
                      </label>
                      {busca.trim() && !resultadosBusca.length && <p className="text-xs text-slate-500 dark:text-slate-400">Nenhum modelo encontrado para esta busca.</p>}
                      {(motivoBloqueio || opcoes.some(item => motivoBloqueioTemplate(item, aptos, tipo))) && (
                        <p className="text-xs text-amber-800 dark:text-amber-200">
                          {motivoBloqueio ?? 'O envio em massa exige variáveis confirmadas e automáticas.'}
                          {user?.isAdmin && <> <Link to="/whatsapp/variaveis" className="font-semibold underline">Variáveis dos modelos</Link></>}
                        </p>
                      )}
                      {modeloSelecionado && (
                        <section aria-label="Texto do modelo" className="space-y-2 rounded-xl border border-slate-200 bg-slate-50 p-3 text-xs leading-5 text-slate-700 dark:border-slate-800 dark:bg-slate-950/50 dark:text-slate-300">
                          <h4 className="font-semibold text-slate-900 dark:text-slate-100">Texto do modelo</h4>
                          {modeloSelecionado.cabecalho && <p className="whitespace-pre-wrap break-words font-semibold">{modeloSelecionado.cabecalho}</p>}
                          <p className="whitespace-pre-wrap break-words">{modeloSelecionado.corpo}</p>
                          {modeloSelecionado.rodape && <p className="whitespace-pre-wrap break-words text-slate-500 dark:text-slate-400">{modeloSelecionado.rodape}</p>}
                        </section>
                      )}
                    </div>
                  ) : !erroModelos && (
                    <div role="status" className="flex items-center gap-2 py-4 text-sm text-slate-500 dark:text-slate-400">
                      <Loader2 className="h-4 w-4 animate-spin text-emerald-600" /> Carregando modelos…
                    </div>
                  )}

                  {carregandoPreview && (
                    <div role="status" className="flex items-center gap-2 py-4 text-sm text-slate-500 dark:text-slate-400">
                      <Loader2 className="h-4 w-4 animate-spin text-emerald-600" /> Preparando destinatários…
                    </div>
                  )}

                  {preview && (
                    <div className="rounded-xl border border-slate-200 dark:border-slate-800">
                      <button type="button" aria-expanded={listaAberta} aria-controls={idListaClientes}
                        onClick={() => setListaAberta((aberta) => !aberta)}
                        className="flex w-full items-center justify-between gap-2 rounded-xl px-3 py-2 text-left text-xs font-semibold text-slate-700 hover:bg-slate-50 dark:text-slate-200 dark:hover:bg-slate-800"
                      >
                        {rotuloClientesSelecionados(gruposSelecionados.length)}
                        <ChevronDown aria-hidden="true" className={`h-4 w-4 shrink-0 ${listaAberta ? 'rotate-180' : ''}`} />
                      </button>
                      <ul id={idListaClientes} hidden={!listaAberta} className="max-h-52 divide-y divide-slate-100 overflow-y-auto border-t border-slate-100 px-3 dark:divide-slate-800 dark:border-slate-800">
                        {listaAberta && resumirClientesSelecionados(gruposSelecionados, preview).map((item) => (
                          <li key={item.chave} className="flex flex-wrap items-baseline gap-x-2 py-2 text-xs text-slate-700 dark:text-slate-200">
                            <span>{item.nome}</span>
                            {item.motivos.length > 0 && (
                              <span className="text-[11px] text-slate-600 dark:text-slate-400">
                                {item.apto ? 'Parte da seleção não será incluída' : 'Não receberá'}: {item.motivos.join(' · ')}
                              </span>
                            )}
                          </li>
                        ))}
                      </ul>
                    </div>
                  )}
                  {erroPreparacao && <ErroRequisicaoWhatsApp erro={erroPreparacao} />}
                </>
              )}

              {passo === 2 && destinatario && (
                <>
                  <CamposVariaveisWhatsApp variaveis={variaveis} valoresPadrao={valoresPadrao} edicoes={edicoes}
                    setEdicoes={setEdicoes} editavel={editavel} emMassa={emMassa} sending={sending} />
                  <div className="rounded-xl border border-slate-200 bg-slate-50 p-4 dark:border-slate-800 dark:bg-slate-950/50">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <p className="text-[10px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400">Prévia da mensagem</p>
                      {emMassa ? (
                        <div className="flex items-center gap-2 text-xs text-slate-600 dark:text-slate-300">
                          <button type="button" onClick={() => setIndicePreview(indicePreview - 1)} disabled={sending || indicePreview === 0} className="rounded-md px-2 py-1 font-semibold hover:bg-slate-200 disabled:opacity-50 dark:hover:bg-slate-800">Anterior</button>
                          <span>{indicePreview + 1} de {aptos}</span>
                          <button type="button" onClick={() => setIndicePreview(indicePreview + 1)} disabled={sending || indicePreview + 1 === aptos} className="rounded-md px-2 py-1 font-semibold hover:bg-slate-200 disabled:opacity-50 dark:hover:bg-slate-800">Próximo</button>
                        </div>
                      ) : <span className="text-xs text-slate-600 dark:text-slate-300">1 de 1</span>}
                    </div>
                    <div aria-live={emMassa ? 'polite' : undefined}>
                      <p className="mt-2 text-xs font-semibold text-slate-700 dark:text-slate-200">{destinatario.nome}</p>
                      <PreviaTextoWhatsApp mensagem={mensagem} modelo={preview?.mensagemTemplate ?? ''}
                        valores={valoresDaPrevia} nomeLegado={nomeLegado} />
                    </div>
                  </div>
                </>
              )}

              {passo === 2 && erroEnvio && <ErroRequisicaoWhatsApp erro={erroEnvio} />}
            </div>
          )}
        </div>

        <div className="shrink-0 space-y-2 border-t border-slate-100 px-4 py-3 dark:border-slate-800 sm:px-5">
          {!resultado && bloqueioAtual && (
            <p id="whatsapp-bloqueio-passo" role="status" className="text-xs font-semibold text-amber-800 dark:text-amber-200">
              {bloqueioAtual}
            </p>
          )}
          <div className="flex flex-wrap justify-end gap-2">
            <button type="button" onClick={fechar} disabled={sending} className="h-9 rounded-xl border border-slate-200 px-4 text-xs font-semibold text-slate-600 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800">{resultado ? 'Fechar' : 'Cancelar'}</button>
            {!resultado && passo > 1 && (
              <button type="button" onClick={() => irParaPasso(1)} disabled={sending} className="h-9 rounded-xl border border-slate-200 px-4 text-xs font-semibold text-slate-600 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800">Voltar</button>
            )}
            {!resultado && (
              <button
                type="button"
                onClick={() => passo === 2 ? void enviar() : irParaPasso(2)}
                disabled={sending || !!bloqueioAtual}
                aria-describedby={bloqueioAtual ? 'whatsapp-bloqueio-passo' : undefined}
                className="inline-flex h-9 items-center gap-2 rounded-xl bg-emerald-600 px-4 text-xs font-bold text-white hover:bg-emerald-700 disabled:cursor-not-allowed disabled:opacity-40"
              >
                {passo === 2
                  ? <>{sending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Send className="h-4 w-4" />}{sending ? 'Enviando…' : `Confirmar envio (${aptos})`}</>
                  : 'Avançar'}
              </button>
            )}
          </div>
        </div>
      </div>
    </div>
  );
};
