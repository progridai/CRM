import { useEffect, useState, type FormEvent } from 'react';
import { BarChart3, Download, Filter, Target } from 'lucide-react';
import { useAuth } from '../auth/AuthProvider';
import { formatarPeriodo } from '../components/Negocios/negociosIndicators';
import {
  competenciaBr, dataBr, GraficoDias, moeda, percentual, TabelaDiaria, TabelaEstipulantes,
  TabelaEtiquetas, TabelaProdutividade, VisaoGeral,
} from '../components/Indicadores/RelatoriosIndicadores';
import {
  consultarIndicadores, exportarIndicadores, salvarMetaIndicadores,
  type AbaIndicadores, type IndicadoresFiltro, type IndicadoresOpcao, type RelatorioIndicadores,
} from '../services/indicadoresService';

const abas: { chave: AbaIndicadores; titulo: string }[] = [
  { chave: 'visao-geral', titulo: 'Visão geral' },
  { chave: 'estipulantes', titulo: 'Estipulantes / apólices' },
  { chave: 'diario', titulo: 'Quitações registradas por dia' },
  { chave: 'produtividade', titulo: 'Produtividade por cobrador' },
  { chave: 'etiquetas', titulo: 'Negócios por etiqueta' },
];

const campo = 'min-w-0 w-full rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm text-slate-900 focus:border-indigo-500 focus:outline-none focus:ring-2 focus:ring-indigo-500/30 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100 disabled:opacity-55';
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
    etiqueta: '', competencia: '', mesCobranca: 'Todos',
  };
}

function Selecao({ titulo, valor, onChange, opcoes = [], extra, todos = 'Todos' }: {
  titulo: string;
  valor: string;
  onChange: (valor: string) => void;
  opcoes?: IndicadoresOpcao[];
  extra?: IndicadoresOpcao;
  todos?: string;
}) {
  return (
    <label className={rotulo}>
      <span>{titulo}</span>
      <select className={campo} value={valor} onChange={e => onChange(e.target.value)}>
        <option value="">{todos}</option>
        {extra && <option value={extra.valor}>{extra.nome}</option>}
        {opcoes.map(o => <option key={o.valor} value={o.valor}>{o.nome}</option>)}
        {valor && valor !== extra?.valor && !opcoes.some(o => o.valor === valor) &&
          <option value={valor}>Opção selecionada</option>}
      </select>
    </label>
  );
}

function Mensagem({ children }: { children: string }) {
  return <p role="alert" className="rounded-lg bg-rose-50 px-4 py-3 text-sm text-rose-800 dark:bg-rose-950/50 dark:text-rose-200">{children}</p>;
}

