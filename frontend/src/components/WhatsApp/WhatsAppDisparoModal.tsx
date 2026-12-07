import React, { useEffect, useState } from 'react';
import { isCancel } from 'axios';
import { AlertCircle, CheckCircle2, Info, Loader2, MessageCircle, Send, X, XCircle } from 'lucide-react';
import {
  criarDisparoWhatsApp,
  listarTemplatesWhatsApp,
  prepararDisparoWhatsApp,
  type WhatsAppDisparoResumoDto,
  type WhatsAppPreviewDto,
  type WhatsAppTemplateDto,
} from '../../services/whatsappService';
import { filtrarTemplates, formatarAvisoPreviewEmMassa, limiteVariavel, motivoBloqueioTemplate, obterSobrescritas, renderizarMensagem, rotuloVariavel } from './whatsappTemplates';

import { ErroRequisicaoWhatsApp } from './ErroRequisicaoWhatsApp';
import { detalharErroWhatsApp, type ErroWhatsApp } from './erroWhatsApp';
import { TodasMensagensWhatsApp } from './TodasMensagensWhatsApp';

interface WhatsAppDisparoModalProps {
  isOpen: boolean;
  negocioIds: string[];
  tipo?: 'individual' | 'massa';
  tituloInicial?: string;
  onClose: () => void;
  onCompleted?: (resultado: WhatsAppDisparoResumoDto) => void;
}

const classeCampo = 'h-10 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm text-slate-800 outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100';

export const WhatsAppDisparoModal: React.FC<WhatsAppDisparoModalProps> = ({ isOpen, ...props }) =>
  isOpen ? <ModalAberto {...props} /> : null;

