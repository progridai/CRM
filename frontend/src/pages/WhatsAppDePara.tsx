import { useEffect, useState } from 'react';
import { isCancel } from 'axios';
import { ArrowLeft, Check, Loader2, MessageCircle } from 'lucide-react';
import { Link } from 'react-router-dom';
import { ErroRequisicaoWhatsApp } from '../components/WhatsApp/ErroRequisicaoWhatsApp';
import { detalharErroWhatsApp, type ErroWhatsApp } from '../components/WhatsApp/erroWhatsApp';
import { escolhaInicial, fontesVariaveis, motivoSalvarMapeamento, rotulosMapeamento, trechosDePara } from '../components/WhatsApp/whatsappDePara';
import {
  listarDeParaWhatsApp, salvarDeParaWhatsApp,
  type WhatsAppFonteVariavel, type WhatsAppSalvarVariavel, type WhatsAppTemplateDeParaDto,
} from '../services/whatsappService';

const rota = '/api/whatsapp/templates/mapeamentos';
const classeCampo = 'h-9 w-full rounded-lg border border-slate-200 bg-white px-3 text-sm text-slate-800 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100';
const classeBotao = 'rounded-lg border border-slate-200 px-3 py-2 text-sm font-semibold text-slate-700 hover:bg-slate-100 disabled:opacity-50 dark:border-slate-700 dark:text-slate-200 dark:hover:bg-slate-800';
const classeStatus = {
  confirmado: 'bg-emerald-100 text-emerald-800 dark:bg-emerald-950 dark:text-emerald-200',
  sugerido: 'bg-sky-100 text-sky-800 dark:bg-sky-950 dark:text-sky-200',
  incompleto: 'bg-amber-100 text-amber-900 dark:bg-amber-950 dark:text-amber-200',
};

function idModelo(item: WhatsAppTemplateDeParaDto) {
  return item.template.publicId ?? 'padrao';
}

function TextoModelo({ texto }: { texto: string }) {
  return trechosDePara(texto).map((trecho, indice) => trecho.marcador
    ? <mark key={indice} className="rounded bg-amber-100 px-1 font-semibold text-amber-950 dark:bg-amber-900 dark:text-amber-100">{trecho.texto}</mark>
    : trecho.texto);
}

