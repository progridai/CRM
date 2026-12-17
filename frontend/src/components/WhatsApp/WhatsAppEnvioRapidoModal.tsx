import { useEffect, useMemo, useRef, useState } from 'react';
import { Loader2, MessageCircle, Send, X } from 'lucide-react';
import type { NegocioDto } from '../../services/negociosService';
import type { WhatsAppDisparoResumoDto, WhatsAppTelefoneDto, WhatsAppTelefoneSelecionado } from '../../services/whatsappService';
import { ErroRequisicaoWhatsApp } from './ErroRequisicaoWhatsApp';
import { CamposVariaveisWhatsApp, FalhasDisparoWhatsApp, PreviaTextoWhatsApp, ResultadoDisparoWhatsApp, classeCampo } from './WhatsAppCamposMensagem';
import { useWhatsAppDisparo } from './useWhatsAppDisparo';
import { bloqueioDestinatarioRapido, telefonesMarcados, tituloEnvioRapido } from './whatsappEnvioRapido';
import { WhatsAppResultadoTelefones, WhatsAppTelefonesRapido } from './WhatsAppTelefonesRapido';
import { rotuloVariavel } from './whatsappTemplates';

interface Props {
  negocio: Pick<NegocioDto, 'publicId' | 'referencia' | 'nomeCliente'>;
  onClose: () => void;
  onCompleted?: (resultado: WhatsAppDisparoResumoDto) => void;
}

