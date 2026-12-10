import { useEffect, useId, useRef, useState } from 'react';
import { Check, ChevronDown, Loader2, Search, Send } from 'lucide-react';
import type { useSelecaoNegociosDisparo } from '../../hooks/useSelecaoNegociosDisparo';
import { formatarPeriodo } from './negociosIndicators';

import { formatarCompetenciasDisparo } from './gruposDisparo';

const todosEstipulantes = 'Todos os estipulantes';

function FiltroEstipulante({ opcoes, valor, onChange }: {
  opcoes: string[];
  valor: string;
  onChange: (valor: string) => void;
}) {
  const [aberto, setAberto] = useState(false);
  const [busca, setBusca] = useState('');
  const filtro = useRef<HTMLDivElement>(null);
  const botao = useRef<HTMLButtonElement>(null);
  const campoBusca = useRef<HTMLInputElement>(null);
  const painelId = useId();
  const resumoId = useId();
  const resumo = valor ? (opcoes.includes(valor) ? valor : 'Estipulante indisponível') : todosEstipulantes;
  const termo = busca.trim().toLocaleLowerCase('pt-BR');
  const resultados = opcoes.filter((opcao) => opcao.toLocaleLowerCase('pt-BR').includes(termo));

  useEffect(() => {
    if (!aberto) return;

    campoBusca.current?.focus();
    function fecharAoClicarFora(event: PointerEvent) {
      if (event.target instanceof Node && !filtro.current?.contains(event.target)) setAberto(false);
    }
    document.addEventListener('pointerdown', fecharAoClicarFora);
    return () => document.removeEventListener('pointerdown', fecharAoClicarFora);
  }, [aberto]);

  function selecionar(opcao: string) {
    onChange(opcao);
    setAberto(false);
    botao.current?.focus();
  }

  return (
    <div ref={filtro} className="relative min-w-0 sm:col-span-2 xl:col-span-1"
      onBlur={(event) => {
        if (event.relatedTarget && !event.currentTarget.contains(event.relatedTarget)) setAberto(false);
      }}
      onKeyDown={(event) => {
        if (!aberto || event.key !== 'Escape') return;
        event.stopPropagation();
        setAberto(false);
        botao.current?.focus();
      }}
    >
      <button ref={botao} type="button" aria-label="Filtrar por estipulante"
        aria-expanded={aberto} aria-controls={aberto ? painelId : undefined} aria-describedby={resumoId}
        onClick={() => { setBusca(''); setAberto(!aberto); }}
        className="flex h-9 w-full items-center justify-between gap-2 rounded-xl border border-slate-200 bg-white px-3 text-left text-xs text-slate-700 outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-200"
      >
        <span id={resumoId} className="min-w-0 truncate" title={resumo}>{resumo}</span>
        <ChevronDown aria-hidden="true" className="h-3.5 w-3.5 shrink-0 text-slate-500" />
      </button>
      {aberto && (
        <div id={painelId} className="absolute right-0 top-full z-30 mt-1 w-full rounded-xl border border-slate-200 bg-white p-2 shadow-lg dark:border-slate-700 dark:bg-slate-900 xl:w-md">
          <input ref={campoBusca} type="search" value={busca} onChange={(event) => setBusca(event.target.value)}
            aria-label="Buscar estipulante" placeholder="Buscar estipulante"
            className="mb-1 h-9 w-full rounded-xl border border-slate-200 bg-white px-3 text-xs outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100"
          />
          <div className="max-h-40 overflow-y-auto overscroll-contain sm:max-h-52">
            {['', ...resultados].map((opcao) => (
              <button key={opcao} type="button" aria-pressed={valor === opcao} onClick={() => selecionar(opcao)}
                className="flex w-full items-start gap-2 rounded-lg px-2 py-1.5 text-left text-xs text-slate-700 hover:bg-slate-100 focus-visible:outline-emerald-500 aria-pressed:font-semibold dark:text-slate-200 dark:hover:bg-slate-800"
              >
                <Check aria-hidden="true" className={`h-3.5 w-3.5 shrink-0 text-emerald-600 dark:text-emerald-400 ${valor === opcao ? '' : 'invisible'}`} />
                <span className="min-w-0 break-words">{opcao || todosEstipulantes}</span>
              </button>
            ))}
            {resultados.length === 0 && <p role="status" className="px-2 py-1.5 text-xs text-slate-500">Nenhum estipulante encontrado.</p>}
          </div>
        </div>
      )}
    </div>
  );
}

