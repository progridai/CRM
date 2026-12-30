import { formatarPeriodo } from '../components/Negocios/negociosIndicators';
import { NegociosMultiSelectFilter } from '../components/Negocios/NegociosMultiSelectFilter';
import { useEffect, useId, useMemo, useRef, useState, type FormEvent } from 'react';
import { BarChart3, CircleHelp, Download, SlidersHorizontal, Target, X } from 'lucide-react';
import { useAuth } from '../auth/AuthProvider';
import { filtrosDaAba, filtrosDaCarteira, mesSelecionadoIndicadores, MOSTRAR_DATAS_ENTRADA, type PeriodoIndicadores } from '../components/Indicadores/filtrosIndicadores';
import {
  competenciaBr, dataBr, GraficoDias, moeda, percentual, TabelaDiaria, TabelaEstipulantes,
  TabelaEtiquetas, TabelaProdutividade, VisaoGeral,
} from '../components/Indicadores/RelatoriosIndicadores';
import {
  consultarIndicadores, exportarIndicadores, salvarMetaIndicadores,
  type AbaIndicadores, type IndicadoresFiltro, type IndicadoresOpcao, type RelatorioIndicadores,
} from '../services/indicadoresService';
import { listarEtapas } from '../services/negociosService';

const abas: { chave: AbaIndicadores; titulo: string }[] = [
  { chave: 'visao-geral', titulo: 'Visão geral' },
  { chave: 'estipulantes', titulo: 'Estipulantes / apólices' },
  { chave: 'diario', titulo: 'Quitações registradas por dia' },
  { chave: 'produtividade', titulo: 'Produtividade por cobrador' },
  { chave: 'etiquetas', titulo: 'Negócios por etiqueta' },
];

const estiloCampo = 'min-w-0 w-full rounded-lg border border-slate-200 bg-white text-slate-900 focus:border-indigo-500 focus:outline-none focus:ring-2 focus:ring-indigo-500/30 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100 disabled:opacity-55';
const campo = `${estiloCampo} px-3 py-2 text-sm`;
const combo = `${estiloCampo} h-8 px-2 text-xs dark:[color-scheme:dark]`;
const botao = 'inline-flex items-center justify-center gap-2 rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm font-medium text-slate-700 transition hover:bg-slate-50 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200 dark:hover:bg-slate-800 disabled:opacity-55';
const principal = 'inline-flex items-center justify-center gap-2 rounded-lg bg-indigo-600 px-3 py-2 text-sm font-semibold text-white transition hover:bg-indigo-700 disabled:opacity-55';
const painel = 'rounded-2xl border border-slate-200 bg-white dark:border-slate-800 dark:bg-slate-900';
const rotulo = 'block space-y-1 text-xs font-semibold text-slate-600 dark:text-slate-300';

function hojeEmSaoPaulo() {
  return new Intl.DateTimeFormat('sv-SE', {
    timeZone: 'America/Sao_Paulo', year: 'numeric', month: '2-digit', day: '2-digit',
  }).format(new Date());
}

function filtrosIniciais(): IndicadoresFiltro {
  return {
    inicio: '', fim: '', estipulante: '', apolice: '', cobrador: '',
    etiqueta: '', competencia: '', mesCobranca: 'recente', etapas: [],
  };
}

function Selecao({ titulo, valor, onChange, opcoes = [], extra, todos = 'Todos', preservarAusente = true }: {
  titulo: string;
  valor: string;
  onChange: (valor: string) => void;
  opcoes?: IndicadoresOpcao[];
  extra?: IndicadoresOpcao;
  todos?: string;
  preservarAusente?: boolean;
}) {
  const ausente = valor && valor !== extra?.valor && !opcoes.some(o => o.valor === valor);
  return (
    <label className={`${rotulo} min-w-0 flex-[1_1_7rem]`}>
      <span>{titulo}</span>
      <select className={combo} aria-label={titulo} value={valor} onChange={e => onChange(e.target.value)}>
        <option value="">{todos}</option>
        {extra && <option value={extra.valor}>{extra.nome}</option>}
        {opcoes.map(o => <option key={o.valor} value={o.valor}>{o.nome}</option>)}
        {ausente && (
          <option value={valor} disabled={!preservarAusente}>
            {preservarAusente ? 'Opção selecionada' : 'Filtro indisponível'}
          </option>
        )}
      </select>
    </label>
  );
}

