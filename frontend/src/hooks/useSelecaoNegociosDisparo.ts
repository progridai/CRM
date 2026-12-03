import { useMemo, useState } from 'react';
import type { EtapaDto, NegocioDto } from '../services/negociosService';

export function useSelecaoNegociosDisparo(negocios: NegocioDto[], etapas: EtapaDto[]) {
  const [selectedIds, setSelectedIds] = useState<string[]>([]);
  const [mesCobranca, setMesCobranca] = useState('');
  const [search, setSearch] = useState('');
  const [operator, setOperator] = useState('todos');
  const [stage, setStage] = useState('todas');
  const [estipulante, setEstipulante] = useState('');

  const operators = useMemo(() => Array.from(new Set(
    negocios.map((item) => item.nomeOperador?.trim()).filter((name): name is string => Boolean(name)),
  )).sort((a, b) => a.localeCompare(b, 'pt-BR')), [negocios]);

  const estipulantes = useMemo(() => Array.from(new Set(
    negocios.map((item) => item.origem?.trim() ?? '').filter(Boolean),
  )).sort((a, b) => a.localeCompare(b, 'pt-BR')), [negocios]);

  const mesesCobranca = useMemo(() => {
    const meses = new Set(negocios.flatMap((item) => item.mesesCobranca ?? []));
    if (mesCobranca) meses.add(mesCobranca);
    return [...meses].sort().reverse();
  }, [negocios, mesCobranca]);

  const negociosNoRecorte = useMemo(() => negocios.filter((item) =>
    (!mesCobranca || item.mesesCobranca?.includes(mesCobranca))
    && (!estipulante || item.origem?.trim() === estipulante),
  ), [negocios, mesCobranca, estipulante]);

  const stageCounts = useMemo(() => negociosNoRecorte.reduce<Record<string, number>>((counts, item) => {
    counts[item.etapaCodigo] = (counts[item.etapaCodigo] ?? 0) + 1;
    return counts;
  }, {}), [negociosNoRecorte]);

  const filtered = useMemo(() => {
    const term = search.trim().toLocaleLowerCase('pt-BR');
    return negociosNoRecorte.filter((item) => {
      const matchesStage = stage === 'todas' || item.etapaCodigo === stage;
      const matchesOperator = operator === 'todos' || item.nomeOperador === operator;
      const matchesSearch = !term || [item.nomeCliente, item.documento, item.telefonePrincipal, item.referencia]
        .some((value) => value?.toLocaleLowerCase('pt-BR').includes(term));
      return matchesStage && matchesOperator && matchesSearch;
    });
  }, [negociosNoRecorte, operator, search, stage]);

  const selectedIdsParaDisparo = useMemo(() => {
    const idsNoRecorte = new Set(negociosNoRecorte.map((item) => item.publicId));
    return selectedIds.filter((id) => idsNoRecorte.has(id));
  }, [negociosNoRecorte, selectedIds]);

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

  const changeEstipulante = (value: string) => {
    if (value === estipulante) return;
    setEstipulante(value);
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
    etapas, selectedIds, setSelectedIds, selectedIdsParaDisparo, mesCobranca, mesesCobranca, changeMesCobranca,
    search, setSearch, stage, changeStage, operator, operators, changeOperator, stageCounts, negociosNoRecorte,
    estipulante, estipulantes, changeEstipulante,
    filtered, allVisibleSelected, toggleVisible,
  };
}