interface SelecaoNegociosDisparoProps {
  selecao: ReturnType<typeof useSelecaoNegociosDisparo>;
  onReview: (ids: string[]) => void;
  limite?: number;
  bloquearRevisao?: boolean;
  carregando?: boolean;
}

export function SelecaoNegociosDisparo({ selecao, onReview, limite, bloquearRevisao, carregando }: SelecaoNegociosDisparoProps) {
  const {
    etapas, chavesSelecionadas, gruposSelecionados, selectedIdsParaDisparo, mesCobranca, mesesCobranca, changeMesCobranca,
    search, setSearch, stage, changeStage, operator, operators, changeOperator, stageCounts, totalNoRecorte,
    estipulante, estipulantes, changeEstipulante,
    filtered, allVisibleSelected, toggleVisible, marcarGrupos,
  } = selecao;
  const excedeuLimite = limite !== undefined && selectedIdsParaDisparo.length > limite;

  return (
  <section className="flex h-[calc(100dvh-17rem)] min-h-[520px] flex-col rounded-2xl border border-slate-200 bg-white shadow-2xs dark:border-slate-800 dark:bg-slate-900">
    <div className="flex flex-col gap-3 border-b border-slate-100 p-4 dark:border-slate-800">
      <div><h2 className="font-display text-sm font-bold text-slate-900 dark:text-slate-100">Selecionar negócios</h2><p className="mt-0.5 text-[11px] text-slate-500">Escolha uma fila do Kanban. Telefones repetidos serão enviados uma única vez.</p></div>
      <div className="grid gap-2 sm:grid-cols-2 xl:grid-cols-[minmax(0,1fr)_minmax(0,1.2fr)_minmax(0,0.85fr)_minmax(0,0.9fr)_minmax(0,1.1fr)]">
        <select
          aria-label="Filtrar por mês de cobrança"
          title="Mês de cobrança"
          value={mesCobranca}
          disabled={carregando}
          onChange={(event) => changeMesCobranca(event.target.value)}
          className="h-9 min-w-0 rounded-xl border border-slate-200 bg-white px-3 text-xs text-slate-700 outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-200"
        >
          <option value="">Todos os meses de cobrança</option>
          {mesesCobranca.map((periodo) => (
            <option key={periodo} value={periodo}>{formatarPeriodo(periodo)}</option>
          ))}
        </select>
        <div className="relative"><Search className="absolute left-3 top-2.5 h-3.5 w-3.5 text-slate-400" /><input value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Buscar cliente, documento ou telefone" className="h-9 w-full rounded-xl border border-slate-200 bg-white pl-8 pr-3 text-xs outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100" /></div>
        <select aria-label="Filtrar por fila do Kanban" value={stage} onChange={(e) => changeStage(e.target.value)} className="h-9 min-w-0 rounded-xl border border-slate-200 bg-white px-3 text-xs text-slate-700 outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-200"><option value="todas">Todas as filas ({totalNoRecorte})</option>{etapas.map((etapa) => <option key={etapa.publicId} value={etapa.codigo}>{etapa.nome} ({stageCounts[etapa.codigo] ?? 0})</option>)}</select>
        <select aria-label="Filtrar por operador" value={operator} onChange={(e) => changeOperator(e.target.value)} className="h-9 min-w-0 rounded-xl border border-slate-200 bg-white px-3 text-xs text-slate-700 outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-200"><option value="todos">Todos os operadores</option>{operators.map((name) => <option key={name} value={name}>{name}</option>)}</select>
        <FiltroEstipulante opcoes={estipulantes} valor={estipulante} onChange={changeEstipulante} />
      </div>
    </div>

    <div className="flex items-center justify-between border-b border-slate-100 bg-slate-50/60 px-4 py-3 dark:border-slate-800 dark:bg-slate-950/30">
      <label className="flex items-center gap-2 text-xs font-semibold text-slate-600 dark:text-slate-300"><input type="checkbox" checked={allVisibleSelected} disabled={carregando} onChange={toggleVisible} className="h-4 w-4 rounded accent-emerald-600" />{filtered.length === 1 ? 'Selecionar o cliente exibido' : `Selecionar os ${filtered.length} clientes exibidos`}</label>
      <div className="flex items-center gap-3"><span className="text-[11px] font-semibold text-slate-500">{gruposSelecionados.length} {gruposSelecionados.length === 1 ? 'cliente selecionado' : 'clientes selecionados'}{excedeuLimite ? ` · ${selectedIdsParaDisparo.length} negócios, máximo de ${limite}` : limite && ` · máximo de ${limite} negócios`}</span><button type="button" onClick={() => onReview(selectedIdsParaDisparo)} disabled={carregando || bloquearRevisao || selectedIdsParaDisparo.length === 0 || excedeuLimite} className="inline-flex h-9 items-center gap-2 rounded-xl bg-emerald-600 px-4 text-xs font-bold text-white hover:bg-emerald-700 disabled:cursor-not-allowed disabled:opacity-40"><Send className="h-3.5 w-3.5" />Revisar disparo</button></div>
    </div>

    <div className="min-h-0 flex-1 overflow-auto custom-scrollbar">
      <table className="w-full min-w-[820px] border-collapse text-left text-xs">
        <thead className="sticky top-0 z-10 bg-slate-50/95 text-[10px] font-bold uppercase tracking-wider text-slate-500 backdrop-blur dark:bg-slate-800/95"><tr><th className="w-12 px-4 py-3"></th><th className="px-4 py-3">Cliente</th><th className="px-4 py-3">Telefone</th><th className="px-4 py-3">Competência</th><th className="px-4 py-3">Referência</th><th className="px-4 py-3">Operador</th></tr></thead>
        <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
          {filtered.map(({ chave, cliente, negocios }) => {
            const referencias = [...new Set(negocios.map(item => item.referencia).filter(Boolean))].join(', ');
            const operadores = [...new Set(negocios.map(item => item.nomeOperador).filter(Boolean))].join(', ');
            return (
              <tr key={chave} className="hover:bg-slate-50/70 dark:hover:bg-slate-800/40">
                <td className="px-4 py-3"><input type="checkbox" aria-label={`Selecionar ${cliente.nomeCliente}`} checked={chavesSelecionadas.has(chave)} onChange={(event) => marcarGrupos([chave], event.target.checked)} className="h-4 w-4 rounded accent-emerald-600" /></td>
                <td className="px-4 py-3"><p className="font-semibold text-slate-800 dark:text-slate-100">{cliente.nomeCliente}</p><p className="text-[10px] text-slate-400">{cliente.documento || 'Documento indisponível'}</p></td>
                <td className="px-4 py-3"><span className={cliente.telefonePrincipal ? 'text-slate-600 dark:text-slate-300' : 'font-semibold text-amber-600'}>{cliente.telefonePrincipal || 'Sem telefone'}</span></td>
                <td className="px-4 py-3 text-slate-600 dark:text-slate-300">
                  <p>{formatarCompetenciasDisparo(negocios)}</p>
                  <p className="text-[10px] text-slate-500 dark:text-slate-400">{negocios.length} {negocios.length === 1 ? 'parcela' : 'parcelas'}</p>
                </td>
                <td className="px-4 py-3 text-slate-600 dark:text-slate-300">{referencias || '—'}</td>
                <td className="px-4 py-3 text-slate-600 dark:text-slate-300">{operadores || 'Sem responsável'}</td>
              </tr>
            );
          })}
          {carregando ? <tr><td colSpan={6} className="px-4 py-14 text-center text-sm text-slate-500">
            <span role="status" className="inline-flex items-center gap-2"><Loader2 aria-hidden="true" className="h-4 w-4 animate-spin text-emerald-600" />Carregando negócios…</span>
          </td></tr> : filtered.length === 0 && <tr><td colSpan={6} className="px-4 py-14 text-center text-sm text-slate-400">Nenhum negócio encontrado.</td></tr>}
        </tbody>
      </table>
    </div>
  </section>
  );
}