const ModalAberto: React.FC<Omit<WhatsAppDisparoModalProps, 'isOpen'>> = ({
  negocioIds,
  tipo,
  tituloInicial = 'Aviso de parcela em aberto',
  onClose,
  onCompleted,
}) => {
  const [titulo, setTitulo] = useState(tituloInicial);
  const [templates, setTemplates] = useState<WhatsAppTemplateDto[] | null>(null);
  const [template, setTemplate] = useState<WhatsAppTemplateDto | null>(null);
  const [busca, setBusca] = useState('');
  const [indicePreview, setIndicePreview] = useState(0);
  const [edicoes, setEdicoes] = useState<Record<string, string>>({});
  const [consulta, setConsulta] = useState<{
    negocioIds: string[];
    template: WhatsAppTemplateDto;
    preview?: WhatsAppPreviewDto;
    erro?: ErroWhatsApp;
  } | null>(null);
  const [sending, setSending] = useState(false);
  const [error, setError] = useState<ErroWhatsApp | null>(null);
  const [resultado, setResultado] = useState<WhatsAppDisparoResumoDto | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    listarTemplatesWhatsApp(controller.signal)
      .then((modelos) => {
        if (controller.signal.aborted) return;
        setTemplates(modelos);
        setTemplate(modelos.find((item) => item.padrao) ?? modelos[0] ?? null);
      })
      .catch((requestError) => {
        if (!controller.signal.aborted && !isCancel(requestError)) {
          setError(detalharErroWhatsApp(requestError, 'carregar os modelos de WhatsApp', '/api/whatsapp/templates', 'GET'));
        }
      });
    return () => controller.abort();
  }, []);

  useEffect(() => {
    if (!template || !negocioIds.length) return;
    const controller = new AbortController();
    prepararDisparoWhatsApp({ titulo: tituloInicial, negocioIds, tipo, templateId: template.publicId ?? undefined }, controller.signal)
      .then((data) => {
        if (controller.signal.aborted) return;
        setIndicePreview(0);
        setEdicoes({});
        setConsulta({ negocioIds, template, preview: data });
      })
      .catch((requestError) => {
        if (!controller.signal.aborted && !isCancel(requestError)) {
          setConsulta({ negocioIds, template, erro: detalharErroWhatsApp(requestError,
            'preparar a prévia do disparo', '/api/whatsapp/disparos/preview', 'POST') });
        }
      });
    return () => controller.abort();
  }, [template, negocioIds, tipo, tituloInicial]);

  const consultaAtual = consulta?.negocioIds === negocioIds && consulta.template === template ? consulta : null;
  const preview = consultaAtual?.preview;
  const erroVisivel = error ?? consultaAtual?.erro;
  const aptos = preview?.aptos ?? 0;
  const emMassa = aptos > 1;
  const editavel = aptos === 1;
  const modeloPreview = preview?.template;
  const motivoBloqueio = modeloPreview && motivoBloqueioTemplate(modeloPreview, aptos);
  const destinatario = !motivoBloqueio ? preview?.destinatarios[indicePreview] : undefined;
  const valoresPadrao = destinatario?.variaveis ?? {};
  const sobrescritas = obterSobrescritas(edicoes, valoresPadrao, aptos);
  const variaveis = modeloPreview?.variaveis.filter((variavel, i, lista) =>
    lista.findIndex((item) => item.chave === variavel.chave) === i) ?? [];
  const pendentes = variaveis.filter(({ chave }) =>
    preview?.variaveisPendentes.includes(chave) && !Object.hasOwn(sobrescritas, chave));
  const mensagem = preview && destinatario && (emMassa ? destinatario.mensagem : renderizarMensagem(
    preview.mensagemTemplate, { ...valoresPadrao, ...sobrescritas },
    modeloPreview?.padrao && modeloPreview.parameterFormat === 'POSITIONAL',
  ));
  const resultadosBusca = filtrarTemplates(templates ?? [], busca);
  const opcoes = template && !resultadosBusca.includes(template) ? [template, ...resultadosBusca] : resultadosBusca;
  const carregandoPreview = !!template && !consultaAtual;

  const selecionarTemplate = (id: string) => {
    const escolhido = templates?.find((item) => (item.publicId ?? 'padrao') === id);
    if (!escolhido || escolhido === template || motivoBloqueioTemplate(escolhido, aptos)) return;
    setTemplate(escolhido);
    setConsulta(null);
    setError(null);
    setEdicoes({});
  };

  const enviar = async () => {
    if (sending || !titulo.trim() || !preview?.aptos || !template || motivoBloqueio || pendentes.length) return;
    setSending(true);
    setError(null);
    try {
      const data = await criarDisparoWhatsApp({
        titulo: titulo.trim(), negocioIds, tipo,
        templateId: preview.template.publicId ?? undefined, variaveis: editavel ? sobrescritas : undefined,
      });
      setResultado(data);
      onCompleted?.(data);
    } catch (requestError) {
      setError(detalharErroWhatsApp(requestError, 'confirmar o disparo', '/api/whatsapp/disparos', 'POST', true));
    } finally {
      setSending(false);
    }
  };

  const fechar = () => {
    if (!sending) onClose();
  };

  const accepted = resultado?.status === 'aceito_fornecedor';
  const uncertain = resultado?.status === 'resultado_incerto';

  return (
    <div className="fixed inset-0 z-[100] flex items-center justify-center bg-slate-950/60 p-4 backdrop-blur-sm" onMouseDown={fechar}>
      <div role="dialog" aria-modal="true" aria-labelledby="whatsapp-disparo-title" className="flex max-h-[90vh] w-full max-w-2xl flex-col overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-2xl dark:border-slate-700 dark:bg-slate-900" onMouseDown={(event) => event.stopPropagation()}>
        <div className="flex items-center justify-between border-b border-slate-100 px-5 py-4 dark:border-slate-800">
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

        <div className="min-h-0 flex-1 overflow-y-auto p-5 custom-scrollbar">
          {resultado ? (
            <div className={`rounded-2xl border p-5 ${accepted ? 'border-emerald-200 bg-emerald-50 dark:border-emerald-800 dark:bg-emerald-950/30' : uncertain ? 'border-amber-200 bg-amber-50 dark:border-amber-800 dark:bg-amber-950/30' : 'border-rose-200 bg-rose-50 dark:border-rose-800 dark:bg-rose-950/30'}`}>
              <div className="flex items-start gap-3">
                {accepted ? <CheckCircle2 className="h-6 w-6 shrink-0 text-emerald-600" /> : uncertain ? <AlertCircle className="h-6 w-6 shrink-0 text-amber-600" /> : <XCircle className="h-6 w-6 shrink-0 text-rose-600" />}
                <div>
                  <h3 className="font-bold text-slate-900 dark:text-slate-100">{accepted ? 'Campanha aceita pela Sisnetsul' : uncertain ? 'Envio sem confirmação' : 'Envio rejeitado pela Sisnetsul'}</h3>
                  <p className="mt-1 text-xs leading-5 text-slate-600 dark:text-slate-300">{resultado.mensagemRetorno || resultado.erro || 'Consulte o histórico para mais detalhes.'}</p>
                  {resultado.campanhaIdExterno && <p className="mt-2 text-[11px] font-semibold text-slate-500">Campanha externa #{resultado.campanhaIdExterno}</p>}
                </div>
              </div>
            </div>
          ) : (
            <div className="space-y-4">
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
                        const motivo = motivoBloqueioTemplate(item, aptos);
                        return (
                          <option key={item.publicId ?? 'padrao'} value={item.publicId ?? 'padrao'} disabled={!!motivo}>
                            {item.nome} ({item.idioma}){item.padrao ? ' · Padrão' : ''}{motivo ? ` · ${motivo}` : ''}
                          </option>
                        );
                      })}
                    </select>
                  </label>
                  {busca.trim() && !resultadosBusca.length && <p className="text-xs text-slate-500 dark:text-slate-400">Nenhum modelo encontrado para esta busca.</p>}
                  {motivoBloqueio ? (
                    <p role="alert" className="text-xs font-semibold text-amber-700 dark:text-amber-300">{motivoBloqueio} Escolha outro modelo.</p>
                  ) : opcoes.some((item) => motivoBloqueioTemplate(item, aptos)) && (
                    <p className="text-xs text-slate-500 dark:text-slate-400">Modelos indisponíveis têm variável sem preenchimento automático. Use-os só no envio individual.</p>
                  )}
                </div>
              ) : !error && (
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
                <>
                  <div className="grid grid-cols-3 gap-3">
                    <div className="rounded-xl border border-slate-200 p-3 dark:border-slate-800"><p className="text-[10px] font-bold uppercase text-slate-400">Selecionados</p><p className="mt-1 text-xl font-extrabold text-slate-900 dark:text-slate-100">{preview.selecionados}</p></div>
                    <div className="rounded-xl border border-emerald-200 p-3 dark:border-emerald-900"><p className="text-[10px] font-bold uppercase text-emerald-600">Aptos</p><p className="mt-1 text-xl font-extrabold text-emerald-600">{preview.aptos}</p></div>
                    <div className="rounded-xl border border-amber-200 p-3 dark:border-amber-900"><p className="text-[10px] font-bold uppercase text-amber-600">Excluídos</p><p className="mt-1 text-xl font-extrabold text-amber-600">{preview.excluidos}</p></div>
                  </div>

                  {destinatario && (
                    <>
                      {variaveis.length > 0 && (
                        <div>
                          <div className="grid gap-3 sm:grid-cols-2">
                            {variaveis.map((variavel) => {
                              const { chave, exemplo } = variavel;
                              const valorPadrao = Object.hasOwn(valoresPadrao, chave) ? valoresPadrao[chave] : '';
                              return (
                                <label key={chave} className="block">
                                  <span className="mb-1.5 block text-[11px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400">{rotuloVariavel(variavel)}</span>
                                  <input
                                    value={editavel && Object.hasOwn(edicoes, chave) ? edicoes[chave] : valorPadrao}
                                    onChange={(event) => setEdicoes({ ...edicoes, [chave]: event.target.value })}
                                    maxLength={limiteVariavel(variavel)}
                                    placeholder={editavel ? exemplo ?? undefined : undefined}
                                    readOnly={!editavel}
                                    disabled={sending}
                                    className={`${classeCampo} read-only:bg-slate-100 dark:read-only:bg-slate-800`}
                                  />
                                  {emMassa && <span className="mt-1 block text-[11px] text-slate-500 dark:text-slate-400">Preenchido por cliente</span>}
                                </label>
                              );
                            })}
                          </div>
                          {pendentes.length > 0 && (
                            <p role="status" className="mt-2 text-xs font-semibold text-amber-700 dark:text-amber-300">
                              {emMassa
                                ? `Há clientes sem dados para ${pendentes.map(rotuloVariavel).join(', ')}. Confira os cadastros para habilitar o envio.`
                                : `Preencha ${pendentes.map(rotuloVariavel).join(', ')} para habilitar o envio.`}
                            </p>
                          )}
                        </div>
                      )}
                      <div className="rounded-xl border border-slate-200 bg-slate-50 p-4 dark:border-slate-800 dark:bg-slate-950/50">
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <p className="text-[10px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400">Prévia da mensagem</p>
                          {emMassa && (
                            <div className="flex items-center gap-2 text-xs text-slate-600 dark:text-slate-300">
                              <button type="button" onClick={() => setIndicePreview(indicePreview - 1)} disabled={sending || indicePreview === 0} className="rounded-md px-2 py-1 font-semibold hover:bg-slate-200 disabled:opacity-50 dark:hover:bg-slate-800">Anterior</button>
                              <span>{indicePreview + 1} de {aptos}</span>
                              <button type="button" onClick={() => setIndicePreview(indicePreview + 1)} disabled={sending || indicePreview + 1 === aptos} className="rounded-md px-2 py-1 font-semibold hover:bg-slate-200 disabled:opacity-50 dark:hover:bg-slate-800">Próximo</button>
                            </div>
                          )}
                        </div>
                        {emMassa && (
                          <div className="mt-2 flex items-start gap-2 rounded-lg border border-amber-200 bg-amber-50 px-3 py-2 text-xs font-medium leading-5 text-amber-900 dark:border-amber-800 dark:bg-amber-950/50 dark:text-amber-200">
                            <Info aria-hidden="true" className="mt-0.5 h-4 w-4 shrink-0" />
                            <p>{formatarAvisoPreviewEmMassa(aptos, variaveis)}</p>
                          </div>
                        )}
                        <div aria-live={emMassa ? 'polite' : undefined}>
                          <p className="mt-2 whitespace-pre-wrap text-xs leading-5 text-slate-700 dark:text-slate-300">{mensagem}</p>
                        </div>
                      </div>
                      {emMassa && <TodasMensagensWhatsApp destinatarios={preview.destinatarios} />}
                    </>
                  )}

                  <div className="overflow-hidden rounded-xl border border-slate-200 dark:border-slate-800">
                    <div className="max-h-48 overflow-y-auto custom-scrollbar">
                      {preview.destinatarios.map((destinatario) => (
                        <div key={`${destinatario.negocioPublicId}-${destinatario.numero}`} className="flex items-center justify-between border-b border-slate-100 px-3 py-2.5 last:border-0 dark:border-slate-800">
                          <span className="truncate text-xs font-semibold text-slate-800 dark:text-slate-100">{destinatario.nome}</span>
                          <span className="ml-3 shrink-0 text-[11px] text-slate-500">+{destinatario.numero}</span>
                        </div>
                      ))}
                      {preview.itensExcluidos.map((item) => (
                        <div key={`${item.negocioPublicId}-${item.motivo}`} className="flex items-start gap-2 border-b border-slate-100 bg-amber-50/50 px-3 py-2.5 last:border-0 dark:border-slate-800 dark:bg-amber-950/10">
                          <XCircle className="mt-0.5 h-3.5 w-3.5 shrink-0 text-amber-500" />
                          <div className="min-w-0"><p className="truncate text-xs font-semibold text-slate-700 dark:text-slate-200">{item.nome}</p><p className="text-[10px] text-amber-700 dark:text-amber-300">{item.motivo}</p></div>
                        </div>
                      ))}
                    </div>
                  </div>
                </>
              )}
            </div>
          )}

          {erroVisivel && (
            <div className="mt-4"><ErroRequisicaoWhatsApp erro={erroVisivel} /></div>
          )}
        </div>

        <div className="flex justify-end gap-2 border-t border-slate-100 px-5 py-4 dark:border-slate-800">
          <button type="button" onClick={fechar} disabled={sending} className="h-9 rounded-xl border border-slate-200 px-4 text-xs font-semibold text-slate-600 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800">{resultado ? 'Fechar' : 'Cancelar'}</button>
          {!resultado && (
            <button type="button" onClick={() => void enviar()} disabled={sending || !preview?.aptos || !template || !!motivoBloqueio || !titulo.trim() || pendentes.length > 0} className="inline-flex h-9 items-center gap-2 rounded-xl bg-emerald-600 px-4 text-xs font-bold text-white hover:bg-emerald-700 disabled:cursor-not-allowed disabled:opacity-40">
              {sending ? <Loader2 className="h-4 w-4 animate-spin" /> : <Send className="h-4 w-4" />}
              {sending ? 'Enviando…' : `Confirmar envio${preview?.aptos ? ` (${preview.aptos})` : ''}`}
            </button>
          )}
        </div>
      </div>
    </div>
  );
};
