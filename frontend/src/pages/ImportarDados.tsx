import { avisoFechamentoCobranca, mesFechamentoAceito } from '../components/Negocios/fechamentoCobranca';
import { confirmacaoImportacao, textosLimpeza } from '../components/Importacoes/alertaLimpeza';
import { useEffect, useMemo, useRef, useState } from 'react';
import { isAxiosError } from 'axios';
import { AlertCircle, ArrowLeft, ArrowRight, CheckCircle2, Database, FileSpreadsheet, History, Loader2, UploadCloud } from 'lucide-react';
import { GerenciarMesCobranca } from '../components/Importacoes/GerenciarMesCobranca';
import { HistoricoImportacoes } from '../components/Importacoes/HistoricoImportacoes';
import { LogImportacao } from '../components/Importacoes/LogImportacao';
import { NovoClienteModal } from '../components/Contatos/NovoClienteModal';
import { BaixarPendencia } from '../components/Importacoes/BaixarPendencia';
import { useAuth } from '../auth/AuthProvider';
import {
  analisarPlanilhaNegocios, importarNegocios, type ImportacaoNegociosResultadoDto,
  descartarPendenciaImportacao, listarPendenciasImportacao, type EscopoSubstituicao,
  type ImportacaoPlanilhaAnaliseDto, type ImportacaoPendenciaLoteDto, type ModoImportacao, type ParametrosRebalanceamento,
} from '../services/importacoesService';
import { formatCurrency, formatarData } from '../utils';
import { PainelRebalanceamento, ResumoRebalanceamento } from '../components/Importacoes/Rebalanceamento';

const etapas = [
  { id: 'configuracao', nome: 'Configuração' },
  { id: 'enviar', nome: 'Enviar Excel' },
  { id: 'analisar', nome: 'Analisar' },
  { id: 'distribuicao', nome: 'Distribuição' },
  { id: 'fimCobranca', nome: 'Fim da cobrança' },
  { id: 'escopoSubstituicao', nome: 'Escopo da substituição' },
  { id: 'confirmar', nome: 'Confirmar' },
] as const;
type Etapa = (typeof etapas)[number]['id'];

const dataFimValida = (data?: string) => Boolean(data && /^(20\d{2}|2100)-\d{2}-\d{2}$/.test(data));
const parametrosRebalanceamentoValidos = (parametros: ParametrosRebalanceamento) =>
  parametros.modo === 'equilibrar' || ('quantidadeClientes' in parametros
    ? Number.isInteger(parametros.quantidadeClientes) && parametros.quantidadeClientes >= 1 && parametros.quantidadeClientes <= 2_147_483_647
    : Number.isInteger(parametros.percentual) && parametros.percentual >= 1 && parametros.percentual <= 50);
const modos = {
  adicionar: { nome: 'Adicionar', descricao: 'Acrescenta a carga aos negócios vinculados ao mês.' },
  substituir: { nome: 'Substituir', descricao: 'Atualiza a carga e permite escolher quais estipulantes terão vínculos encerrados para parcelas ausentes no arquivo.' },
  limpar: { nome: 'Limpar e importar novamente', descricao: 'Encerra os vínculos e cancela as pendências abertas do mês. Redistribui os negócios elegíveis sem trabalho registrado e gera pendências para as rejeitadas.' },
  pendencias: { nome: 'Importação de pendências', descricao: 'Importa a planilha corrigida de um lote aberto, preservando os vínculos do mês.' },
} satisfies Record<ModoImportacao, { nome: string; descricao: string }>;

const avisoMesInteiro = 'Negócios de estipulantes ausentes na planilha ficarão em Ocultos se todos os seus vínculos forem encerrados. Os cadastros manuais, o histórico e as atividades serão preservados.';

const mensagemSelecaoParcial = 'Substituir e Limpar encerram vínculos do mês que ficam fora da carga. ' +
  'Uma seleção parcial poderia encerrar negócios de clientes apenas desmarcados. Para testar poucos clientes, use Adicionar. ' +
  'Para Substituir ou Limpar, selecione todos os clientes aptos.';
const painel = 'rounded-2xl border border-slate-200 bg-white p-5 shadow-2xs dark:border-slate-800 dark:bg-slate-900';
const campo = 'rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950';
const botao = 'inline-flex min-h-9 items-center gap-2 rounded-xl border border-slate-200 px-4 py-2 text-xs font-semibold hover:bg-slate-100 disabled:opacity-50 dark:border-slate-700 dark:hover:bg-slate-800';
const principal = 'inline-flex min-h-9 items-center gap-2 rounded-xl bg-indigo-600 px-4 py-2 text-xs font-bold text-white hover:bg-indigo-700 disabled:cursor-not-allowed disabled:opacity-50';
const formatarDataHora = (data: string) => new Date(data).toLocaleString('pt-BR', {
  dateStyle: 'short', timeStyle: 'short', timeZone: 'America/Sao_Paulo',
});

function ResumoDistribuicao({ distribuicao }: { distribuicao: ImportacaoPlanilhaAnaliseDto['distribuicao'] }) {
  const comResponsavel = distribuicao.reduce((total, d) => total + d.existentes + d.planilha, 0);
  const distribuidos = distribuicao.reduce((total, d) => total + d.distribuidos, 0);
  const rebalanceados = distribuicao.reduce((total, d) => total + d.rebalanceados, 0);

  return <div className="space-y-2">
    <p className="text-sm text-slate-600 dark:text-slate-300">
      {comResponsavel === 1 ? '1 registro já tinha' : `${comResponsavel} registros já tinham`} responsável (existente ou da planilha).{' '}
      {distribuidos === 0 ? 'Nenhum foi distribuído' : distribuidos === 1 ? '1 foi distribuído' : `${distribuidos} foram distribuídos`} entre as cobradoras marcadas.
      {rebalanceados > 0 && ` Registros rebalanceados: ${rebalanceados}.`}
    </p>
    <div className="overflow-x-auto"><table className="w-full text-left text-sm">
      <thead><tr>{['Cobradora', 'Clientes', 'Negócios', 'Valor', 'Origem'].map(coluna => <th key={coluna} className="p-2">{coluna}</th>)}</tr></thead>
      <tbody>{distribuicao.map(d => <tr key={d.cobradoraId ?? 'sem'} className="border-t border-slate-100 dark:border-slate-800">
        <td className="p-2">{d.nome}</td><td className="p-2">{d.clientes}</td><td className="p-2">{d.negocios}</td><td className="p-2">{formatCurrency(d.valorTotal)}</td>
        <td className="p-2">{[
          d.existentes > 0 ? `Existente (${d.existentes})` : '',
          d.planilha > 0 ? `Planilha (${d.planilha})` : '',
          d.distribuidos > 0 ? `Distribuição (${d.distribuidos})` : '',
          d.rebalanceados > 0 ? `Rebalanceamento (${d.rebalanceados})` : '',
        ].filter(Boolean).join(' · ') || '—'}</td>
      </tr>)}</tbody>
    </table></div>
  </div>;
}

