import { useEffect, useMemo, useState } from 'react';
import { agruparNegociosDisparo, negociosDisponiveisParaDisparo } from '../components/Negocios/gruposDisparo';
import { listarNegocios, type EtapaDto, type NegocioDto } from '../services/negociosService';

interface FiltroMesServidor {
  recorte?: 'whatsapp';
  mesCobranca: string;
  mesesCobranca: string[];
  onChange: (mes: string) => void;
}

export function useSelecaoNegociosDisparo(dados: NegocioDto[], etapas: EtapaDto[], filtroMesServidor: FiltroMesServidor) {
  const [chavesSelecionadas, setChavesSelecionadas] = useState(() => new Set<string>());
  const [search, setSearch] = useState('');
  const [operator, setOperator] = useState('todos');
  const [stage, setStage] = useState('todas');
  const [estipulantesSelecionados, setEstipulantesSelecionados] = useState<string[]>([]);
  const [recorte, setRecorte] = useState<{
    base: NegocioDto[]; mes: string; selecao: string[]; negocios?: NegocioDto[];
  }>();
  const { mesCobranca, recorte: recorteServidor } = filtroMesServidor;

  useEffect(() => {
    if (!estipulantesSelecionados.length || !dados.length) return;
    const controller = new AbortController();
    const { signal } = controller;
    const pedido = { base: dados, mes: mesCobranca, selecao: estipulantesSelecionados };
    listarNegocios(signal, recorteServidor ? undefined : mesCobranca, {
      recorte: recorteServidor, estipulantes: estipulantesSelecionados,
    }).then(
      (lista) => {
        if (!signal.aborted) setRecorte({ ...pedido, negocios: negociosDisponiveisParaDisparo(lista) });
      },
      () => {
        if (!signal.aborted) setRecorte(pedido);
      },
    );
    return () => controller.abort();
  }, [dados, mesCobranca, recorteServidor, estipulantesSelecionados]);

  const negocios = useMemo(() => negociosDisponiveisParaDisparo(dados), [dados]);

  const operators = useMemo(() => Array.from(new Set(
    [
      ...negocios.map((item) => item.nomeOperador?.trim()),
      operator !== 'todos' ? operator : undefined,
    ].filter((name): name is string => Boolean(name)),
  )).sort((a, b) => a.localeCompare(b, 'pt-BR')), [negocios, operator]);

  const estipulantes = useMemo(() => Array.from(new Set([
    ...negocios.map((item) => item.origem?.trim() ?? '').filter(Boolean),
    ...estipulantesSelecionados,
  ])).sort((a, b) => a.localeCompare(b, 'pt-BR')), [negocios, estipulantesSelecionados]);

  const comRecorte = estipulantesSelecionados.length > 0 && dados.length > 0;
  const recorteAtual = recorte?.selecao === estipulantesSelecionados && recorte.mes === mesCobranca
    && recorte.base === dados ? recorte : undefined;
  const carregandoRecorte = comRecorte && !recorteAtual;
  const erroRecorte = comRecorte && !!recorteAtual && !recorteAtual.negocios;
  const negociosNoRecorte = useMemo(() => estipulantesSelecionados.length
    ? recorteAtual?.negocios ?? []
    : negocios, [estipulantesSelecionados, recorteAtual, negocios]);

  const gruposNoRecorte = useMemo(() => agruparNegociosDisparo(negociosNoRecorte), [negociosNoRecorte]);
  const stageCounts = useMemo(() => gruposNoRecorte.reduce<Record<string, number>>((counts, grupo) => {
    for (const etapa of new Set(grupo.negocios.map(item => item.etapaCodigo))) {
      counts[etapa] = (counts[etapa] ?? 0) + 1;
    }
    return counts;
  }, {}), [gruposNoRecorte]);

  const grupos = useMemo(() => {
    if (stage === 'todas' && operator === 'todos') return gruposNoRecorte;
    return agruparNegociosDisparo(negociosNoRecorte.filter((item) =>
      (stage === 'todas' || item.etapaCodigo === stage)
      && (operator === 'todos' || item.nomeOperador?.trim() === operator),
    ));
  }, [gruposNoRecorte, negociosNoRecorte, operator, stage]);

  const filtered = useMemo(() => {
    const term = search.trim().toLocaleLowerCase('pt-BR');
    return grupos.filter(grupo => !term || grupo.negocios.some(item =>
      [item.nomeCliente, item.documento, item.telefonePrincipal, item.referencia]
        .some(value => value?.toLocaleLowerCase('pt-BR').includes(term)),
    ));
  }, [grupos, search]);

  const gruposSelecionados = useMemo(() => grupos.filter(grupo => chavesSelecionadas.has(grupo.chave)),
    [chavesSelecionadas, grupos]);
  const selectedIdsParaDisparo = useMemo(() => gruposSelecionados.flatMap(grupo => grupo.negocios.map(item => item.publicId)),
    [gruposSelecionados]);

  const limparSelecao = () => setChavesSelecionadas(new Set());
  const changeMesCobranca = (value: string) => {
    filtroMesServidor.onChange(value);
    limparSelecao();
  };

  const changeStage = (value: string) => {
    setStage(value);
    limparSelecao();
  };

  const changeOperator = (value: string) => {
    setOperator(value);
    limparSelecao();
  };

  const changeEstipulantes = (values: string[]) => {
    setEstipulantesSelecionados(values);
    limparSelecao();
  };

  const allVisibleSelected = filtered.length > 0 && filtered.every(grupo => chavesSelecionadas.has(grupo.chave));
  const marcarGrupos = (chaves: string[], marcar: boolean) => {
    setChavesSelecionadas(atuais => {
      const proximas = new Set(atuais);
      for (const chave of chaves) {
        if (marcar) proximas.add(chave);
        else proximas.delete(chave);
      }
      return proximas;
    });
  };
  const toggleVisible = () => marcarGrupos(filtered.map(grupo => grupo.chave), !allVisibleSelected);

  return {
    etapas, chavesSelecionadas, limparSelecao, gruposSelecionados, selectedIdsParaDisparo,
    mesCobranca: filtroMesServidor.mesCobranca, mesesCobranca: filtroMesServidor.mesesCobranca, changeMesCobranca,
    search, setSearch, stage, changeStage, operator, operators, changeOperator,
    stageCounts, totalNoRecorte: gruposNoRecorte.length, estipulantesSelecionados, estipulantes, changeEstipulantes,
    carregandoRecorte, erroRecorte,
    filtered, allVisibleSelected, toggleVisible, marcarGrupos,
  };
}