function Mensagem({ children }: { children: string }) {
  return <p role="alert" className="rounded-lg bg-rose-50 px-4 py-3 text-sm text-rose-800 dark:bg-rose-950/50 dark:text-rose-200">{children}</p>;
}

function AjudaIndicadores({ relatorio, aba }: { relatorio: RelatorioIndicadores | null; aba: AbaIndicadores }) {
  const dialogo = useRef<HTMLDialogElement>(null);
  const titulo = useId();

  return (
    <>
      <button type="button" aria-label="Ajuda sobre os indicadores" aria-haspopup="dialog"
        title="Como os indicadores são calculados"
        onClick={() => dialogo.current?.showModal()}
        className="grid size-8 place-items-center rounded-full border border-indigo-300/70 bg-indigo-100 text-indigo-800 shadow-xs shadow-indigo-900/10 hover:bg-indigo-200/80 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-500 motion-safe:transition-colors dark:border-indigo-700/80 dark:bg-indigo-900/60 dark:text-indigo-100 dark:shadow-none dark:hover:bg-indigo-800/80">
        <CircleHelp aria-hidden="true" size={19} strokeWidth={2.25} />
      </button>
      <dialog ref={dialogo} aria-labelledby={titulo}
        onClick={event => { if (event.target === event.currentTarget) event.currentTarget.close(); }}
        className="m-auto w-[calc(100%-2rem)] max-w-lg rounded-2xl border border-slate-200 bg-white p-0 text-slate-900 shadow-xl backdrop:bg-slate-950/45 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100">
        <div className="p-5 sm:p-6">
          <div className="mb-3 flex items-center justify-between gap-3">
            <h2 id={titulo} className="font-display text-lg font-semibold">Como ler os indicadores</h2>
            <button type="button" aria-label="Fechar ajuda" className={botao} onClick={() => dialogo.current?.close()}>
              <X size={16} aria-hidden="true" />
            </button>
          </div>
          <div className="space-y-3 text-sm leading-relaxed text-slate-700 dark:text-slate-300">
            <p>O filtro começa no ciclo de cobrança mais recente. A carteira, a recuperação e a produtividade consideram o ciclo escolhido. No Diário, as datas opcionais filtram quando os eventos aconteceram.</p>
            <p>Quitado conta o valor integral na data do histórico do Kanban, no horário de São Paulo. Apólice e grupo vêm do texto da origem. O relatório usa a etiqueta atual.</p>
            {relatorio && <p>Meta global de {percentual(relatorio.metaPercentual)} da carteira. O mês escolhido pode ter metas específicas por empresa.
              {aba !== 'diario' && aba !== 'etiquetas' && <> A meta neste recorte é de {moeda(relatorio.totais.meta)}.</>}
            </p>}
            <p>Os contatos são tentativas atribuídas a quem fez a ação. O registro da integração prevalece quando coincide em até dois minutos com um registro manual da mesma pessoa, no mesmo negócio, canal e dia.</p>
          </div>
        </div>
      </dialog>
    </>
  );
}

