import React, { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { SisnetsulImportarCsv } from '../components/Integracoes/SisnetsulImportarCsv';
import { SisnetsulModelos } from '../components/Integracoes/SisnetsulModelos';
import { SisnetsulOperadores } from '../components/Integracoes/SisnetsulOperadores';
import { WebhooksConfiguracao } from '../components/Integracoes/WebhooksConfiguracao';
import { resolverFilaPadrao } from '../components/Integracoes/sisnetsulVinculos';
import { CheckCircle2, KeyRound, Loader2, MessageCircle, PlugZap, RefreshCw, Save, Server } from 'lucide-react';
import { obterDiretorioSisnetsul, ROTA_SISNETSUL, sincronizarSisnetsul, type SisnetsulDiretorio } from '../services/sisnetsulService';
import { useAuth } from '../auth/AuthProvider';
import { ComteleConfiguracaoForm } from '../components/Sms/ComteleConfiguracaoForm';
import { AssertivaConfiguracaoForm } from '../components/Assertiva/AssertivaConfiguracaoForm';
import { VoipConfiguracaoForm } from '../components/Voip/VoipConfiguracaoForm';
import {
  atualizarConfiguracaoWhatsApp,
  obterConfiguracaoWhatsApp,
  type AtualizarWhatsAppConfiguracaoPayload,
  type WhatsAppConfiguracaoDto,
} from '../services/whatsappService';

import { ErroRequisicaoAviso } from '../components/Erros/ErroRequisicaoAviso';
import { detalharErroRequisicao, type ErroRequisicao } from '../components/Erros/erroRequisicao';

const ROTA_CONFIGURACAO = '/api/integracoes/whatsapp';

export const IntegracoesPage: React.FC = () => {
  const { user } = useAuth();
  const [aba, setAba] = useState<'sisnetsul' | 'assertiva' | 'voip' | 'sms' | 'webhooks'>('sisnetsul');
  const exibirAssertiva = user?.isAdmin && user.podeUsarAssertiva;
  const exibirVoip = user?.isAdmin && user.podeUsarDiscadorVoip;
  const exibirSms = user?.isAdmin && user.podeUsarComtele === true;
  const abaAtiva = aba === 'assertiva' && exibirAssertiva ? 'assertiva'
    : aba === 'voip' && exibirVoip ? 'voip'
    : aba === 'sms' && exibirSms ? 'sms'
    : aba === 'webhooks' && user?.isAdmin ? 'webhooks'
    : 'sisnetsul';
  const botoes = 'border-b-2 px-3 py-2 text-sm font-semibold';
  const ativo = 'border-indigo-500 text-indigo-700 dark:text-indigo-300';
  const inativo = 'border-transparent text-slate-500 dark:text-slate-400';

  return (
    <div className="mx-auto w-full max-w-6xl space-y-5">
      <div className="flex items-start gap-3">
        <span className="flex h-11 w-11 items-center justify-center rounded-2xl bg-indigo-100 text-indigo-700 dark:bg-indigo-950 dark:text-indigo-300"><PlugZap className="h-5 w-5" /></span>
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-slate-900 dark:text-slate-100">Integrações</h1>
          <p className="mt-0.5 text-xs text-slate-500 dark:text-slate-400">Configurações técnicas disponíveis somente para administradores.</p>
        </div>
      </div>
      <div className="flex flex-wrap gap-2 border-b border-slate-200 dark:border-slate-800" aria-label="Integrações">
        <button type="button" aria-pressed={abaAtiva === 'sisnetsul'} onClick={() => setAba('sisnetsul')}
          className={`${botoes} ${abaAtiva === 'sisnetsul' ? ativo : inativo}`}>Sisnetsul</button>
        {exibirAssertiva && <button type="button" aria-pressed={abaAtiva === 'assertiva'} onClick={() => setAba('assertiva')}
          className={`${botoes} ${abaAtiva === 'assertiva' ? ativo : inativo}`}>Assertiva</button>}
        {exibirVoip && <button type="button" aria-pressed={abaAtiva === 'voip'} onClick={() => setAba('voip')}
          className={`${botoes} ${abaAtiva === 'voip' ? ativo : inativo}`}>Discador VoIP</button>}
        {exibirSms && <button type="button" aria-pressed={abaAtiva === 'sms'} onClick={() => setAba('sms')}
          className={`${botoes} ${abaAtiva === 'sms' ? ativo : inativo}`}>SMS</button>}
        {user?.isAdmin && <button type="button" aria-pressed={abaAtiva === 'webhooks'} onClick={() => setAba('webhooks')}
          className={`${botoes} ${abaAtiva === 'webhooks' ? ativo : inativo}`}>Webhooks</button>}
      </div>
      <div hidden={abaAtiva !== 'sisnetsul'}>{user?.isAdmin && <SisnetsulConfiguracao />}</div>
      {abaAtiva === 'assertiva' && <AssertivaConfiguracaoForm />}
      {abaAtiva === 'voip' && <VoipConfiguracaoForm />}
      {abaAtiva === 'sms' && <ComteleConfiguracaoForm />}
      {abaAtiva === 'webhooks' && <WebhooksConfiguracao />}
    </div>
  );
};

const subAbasSisnetsul = [
  { id: 'conexao', rotulo: 'Conexão' },
  { id: 'modelos', rotulo: 'Modelos' },
  { id: 'usuarios', rotulo: 'Usuários e filas' },
] as const;

const SisnetsulConfiguracao: React.FC = () => {
  const [parametros, setParametros] = useSearchParams();
  const abaPedida = parametros.get('sisnetsul');
  const subAba = abaPedida === 'csv' || abaPedida === 'sincronizacao' ? 'modelos'
    : subAbasSisnetsul.find(item => item.id === abaPedida)?.id ?? 'conexao';
  const [revisaoCatalogo, setRevisaoCatalogo] = useState(0);
  const [diretorio, setDiretorio] = useState<SisnetsulDiretorio | null>(null);
  const [sincronizando, setSincronizando] = useState(false);
  const [erroSync, setErroSync] = useState<ErroRequisicao | null>(null);
  const [config, setConfig] = useState<WhatsAppConfiguracaoDto | null>(null);
  const [form, setForm] = useState<AtualizarWhatsAppConfiguracaoPayload | null>(null);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<ErroRequisicao | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  const carregar = async () => {
    setLoading(true);
    setError(null);
    let rota: string = ROTA_SISNETSUL;
    try {
      const catalogo = await obterDiretorioSisnetsul();
      setDiretorio(catalogo);
      if (!catalogo.ativo) return;
      rota = ROTA_CONFIGURACAO;
      const data = await obterConfiguracaoWhatsApp();
      setConfig(data);
      setForm({
        baseUrl: data.baseUrl,
        endpointDisparo: data.endpointDisparo,
        canal: data.canal,
        templatePadrao: data.templatePadrao,
        templateLanguage: data.templateLanguage,
        mensagemTemplate: data.mensagemTemplate,
        seguroPadrao: data.seguroPadrao,
        abrirAtendimento: data.abrirAtendimento,
        filaDisparo: data.filaDisparo,
        filaPadraoId: data.filaPadraoId,
        agenteDisparo: data.agenteDisparo,
        timeoutSegundos: data.timeoutSegundos,
      });
    } catch (requestError) {
      setError(detalharErroRequisicao(requestError, 'Não foi possível carregar as configurações da integração.', rota, 'GET'));
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => { void carregar(); }, []);

  const update = <K extends keyof AtualizarWhatsAppConfiguracaoPayload>(key: K, value: AtualizarWhatsAppConfiguracaoPayload[K]) => {
    setForm((current) => current ? { ...current, [key]: value } : current);
  };

  async function sincronizar() {
    if (!diretorio?.ativo || sincronizando) return;
    setSincronizando(true);
    setErroSync(null);
    let metodo: ErroRequisicao['metodo'] = 'POST';
    try {
      const resultado = await sincronizarSisnetsul();
      setDiretorio(atual => atual && { ...atual, ultimaSincronizacao: resultado });
      metodo = 'GET';
      try {
        setDiretorio(await obterDiretorioSisnetsul());
      } finally {
        setRevisaoCatalogo(revisao => revisao + 1);
      }
    } catch (falha) {
      setErroSync(detalharErroRequisicao(falha,
        metodo === 'POST' ? 'Não foi possível sincronizar com a Sisnetsul.' : 'Não foi possível atualizar o catálogo da Sisnetsul.',
        metodo === 'POST' ? `${ROTA_SISNETSUL}/sincronizar` : ROTA_SISNETSUL, metodo));
    } finally {
      setSincronizando(false);
    }
  }

  const salvar = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!form) return;
    setSaving(true);
    setError(null);
    setSuccess(null);
    try {
      const data = await atualizarConfiguracaoWhatsApp(form);
      setConfig(data);
      setSuccess('Configuração atualizada. Os próximos disparos já usarão esses dados.');
    } catch (requestError) {
      setError(detalharErroRequisicao(requestError, 'Não foi possível salvar as configurações da integração.', ROTA_CONFIGURACAO, 'PUT'));
    } finally {
      setSaving(false);
    }
  };

  const ultimaSincronizacao = diretorio?.ultimaSincronizacao;

  if (loading) {
    return <div className="flex min-h-[420px] items-center justify-center gap-2 text-sm text-slate-500"><Loader2 className="h-5 w-5 animate-spin text-indigo-600" />Carregando integração…</div>;
  }

  return (
    <div className="space-y-5">
      {diretorio?.ativo && (
        <nav aria-label="Sisnetsul" className="flex flex-wrap gap-2">
          {subAbasSisnetsul.map(item => (
            <button key={item.id} type="button" aria-pressed={subAba === item.id} onClick={() => {
              const proximos = new URLSearchParams(parametros);
              proximos.set('sisnetsul', item.id);
              setParametros(proximos);
            }} className="rounded-lg border border-slate-200 px-3 py-2 text-xs font-semibold text-slate-600 aria-pressed:border-indigo-300 aria-pressed:bg-indigo-50 aria-pressed:text-indigo-700 dark:border-slate-700 dark:text-slate-300 dark:aria-pressed:border-indigo-700 dark:aria-pressed:bg-indigo-950 dark:aria-pressed:text-indigo-300">
              {item.rotulo}
            </button>
          ))}
        </nav>
      )}
      {error && <ErroRequisicaoAviso erro={error} />}
      {subAba === 'conexao' && success && <div className="flex items-start gap-2 rounded-xl border border-emerald-200 bg-emerald-50 p-3 text-xs text-emerald-700 dark:border-emerald-800 dark:bg-emerald-950/30 dark:text-emerald-300"><CheckCircle2 className="h-4 w-4 shrink-0" />{success}</div>}

      {diretorio?.ativo === false && <p className="text-sm text-slate-500">Integração Sisnetsul desabilitada.</p>}
      {diretorio?.ativo && subAba !== 'conexao' && (
        <section aria-label="Sincronização Sisnetsul" className="space-y-2 rounded-xl border border-slate-200 bg-white px-4 py-3 dark:border-slate-800 dark:bg-slate-900">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div>
              <p className="text-xs text-slate-500">{ultimaSincronizacao
                ? `Última sincronização em ${new Date(ultimaSincronizacao.realizadoEm).toLocaleString('pt-BR', { timeZone: 'America/Sao_Paulo' })}`
                : 'Nenhuma sincronização realizada neste canal.'}</p>
            </div>
            <button type="button" onClick={() => void sincronizar()} disabled={sincronizando}
              className="inline-flex items-center gap-2 rounded-lg bg-indigo-600 px-4 py-2 text-xs font-semibold text-white disabled:opacity-50">
              <RefreshCw className={`h-4 w-4 ${sincronizando ? 'animate-spin' : ''}`} />
              {sincronizando ? 'Sincronizando…' : 'Sincronizar com Sisnetsul'}
            </button>
          </div>
          {erroSync && <ErroRequisicaoAviso erro={erroSync} />}
          {ultimaSincronizacao && (
            <ul aria-live="polite" className="flex flex-wrap gap-x-4 gap-y-1 text-xs text-slate-600 dark:text-slate-300">
              {(['templates', 'agentes', 'filas'] as const).map(grupo => {
                const { inseridos, atualizados, inativados } = ultimaSincronizacao[grupo];
                return <li key={grupo}><span className="font-semibold capitalize">{grupo}</span> · {inseridos} inseridos · {atualizados} atualizados · {inativados} inativados</li>;
              })}
            </ul>
          )}
        </section>
      )}
      {diretorio?.ativo && subAba === 'modelos' && (
        <>
          <SisnetsulModelos revisao={revisaoCatalogo} />
          <SisnetsulImportarCsv />
        </>
      )}
      {diretorio?.ativo && config && subAba === 'usuarios' && <SisnetsulOperadores
        diretorio={diretorio} revisao={revisaoCatalogo} filaPadrao={resolverFilaPadrao(diretorio.filas, config.filaPadraoId, config.filaDisparo)} />}
      {diretorio?.ativo && subAba === 'conexao' && config && form && (
        <form onSubmit={salvar} className="overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-2xs dark:border-slate-800 dark:bg-slate-900">
          <div className="flex flex-col gap-4 border-b border-slate-100 p-5 dark:border-slate-800 sm:flex-row sm:items-center sm:justify-between">
            <div className="flex items-center gap-3">
              <span className="flex h-10 w-10 items-center justify-center rounded-xl bg-emerald-100 text-emerald-700 dark:bg-emerald-950 dark:text-emerald-300"><MessageCircle className="h-5 w-5" /></span>
              <h2 className="font-display text-base font-bold text-slate-900 dark:text-slate-100">Conexão Sisnetsul</h2>
            </div>
            <div className={`inline-flex w-fit items-center gap-2 rounded-full px-3 py-1.5 text-[11px] font-bold ${config.credencialConfigurada ? 'bg-emerald-50 text-emerald-700 dark:bg-emerald-950/40 dark:text-emerald-300' : 'bg-rose-50 text-rose-700 dark:bg-rose-950/40 dark:text-rose-300'}`}>
              <KeyRound className="h-3.5 w-3.5" />
              Credencial {config.credencialConfigurada ? 'configurada' : 'ausente'}
            </div>
          </div>

          <div className="grid gap-5 p-5 lg:grid-cols-2">
            <section className="space-y-4 rounded-2xl border border-slate-100 p-4 dark:border-slate-800">
              <div className="flex items-center gap-2"><Server className="h-4 w-4 text-indigo-600" /><h3 className="text-sm font-bold text-slate-800 dark:text-slate-100">Conexão</h3></div>
              <label className="block"><span className="mb-1.5 block text-[10px] font-bold uppercase tracking-wider text-slate-500">Endereço base HTTPS</span><input required type="url" value={form.baseUrl} onChange={(e) => update('baseUrl', e.target.value)} className="h-10 w-full rounded-xl border border-slate-200 bg-white px-3 text-xs text-slate-800 outline-none focus:border-indigo-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100" /></label>
              <label className="block"><span className="mb-1.5 block text-[10px] font-bold uppercase tracking-wider text-slate-500">Endpoint de disparo</span><input required value={form.endpointDisparo} onChange={(e) => update('endpointDisparo', e.target.value)} className="h-10 w-full rounded-xl border border-slate-200 bg-white px-3 font-mono text-xs text-slate-800 outline-none focus:border-indigo-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100" /></label>
              <div className="grid grid-cols-2 gap-3">
                <label className="block"><span className="mb-1.5 block text-[10px] font-bold uppercase tracking-wider text-slate-500">Canal oficial</span><input required value={form.canal} onChange={(e) => update('canal', e.target.value)} className="h-10 w-full rounded-xl border border-slate-200 bg-white px-3 text-xs text-slate-800 outline-none focus:border-indigo-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100" /></label>
                <label className="block"><span className="mb-1.5 block text-[10px] font-bold uppercase tracking-wider text-slate-500">Timeout</span><input required type="number" min={5} max={120} value={form.timeoutSegundos} onChange={(e) => update('timeoutSegundos', Number(e.target.value))} className="h-10 w-full rounded-xl border border-slate-200 bg-white px-3 text-xs text-slate-800 outline-none focus:border-indigo-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100" /></label>
              </div>
              <div className="rounded-xl bg-slate-50 p-3 text-[10px] leading-4 text-slate-500 dark:bg-slate-950/50 dark:text-slate-400">A chave permanece somente na variável <code className="font-semibold text-slate-700 dark:text-slate-200">Integracoes__Sisnetsul__ApiKey</code> do servidor.</div>
            </section>

            <section className="space-y-4 rounded-2xl border border-slate-100 p-4 dark:border-slate-800">
              <h3 className="text-sm font-bold text-slate-800 dark:text-slate-100">Template e atendimento</h3>
              <div className="grid grid-cols-[1fr_110px] gap-3">
                <label className="block"><span className="mb-1.5 block text-[10px] font-bold uppercase tracking-wider text-slate-500">Template aprovado</span><input required value={form.templatePadrao} onChange={(e) => update('templatePadrao', e.target.value)} className="h-10 w-full rounded-xl border border-slate-200 bg-white px-3 text-xs text-slate-800 outline-none focus:border-indigo-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100" /></label>
                <label className="block"><span className="mb-1.5 block text-[10px] font-bold uppercase tracking-wider text-slate-500">Idioma</span><input required value={form.templateLanguage} onChange={(e) => update('templateLanguage', e.target.value)} className="h-10 w-full rounded-xl border border-slate-200 bg-white px-3 text-xs text-slate-800 outline-none focus:border-indigo-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100" /></label>
              </div>
              <div className="grid gap-2 rounded-xl bg-slate-50 p-3 text-[10px] leading-4 text-slate-500 dark:bg-slate-950/50 dark:text-slate-400 sm:grid-cols-3">
                <span><code className="font-bold text-slate-700 dark:text-slate-200">{'{{1}}'}</code> Nome do cliente</span>
                <span><code className="font-bold text-slate-700 dark:text-slate-200">{'{{2}}'}</code> Parcela (MM/AAAA)</span>
                <span><code className="font-bold text-slate-700 dark:text-slate-200">{'{{3}}'}</code> Seguro</span>
              </div>
              <label className="block"><span className="mb-1.5 block text-[10px] font-bold uppercase tracking-wider text-slate-500">Seguro padrão (variável 3)</span><input required value={form.seguroPadrao} onChange={(e) => update('seguroPadrao', e.target.value)} className="h-10 w-full rounded-xl border border-slate-200 bg-white px-3 text-xs text-slate-800 outline-none focus:border-indigo-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100" /><span className="mt-1 block text-[10px] text-slate-400">Nome enviado à Sisnetsul, por exemplo: Icatu - COPEL.</span></label>
              {diretorio?.ativo && (
                <label className="block text-xs font-semibold">Fila padrão do disparo
                  <select value={form.filaPadraoId ?? (form.filaDisparo ? 'legada' : '')} onChange={event => {
                    const filaPadraoId = event.target.value ? Number(event.target.value) : null;
                    setForm(atual => atual && { ...atual, filaPadraoId, filaDisparo: undefined });
                  }} className="mt-1 h-10 w-full rounded-xl border border-slate-200 bg-white px-3 dark:border-slate-700 dark:bg-slate-950">
                    <option value="">Sem fila padrão</option>
                    {form.filaPadraoId == null && form.filaDisparo && (
                      <option value="legada" disabled>Fila anterior: {form.filaDisparo}</option>
                    )}
                    {form.filaPadraoId != null && !diretorio.filas.some(fila => fila.id === form.filaPadraoId) && (
                      <option value={form.filaPadraoId} disabled>Fila atual indisponível</option>
                    )}
                    {diretorio.filas.map(fila => <option key={fila.id} value={fila.id}>{fila.nome}</option>)}
                  </select>
                </label>
              )}
            </section>

            <section className="lg:col-span-2">
              <label className="block"><span className="mb-1.5 block text-[10px] font-bold uppercase tracking-wider text-slate-500">Texto registrado no histórico da Sisnetsul</span><textarea required rows={7} value={form.mensagemTemplate} onChange={(e) => update('mensagemTemplate', e.target.value)} className="w-full resize-y rounded-xl border border-slate-200 bg-white px-3 py-2.5 text-xs leading-5 text-slate-800 outline-none focus:border-indigo-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100" /><p className="mt-1 text-[10px] text-slate-400">Use {'{{1}}'} para o nome, {'{{2}}'} para a parcela e {'{{3}}'} para o seguro.</p></label>
            </section>
          </div>

          <div className="flex items-center justify-between border-t border-slate-100 px-5 py-4 dark:border-slate-800">
            <p className="text-[10px] text-slate-400">Última alteração: {new Date(config.atualizadoEm).toLocaleString('pt-BR')}{config.atualizadoPor ? ` por ${config.atualizadoPor}` : ''}</p>
            <button type="submit" disabled={saving} className="inline-flex h-10 items-center gap-2 rounded-xl bg-indigo-600 px-4 text-xs font-bold text-white hover:bg-indigo-700 disabled:opacity-50">{saving ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />}{saving ? 'Salvando…' : 'Salvar configurações'}</button>
          </div>
        </form>
      )}
    </div>
  );
};
