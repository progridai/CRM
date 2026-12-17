import { ErroRequisicaoAviso } from '../Erros/ErroRequisicaoAviso';
import { detalharErroRequisicao, type ErroRequisicao } from '../Erros/erroRequisicao';
import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { KeyRound, Save } from 'lucide-react';
import { erroSms, obterComtele, salvarComtele, type ComteleConfiguracao } from '../../services/comteleService';
import { botaoSms, caixaSms, campoSms } from './smsApresentacao';

export function ComteleConfiguracaoForm() {
  const [config, setConfig] = useState<ComteleConfiguracao | null>(null);
  const [chave, setChave] = useState('');
  const [ocupado, setOcupado] = useState(false);
  const [erro, setErro] = useState<ErroRequisicao | null>(null);
  const [salvo, setSalvo] = useState(false);

  useEffect(() => {
    let ativo = true;
    obterComtele().then(
      (atual) => { if (ativo) setConfig(atual); },
      (falha: unknown) => { if (ativo) setErro(detalharErroRequisicao(falha, erroSms(falha))); },
    );
    return () => { ativo = false; };
  }, []);

  async function salvar(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!config || ocupado) return;
    setOcupado(true);
    setErro(null);
    setSalvo(false);
    try {
      const { baseUrl, sender, incluirPrefixo55 } = config;
      setConfig(await salvarComtele({ baseUrl, sender, incluirPrefixo55, chaveApi: chave.trim() || undefined }));
      setChave('');
      setSalvo(true);
    } catch (falha) {
      setErro(detalharErroRequisicao(falha, erroSms(falha)));
    } finally {
      setOcupado(false);
    }
  }

  return (
    <section className={caixaSms}>
      <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
        <div className="flex items-center gap-2">
          <KeyRound className="h-5 w-5 text-indigo-500" />
          <h2 className="font-display text-base font-bold">SMS · Comtele</h2>
        </div>
        {config && <span className="rounded-full bg-slate-100 px-3 py-1 text-xs font-semibold dark:bg-slate-800">
          {config.chaveConfigurada ? 'Chave configurada' : 'Chave pendente'}
        </span>}
      </div>
      {erro && <ErroRequisicaoAviso erro={erro} />}
      {!config && !erro && <p role="status" className="text-sm text-slate-500">Carregando configuração…</p>}
      {config && (
        <form onSubmit={salvar} className="space-y-4">
          <fieldset disabled={ocupado} className="space-y-3 border-t border-slate-100 pt-3 dark:border-slate-800">
            <legend className="pr-2 text-xs font-bold uppercase tracking-wide text-slate-500">Conexão</legend>
            <div className="grid gap-3 md:grid-cols-2">
              <label className="space-y-1 text-sm font-semibold">
                <span>URL base da API v2</span>
                <input className={campoSms} type="url" required maxLength={500}
                  value={config.baseUrl} onChange={(event) => setConfig({ ...config, baseUrl: event.target.value })} />
              </label>
              <label className="space-y-1 text-sm font-semibold">
                <span>Chave de API</span>
                <input className={campoSms} type="password" autoComplete="new-password" maxLength={36}
                  required={!config.chaveConfigurada} value={chave} onChange={(event) => setChave(event.target.value)}
                  placeholder={config.chaveConfigurada ? 'Preencha para substituir a chave salva' : 'UUID da API Comtele'} />
              </label>
            </div>
          </fieldset>
          <fieldset disabled={ocupado} className="space-y-3 border-t border-slate-100 pt-3 dark:border-slate-800">
            <legend className="pr-2 text-xs font-bold uppercase tracking-wide text-slate-500">Envio</legend>
            <label className="block max-w-md space-y-1 text-sm font-semibold">
              <span>Remetente (opcional)</span>
              <input className={campoSms} maxLength={120}
                value={config.sender ?? ''} onChange={(event) => setConfig({ ...config, sender: event.target.value })} />
            </label>
            <label className="flex items-center gap-2 text-sm">
              <input type="checkbox" className="accent-indigo-600" checked={config.incluirPrefixo55}
                onChange={(event) => setConfig({ ...config, incluirPrefixo55: event.target.checked })} />
              Incluir o prefixo 55 antes do DDD
            </label>
          </fieldset>
          <div className="flex flex-wrap items-center gap-3">
            <button type="submit" className={botaoSms} disabled={ocupado}><Save className="h-4 w-4" />
              {ocupado ? 'Salvando…' : 'Salvar configuração'}
            </button>
            {salvo && <p role="status" className="text-sm text-emerald-700 dark:text-emerald-300">Configuração salva.</p>}
          </div>
        </form>
      )}
    </section>
  );
}