export function WhatsAppEnvioRapidoModal({ negocio, onClose, onCompleted }: Props) {
  const [escolha, setEscolha] = useState<WhatsAppTelefoneSelecionado[] | null>(null);
  const titulo = tituloEnvioRapido(negocio.referencia, negocio.nomeCliente);
  const negocioIds = useMemo(() => [negocio.publicId], [negocio.publicId]);
  const {
    templates, template, selecionarTemplate, preview, erroPreparacao, erroEnvio, carregandoPreview,
    variaveis, pendentes, edicoes, setEdicoes, valoresPadrao, valoresDaPrevia, nomeLegado, mensagem,
    editavel, sending, resultado, enviar, fechar,
  } = useWhatsAppDisparo({ negocioIds, tipo: 'individual', titulo, tituloInicial: titulo, selecionarTelefones: true, onClose, onCompleted });
  const tituloModal = useRef<HTMLHeadingElement>(null);
  const tituloResultado = useRef<HTMLHeadingElement>(null);
  const preparando = (!templates || carregandoPreview) && !erroPreparacao;
  const telefones = preview?.telefones ?? [];
  const marcados = telefonesMarcados(telefones, escolha);
  const bloqueioDestinatario = preview && (preview.itensExcluidos[0]?.motivo
    ?? bloqueioDestinatarioRapido(telefones, marcados.length));

  function marcarTelefone(telefone: WhatsAppTelefoneDto, marcar: boolean) {
    if (!telefone.numero || telefone.motivo) return;
    setEscolha(marcar ? [...marcados, { id: telefone.id, numero: telefone.numero }]
      : marcados.filter(item => item.id !== telefone.id));
  }
  const aviso = bloqueioDestinatario ?? (pendentes.length
    ? `Preencha ${pendentes.map(rotuloVariavel).join(', ')} para enviar.`
    : templates?.length === 0 ? 'Nenhum modelo de mensagem está disponível.' : undefined);
  const podeEnviar = !!preview && !!template && !erroPreparacao && !aviso && editavel && !sending;
  const erro = erroPreparacao ?? erroEnvio;

  useEffect(() => {
    (resultado ? tituloResultado : tituloModal).current?.focus({ preventScroll: true });
  }, [resultado]);

  return (
    <div className="fixed inset-0 z-[100] flex items-center justify-center bg-slate-950/60 p-4 backdrop-blur-sm" onMouseDown={fechar}>
      <div role="dialog" aria-modal="true" aria-labelledby="whatsapp-rapido-title"
        className="flex max-h-[calc(100dvh-2rem)] w-full max-w-lg flex-col overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-2xl dark:border-slate-700 dark:bg-slate-900"
        onMouseDown={(event) => event.stopPropagation()}
        onKeyDown={(event) => { if (event.key === 'Escape') fechar(); }}
      >
        <header className="flex shrink-0 items-center justify-between gap-3 border-b border-slate-100 px-4 py-3 dark:border-slate-800 sm:px-5">
          <div className="flex min-w-0 items-center gap-3">
            <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-emerald-100 text-emerald-700 dark:bg-emerald-950 dark:text-emerald-300">
              <MessageCircle aria-hidden="true" className="h-5 w-5" />
            </span>
            <div className="min-w-0">
              <h2 id="whatsapp-rapido-title" ref={tituloModal} tabIndex={-1} className="font-display text-base font-bold text-slate-900 outline-none dark:text-slate-100">Enviar mensagem inicial</h2>
              <p className="truncate text-xs text-slate-500 dark:text-slate-400">{negocio.nomeCliente}</p>
            </div>
          </div>
          <button type="button" onClick={fechar} disabled={sending} className="rounded-lg p-2 text-slate-400 hover:bg-slate-100 dark:hover:bg-slate-800" aria-label="Fechar">
            <X aria-hidden="true" className="h-4 w-4" />
          </button>
        </header>

        <div className="min-h-0 space-y-3 overflow-y-auto p-4 custom-scrollbar sm:px-5">
          {resultado?.resultadosPorNumero?.length
            ? <>
              <WhatsAppResultadoTelefones resultados={resultado.resultadosPorNumero} tituloRef={tituloResultado} />
              <FalhasDisparoWhatsApp resultado={resultado} />
            </>
            : resultado ? <ResultadoDisparoWhatsApp resultado={resultado} tituloRef={tituloResultado} /> : (
            <>
              {templates && (
                <label className="block">
                  <span className="mb-1 block text-xs font-semibold text-slate-700 dark:text-slate-300">Modelo de mensagem</span>
                  <select value={template?.publicId ?? (template ? 'padrao' : '')}
                    onChange={(event) => selecionarTemplate(event.target.value)}
                    disabled={sending || !templates.length} className={classeCampo}
                  >
                    {!templates.length && <option value="">Nenhum modelo disponível</option>}
                    {templates.map((item) => (
                      <option key={item.publicId ?? 'padrao'} value={item.publicId ?? 'padrao'}>
                        {item.nome} ({item.idioma}){item.padrao ? ' · Padrão' : ''}
                      </option>
                    ))}
                  </select>
                </label>
              )}

              {preparando && (
                <p role="status" className="flex items-center gap-2 text-xs text-slate-500 dark:text-slate-400">
                  <Loader2 aria-hidden="true" className="h-4 w-4 animate-spin text-emerald-600" />
                  {templates ? 'Preparando a prévia…' : 'Carregando modelos…'}
                </p>
              )}

              {telefones.length > 0 && (
                <WhatsAppTelefonesRapido telefones={telefones} marcados={marcados} onChange={marcarTelefone} disabled={sending} />
              )}

              {preview && editavel && (
                <>
                  <CamposVariaveisWhatsApp variaveis={variaveis} valoresPadrao={valoresPadrao} edicoes={edicoes}
                    setEdicoes={setEdicoes} editavel emMassa={false} sending={sending} />
                  <div className="rounded-xl border border-slate-200 bg-slate-50 p-3 dark:border-slate-800 dark:bg-slate-950/50">
                    <h3 className="text-xs font-semibold text-slate-800 dark:text-slate-200">Prévia final</h3>
                    <PreviaTextoWhatsApp mensagem={mensagem} modelo={preview.mensagemTemplate}
                      valores={valoresDaPrevia} nomeLegado={nomeLegado} />
                  </div>
                </>
              )}
              {erro && <ErroRequisicaoWhatsApp erro={erro} />}
              {aviso && (
                <p id="whatsapp-rapido-aviso" role="status" className="rounded-lg bg-amber-50 px-3 py-2 text-xs font-semibold text-amber-900 dark:bg-amber-950/50 dark:text-amber-200">
                  {aviso}
                </p>
              )}
            </>
          )}
        </div>

        <footer className="flex shrink-0 justify-end gap-2 border-t border-slate-100 px-4 py-3 dark:border-slate-800 sm:px-5">
          <button type="button" onClick={fechar} disabled={sending}
            className="h-9 rounded-xl border border-slate-200 px-4 text-xs font-semibold text-slate-600 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
          >{resultado ? 'Fechar' : 'Cancelar'}</button>
          {!resultado && (
            <button type="button" onClick={() => { if (podeEnviar) void enviar(marcados); }} disabled={!podeEnviar}
              aria-describedby={aviso ? 'whatsapp-rapido-aviso' : undefined}
              className="inline-flex h-9 items-center gap-2 rounded-xl bg-emerald-600 px-4 text-xs font-bold text-white hover:bg-emerald-700 disabled:cursor-not-allowed disabled:opacity-40"
            >
              {sending ? <Loader2 aria-hidden="true" className="h-4 w-4 animate-spin" /> : <Send aria-hidden="true" className="h-4 w-4" />}
              {sending ? 'Enviando…' : marcados.length > 1 ? `Enviar para ${marcados.length} números` : 'Enviar'}
            </button>
          )}
        </footer>
      </div>
    </div>
  );
}