export function IndicadoresPage() {
  const { user } = useAuth();
  const isAdmin = user?.isAdmin === true;
  const hoje = hojeEmSaoPaulo();
  const [aba, setAba] = useState<AbaIndicadores>('visao-geral');
  const [filtros, setFiltros] = useState(filtrosIniciais);
  const [aplicados, setAplicados] = useState(filtrosIniciais);
  const [pagina, setPagina] = useState(1);
  const [relatorio, setRelatorio] = useState<RelatorioIndicadores | null>(null);
  const [opcoes, setOpcoes] = useState<RelatorioIndicadores['opcoes']>();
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
    consultarIndicadores(aba, aplicados, pagina, controller.signal)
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
  }, [aba, aplicados, pagina, atualizacao]);

  function iniciarConsulta() {
    setCarregando(true);
    setErro('');
    setErroAcao('');
    setRelatorio(null);
  }

  function aplicar(proximos: IndicadoresFiltro) {
    iniciarConsulta();
    setPagina(1);
    setFiltros(proximos);
    setAplicados({ ...proximos });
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
    setFiltros(aplicados);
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
      await exportarIndicadores(aba, aplicados, relatorio.corte);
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

  const titulo = abas.find(item => item.chave === aba)!.titulo;
  return (
    <div className="mx-auto flex w-full max-w-[1600px] flex-col gap-5 px-1 text-slate-900 dark:text-slate-100">
      <header className="flex flex-wrap items-start justify-between gap-3">
        <div className="flex items-center gap-3">
          <span className="rounded-xl bg-indigo-100 p-2.5 text-indigo-700 dark:bg-indigo-950 dark:text-indigo-300">
            <BarChart3 size={24} aria-hidden="true" />
          </span>
          <h1 className="font-display text-2xl font-bold tracking-tight">Indicadores</h1>
        </div>
        {isAdmin && (
          <div className="flex flex-wrap gap-2">
            {aba === 'visao-geral' && <button type="button" className={botao} disabled={!relatorio || salvandoMeta}
              onClick={() => {
                if (relatorio) setMeta(String(relatorio.metaPercentual));
                setEditando(aberto => !aberto);
              }}>
              <Target size={16} aria-hidden="true" /> Configurar meta
            </button>}
            <button type="button" className={botao} disabled={!relatorio || exportando} onClick={exportar}>
              <Download size={16} aria-hidden="true" /> {exportando ? 'Exportando…' : 'Exportar Excel'}
            </button>
          </div>
        )}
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

      <form className={`${painel} flex flex-col gap-3 p-4`} onSubmit={e => { e.preventDefault(); aplicar(filtros); }}>
        <div className="grid grid-cols-[repeat(auto-fit,minmax(min(100%,8rem),1fr))] items-end gap-3">
          <label className={rotulo}>
            <span className="font-bold text-indigo-700 dark:text-indigo-300">Mês de Cobrança</span>
            <select className={campo} value={filtros.mesCobranca} onChange={e => selecionarMes(e.target.value)}>
              <option value="Todos">Todos</option>
              {opcoes?.mesesCobranca.map(mes => <option key={mes} value={mes}>{formatarPeriodo(mes)}</option>)}
              {filtros.mesCobranca !== 'Todos' && !opcoes?.mesesCobranca.includes(filtros.mesCobranca) &&
                <option value={filtros.mesCobranca}>{formatarPeriodo(filtros.mesCobranca)}</option>}
            </select>
          </label>
          <Selecao titulo="Estipulante" valor={filtros.estipulante} opcoes={opcoes?.estipulantes} onChange={v => mudarFiltro('estipulante', v)} />
          <Selecao titulo="Apólice / grupo" valor={filtros.apolice} opcoes={opcoes?.apolices} onChange={v => mudarFiltro('apolice', v)} />
          {isAdmin && <Selecao titulo="Cobrador" valor={filtros.cobrador} opcoes={opcoes?.cobradores} onChange={v => mudarFiltro('cobrador', v)} />}
          <Selecao titulo="Competência" valor={filtros.competencia} onChange={v => mudarFiltro('competencia', v)}
            opcoes={opcoes?.competencias.map(valor => ({ valor: String(valor), nome: competenciaBr(valor) }))} />
          <Selecao titulo="Etiqueta atual" valor={filtros.etiqueta} opcoes={opcoes?.etiquetas} onChange={v => mudarFiltro('etiqueta', v)}
            todos="Todas" extra={{ valor: 'sem-etiqueta', nome: 'Sem etiqueta' }} />
        </div>
        <div className="flex flex-wrap items-center gap-3">
          <button type="submit" className={principal}><Filter size={16} aria-hidden="true" /> Aplicar filtros</button>
          {aba === 'diario' && <button type="button" className={botao}
            onClick={() => aplicar({ ...aplicados, inicio: hoje, fim: hoje })}>Hoje</button>}
          <button type="button" className={botao} onClick={() => aplicar(filtrosIniciais())}>Limpar filtros</button>
          {relatorio && <span className="text-xs text-slate-500 dark:text-slate-400">Data de corte {dataBr(relatorio.corte)}</span>}
        </div>

        <details className="rounded-lg border border-slate-200 px-3 py-2 dark:border-slate-700">
          <summary className="cursor-pointer text-sm font-semibold">
            Mais filtros{(aplicados.inicio || aplicados.fim) && <span className="ml-2 text-xs font-normal text-slate-600 dark:text-slate-300">
              Período aplicado
            </span>}
          </summary>
          <fieldset className="mt-3 grid gap-3 border-0 sm:grid-cols-2">
            <legend className="pt-3 text-xs font-semibold text-slate-600 dark:text-slate-300">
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
          </fieldset>
        </details>
      </form>

      <aside className="rounded-xl bg-indigo-50 px-4 py-3 text-sm leading-relaxed text-slate-700 dark:bg-indigo-950/50 dark:text-slate-300">
        Os números são da carteira do Mês de Cobrança escolhido, o mesmo da tela Negócios. O período de datas é opcional.
        Quitado conta o valor integral na data do histórico do Kanban, no horário de São Paulo.
        Apólice e grupo vêm do texto da origem. A etiqueta é a atual. {relatorio && <>Meta global de {percentual(relatorio.metaPercentual)} da carteira{aba !== 'diario' && aba !== 'etiquetas' && <> (meta no recorte {moeda(relatorio.totais.meta)})</>}. </>}
        Os contatos são tentativas atribuídas a quem fez a ação. O registro da integração prevalece quando coincide em até dois minutos com um registro manual da mesma pessoa, no mesmo negócio, canal e dia.
      </aside>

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
        {relatorio && aba === 'visao-geral' && <VisaoGeral relatorio={relatorio} />}
        {relatorio && aba === 'estipulantes' && <TabelaEstipulantes relatorio={relatorio} mes={aplicados.mesCobranca}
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