export function WhatsAppDeParaPage() {
  const [modelos, setModelos] = useState<WhatsAppTemplateDeParaDto[] | null>(null);
  const [selecionado, setSelecionado] = useState<string | null>(null);
  const [busca, setBusca] = useState('');
  const [edicoes, setEdicoes] = useState<Record<string, WhatsAppSalvarVariavel>>({});
  const [salvando, setSalvando] = useState(false);
  const [aviso, setAviso] = useState('');
  const [erro, setErro] = useState<ErroWhatsApp>();

  useEffect(() => {
    const controller = new AbortController();
    listarDeParaWhatsApp(controller.signal).then(setModelos).catch((falha) => {
      if (!isCancel(falha)) setErro(detalharErroWhatsApp(falha, 'carregar os modelos', rota, 'GET'));
    });
    return () => controller.abort();
  }, []);

  const atual = modelos?.find(item => idModelo(item) === selecionado);
  const filtrados = modelos?.filter(item => item.template.nome.toLocaleLowerCase('pt-BR').includes(busca.trim().toLocaleLowerCase('pt-BR')));
  const temEdicoes = Object.keys(edicoes).length > 0;
  const escolhas = atual?.variaveis.flatMap(item => {
    const escolha = Object.hasOwn(edicoes, item.chave) ? edicoes[item.chave] : escolhaInicial(item);
    return escolha ? [escolha] : [];
  }) ?? [];
  const bloqueio = motivoSalvarMapeamento(escolhas);
  const temSugestoes = atual?.variaveis.some(item => !item.configuracao && item.sugestao);

  function escolher(id: string) {
    if (id === selecionado) return;
    if (temEdicoes && !window.confirm('Descartar as alterações que ainda não foram salvas?')) return;
    setSelecionado(id);
    setEdicoes({});
    setErro(undefined);
    setAviso('');
  }

  async function salvar(confirmarSugestoes: boolean) {
    if (!atual || salvando || (confirmarSugestoes ? !temSugestoes || temEdicoes : !!bloqueio)) return;
    setSalvando(true);
    setErro(undefined);
    setAviso('');
    try {
      const salvo = await salvarDeParaWhatsApp(idModelo(atual), atual.versao,
        confirmarSugestoes ? undefined : escolhas, confirmarSugestoes);
      setModelos(anteriores => anteriores?.map(item => idModelo(item) === idModelo(salvo) ? salvo : item) ?? []);
      setEdicoes({});
      setAviso(salvo.status === 'confirmado' ? 'Todas as variáveis foram confirmadas.' : 'Alterações salvas. Ainda há variáveis a definir.');
    } catch (falha) {
      setErro(detalharErroWhatsApp(falha, 'salvar as variáveis', `${rota}/${idModelo(atual)}`, 'PUT'));
    } finally {
      setSalvando(false);
    }
  }

  return (
    <section className="mx-auto max-w-6xl space-y-5 text-slate-900 dark:text-slate-100">
      <header className="space-y-2">
        <Link to="/whatsapp" className="inline-flex items-center gap-2 text-sm font-semibold text-emerald-700 dark:text-emerald-300">
          <ArrowLeft aria-hidden="true" className="h-4 w-4" /> WhatsApp
        </Link>
        <h1 className="flex items-center gap-2 font-display text-2xl font-bold"><MessageCircle aria-hidden="true" className="h-6 w-6 text-emerald-600" />Variáveis dos modelos</h1>
        <p className="text-sm text-slate-600 dark:text-slate-300">Escolha quais dados do CRM entram em cada campo da mensagem.</p>
        <p className="text-xs text-slate-600 dark:text-slate-400">Confirmado: todas as origens foram salvas. Sugerido: há sugestões para todos os campos e nenhuma origem salva. Incompleto: ainda há campos a definir ou confirmar.</p>
      </header>

      {erro && <ErroRequisicaoWhatsApp erro={erro} />}
      <div className="grid items-start gap-4 lg:grid-cols-[300px_minmax(0,1fr)]">
        <aside aria-label="Modelos disponíveis" className="space-y-3 rounded-xl border border-slate-200 bg-white p-3 dark:border-slate-800 dark:bg-slate-900">
          <label className="block space-y-1">
            <span className="text-xs font-semibold">Buscar por nome</span>
            <input type="search" value={busca} onChange={event => setBusca(event.target.value)} className={classeCampo} />
          </label>
          {!modelos && !erro && <p role="status" className="text-sm">Carregando modelos…</p>}
          {filtrados?.length === 0 && <p className="text-sm text-slate-600 dark:text-slate-400">Nenhum modelo encontrado.</p>}
          <ul className="max-h-[55dvh] space-y-1 overflow-y-auto">
            {filtrados?.map(item => (
              <li key={idModelo(item)}>
                <button type="button" onClick={() => escolher(idModelo(item))} disabled={salvando}
                  aria-pressed={selecionado === idModelo(item)}
                  className="flex w-full flex-col items-start gap-1 rounded-lg px-2 py-2 text-left text-xs hover:bg-slate-50 aria-pressed:bg-emerald-50 dark:hover:bg-slate-800 dark:aria-pressed:bg-emerald-950"
                >
                  <span className="min-w-0 break-all font-semibold">{item.template.nome} <span className="font-normal text-slate-500 dark:text-slate-400">{item.template.idioma}</span></span>
                  <span className={`rounded-full px-2 py-0.5 font-semibold ${classeStatus[item.status]}`}>{rotulosMapeamento[item.status]}</span>
                </button>
              </li>
            ))}
          </ul>
        </aside>

        {atual ? (
          <article className="space-y-4 rounded-xl border border-slate-200 bg-white p-4 dark:border-slate-800 dark:bg-slate-900">
            <div className="flex flex-wrap items-center gap-2">
              <h2 className="break-all text-lg font-bold">{atual.template.nome}</h2>
              <span className={`rounded-full px-2 py-0.5 text-xs font-semibold ${classeStatus[atual.status]}`}>{rotulosMapeamento[atual.status]}</span>
            </div>
            <section aria-label="Texto do modelo" className="space-y-2 rounded-lg bg-slate-50 p-3 text-sm leading-6 dark:bg-slate-950">
              {atual.template.cabecalho && <p className="whitespace-pre-wrap font-semibold"><TextoModelo texto={atual.template.cabecalho} /></p>}
              <p className="whitespace-pre-wrap break-words"><TextoModelo texto={atual.template.corpo} /></p>
              {atual.template.rodape && <p className="whitespace-pre-wrap text-xs text-slate-600 dark:text-slate-400"><TextoModelo texto={atual.template.rodape} /></p>}
            </section>
            <div className="divide-y divide-slate-100 dark:divide-slate-800">
              {atual.variaveis.length === 0 && <p className="text-sm text-slate-500">Este modelo não tem variáveis.</p>}
              {atual.variaveis.map(item => {
                const alterada = Object.hasOwn(edicoes, item.chave);
                const escolha = alterada ? edicoes[item.chave] : escolhaInicial(item);
                const status = alterada ? 'incompleto' : item.configuracao ? 'confirmado' : item.sugestao ? 'sugerido' : 'incompleto';
                return (
                  <div key={item.chave} className="grid gap-2 py-3 sm:grid-cols-[minmax(0,1fr)_minmax(0,1.35fr)]">
                    <div className="space-y-1">
                      <code className="break-all text-sm font-semibold">{`{{${item.chave}}}`}</code>{' '}
                      <span className={`rounded-full px-2 py-0.5 text-[11px] font-semibold ${classeStatus[status]}`}>
                        {alterada ? 'A salvar' : status === 'incompleto' ? 'A definir' : rotulosMapeamento[status]}
                      </span>
                      {item.exemplo && <p className="break-words text-xs text-slate-500 dark:text-slate-400">Exemplo: {item.exemplo}</p>}
                    </div>
                    <div className="space-y-2">
                      <label className="block space-y-1">
                        <span className="text-xs font-semibold">O que representa</span>
                        <select aria-label={`O que representa ${item.chave}`} value={escolha?.fonte ?? ''} disabled={salvando}
                          onChange={event => setEdicoes(atual => ({ ...atual, [item.chave]: {
                            chave: item.chave, fonte: event.target.value as WhatsAppFonteVariavel, textoFixo: escolha?.textoFixo,
                          } }))} className={classeCampo}>
                          <option value="" disabled>Preencher manualmente · a decidir</option>
                          {Object.entries(fontesVariaveis).map(([fonte, rotulo]) => <option key={fonte} value={fonte}>{rotulo}</option>)}
                        </select>
                      </label>
                      {(escolha?.fonte === 'todas_competencias' || escolha?.fonte === 'valor_total') && (
                        <p className="text-xs text-slate-500 dark:text-slate-400">Em massa, considera os negócios selecionados que estão em aberto.</p>
                      )}
                      {escolha?.fonte === 'texto_fixo' && (
                        <label className="block space-y-1">
                          <span className="text-xs font-semibold">Texto fixo</span>
                          <input value={escolha.textoFixo ?? ''} maxLength={1024} disabled={salvando}
                            onChange={event => setEdicoes(atual => ({ ...atual, [item.chave]: { ...escolha, textoFixo: event.target.value } }))}
                            className={classeCampo} />
                        </label>
                      )}
                    </div>
                  </div>
                );
              })}
            </div>
            {aviso && <p role="status" className="flex items-center gap-2 text-sm text-emerald-700 dark:text-emerald-300"><Check aria-hidden="true" className="h-4 w-4" />{aviso}</p>}
            <footer className="flex flex-wrap items-center justify-end gap-2 border-t border-slate-100 pt-3 dark:border-slate-800">
              {atual.variaveis.length > 0 && bloqueio && <p className="mr-auto text-xs text-slate-600 dark:text-slate-400">{bloqueio}</p>}
              <button type="button" className={classeBotao} onClick={() => void salvar(true)} disabled={salvando || !temSugestoes || temEdicoes}>
                Confirmar sugestões
              </button>
              <button type="button" onClick={() => void salvar(false)} disabled={salvando || !!bloqueio}
                className="inline-flex items-center gap-2 rounded-lg bg-emerald-700 px-4 py-2 text-sm font-semibold text-white hover:bg-emerald-800 disabled:opacity-50">
                {salvando && <Loader2 aria-hidden="true" className="h-4 w-4 animate-spin" />}Salvar
              </button>
            </footer>
          </article>
        ) : <p className="rounded-xl border border-dashed border-slate-200 p-5 text-sm text-slate-600 dark:border-slate-800 dark:text-slate-400">Selecione um modelo para revisar suas variáveis.</p>}
      </div>
    </section>
  );
}