export function ImportarDadosPage() {
  const { user } = useAuth();
  const fileRef = useRef<HTMLInputElement>(null);
  const [aba, setAba] = useState<'importar' | 'historico' | 'gerenciar'>('importar');
  const [etapa, setEtapa] = useState<Etapa>('configuracao');
  const [periodo, setPeriodo] = useState('');
  const [modo, setModo] = useState<ModoImportacao>('adicionar');
  const [tipoEscopo, setTipoEscopo] = useState<EscopoSubstituicao['tipo']>('estipulantes');
  const [estipulantesSelecionados, setEstipulantesSelecionados] = useState<Set<string>>(new Set());
  const [codigoPendencia, setCodigoPendencia] = useState('');
  const [consultaPendencias, setConsultaPendencias] = useState<{
    periodo: string; versao: number; lotes?: ImportacaoPendenciaLoteDto[];
  } | null>(null);
  const [versaoPendencias, setVersaoPendencias] = useState(0);
  const [descartando, setDescartando] = useState(false);
  const [arquivo, setArquivo] = useState<File | null>(null);
  const [arrastando, setArrastando] = useState(false);
  const [analiseCompleta, setAnaliseCompleta] = useState<ImportacaoPlanilhaAnaliseDto | null>(null);
  const [analise, setAnalise] = useState<ImportacaoPlanilhaAnaliseDto | null>(null);
  const [clientesSelecionados, setClientesSelecionados] = useState<Set<string>>(new Set());
  const [datasFimCobranca, setDatasFimCobranca] = useState<Record<string, string>>({});
  const [participantes, setParticipantes] = useState<number[]>([]);
  const [distribuicaoAtual, setDistribuicaoAtual] = useState(false);
  const [rebalanceamento, setRebalanceamento] = useState<ParametrosRebalanceamento | null>(null);
  const [avisoPrevia, setAvisoPrevia] = useState('A seleção de cobradoras mudou. Calcule a prévia novamente.');
  const [revisaoFechamentoAceita, setRevisaoFechamentoAceita] = useState<string>();
  const [revisaoLimpezaAceita, setRevisaoLimpezaAceita] = useState<string>();
  const [resultado, setResultado] = useState<ImportacaoNegociosResultadoDto | null>(null);
  const [processando, setProcessando] = useState(false);
  const [progresso, setProgresso] = useState(0);
  const [erro, setErro] = useState('');
  const [clienteParaCadastro, setClienteParaCadastro] = useState<{ documento: string; nome: string } | null>(null);
  const [statusCadastro, setStatusCadastro] = useState<'pendente' | 'reanalisado' | null>(null);
  const [historicoRefreshKey, setHistoricoRefreshKey] = useState(0);
  const [anoCobranca, mesCobranca] = periodo.split('-').map(Number);
  const periodoValido = anoCobranca >= 2000 && anoCobranca <= 2100 && mesCobranca >= 1 && mesCobranca <= 12;
  const consultaAtual = consultaPendencias?.periodo === periodo && consultaPendencias.versao === versaoPendencias
    ? consultaPendencias : null;
  const lotesAbertos = consultaAtual?.lotes ?? [];
  const loteSelecionado = lotesAbertos.find(lote => lote.codigo === codigoPendencia);
  const configuracaoPodeAvancar = periodoValido && !descartando &&
    (modo !== 'substituir' || (consultaAtual?.lotes && lotesAbertos.length === 0)) &&
    (modo !== 'limpar' || user?.isAdmin) && (modo !== 'pendencias' || loteSelecionado);
  const registrosAptos = useMemo(() => analiseCompleta?.logs.filter(log => log.status !== 'nao_importado') ?? [], [analiseCompleta]);
  const clientesAptos = useMemo(() => new Set(registrosAptos.flatMap(log => log.clienteChave ? [log.clienteChave] : [])), [registrosAptos]);
  const totaisSelecao = useMemo(() => {
    let novos = 0;
    let existentes = 0;
    let valor = 0;
    for (const log of registrosAptos) {
      if (!log.clienteChave || !clientesSelecionados.has(log.clienteChave)) continue;
      if (log.status === 'sucesso') novos++;
      else existentes++;
      valor += log.valor ?? 0;
    }
    return { novos, existentes, valor };
  }, [registrosAptos, clientesSelecionados]);
  const bloqueiaSelecaoParcial = (modo === 'substituir' || modo === 'limpar') && clientesSelecionados.size < clientesAptos.size;
  const bloqueiaRejeitados = modo === 'substituir' && Boolean(analiseCompleta?.rejeitados);
  const selecaoPodeAvancar = clientesSelecionados.size > 0 && !bloqueiaSelecaoParcial && !bloqueiaRejeitados;
  const periodoExibido = periodo.split('-').reverse().join('/');
  const datasPreenchidas = Boolean(analise?.apolices.length &&
    analise.apolices.every(({ chave }) => dataFimValida(datasFimCobranca[chave])));
  const temEscopo = modo === 'substituir' || modo === 'limpar';
  const etapasDoModo = etapas.filter(item => temEscopo || item.id !== 'escopoSubstituicao')
    .map(item => item.id === 'escopoSubstituicao' && modo === 'limpar' ? { ...item, nome: 'Escopo da limpeza' } : item);
  const etapaAnterior = etapasDoModo[etapasDoModo.findIndex(item => item.id === etapa) - 1]?.id;
  const estipulantes = analiseCompleta?.estipulantes ?? [];
  const estipulantesNoEscopo = estipulantes.filter(({ chave }) => estipulantesSelecionados.has(chave));
  const escopoValido = !temEscopo || tipoEscopo === 'mes_inteiro' || estipulantesNoEscopo.length > 0;
  const marcadasSemCarga = analise?.distribuicao.filter(d => d.cobradoraId != null && participantes.includes(d.cobradoraId) && d.negocios === 0) ?? [];
  const rebalanceamentoValido = !rebalanceamento || (user?.isAdmin && parametrosRebalanceamentoValidos(rebalanceamento));

  useEffect(() => {
    if (aba !== 'importar' || etapa !== 'configuracao' || !periodoValido) return;

    const controle = new AbortController();
    listarPendenciasImportacao(anoCobranca, mesCobranca, controle.signal)
      .then(lotes => {
        if (!controle.signal.aborted) setConsultaPendencias({ periodo, versao: versaoPendencias, lotes });
      })
      .catch(() => {
        if (!controle.signal.aborted) setConsultaPendencias({ periodo, versao: versaoPendencias });
      });
    return () => controle.abort();
  }, [aba, etapa, periodo, anoCobranca, mesCobranca, periodoValido, versaoPendencias]);

  async function descartarLote(codigo: string) {
    if (!user?.isAdmin || descartando || !window.confirm(`Descartar a pendência ${codigo}? O lote deixará de aceitar reimportação.`)) return;
    setDescartando(true);
    setErro('');
    try {
      await descartarPendenciaImportacao(codigo);
      if (codigoPendencia === codigo) setCodigoPendencia('');
      if (modo === 'pendencias' && lotesAbertos.length === 1) setModo('adicionar');
    } catch (error) {
      setErro(isAxiosError<{ message?: string }>(error) ? error.response?.data?.message ?? 'Não foi possível descartar a pendência.'
        : 'Não foi possível descartar a pendência.');
    } finally {
      setVersaoPendencias(atual => atual + 1);
      setDescartando(false);
    }
  }

  function selecionarArquivo(file?: File) {
    if (!file) return;
    setArquivo(null);
    setTipoEscopo(modo === 'limpar' ? 'mes_inteiro' : 'estipulantes');
    setEstipulantesSelecionados(new Set());
    setAnaliseCompleta(null);
    setStatusCadastro(null);
    setAnalise(null);
    setDistribuicaoAtual(false);
    setRebalanceamento(null);
    setClientesSelecionados(new Set());
    setDatasFimCobranca({});
    setErro('');
    if (modo === 'pendencias' && file.name !== loteSelecionado?.nomeArquivo) {
      setErro('Este não é o arquivo esperado para reimportação.');
      return;
    }
    if (!/\.(xls|xlsx)$/i.test(file.name) || !file.size || file.size > 10 * 1024 * 1024) {
      setErro('Selecione um arquivo .xls ou .xlsx de até 10 MB.');
      return;
    }
    setArquivo(file);
  }

  function alterarCobradora(id: number) {
    setParticipantes(atuais => atuais.includes(id) ? atuais.filter(item => item !== id) : [...atuais, id]);
    setDistribuicaoAtual(false);
    setAvisoPrevia('A seleção de cobradoras mudou. Calcule a prévia novamente.');
  }

  function alterarRebalanceamento(parametros: ParametrosRebalanceamento | null) {
    setRebalanceamento(parametros);
    setDistribuicaoAtual(false);
    setAvisoPrevia('A configuração do rebalanceamento mudou. Calcule a prévia novamente.');
  }

  function alternarCliente(chave: string) {
    setClientesSelecionados(atuais => {
      const proximos = new Set(atuais);
      if (proximos.has(chave)) proximos.delete(chave);
      else proximos.add(chave);
      return proximos;
    });
  }

  const aceiteFechamento = mesFechamentoAceito(analise?.mesAFechar, analise?.revisao, revisaoFechamentoAceita);
  const { limpezaAceita, bloqueada: exigeAceite } = confirmacaoImportacao(modo, analise, revisaoLimpezaAceita, aceiteFechamento);
  const alertaLimpeza = modo === 'limpar' && analise?.alertaLimpeza
    ? textosLimpeza(periodoExibido, analise.alertaLimpeza, tipoEscopo === 'estipulantes') : null;

  async function executar(destino: 'analisar' | 'distribuicao' | 'fimCobranca' | 'confirmar' | 'importar', preservarSelecao = false) {
    if (!arquivo || !periodoValido || processando) return;
    if (destino !== 'analisar' && !selecaoPodeAvancar) return;
    if ((etapa === 'distribuicao' || destino === 'importar') && !rebalanceamentoValido) return;
    const comEscopoFinal = destino === 'confirmar' || destino === 'importar';
    if (comEscopoFinal && (!analise || !datasPreenchidas || !escopoValido)) return;
    if (destino === 'importar' && exigeAceite) return;
    const escopoSubstituicao: EscopoSubstituicao | undefined = temEscopo && comEscopoFinal
      ? tipoEscopo === 'mes_inteiro'
        ? { tipo: 'mes_inteiro' }
        : { tipo: 'estipulantes', estipulantes: estipulantesNoEscopo.map(({ chave }) => chave) }
      : undefined;
    setProcessando(true);
    setProgresso(0);
    setErro('');
    const dados = { arquivo, mesCobranca, anoCobranca, modo, participantes, escopoSubstituicao, onProgress: setProgresso,
      clientesSelecionados: destino === 'analisar' ? undefined : [...clientesSelecionados],
      codigoPendencia: modo === 'pendencias' ? codigoPendencia : undefined,
      rebalanceamento: destino !== 'analisar' && rebalanceamentoValido ? rebalanceamento ?? undefined : undefined };
    try {
      if (destino === 'importar') {
        setResultado(await importarNegocios({ ...dados, revisao: analise?.revisao,
          mesFechamentoAceito: aceiteFechamento, revisaoLimpezaAceita: limpezaAceita, datasFimCobranca }));
        setHistoricoRefreshKey(chave => chave + 1);
        setVersaoPendencias(atual => atual + 1);
      } else {
        const nova = await analisarPlanilhaNegocios(dados);
        if (destino === 'analisar') {
          setAnaliseCompleta(nova);
          const novosAptos = nova.logs.flatMap(log => log.status !== 'nao_importado' && log.clienteChave ? [log.clienteChave] : []);
          const reanaliseCadastro = preservarSelecao || statusCadastro === 'pendente';
          setClientesSelecionados(new Set(reanaliseCadastro
            ? novosAptos.filter(chave => clientesSelecionados.has(chave) || !clientesAptos.has(chave))
            : novosAptos));
          const chavesAnteriores = new Set(estipulantes.map(({ chave }) => chave));
          setEstipulantesSelecionados(atuais => new Set(nova.estipulantes
            .filter(({ chave }) => atuais.has(chave) || !chavesAnteriores.has(chave))
            .map(({ chave }) => chave)));
          if (reanaliseCadastro) setStatusCadastro('reanalisado');
          setAnalise(null);
          setDistribuicaoAtual(false);
          setEtapa(destino);
          return;
        }
        setAnalise(nova);
        setRevisaoFechamentoAceita(undefined);
        setRevisaoLimpezaAceita(undefined);
        setDatasFimCobranca(atuais => Object.fromEntries(
          nova.apolices.map(({ chave }) => [chave, atuais[chave] ?? '']),
        ));
        setDistribuicaoAtual(Boolean(rebalanceamentoValido));
        if ((destino === 'fimCobranca' || destino === 'confirmar') && (nova.semDistribuicao || nova.novos + nova.existentes === 0 ||
            (modo === 'substituir' && nova.rejeitados))) {
          setErro('Revise os registros rejeitados e selecione cobradoras para os negócios sem responsável.');
          return;
        }
        if (destino === 'confirmar' && nova.apolices.some(({ chave }) => !dataFimValida(datasFimCobranca[chave]))) {
          setEtapa('fimCobranca');
          setErro('Revise as datas de fim da cobrança antes de confirmar.');
          return;
        }
        setEtapa(destino);
      }
    } catch (error) {
      const resposta = isAxiosError<{ message?: string; referencia?: string }>(error) ? error.response : undefined;
      if (isAxiosError(error) && !resposta && error.request) {
        setErro('A API do CRM não respondeu. Verifique a conexão e tente novamente.');
      } else {
        const mensagem = resposta?.data?.message ?? 'Não foi possível processar a importação.';
        const referencia = resposta?.data?.referencia;
        setErro(referencia ? `${mensagem} Referência ${referencia}.` : mensagem);
      }
      if (destino === 'importar' && resposta?.status === 409) {
        setRevisaoLimpezaAceita(undefined);
        setRevisaoFechamentoAceita(undefined);
        setEtapa('distribuicao');
      }
    } finally {
      setProcessando(false);
    }
  }

  function iniciarNova() {
    setEtapa('configuracao');
    setPeriodo('');
    setModo('adicionar');
    setCodigoPendencia('');
    setArquivo(null);
    setTipoEscopo('estipulantes');
    setEstipulantesSelecionados(new Set());
    setAnaliseCompleta(null);
    setAnalise(null);
    setClientesSelecionados(new Set());
    setDatasFimCobranca({});
    setParticipantes([]);
    setRebalanceamento(null);
    setDistribuicaoAtual(false);
    setResultado(null);
    setRevisaoFechamentoAceita(undefined);
    setRevisaoLimpezaAceita(undefined);
    setStatusCadastro(null);
    setErro('');
  }

  return <div className="mx-auto max-w-7xl space-y-5">
    <div className="flex flex-wrap items-center justify-between gap-3">
      <div><h1 className="font-display text-2xl font-bold">Importação de negócios</h1><p className="text-sm text-slate-500">Carteiras de cobrança do Sistema Vida</p></div>
      {resultado && <button type="button" className={botao} onClick={iniciarNova}>Nova importação</button>}
    </div>
    <div className="flex flex-wrap gap-2">
      {([{ id: 'importar', texto: 'Importar', Icon: UploadCloud },
        { id: 'historico', texto: 'Histórico', Icon: History }, { id: 'gerenciar', texto: 'Resumo por mês', Icon: Database }] as const).map(({ id, texto, Icon }) =>
        <button key={id} type="button" className={aba === id ? principal : botao} onClick={() => setAba(id)}><Icon className="size-4" />{texto}</button>)}
    </div>

    {aba === 'historico' && <HistoricoImportacoes refreshKey={historicoRefreshKey} />}
    {aba === 'gerenciar' && <GerenciarMesCobranca />}
    {aba === 'importar' && <>
      {erro && <div role="alert" className="flex items-center gap-2 rounded-xl bg-rose-50 p-3 text-sm text-rose-700 dark:bg-rose-950 dark:text-rose-200"><AlertCircle className="size-4 shrink-0" />{erro}</div>}
      {resultado ? <section className={painel + ' space-y-4'}>
        <h2 className="flex items-center gap-2 font-bold"><CheckCircle2 className="size-5 text-emerald-600" /> Importação concluída</h2>
        <p className="text-sm">{periodoExibido} · {resultado.inseridos} novos · {resultado.vinculados} existentes · {resultado.naoImportados} rejeitados · {formatCurrency(resultado.valorImportado)}</p>
        {resultado.pendenciaGerada && <div className="space-y-2 rounded-xl bg-amber-50 p-3 text-sm text-amber-900 dark:bg-amber-950 dark:text-amber-100">
          <p>Gerou pendência <strong>{resultado.pendenciaGerada.codigo}</strong> ({resultado.pendenciaGerada.quantidadeLinhas} linha(s)).</p>
          <BaixarPendencia lote={resultado.pendenciaGerada} />
        </div>}
        <LogImportacao logs={resultado.logs} />
      </section> : <section className={painel + ' space-y-5'}>
        <ol aria-label="Etapas da importação" className="flex flex-wrap gap-x-5 gap-y-2 border-b border-slate-100 pb-4 dark:border-slate-800">
          {etapasDoModo.map(({ id, nome }) => <li key={id} aria-current={id === etapa ? 'step' : undefined}
            className={id === etapa ? 'text-sm font-bold text-indigo-700 dark:text-indigo-300' : 'text-sm text-slate-500'}>{nome}</li>)}
        </ol>

        {etapa === 'configuracao' && <div className="space-y-4">
          <label className="flex w-fit flex-col gap-1 text-sm font-semibold">Mês de cobrança
            <input className={campo} type="month" min="2000-01" max="2100-12" value={periodo} disabled={descartando} onChange={e => {
              setPeriodo(e.target.value);
              setCodigoPendencia('');
              if (modo === 'pendencias') setModo('adicionar');
              setArquivo(null);
              setErro('');
            }} />
          </label>
          <fieldset className="space-y-2"><legend className="mb-2 text-sm font-bold">Operação</legend>
            {(Object.keys(modos) as ModoImportacao[]).filter(id => (id !== 'limpar' || user?.isAdmin) &&
              (id !== 'pendencias' || lotesAbertos.length > 0)).map(id =>
              <label key={id} className="flex cursor-pointer items-start gap-2 rounded-xl border border-slate-200 p-3 dark:border-slate-700">
                <input className="mt-1 accent-indigo-600" type="radio" name="modo" value={id} checked={modo === id}
                  disabled={descartando || (id === 'substituir' && (!consultaAtual?.lotes || lotesAbertos.length > 0))}
                  onChange={() => { setModo(id); setArquivo(null); setErro(''); }} />
                <span className="text-sm"><strong>{modos[id].nome}</strong><span className="block text-xs text-slate-500">{modos[id].descricao}</span></span>
              </label>)}
          </fieldset>
          {periodoValido && !consultaAtual && <p role="status" className="text-sm text-slate-500">Consultando pendências do mês…</p>}
          {consultaAtual && !consultaAtual.lotes && <div className="flex flex-wrap items-center gap-2 text-sm text-rose-600 dark:text-rose-400" role="alert">
            Não foi possível consultar as pendências do mês.
            <button type="button" className={botao} onClick={() => setVersaoPendencias(atual => atual + 1)}>Tentar novamente</button>
          </div>}
          {lotesAbertos.length > 0 && <p className="text-sm text-amber-700 dark:text-amber-300">
            O mês tem {lotesAbertos.length} lote(s) de pendências aberto(s). Resolva ou descarte os lotes antes de substituir a carga.
          </p>}
          {modo === 'pendencias' && lotesAbertos.length > 0 && <fieldset className="space-y-2">
            <legend className="mb-2 text-sm font-bold">Lotes abertos do mês</legend>
            {lotesAbertos.map(lote => <div key={lote.codigo} className="space-y-2 rounded-xl border border-slate-200 p-3 dark:border-slate-800">
              <label className="flex items-start gap-2 text-sm">
                <input className="mt-1 accent-indigo-600" type="radio" name="lote-pendencia" value={lote.codigo}
                  checked={codigoPendencia === lote.codigo} disabled={descartando}
                  onChange={() => { setCodigoPendencia(lote.codigo); setArquivo(null); setErro(''); }} />
                <span><strong>{lote.codigo}</strong> · {lote.quantidadeLinhas} linha(s)
                  <span className="block break-words text-xs text-slate-500">Origem: {lote.arquivoOrigem ?? '—'} · {formatarDataHora(lote.dataOperacaoOrigem)}</span>
                  <span className="block text-xs text-slate-500">Gerado em {formatarDataHora(lote.criadoEm)} · {lote.usuarioNome ?? '—'}</span>
                </span>
              </label>
              <div className="flex flex-wrap gap-2">
                <BaixarPendencia lote={lote} />
                {user?.isAdmin && <button type="button" className={botao + ' text-rose-600 dark:text-rose-400'}
                  disabled={descartando} onClick={() => void descartarLote(lote.codigo)}>Descartar pendência</button>}
              </div>
            </div>)}
          </fieldset>}
        </div>}

        {etapa === 'enviar' && <div className="space-y-4">
          {modo === 'pendencias' && loteSelecionado ? <div className="space-y-2 text-sm">
            <p>Corrija e envie o arquivo <strong className="break-all">{loteSelecionado.nomeArquivo}</strong>. Mantenha o nome original.</p>
            <BaixarPendencia lote={loteSelecionado} />
          </div> : <ol className="list-decimal space-y-1 pl-5 text-sm text-slate-600 dark:text-slate-300">
            <li>Acesse o Sistema Vida.</li><li>Abra o Relatório de Clientes que não Descontaram.</li>
            <li>Selecione os filtros e estipulantes desejados.</li><li>Gere o arquivo Excel.</li><li>Arraste o arquivo para o CRM.</li>
          </ol>}
          <input ref={fileRef} type="file" accept=".xls,.xlsx" className="hidden" onChange={e => selecionarArquivo(e.target.files?.[0])} />
          <button type="button" disabled={processando} onClick={() => fileRef.current?.click()}
            onDragOver={e => { e.preventDefault(); if (!processando) setArrastando(true); }}
            onDragLeave={() => setArrastando(false)} onDrop={e => {
              e.preventDefault();
              setArrastando(false);
              if (!processando) selecionarArquivo(e.dataTransfer.files[0]);
            }}
            className={'flex min-h-36 w-full flex-col items-center justify-center gap-2 rounded-xl border-2 border-dashed p-4 text-sm font-semibold ' +
              (arrastando ? 'border-indigo-500 bg-indigo-50 dark:bg-indigo-950' : 'border-slate-300 dark:border-slate-700')}>
            <FileSpreadsheet className="size-7 text-indigo-600" />{arquivo?.name ?? 'Arraste o Excel ou selecione um arquivo'}
            <span className="text-xs text-slate-500">.xls ou .xlsx · até 10 MB</span>
          </button>
        </div>}

        {etapa === 'analisar' && analiseCompleta && <div className="space-y-4">
          {statusCadastro && <div role="status" className="flex flex-wrap items-center gap-2 rounded-xl bg-emerald-50 p-3 text-sm text-emerald-800 dark:bg-emerald-950 dark:text-emerald-200">
            {statusCadastro === 'reanalisado' ? 'Cliente cadastrado. A análise da planilha foi atualizada.'
              : processando ? 'Cliente cadastrado. Atualizando a análise da planilha…' : 'Cliente cadastrado. Atualize a análise para conferir as linhas.'}
            {statusCadastro === 'pendente' && !processando && <button type="button" className={botao}
              onClick={() => void executar('analisar', true)}>Reanalisar planilha</button>}
          </div>}
          <div className="grid grid-cols-2 gap-3 text-sm sm:grid-cols-3 lg:grid-cols-4 xl:grid-cols-7">
            {[['Registros encontrados', analiseCompleta.totalLinhas], ['Prêmios encontrados', formatCurrency(analiseCompleta.valorEncontrado)],
              ['Valor apto selecionado', formatCurrency(totaisSelecao.valor)], ['Novos selecionados', totaisSelecao.novos],
              ['Existentes selecionados', totaisSelecao.existentes], ['Rejeitados no arquivo', analiseCompleta.rejeitados],
              ['Com alerta', analiseCompleta.logs.filter(log => log.alertas?.length).length]].map(([label, valor]) =>
              <div key={label} className="rounded-xl bg-slate-50 p-3 dark:bg-slate-950"><p className="text-xs text-slate-500">{label}</p><strong>{valor}</strong></div>)}
          </div>
          {bloqueiaSelecaoParcial && <p role="alert" className="text-sm text-amber-700 dark:text-amber-300">{mensagemSelecaoParcial}</p>}
          {bloqueiaRejeitados && <p className="text-sm text-amber-700 dark:text-amber-300">Corrija as linhas rejeitadas antes de substituir a carga do mês.</p>}
          {!bloqueiaRejeitados && analiseCompleta.rejeitados > 0 && clientesAptos.size > 0 && <p className="text-sm text-amber-700 dark:text-amber-300">
            Ao confirmar, todas as {analiseCompleta.rejeitados} linhas rejeitadas do arquivo serão reunidas em uma planilha de pendências.
          </p>}
          <LogImportacao logs={analiseCompleta.logs} onCadastrarCliente={setClienteParaCadastro} selecao={{
            chaves: clientesSelecionados,
            totalClientes: clientesAptos.size,
            totalRegistros: registrosAptos.length,
            registrosSelecionados: totaisSelecao.novos + totaisSelecao.existentes,
            desabilitada: processando,
            alternar: alternarCliente,
            selecionarTodos: marcar => setClientesSelecionados(marcar ? clientesAptos : new Set()),
          }} />
        </div>}

        {etapa === 'distribuicao' && analise && <div className="space-y-4">
          <p className="text-sm">{clientesSelecionados.size} cliente(s) · {analise.novos + analise.existentes} registro(s) · {formatCurrency(analise.valorTotal)}</p>
          <fieldset className="space-y-2"><legend className="mb-2 text-sm font-bold">Cobradoras participantes</legend>
            <p className="text-xs text-slate-500">A responsável existente tem prioridade, seguida da responsável informada na planilha. Os demais segurados são distribuídos em grupo pelo valor das parcelas.</p>
            <div className="grid max-h-52 gap-2 overflow-auto sm:grid-cols-2 lg:grid-cols-3">
              {analise.cobradoras.map(c => <label key={c.id} className="flex items-center gap-2 text-sm">
                <input type="checkbox" checked={participantes.includes(c.id)} disabled={processando} onChange={() => alterarCobradora(c.id)} />{c.nome}
              </label>)}
            </div>
          </fieldset>
          {user?.isAdmin && rebalanceamento && <PainelRebalanceamento parametros={rebalanceamento}
            processando={processando} onChange={alterarRebalanceamento} />}
          <button type="button" className={botao} disabled={processando || !rebalanceamentoValido} onClick={() => void executar('distribuicao')}>Calcular prévia</button>
          {distribuicaoAtual ? <>
            {marcadasSemCarga.length > 0 && <div className="space-y-2 rounded-xl bg-amber-50 p-3 text-sm text-amber-900 dark:bg-amber-950 dark:text-amber-100">
              <p>{marcadasSemCarga.map(d => d.nome).join(', ')} {marcadasSemCarga.length === 1 ? 'está marcada e não receberá nenhum cliente' : 'estão marcadas e não receberão nenhum cliente'} porque os registros já têm responsável.{' '}
                {user?.isAdmin ? 'Use Rebalancear para transferir clientes.' : 'Um administrador pode rebalancear a carga.'}</p>
              {user?.isAdmin && !rebalanceamento && <button type="button" className={botao} disabled={processando}
                onClick={() => alterarRebalanceamento({ modo: 'equilibrar' })}>Rebalancear</button>}
            </div>}
            <ResumoDistribuicao distribuicao={analise.distribuicao} />
            {analise.rebalanceamento && <ResumoRebalanceamento resumo={analise.rebalanceamento} />}
            {analise.semDistribuicao > 0 && <p className="text-sm text-amber-700 dark:text-amber-300">{analise.semDistribuicao} negócio(s) aguardando distribuição.</p>}
          </> : <p role="status" className="text-sm text-slate-500">{avisoPrevia}</p>}
        </div>}

        {etapa === 'fimCobranca' && analise && <div className="space-y-3">
          <p className="text-sm text-slate-600 dark:text-slate-300">Informe uma data fim da cobrança para cada apólice da carga.</p>
          {analise.apolices.map((apolice, indice) => {
            const id = `data-fim-cobranca-${indice}`;
            const descricao = `${id}-descricao`;
            return <div key={apolice.chave} className="flex flex-wrap items-start justify-between gap-3 rounded-xl border border-slate-200 p-3 dark:border-slate-800">
              <div id={descricao} className="min-w-0 space-y-1 text-sm">
                <p className="font-semibold">{apolice.rotulo} · {apolice.quantidadeNegocios} negócio(s)</p>
                <ul className="break-words text-xs text-slate-500 dark:text-slate-400">
                  {apolice.origens.map(origem => <li key={origem}>{origem}</li>)}
                </ul>
                {apolice.datasFimAtuais.length > 0 && <p className="text-xs text-amber-700 dark:text-amber-300">
                  {apolice.datasFimAtuais.length > 1 ? 'Datas atuais' : 'Data atual'} · {apolice.datasFimAtuais.map(formatarData).join(', ')}.
                  {apolice.datasFimAtuais.length > 1
                    ? ' Essas datas serão substituídas pela data informada nos negócios desta apólice no arquivo.'
                    : ' A data informada será aplicada aos negócios desta apólice no arquivo.'}
                </p>}
              </div>
              <label htmlFor={id} className="flex flex-col gap-1 text-xs font-semibold">
                Data fim da cobrança
                <input id={id} aria-describedby={descricao} className={campo} type="date" required min="2000-01-01" max="2100-12-31"
                  value={datasFimCobranca[apolice.chave] ?? ''}
                  onChange={event => {
                    const data = event.target.value;
                    setDatasFimCobranca(atuais => ({ ...atuais, [apolice.chave]: data }));
                  }} />
              </label>
            </div>;
          })}
        </div>}

        {etapa === 'escopoSubstituicao' && <fieldset className="space-y-3" disabled={processando}>
          <legend className="mb-3 font-semibold">{modo === 'limpar' ? 'Escopo da limpeza' : 'Escopo da substituição'}</legend>
          <label className="flex items-center gap-2 rounded-xl border border-slate-200 p-3 text-sm font-medium dark:border-slate-700">
            <input type="radio" name="escopo-substituicao" className="accent-indigo-600"
              checked={tipoEscopo === 'estipulantes'} onChange={() => setTipoEscopo('estipulantes')} />
            {modo === 'limpar' ? 'Limpar' : 'Substituir'} apenas os estipulantes selecionados
          </label>
          {tipoEscopo === 'estipulantes' && <div className="space-y-2 px-3">
            <p className="text-sm text-slate-600 dark:text-slate-300">
              {modo === 'limpar'
                ? 'Todas as linhas aptas da planilha serão importadas. A limpeza excluirá da cobrança todos os negócios dos estipulantes selecionados, inclusive os que estão na planilha.'
                : 'As linhas aptas da planilha serão importadas normalmente. A seleção abaixo define quais estipulantes podem ter vínculos encerrados para parcelas que ficaram fora do arquivo.'}
            </p>
            <ul className="max-h-64 space-y-1 overflow-auto">
              {estipulantes.map(({ chave, nome, quantidadeLinhas }) => <li key={chave}>
                <label className="flex items-start gap-2 rounded-lg px-2 py-1.5 text-sm hover:bg-slate-50 dark:hover:bg-slate-800">
                  <input className="mt-1 accent-indigo-600" type="checkbox" checked={estipulantesSelecionados.has(chave)}
                    onChange={event => {
                      const marcado = event.target.checked;
                      setEstipulantesSelecionados(atuais => {
                        const proximos = new Set(atuais);
                        if (marcado) proximos.add(chave);
                        else proximos.delete(chave);
                        return proximos;
                      });
                    }} />
                  <span className="min-w-0 flex-1 break-words">{nome}</span>
                  <span className="shrink-0 text-slate-500 dark:text-slate-400">{quantidadeLinhas} {quantidadeLinhas === 1 ? 'linha' : 'linhas'}</span>
                </label>
              </li>)}
            </ul>
            {!escopoValido && <p className="text-sm text-amber-700 dark:text-amber-300">Selecione pelo menos um estipulante para continuar.</p>}
          </div>}
          <label className="flex items-center gap-2 rounded-xl border border-slate-200 p-3 text-sm font-medium dark:border-slate-700">
            <input type="radio" name="escopo-substituicao" className="accent-indigo-600"
              checked={tipoEscopo === 'mes_inteiro'} onChange={() => setTipoEscopo('mes_inteiro')} />
            {modo === 'limpar' ? 'Limpar' : 'Substituir'} o mês inteiro (todos os estipulantes)
          </label>
          {tipoEscopo === 'mes_inteiro' && <p className="rounded-xl bg-amber-50 p-3 text-sm text-amber-800 dark:bg-amber-950 dark:text-amber-200">{avisoMesInteiro}</p>}
        </fieldset>}

        {etapa === 'confirmar' && analise && <div className="space-y-4">
          {alertaLimpeza && <div className="space-y-4 rounded-xl border-2 border-red-600 bg-red-50 p-5 text-red-900 dark:bg-red-950 dark:text-red-100">
            <div role="alert" id="aviso-limpeza" className="space-y-3">
              <p className="flex items-start gap-3 text-xl font-extrabold leading-snug text-red-800 dark:text-red-200 sm:text-2xl">
                <AlertCircle className="mt-0.5 size-7 shrink-0" aria-hidden="true" />
                {alertaLimpeza.titulo}
              </p>
              {tipoEscopo === 'estipulantes' && <p className="break-words font-semibold">{estipulantesNoEscopo.map(item => item.nome).join(', ')}</p>}
              <p className="font-semibold">{alertaLimpeza.aviso}</p>
              <p>{alertaLimpeza.orientacao} Em Substituir, confira os estipulantes escolhidos. As parcelas ausentes da planilha também serão excluídas da cobrança nesse escopo.</p>
            </div>
            <label className="flex cursor-pointer items-start gap-3 border-t border-red-300 pt-4 font-bold dark:border-red-800">
              <input type="checkbox" className="mt-0.5 size-5 shrink-0 accent-red-700" aria-describedby="aviso-limpeza"
                checked={Boolean(limpezaAceita)} disabled={processando}
                onChange={event => setRevisaoLimpezaAceita(event.target.checked ? analise.revisao : undefined)} />
              {alertaLimpeza.checkbox}
            </label>
          </div>}
          {modo === 'limpar' && !alertaLimpeza && <p role="alert">A prévia da limpeza está indisponível. Calcule a prévia novamente.</p>}
          {analise.mesAFechar && <div className="space-y-3 rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-900 dark:border-amber-900 dark:bg-amber-950 dark:text-amber-200">
            <p id="aviso-fechamento-cobranca">{avisoFechamentoCobranca(periodo, analise.mesAFechar)}</p>
            <label className="flex w-fit items-center gap-2 font-semibold">
              <input type="checkbox" aria-describedby="aviso-fechamento-cobranca" checked={Boolean(aceiteFechamento)}
                disabled={processando}
                onChange={event => setRevisaoFechamentoAceita(event.target.checked ? analise.revisao : undefined)} />
              Entendi
            </label>
          </div>}
          <dl className="grid grid-cols-2 gap-3 rounded-xl bg-slate-50 p-4 text-sm dark:bg-slate-950">
          {[['Mês de cobrança', periodoExibido], ['Operação', modos[modo].nome], ['Arquivo', arquivo?.name],
            ...(modo === 'pendencias' ? [['Lote de pendências', codigoPendencia]] : []),
            ['Clientes selecionados', clientesSelecionados.size], ['Registros selecionados', analise.novos + analise.existentes],
            ['Valor da carga', formatCurrency(analise.valorTotal)], ['Novos', analise.novos], ['Existentes', analise.existentes],
            ['Rejeitados no arquivo', analise.rejeitados], ['Vínculos anteriores a encerrar', analise.vinculosEncerrados]].map(([label, valor]) =>
            <div key={label}><dt className="text-slate-500">{label}</dt><dd className="font-semibold">{valor}</dd></div>)}
        </dl>
          {modo === 'substituir' && <div className={tipoEscopo === 'mes_inteiro'
            ? 'rounded-xl bg-amber-50 p-4 text-sm text-amber-800 dark:bg-amber-950 dark:text-amber-200'
            : 'rounded-xl bg-indigo-50 p-4 text-sm text-indigo-900 dark:bg-indigo-950 dark:text-indigo-200'}>
            <p className="font-semibold">{tipoEscopo === 'mes_inteiro'
              ? 'Substituir o mês inteiro'
              : `Substituir apenas ${estipulantesNoEscopo.length} ${estipulantesNoEscopo.length === 1 ? 'estipulante selecionado' : 'estipulantes selecionados'}`}</p>
            <p className="mt-1 break-words">{tipoEscopo === 'mes_inteiro' ? avisoMesInteiro : estipulantesNoEscopo.map(({ nome }) => nome).join(', ')}</p>
          </div>}
          {modo === 'limpar' && <p className="text-sm text-amber-700 dark:text-amber-300">Os lotes de pendências abertos do mês serão cancelados.</p>}
          <ResumoDistribuicao distribuicao={analise.distribuicao} />
          {analise.rebalanceamento && <ResumoRebalanceamento resumo={analise.rebalanceamento} />}
          <div className="rounded-xl bg-slate-50 p-4 text-sm dark:bg-slate-950">
            <h2 className="mb-2 font-semibold">Fim da cobrança por apólice</h2>
            <dl className="max-h-56 space-y-1 overflow-auto">
              {analise.apolices.map(({ chave, rotulo }) => <div key={chave} className="flex flex-wrap justify-between gap-x-4">
                <dt>{rotulo}</dt><dd className="font-medium">{formatarData(datasFimCobranca[chave])}</dd>
              </div>)}
            </dl>
          </div>
        </div>}

        <div className="flex flex-wrap items-center justify-between gap-3 border-t border-slate-100 pt-4 dark:border-slate-800">
          {etapaAnterior ? <button type="button" className={botao} disabled={processando} onClick={() => { setEtapa(etapaAnterior); setErro(''); }}><ArrowLeft className="size-4" />Voltar</button> : <span />}
          {processando && <span role="status" className="flex items-center gap-2 text-sm text-slate-500"><Loader2 className="size-4 animate-spin" />{progresso < 100 ? 'Enviando Excel…' : 'Processando…'}</span>}
          <button type="button" className={principal} disabled={processando || (etapa === 'configuracao' && !configuracaoPodeAvancar) ||
            (etapa === 'distribuicao' && (!rebalanceamentoValido || !distribuicaoAtual)) ||
            (etapa === 'enviar' && !arquivo) || (etapa === 'analisar' && (!selecaoPodeAvancar || statusCadastro === 'pendente')) ||
            ((etapa === 'fimCobranca' || etapa === 'escopoSubstituicao' || etapa === 'confirmar') && (!datasPreenchidas || !selecaoPodeAvancar)) ||
            ((etapa === 'escopoSubstituicao' || etapa === 'confirmar') && !escopoValido) || (etapa === 'confirmar' && exigeAceite)}
            onClick={() => {
              setErro('');
              switch (etapa) {
                case 'configuracao': setEtapa('enviar'); break;
                case 'enviar': void executar('analisar'); break;
                case 'analisar': void executar('distribuicao'); break;
                case 'distribuicao': void executar('fimCobranca'); break;
                case 'fimCobranca': setEtapa(temEscopo ? 'escopoSubstituicao' : 'confirmar'); break;
                case 'escopoSubstituicao': void executar('confirmar'); break;
                case 'confirmar': void executar('importar'); break;
              }
            }}>
            {etapa === 'enviar' ? 'Analisar planilha' : etapa === 'confirmar' ? 'Confirmar importação' : 'Continuar'}<ArrowRight className="size-4" />
          </button>
        </div>
      </section>}
    </>}
    {clienteParaCadastro && <NovoClienteModal documentoInicial={clienteParaCadastro.documento} nomeInicial={clienteParaCadastro.nome}
      onClose={() => setClienteParaCadastro(null)} onCreated={() => {
        setStatusCadastro('pendente');
        void executar('analisar', true);
      }} />}
  </div>;
}