export function IndicadoresPage() {
  const { user } = useAuth();
  const isAdmin = user?.isAdmin === true;
  const hoje = hojeEmSaoPaulo();
  const [aba, setAba] = useState<AbaIndicadores>('visao-geral');
  const [filtros, setFiltros] = useState(filtrosIniciais);
  const [aplicados, setAplicados] = useState(filtrosIniciais);
  const [periodoDiario, setPeriodoDiario] = useState<PeriodoIndicadores>({ inicio: '', fim: '' });
  const [maisFiltros, setMaisFiltros] = useState(false);
  const painelFiltrosId = useId();
  const consulta = useMemo(() => filtrosDaAba(aba, aplicados, periodoDiario), [aba, aplicados, periodoDiario]);
  const [pagina, setPagina] = useState(1);
  const [relatorio, setRelatorio] = useState<RelatorioIndicadores | null>(null);
  const [opcoes, setOpcoes] = useState<RelatorioIndicadores['opcoes']>();
  const [opcoesEtapas, setOpcoesEtapas] = useState<{ value: string; label: string }[]>([]);
  const [erroEtapas, setErroEtapas] = useState(false);
  const [carregando, setCarregando] = useState(true);
  const [erro, setErro] = useState('');
  const [erroAcao, setErroAcao] = useState('');
  const [exportando, setExportando] = useState(false);
  const [atualizacao, setAtualizacao] = useState(0);
  const [editando, setEditando] = useState(false);
  const [meta, setMeta] = useState('');
  const [salvandoMeta, setSalvandoMeta] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    consultarIndicadores(aba, consulta, pagina, controller.signal)
      .then(data => {
        if (controller.signal.aborted) return;
        setRelatorio(data);
        setOpcoes(data.opcoes);
      })
      .catch(() => {
        if (!controller.signal.aborted) setErro('Não foi possível carregar os indicadores.');
      })
      .finally(() => {
        if (!controller.signal.aborted) setCarregando(false);
      });
    return () => controller.abort();
  }, [aba, consulta, pagina, atualizacao]);

  useEffect(() => {
    if (aba !== 'etiquetas' || !maisFiltros) return;
    const controller = new AbortController();
    listarEtapas(controller.signal)
      .then(etapas => {
        if (controller.signal.aborted) return;
        setOpcoesEtapas(etapas.map(etapa => ({ value: etapa.codigo, label: etapa.nome })));
        setErroEtapas(false);
      })
      .catch(() => {
        if (!controller.signal.aborted) setErroEtapas(true);
      });
    return () => controller.abort();
  }, [aba, maisFiltros]);

  function iniciarConsulta() {
    setCarregando(true);
    setErro('');
    setErroAcao('');
    setRelatorio(null);
  }

  function aplicar(proximos: IndicadoresFiltro) {
    iniciarConsulta();
    setPagina(1);
    const evento = aba === 'diario';
    const periodo = evento ? { inicio: proximos.inicio, fim: proximos.fim } : periodoDiario;
    const carteira = filtrosDaCarteira(evento
      ? { ...proximos, inicio: aplicados.inicio, fim: aplicados.fim }
      : proximos);
    setFiltros(filtrosDaAba(aba, carteira, periodo));
    setAplicados({ ...carteira, etapas: aba === 'etiquetas' ? carteira.etapas : aplicados.etapas });
    if (evento) setPeriodoDiario(periodo);
  }

  function limparFiltros() {
    const iniciais = filtrosIniciais();
    iniciarConsulta();
    setPagina(1);
    setFiltros(iniciais);
    setAplicados(iniciais);
    setPeriodoDiario({ inicio: '', fim: '' });
  }

  function selecionarMes(mesCobranca: string) {
    iniciarConsulta();
    setPagina(1);
    setFiltros(atuais => ({ ...atuais, mesCobranca }));
    setAplicados(atuais => ({ ...atuais, mesCobranca }));
  }

  function trocarAba(chave: AbaIndicadores) {
    if (chave === aba) return;
    iniciarConsulta();
    setEditando(false);
    setFiltros(filtrosDaAba(chave, aplicados, periodoDiario));
    setPagina(1);
    setAba(chave);
  }

  function mudarPagina(numero: number) {
    iniciarConsulta();
    setPagina(numero);
  }

  function mudarFiltro<K extends keyof IndicadoresFiltro>(chave: K, valor: IndicadoresFiltro[K]) {
    setFiltros(atuais => ({ ...atuais, [chave]: valor }));
  }

  async function exportar() {
    if (!relatorio) return;
    setExportando(true);
    setErroAcao('');
    try {
      await exportarIndicadores(aba, { ...consulta, mesCobranca: relatorio.mesCobranca }, relatorio.corte);
    } catch {
      setErroAcao('Não foi possível baixar a planilha. Tente novamente.');
    } finally {
      setExportando(false);
    }
  }

  async function atualizarMeta(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    setSalvandoMeta(true);
    setErroAcao('');
    try {
      await salvarMetaIndicadores(Number(meta));
      setEditando(false);
      iniciarConsulta();
      setAtualizacao(valor => valor + 1);
    } catch {
      setErroAcao('Não foi possível salvar a meta. Confira o percentual e tente novamente.');
    } finally {
      setSalvandoMeta(false);
    }
  }

  const mesSelecionado = mesSelecionadoIndicadores(filtros.mesCobranca, opcoes?.mesesCobranca, relatorio?.mesCobranca);
  const opcoesEtiqueta = [{ valor: 'sem-etiqueta', nome: 'Sem etiqueta' }, ...(opcoes?.etiquetas ?? [])];
  const opcoesCompetencia = opcoes?.competencias.map(valor => ({ valor: String(valor), nome: competenciaBr(valor) }));
  const chips = [
    ...([
      ['estipulante', 'Estipulante', opcoes?.estipulantes],
      ['apolice', 'Apólice / grupo', opcoes?.apolices],
      ['cobrador', 'Cobrador', opcoes?.cobradores],
      ['competencia', 'Competência', opcoesCompetencia],
      ['etiqueta', 'Etiqueta atual', opcoesEtiqueta],
    ] as const).flatMap(([chave, nome, itens]) => !consulta[chave] || (chave === 'cobrador' && !isAdmin) ? [] : [{
      nome,
      valor: itens?.find(item => item.valor === consulta[chave])?.nome
        ?? (chave === 'estipulante' || chave === 'apolice' ? 'Filtro indisponível' : consulta[chave]),
      remover: () => aplicar({ ...consulta, [chave]: '' }),
    }]),
    ...(consulta.etapas.length === 0 ? [] : [{
      nome: 'Etapas',
      valor: consulta.etapas.map(codigo => opcoesEtapas.find(etapa => etapa.value === codigo)?.label ?? codigo).join(', '),
      remover: () => aplicar({ ...consulta, etapas: [] }),
    }]),
    ...(!consulta.inicio && !consulta.fim ? [] : [{
      nome: aba === 'diario' ? 'Datas dos eventos' : 'Entrada da carteira',
      valor: consulta.inicio && consulta.fim ? `${dataBr(consulta.inicio)} a ${dataBr(consulta.fim)}`
        : consulta.inicio ? `desde ${dataBr(consulta.inicio)}` : `até ${dataBr(consulta.fim)}`,
      remover: () => aplicar({ ...consulta, inicio: '', fim: '' }),
    }]),
  ];
  const titulo = abas.find(item => item.chave === aba)!.titulo;
  return (
    <div className="mx-auto flex w-full max-w-[1600px] min-w-0 flex-col gap-3 px-1 text-slate-900 dark:text-slate-100">
      <header className="flex flex-wrap items-start justify-between gap-3">
        <div className="flex items-center gap-3">
          <span className="rounded-xl bg-indigo-100 p-2.5 text-indigo-700 dark:bg-indigo-950 dark:text-indigo-300">
            <BarChart3 size={24} aria-hidden="true" />
          </span>
          <h1 className="font-display text-2xl font-bold tracking-tight">Indicadores</h1>
          <AjudaIndicadores relatorio={relatorio} aba={aba} />
        </div>
      </header>

      <nav className="flex flex-wrap gap-1 border-b border-slate-200 dark:border-slate-800" aria-label="Relatórios de indicadores">
        {abas.map(item => (
          <button key={item.chave} type="button" onClick={() => trocarAba(item.chave)}
            aria-current={aba === item.chave ? 'page' : undefined}
            className={`border-b-2 px-3 py-2.5 text-sm font-semibold transition ${aba === item.chave
              ? 'border-indigo-500 text-indigo-700 dark:text-indigo-300'
              : 'border-transparent text-slate-600 hover:bg-slate-50 dark:text-slate-400 dark:hover:bg-slate-800'}`}>
            {item.titulo}
          </button>
        ))}
      </nav>

      <form className={`${painel} min-w-0 p-2.5`} onSubmit={e => { e.preventDefault(); aplicar(filtros); }}>
        <div className="flex flex-wrap items-center gap-2">
          <label className="inline-flex h-8 items-center gap-2 rounded-lg border border-indigo-200 bg-indigo-50 px-2 text-xs font-semibold text-indigo-800 dark:border-indigo-800 dark:bg-indigo-950 dark:text-indigo-200">
            Mês de Cobrança
            <select className="cursor-pointer bg-transparent font-bold focus-visible:outline-indigo-500 dark:[color-scheme:dark]"
              aria-label="Mês de Cobrança" value={mesSelecionado} onChange={e => selecionarMes(e.target.value)} disabled={!opcoes}>
              {!mesSelecionado && <option value="" disabled>Carregando…</option>}
              <option value="Todos">Todos</option>
              {opcoes?.mesesCobranca.map(mes => <option key={mes} value={mes}>{formatarPeriodo(mes)}</option>)}
              {mesSelecionado && mesSelecionado !== 'Todos' && !opcoes?.mesesCobranca.includes(mesSelecionado) &&
                <option value={mesSelecionado}>{formatarPeriodo(mesSelecionado)}</option>}
            </select>
          </label>
          <button type="button" className={`${botao} h-8 px-2.5 py-1 text-xs aria-expanded:border-indigo-300 aria-expanded:text-indigo-700 dark:aria-expanded:border-indigo-800 dark:aria-expanded:text-indigo-300`}
            aria-expanded={maisFiltros} aria-controls={painelFiltrosId} onClick={() => setMaisFiltros(aberto => !aberto)}>
            <SlidersHorizontal size={14} aria-hidden="true" /> Mais filtros
            {chips.length > 0 && <span className="rounded-full bg-indigo-100 px-1.5 text-indigo-700 dark:bg-indigo-900 dark:text-indigo-200">
              {chips.length}<span className="sr-only"> filtros ativos</span>
            </span>}
          </button>
          {aba === 'diario' && <button type="button" className={`${botao} h-8 px-2.5 py-1 text-xs`}
            onClick={() => aplicar({ ...consulta, inicio: hoje, fim: hoje })}>Hoje</button>}
          {relatorio && <span className="text-xs text-slate-500 dark:text-slate-400">Data de corte {dataBr(relatorio.corte)}</span>}
          {isAdmin && <div className="ml-auto flex flex-wrap gap-2">
            {aba === 'visao-geral' && <button type="button" className={`${botao} h-8 px-2.5 py-1 text-xs`}
              disabled={!relatorio || salvandoMeta}
              onClick={() => {
                if (relatorio) setMeta(String(relatorio.metaPercentual));
                setEditando(aberto => !aberto);
              }}>
              <Target size={14} aria-hidden="true" /> Configurar meta
            </button>}
            <button type="button" className={`${botao} h-8 px-2.5 py-1 text-xs`} disabled={!relatorio || exportando} onClick={exportar}>
              <Download size={14} aria-hidden="true" /> {exportando ? 'Exportando…' : 'Exportar Excel'}
            </button>
          </div>}
        </div>

        {(chips.length > 0 || filtros.mesCobranca !== 'recente') &&
          <div className="mt-2 flex flex-wrap items-center gap-1.5" role="group" aria-label="Filtros ativos">
            {chips.map(chip => <button key={chip.nome} type="button" title={`Remover ${chip.nome}`}
              aria-label={`Remover filtro ${chip.nome}: ${chip.valor}`} onClick={chip.remover}
              className="inline-flex max-w-full items-center gap-1.5 rounded-full border border-indigo-100 bg-indigo-50 px-2 py-1 text-xs text-indigo-800 hover:bg-indigo-100 focus-visible:outline-indigo-500 dark:border-indigo-900 dark:bg-indigo-950 dark:text-indigo-200 dark:hover:bg-indigo-900">
              <span className="truncate">{chip.nome} · {chip.valor}</span><X size={12} className="shrink-0" aria-hidden="true" />
            </button>)}
            <button type="button" onClick={limparFiltros}
              className="rounded px-2 py-1 text-xs font-medium text-slate-600 hover:bg-slate-100 dark:text-slate-300 dark:hover:bg-slate-800">
              Limpar filtros
            </button>
          </div>}

        <div id={painelFiltrosId} hidden={!maisFiltros} className="relative mt-2 rounded-xl border border-slate-200 bg-slate-50 p-3 dark:border-slate-800 dark:bg-slate-950">
          {maisFiltros && <>
            <div className="flex flex-wrap items-end gap-2">
              {aba === 'etiquetas' && <NegociosMultiSelectFilter
                options={opcoesEtapas}
                selected={filtros.etapas}
                onChange={selecionadas => mudarFiltro('etapas', selecionadas)}
                label="Etapas"
                ariaLabel="Filtrar por etapas do pipeline"
                title="Etapas"
                emptyMessage={erroEtapas ? 'Não foi possível carregar as etapas.' : 'Nenhuma etapa disponível.'}
              />}
              <Selecao preservarAusente={false} titulo="Estipulante" valor={filtros.estipulante} opcoes={opcoes?.estipulantes} onChange={v => mudarFiltro('estipulante', v)} />
              <Selecao preservarAusente={false} titulo="Apólice / grupo" valor={filtros.apolice} opcoes={opcoes?.apolices} onChange={v => mudarFiltro('apolice', v)} />
              {isAdmin && <Selecao titulo="Cobrador" valor={filtros.cobrador} opcoes={opcoes?.cobradores} onChange={v => mudarFiltro('cobrador', v)} />}
              <Selecao titulo="Competência" valor={filtros.competencia} onChange={v => mudarFiltro('competencia', v)} opcoes={opcoesCompetencia} />
              <Selecao titulo="Etiqueta atual" valor={filtros.etiqueta} opcoes={opcoes?.etiquetas} onChange={v => mudarFiltro('etiqueta', v)}
                todos="Todas" extra={opcoesEtiqueta[0]} />
              <button type="submit" className={`${principal} h-8 shrink-0 px-2.5 py-1 text-xs`}>Aplicar filtros</button>
            </div>
            {(aba === 'diario' || MOSTRAR_DATAS_ENTRADA) && <fieldset className="mt-2 flex flex-wrap items-end gap-2">
              <legend className="text-xs font-medium text-slate-600 dark:text-slate-300">
                {aba === 'diario' ? 'Datas dos eventos (opcional)' : 'Datas de entrada da carteira (opcional)'}
              </legend>
              <label className={rotulo}>De
                <input className={campo} type="date" value={filtros.inicio} max={filtros.fim || hoje}
                  min="2000-01-01" onChange={e => mudarFiltro('inicio', e.target.value)} />
              </label>
              <label className={rotulo}>Até
                <input className={campo} type="date" value={filtros.fim} max={hoje}
                  min={filtros.inicio || '2000-01-01'} onChange={e => mudarFiltro('fim', e.target.value)} />
              </label>
            </fieldset>}
          </>}
        </div>
      </form>

      {editando && aba === 'visao-geral' && isAdmin && (
        <form onSubmit={atualizarMeta} className={`${painel} flex flex-wrap items-end gap-2 p-4`}>
          <label className={rotulo}>Meta de recuperação (%)
            <input className={campo} type="number" required min="0.01" max="100" step="0.01" value={meta} onChange={e => setMeta(e.target.value)} />
          </label>
          <button type="submit" className={principal} disabled={salvandoMeta}>{salvandoMeta ? 'Salvando…' : 'Salvar meta'}</button>
          <button type="button" className={botao} onClick={() => setEditando(false)}>Cancelar</button>
        </form>
      )}

      <section aria-label={titulo} aria-busy={carregando} className="min-w-0 space-y-4">
        {erroAcao && <Mensagem>{erroAcao}</Mensagem>}
        {erro && <>
          <Mensagem>{erro}</Mensagem>
          <button type="button" className={botao} onClick={() => { iniciarConsulta(); setAtualizacao(v => v + 1); }}>Tentar novamente</button>
        </>}
        {carregando && <p role="status" className="px-1 py-4 text-sm text-slate-500 dark:text-slate-400">Carregando indicadores…</p>}
        {relatorio?.mesCobranca === 'Todos' && <p className="text-sm text-slate-600 dark:text-slate-300">
          Os totais somam os negócios de todos os meses. Uma dívida importada em mais de um mês pode aparecer mais de uma vez.
        </p>}
        {relatorio && aba === 'visao-geral' && <>
          {relatorio.totais.negocios === 0 && <p className="text-sm text-slate-600 dark:text-slate-300">
            Nenhum negócio no recorte. Revise o Mês de Cobrança e os filtros ativos.
          </p>}
          <VisaoGeral relatorio={relatorio} />
        </>}
        {relatorio && aba === 'estipulantes' && <TabelaEstipulantes relatorio={relatorio} mes={relatorio.mesCobranca}
          isAdmin={isAdmin} atualizar={() => { iniciarConsulta(); setAtualizacao(valor => valor + 1); }} />}
        {relatorio && aba === 'diario' && <>
          <GraficoDias dias={relatorio.dias} carteira />
          <TabelaDiaria dias={relatorio.dias} totais={relatorio.totaisDiarios} />
        </>}
        {relatorio && aba === 'produtividade' && <>
          <p className="text-sm text-slate-600 dark:text-slate-300">A carteira é atribuída ao responsável atual. As tentativas aparecem na linha de quem fez o contato.</p>
          <TabelaProdutividade relatorio={relatorio} />
        </>}
        {relatorio && aba === 'etiquetas' && <>
          <TabelaEtiquetas relatorio={relatorio} />
          {relatorio.totalPaginas > 1 && (
            <div className="flex items-center justify-end gap-3">
              <button type="button" className={botao} disabled={relatorio.pagina <= 1} onClick={() => mudarPagina(relatorio.pagina - 1)}>Anterior</button>
              <span className="text-xs tabular-nums text-slate-600 dark:text-slate-300">Página {relatorio.pagina} de {relatorio.totalPaginas}</span>
              <button type="button" className={botao} disabled={relatorio.pagina >= relatorio.totalPaginas} onClick={() => mudarPagina(relatorio.pagina + 1)}>Próxima</button>
            </div>
          )}
        </>}
      </section>
    </div>
  );
}
