import { useMemo, useState } from 'react';
import { Search, Send } from 'lucide-react';
import type { EtapaDto, NegocioDto } from '../../services/negociosService';
import { formatarPeriodo } from './negociosIndicators';

const formatCompetencia = (negocio: NegocioDto) =>
  `${String(negocio.competenciaMes).padStart(2, '0')}/${negocio.competenciaAno}`;

export function useSelecaoNegociosDisparo(negocios: NegocioDto[], etapas: EtapaDto[]) {
  const [selectedIds, setSelectedIds] = useState<string[]>([]);
  const [mesCobranca, setMesCobranca] = useState('');
  const [search, setSearch] = useState('');
  const [operator, setOperator] = useState('todos');
  const [stage, setStage] = useState('todas');

  const operators = useMemo(() => Array.from(new Set(
    negocios.map((item) => item.nomeOperador?.trim()).filter((name): name is string => Boolean(name)),
  )).sort((a, b) => a.localeCompare(b, 'pt-BR')), [negocios]);

  const mesesCobranca = useMemo(() => {
    const meses = new Set(negocios.flatMap((item) => item.mesesCobranca ?? []));
    if (mesCobranca) meses.add(mesCobranca);
    return [...meses].sort().reverse();
  }, [negocios, mesCobranca]);

  const negociosDoMes = useMemo(() => mesCobranca
    ? negocios.filter((item) => item.mesesCobranca?.includes(mesCobranca))
    : negocios, [negocios, mesCobranca]);

  const stageCounts = useMemo(() => negociosDoMes.reduce<Record<string, number>>((counts, item) => {
    counts[item.etapaCodigo] = (counts[item.etapaCodigo] ?? 0) + 1;
    return counts;
  }, {}), [negociosDoMes]);

  const filtered = useMemo(() => {
    const term = search.trim().toLocaleLowerCase('pt-BR');
    return negociosDoMes.filter((item) => {
      const matchesStage = stage === 'todas' || item.etapaCodigo === stage;
      const matchesOperator = operator === 'todos' || item.nomeOperador === operator;
      const matchesSearch = !term || [item.nomeCliente, item.documento, item.telefonePrincipal, item.referencia]
        .some((value) => value?.toLocaleLowerCase('pt-BR').includes(term));
      return matchesStage && matchesOperator && matchesSearch;
    });
  }, [negociosDoMes, operator, search, stage]);

  const selectedIdsDoMes = useMemo(() => {
    const idsDoMes = new Set(negociosDoMes.map((item) => item.publicId));
    return selectedIds.filter((id) => idsDoMes.has(id));
  }, [negociosDoMes, selectedIds]);

  const changeMesCobranca = (value: string) => {
    setMesCobranca(value);
    setSelectedIds([]);
  };

  const changeStage = (value: string) => {
    setStage(value);
    setSelectedIds([]);
  };

  const changeOperator = (value: string) => {
    setOperator(value);
    setSelectedIds([]);
  };

  const allVisibleSelected = filtered.length > 0 && filtered.every((item) => selectedIds.includes(item.publicId));
  const toggleVisible = () => {
    const visibleIds = filtered.map((item) => item.publicId);
    setSelectedIds((current) => allVisibleSelected
      ? current.filter((id) => !visibleIds.includes(id))
      : Array.from(new Set([...current, ...visibleIds])));
  };

  return {
    etapas, selectedIds, setSelectedIds, selectedIdsDoMes, mesCobranca, mesesCobranca, changeMesCobranca,
    search, setSearch, stage, changeStage, operator, operators, changeOperator, stageCounts, negociosDoMes,
    filtered, allVisibleSelected, toggleVisible,
  };
}

interface SelecaoNegociosDisparoProps {
  selecao: ReturnType<typeof useSelecaoNegociosDisparo>;
  onReview: (ids: string[]) => void;
  limite?: number;
}

