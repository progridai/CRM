import { Loader2, Search, Send } from 'lucide-react';
import type { useSelecaoNegociosDisparo } from '../../hooks/useSelecaoNegociosDisparo';
import { rotuloMesCobranca, type FechamentoCobranca } from './fechamentoCobranca';

import { NegociosOriginFilter } from './NegociosOriginFilter';
import { formatarCompetenciasDisparo } from './gruposDisparo';

interface SelecaoNegociosDisparoProps {
  selecao: ReturnType<typeof useSelecaoNegociosDisparo>;
  onReview: (ids: string[]) => void;
  limite?: number;
  fechamentos?: FechamentoCobranca[];
  apenasMesAtual?: boolean;
  bloquearRevisao?: boolean;
  carregando?: boolean;
}

export function SelecaoNegociosDisparo({ selecao, onReview, limite, fechamentos, apenasMesAtual, bloquearRevisao, carregando: carregandoLista }: SelecaoNegociosDisparoProps) {
  const {
    etapas, chavesSelecionadas, gruposSelecionados, selectedIdsParaDisparo, mesCobranca, mesesCobranca, changeMesCobranca,
    search, setSearch, stage, changeStage, operator, operators, changeOperator, stageCounts, totalNoRecorte,
    estipulantesSelecionados, estipulantes, changeEstipulantes, carregandoRecorte, erroRecorte,
    filtered, allVisibleSelected, toggleVisible, marcarGrupos,
  } = selecao;
  const carregando = carregandoLista || carregandoRecorte;
  const foraDoMesAtual = apenasMesAtual && mesCobranca !== (mesesCobranca[0] ?? '');
  const excedeuLimite = limite !== undefined && selectedIdsParaDisparo.length > limite;

  return (
  <section className="flex h-[calc(100dvh-17rem)] min-h-[520px] flex-col rounded-2xl border border-slate-200 bg-white shadow-2xs dark:border-slate-800 dark:bg-slate-900">
    <div className="flex flex-col gap-3 border-b border-slate-100 p-4 dark:border-slate-800">
      <div><h2 className="font-display text-sm font-bold text-slate-900 dark:text-slate-100">Selecionar negócios</h2><p className="mt-0.5 text-[11px] text-slate-500">{apenasMesAtual && 'Campanhas disponíveis no mês atual. '}Escolha uma fila do Kanban. Telefones repetidos serão enviados uma única vez.</p></div>
      <div className="grid gap-2 sm:grid-cols-2 xl:grid-cols-[minmax(0,1fr)_minmax(0,1.2fr)_minmax(0,0.85fr)_minmax(0,0.9fr)_minmax(0,1.1fr)]">
        <select
          aria-label="Filtrar por mês de cobrança"
          title="Mês de cobrança"
          value={mesCobranca}
          disabled={carregando}
          onChange={(event) => changeMesCobranca(event.target.value)}
          className="h-9 min-w-0 rounded-xl border border-slate-200 bg-white px-3 text-xs text-slate-700 outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-200"
        >
          {(!apenasMesAtual || !mesesCobranca.length) && <option value="">Todos os meses de cobrança</option>}
          {mesesCobranca.map((periodo) => (
            <option key={periodo} value={periodo} disabled={apenasMesAtual && periodo !== mesesCobranca[0]}>
              {rotuloMesCobranca(periodo, fechamentos, mesesCobranca[0])}
            </option>
          ))}
        </select>
        <div className="relative"><Search className="absolute left-3 top-2.5 h-3.5 w-3.5 text-slate-400" /><input value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Buscar cliente, documento ou telefone" className="h-9 w-full rounded-xl border border-slate-200 bg-white pl-8 pr-3 text-xs outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100" /></div>
        <select aria-label="Filtrar por fila do Kanban" value={stage} onChange={(e) => changeStage(e.target.value)} className="h-9 min-w-0 rounded-xl border border-slate-200 bg-white px-3 text-xs text-slate-700 outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-200"><option value="todas">Todas as filas ({totalNoRecorte})</option>{etapas.map((etapa) => <option key={etapa.publicId} value={etapa.codigo}>{etapa.nome} ({stageCounts[etapa.codigo] ?? 0})</option>)}</select>
        <select aria-label="Filtrar por operador" value={operator} onChange={(e) => changeOperator(e.target.value)} className="h-9 min-w-0 rounded-xl border border-slate-200 bg-white px-3 text-xs text-slate-700 outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-200"><option value="todos">Todos os operadores</option>{operators.map((name) => <option key={name} value={name}>{name}</option>)}</select>
        <NegociosOriginFilter disparo options={estipulantes} selected={estipulantesSelecionados} onChange={changeEstipulantes} />
      </div>
    </div>

    <div className="flex items-center justify-between border-b border-slate-100 bg-slate-50/60 px-4 py-3 dark:border-slate-800 dark:bg-slate-950/30">
      <label className="flex items-center gap-2 text-xs font-semibold text-slate-600 dark:text-slate-300"><input type="checkbox" checked={allVisibleSelected} disabled={carregando} onChange={toggleVisible} className="h-4 w-4 rounded accent-emerald-600" />{filtered.length === 1 ? 'Selecionar o cliente exibido' : `Selecionar os ${filtered.length} clientes exibidos`}</label>
      <div className="flex items-center gap-3"><span className="text-[11px] font-semibold text-slate-500">{gruposSelecionados.length} {gruposSelecionados.length === 1 ? 'cliente selecionado' : 'clientes selecionados'}{excedeuLimite ? ` · ${selectedIdsParaDisparo.length} negócios, máximo de ${limite}` : limite && ` · máximo de ${limite} negócios`}</span><button type="button" onClick={() => onReview(selectedIdsParaDisparo)} disabled={carregando || foraDoMesAtual || bloquearRevisao || selectedIdsParaDisparo.length === 0 || excedeuLimite} className="inline-flex h-9 items-center gap-2 rounded-xl bg-emerald-600 px-4 text-xs font-bold text-white hover:bg-emerald-700 disabled:cursor-not-allowed disabled:opacity-40"><Send className="h-3.5 w-3.5" />Revisar disparo</button></div>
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
          </td></tr> : erroRecorte ? <tr><td colSpan={6} role="alert" className="px-4 py-14 text-center text-sm text-rose-600">Não foi possível carregar os estipulantes marcados. Atualize a lista para tentar de novo.</td></tr> : filtered.length === 0 && <tr><td colSpan={6} className="px-4 py-14 text-center text-sm text-slate-400">Nenhum negócio encontrado.</td></tr>}
        </tbody>
      </table>
    </div>
  </section>
  );
}