export function SelecaoNegociosDisparo({ selecao, onReview, limite }: SelecaoNegociosDisparoProps) {
  const {
    etapas, selectedIds, setSelectedIds, selectedIdsDoMes, mesCobranca, mesesCobranca, changeMesCobranca,
    search, setSearch, stage, changeStage, operator, operators, changeOperator, stageCounts, negociosDoMes,
    filtered, allVisibleSelected, toggleVisible,
  } = selecao;
  const excedeuLimite = limite !== undefined && selectedIdsDoMes.length > limite;

  return (
  <section className="flex h-[calc(100dvh-17rem)] min-h-[520px] flex-col overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-2xs dark:border-slate-800 dark:bg-slate-900">
    <div className="flex flex-col gap-3 border-b border-slate-100 p-4 dark:border-slate-800 xl:flex-row xl:items-center xl:justify-between">
      <div><h2 className="font-display text-sm font-bold text-slate-900 dark:text-slate-100">Selecionar negócios</h2><p className="mt-0.5 text-[11px] text-slate-500">Escolha uma fila do Kanban. Telefones repetidos serão enviados uma única vez.</p></div>
      <div className="grid gap-2 sm:grid-cols-2 xl:grid-cols-[180px_minmax(180px,1fr)_160px_170px] 2xl:grid-cols-[180px_minmax(220px,1fr)_190px_190px]">
        <select
          aria-label="Filtrar por mês de cobrança"
          title="Mês de cobrança"
          value={mesCobranca}
          onChange={(event) => changeMesCobranca(event.target.value)}
          className="h-9 rounded-xl border border-slate-200 bg-white px-3 text-xs text-slate-700 outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-200"
        >
          <option value="">Todos os meses de cobrança</option>
          {mesesCobranca.map((periodo) => (
            <option key={periodo} value={periodo}>{formatarPeriodo(periodo)}</option>
          ))}
        </select>
        <div className="relative"><Search className="absolute left-3 top-2.5 h-3.5 w-3.5 text-slate-400" /><input value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Buscar cliente, documento ou telefone" className="h-9 w-full rounded-xl border border-slate-200 bg-white pl-8 pr-3 text-xs outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100" /></div>
        <select aria-label="Filtrar por fila do Kanban" value={stage} onChange={(e) => changeStage(e.target.value)} className="h-9 rounded-xl border border-slate-200 bg-white px-3 text-xs text-slate-700 outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-200"><option value="todas">Todas as filas ({negociosDoMes.length})</option>{etapas.map((etapa) => <option key={etapa.publicId} value={etapa.codigo}>{etapa.nome} ({stageCounts[etapa.codigo] ?? 0})</option>)}</select>
        <select aria-label="Filtrar por operador" value={operator} onChange={(e) => changeOperator(e.target.value)} className="h-9 rounded-xl border border-slate-200 bg-white px-3 text-xs text-slate-700 outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-200"><option value="todos">Todos os operadores</option>{operators.map((name) => <option key={name} value={name}>{name}</option>)}</select>
      </div>
    </div>

    <div className="flex items-center justify-between border-b border-slate-100 bg-slate-50/60 px-4 py-3 dark:border-slate-800 dark:bg-slate-950/30">
      <label className="flex items-center gap-2 text-xs font-semibold text-slate-600 dark:text-slate-300"><input type="checkbox" checked={allVisibleSelected} onChange={toggleVisible} className="h-4 w-4 rounded accent-emerald-600" />Selecionar os {filtered.length} exibidos</label>
      <div className="flex items-center gap-3"><span className="text-[11px] font-semibold text-slate-500">{selectedIdsDoMes.length} selecionado(s){limite && ` · máximo de ${limite}`}</span><button type="button" onClick={() => onReview(selectedIdsDoMes)} disabled={selectedIdsDoMes.length === 0 || excedeuLimite} className="inline-flex h-9 items-center gap-2 rounded-xl bg-emerald-600 px-4 text-xs font-bold text-white hover:bg-emerald-700 disabled:cursor-not-allowed disabled:opacity-40"><Send className="h-3.5 w-3.5" />Revisar disparo</button></div>
    </div>

    <div className="min-h-0 flex-1 overflow-auto custom-scrollbar">
      <table className="w-full min-w-[820px] border-collapse text-left text-xs">
        <thead className="sticky top-0 z-10 bg-slate-50/95 text-[10px] font-bold uppercase tracking-wider text-slate-500 backdrop-blur dark:bg-slate-800/95"><tr><th className="w-12 px-4 py-3"></th><th className="px-4 py-3">Cliente</th><th className="px-4 py-3">Telefone</th><th className="px-4 py-3">Competência</th><th className="px-4 py-3">Referência</th><th className="px-4 py-3">Operador</th></tr></thead>
        <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
          {filtered.map((negocio) => (
            <tr key={negocio.publicId} className="hover:bg-slate-50/70 dark:hover:bg-slate-800/40">
              <td className="px-4 py-3"><input type="checkbox" aria-label={`Selecionar ${negocio.nomeCliente} · ${formatCompetencia(negocio)}`} checked={selectedIds.includes(negocio.publicId)} onChange={() => setSelectedIds((current) => current.includes(negocio.publicId) ? current.filter((id) => id !== negocio.publicId) : [...current, negocio.publicId])} className="h-4 w-4 rounded accent-emerald-600" /></td>
              <td className="px-4 py-3"><p className="font-semibold text-slate-800 dark:text-slate-100">{negocio.nomeCliente}</p><p className="text-[10px] text-slate-400">{negocio.documento || 'Documento indisponível'}</p></td>
              <td className="px-4 py-3"><span className={negocio.telefonePrincipal ? 'text-slate-600 dark:text-slate-300' : 'font-semibold text-amber-600'}>{negocio.telefonePrincipal || 'Sem telefone'}</span></td>
              <td className="px-4 py-3 text-slate-600 dark:text-slate-300">{formatCompetencia(negocio)}</td>
              <td className="px-4 py-3 text-slate-600 dark:text-slate-300">{negocio.referencia || '—'}</td>
              <td className="px-4 py-3 text-slate-600 dark:text-slate-300">{negocio.nomeOperador || 'Sem responsável'}</td>
            </tr>
          ))}
          {filtered.length === 0 && <tr><td colSpan={6} className="px-4 py-14 text-center text-sm text-slate-400">Nenhum negócio encontrado.</td></tr>}
        </tbody>
      </table>
    </div>
  </section>
  );
}
