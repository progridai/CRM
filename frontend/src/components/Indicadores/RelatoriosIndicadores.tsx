import { Fragment, useEffect, useId, useRef, useState, type FormEvent, type ReactNode } from 'react';
import { ChevronDown, ChevronRight, CircleHelp } from 'lucide-react';
import type {
  ContatosIndicadores, DiaIndicadores, GrupoIndicadores, RelatorioIndicadores, TotaisIndicadores,
} from '../../services/indicadoresService';

import { removerMetaEstipulante, salvarMetaEstipulante } from '../../services/indicadoresService';
import { formatarPeriodo } from '../Negocios/negociosIndicators';

const real = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });
const decimal = new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 2 });
const inteiro = new Intl.NumberFormat('pt-BR');
export const moeda = (valor: number | null) => valor === null ? '—' : real.format(valor);
export const percentual = (valor: number | null) => valor === null ? '—' : `${decimal.format(valor)}%`;
const quantidade = (valor: number) => inteiro.format(valor);
export const dataBr = (data: string) => data.split('-').reverse().join('/');
export function competenciaBr(valor: number) {
  return `${String(valor % 100).padStart(2, '0')}/${Math.floor(valor / 100)}`;
}

const painel = 'rounded-2xl border border-slate-200 bg-white dark:border-slate-800 dark:bg-slate-900';
const linha = 'border-b border-slate-100 last:border-0 dark:border-slate-800';
const celula = 'px-3 py-3 align-middle whitespace-nowrap';
const total = 'border-t border-slate-200 bg-slate-50 font-semibold dark:border-slate-700 dark:bg-slate-800/60';

function Tabela({ colunas, children, rodape, titulo, compacta = false }: {
  colunas: string[];
  children: ReactNode;
  rodape?: ReactNode;
  titulo: string;
  compacta?: boolean;
}) {
  const classeCelula = compacta ? 'px-2 py-3 align-middle' : celula;
  return (
    <div className={`${painel} overflow-x-auto`} tabIndex={0} role="region" aria-label={titulo}>
      <table className="min-w-full text-left text-sm tabular-nums">
        <thead className="bg-slate-50 text-xs font-semibold text-slate-600 dark:bg-slate-800/70 dark:text-slate-300">
          <tr>{colunas.map(coluna => <th scope="col" className={`${classeCelula} ${compacta ? 'whitespace-normal' : 'whitespace-nowrap'}`} key={coluna}>{coluna}</th>)}</tr>
        </thead>
        <tbody>{children}</tbody>
        {rodape && <tfoot className={total}>{rodape}</tfoot>}
      </table>
    </div>
  );
}

function Celulas({ valores }: { valores: ReactNode[] }) {
  return <>{valores.map((valor, indice) => <td key={indice} className={celula}>{valor}</td>)}</>;
}

function Vazio({ colunas }: { colunas: number }) {
  return <tr><td colSpan={colunas} className="p-8 text-center text-slate-500 dark:text-slate-400">Nenhum resultado para estes filtros.</td></tr>;
}

function Prazo({ totais }: { totais: TotaisIndicadores }) {
  const { prazoInicial, prazoFinal, semPrazo } = totais;
  if (!prazoInicial) return totais.negocios ? 'Sem prazo' : '—';
  return (
    <>
      {prazoInicial === prazoFinal ? dataBr(prazoInicial) : `${dataBr(prazoInicial)} a ${dataBr(prazoFinal!)}`}
      {semPrazo > 0 && <span className="block text-xs text-slate-500 dark:text-slate-400">{quantidade(semPrazo)} sem prazo</span>}
    </>
  );
}

function valoresCarteira(t: TotaisIndicadores) {
  return [moeda(t.carteira), moeda(t.recuperado), percentual(t.percentualRecuperacao)];
}

function valoresComplementares(t: TotaisIndicadores, participacao: number | null): ReactNode[] {
  return [moeda(t.pendente), moeda(t.encerradoSemPagamento), percentual(participacao),
    quantidade(t.negocios), quantidade(t.quitados), <Prazo totais={t} />];
}

function diasDaMeta(dias: number | null) {
  if (dias === null) return '—';
  if (dias === 0) return 'Vence hoje';
  const duracao = `${quantidade(Math.abs(dias))} ${Math.abs(dias) === 1 ? 'dia' : 'dias'}`;
  return dias < 0 ? `Venceu há ${duracao}` : duracao;
}

function EditorMeta({ grupo, mes, fechar, atualizar }: {
  grupo: GrupoIndicadores;
  mes: string;
  fechar: () => void;
  atualizar: () => void;
}) {
  const [valor, setValor] = useState(grupo.metaEspecifica?.valor?.toString() ?? '');
  const [taxa, setTaxa] = useState(grupo.metaEspecifica?.percentual?.toString() ?? '');
  const [prazo, setPrazo] = useState(grupo.metaEspecifica?.prazo ?? '');
  const [erro, setErro] = useState('');
  const [pendente, setPendente] = useState(false);
  const primeiroCampo = useRef<HTMLInputElement>(null);
  useEffect(() => primeiroCampo.current?.focus(), []);

  const campo = 'block w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950';
  const botao = 'rounded-lg border border-slate-300 px-3 py-2 text-sm font-semibold disabled:opacity-50 dark:border-slate-700';

  async function alterar(remover: boolean) {
    setErro('');
    if (!remover && !valor && !taxa) {
      setErro('Informe a meta em reais ou em porcentagem.');
      return;
    }
    setPendente(true);
    try {
      if (remover) await removerMetaEstipulante(grupo.chave, mes);
      else await salvarMetaEstipulante(grupo.chave, mes, {
        valor: valor ? Number(valor) : null, percentual: taxa ? Number(taxa) : null, prazo: prazo || null,
      });
      fechar();
      atualizar();
    } catch {
      setErro(remover ? 'Não foi possível remover a meta.' : 'Não foi possível salvar a meta. Confira os campos e tente de novo.');
    } finally {
      setPendente(false);
    }
  }

  function enviar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    void alterar(false);
  }

  return (
    <form onSubmit={enviar} className="space-y-3 text-sm">
      <div className="font-semibold">Meta de {grupo.nome} · {formatarPeriodo(mes)}</div>
      <p className="text-slate-600 dark:text-slate-300">Informe um valor ou percentual. Se preencher os dois, vale o valor em reais. O prazo é opcional.</p>
      <fieldset disabled={pendente} className="grid max-w-2xl gap-3 sm:grid-cols-3">
        <label>Meta em reais
          <input ref={primeiroCampo} className={campo} type="number" min="0.01" max="99999999999999.99" step="0.01"
            value={valor} onChange={e => setValor(e.target.value)} />
        </label>
        <label>Meta em porcentagem
          <input className={campo} type="number" min="0.01" max="100" step="0.01"
            value={taxa} onChange={e => setTaxa(e.target.value)} />
        </label>
        <label>Prazo da meta
          <input className={campo} type="date" value={prazo} onChange={e => setPrazo(e.target.value)} />
        </label>
      </fieldset>
      {erro && <p role="alert" className="text-rose-700 dark:text-rose-300">{erro}</p>}
      <div className="flex flex-wrap gap-2">
        <button className="rounded-lg bg-indigo-600 px-3 py-2 text-sm font-semibold text-white disabled:opacity-50"
          type="submit" disabled={pendente}>{pendente ? 'Processando…' : 'Salvar meta'}</button>
        {grupo.metaEspecifica && <button className={botao} type="button" disabled={pendente}
          onClick={() => void alterar(true)}>Remover meta</button>}
        <button className={botao} type="button" disabled={pendente} onClick={fechar}>Fechar</button>
      </div>
    </form>
  );
}

export function TabelaEstipulantes({ relatorio, mes, isAdmin, atualizar }: {
  relatorio: RelatorioIndicadores;
  mes: string;
  isAdmin: boolean;
  atualizar: () => void;
}) {
  const [abertos, setAbertos] = useState<Set<string>>(new Set());
  const [editando, setEditando] = useState<string | null>(null);
  const podeEditar = isAdmin && mes !== 'Todos';
  const colunas = ['Estipulante / Apólice', ...(podeEditar ? ['Ações'] : []),
    'Enviado para cobrança', 'Valor quitado', '% recuperação', 'Meta (R$)', '% da meta', 'Prazo da meta',
    'Dias até o prazo', 'Saldo em aberto', 'Encerrado sem pagamento', '% da carteira', 'Negócios',
    'Quitados', 'Prazo de cobrança'];
  const totais = relatorio.totais;

  const grupoEditando = podeEditar ? relatorio.grupos.find(grupo => grupo.chave === editando) : undefined;
  return (
    <>
      {isAdmin && !podeEditar && <p className="text-sm text-slate-600 dark:text-slate-300">
        Escolha um Mês de Cobrança para configurar as metas por empresa.
      </p>}
      {grupoEditando && <div className={`${painel} p-4`}>
        <EditorMeta key={`${mes}:${grupoEditando.chave}`} grupo={grupoEditando} mes={mes}
          fechar={() => setEditando(null)} atualizar={atualizar} />
      </div>}
      <Tabela compacta colunas={colunas} titulo="Resultado por estipulante e apólice" rodape={
        <tr><th scope="row" className={celula}>Total</th>
          <Celulas valores={[...(podeEditar ? [null] : []), ...valoresCarteira(totais), moeda(totais.meta),
            percentual(totais.atingimentoMeta), '—', '—', ...valoresComplementares(totais, totais.carteira > 0 ? 100 : null)]} />
        </tr>
      }>
        {relatorio.grupos.length === 0 && <Vazio colunas={colunas.length} />}
        {relatorio.grupos.map(grupo => {
          const apolices = grupo.apolices.filter(a => grupo.apolices.length > 1 || a.chave !== grupo.chave);
          const aberto = abertos.has(grupo.chave);
          return (
            <Fragment key={grupo.chave}>
              <tr className={linha}>
                <th scope="row" className="min-w-32 max-w-56 px-3 py-3 align-middle">
                  {apolices.length ? <button type="button" aria-expanded={aberto} className="flex items-center gap-2 text-left font-semibold hover:text-indigo-600 dark:hover:text-indigo-300"
                    onClick={() => setAbertos(atuais => {
                      const proximos = new Set(atuais);
                      if (proximos.has(grupo.chave)) proximos.delete(grupo.chave);
                      else proximos.add(grupo.chave);
                      return proximos;
                    })}>
                    {aberto ? <ChevronDown size={16} className="shrink-0" /> : <ChevronRight size={16} className="shrink-0" />}
                    {grupo.nome}
                  </button> : grupo.nome}
                </th>
                <Celulas valores={[
                  ...(podeEditar ? [grupo.chave !== 'SEM VÍNCULO' && <button type="button"
                    aria-label={`Editar meta de ${grupo.nome}`} className="font-semibold text-indigo-700 disabled:opacity-50 dark:text-indigo-300"
                    disabled={editando !== null} onClick={() => setEditando(grupo.chave)}>Editar meta</button>] : []),
                  ...valoresCarteira(grupo.totais),
                  <>{moeda(grupo.totais.meta)}<span className="block text-xs text-slate-600 dark:text-slate-300">
                    {grupo.metaEspecifica ? 'Meta específica' : 'Padrão global'}
                  </span></>,
                  percentual(grupo.totais.atingimentoMeta), grupo.metaEspecifica?.prazo ? dataBr(grupo.metaEspecifica.prazo) : '—',
                  diasDaMeta(grupo.diasParaMeta), ...valoresComplementares(grupo.totais, grupo.participacao),
                ]} />
              </tr>
              {aberto && apolices.map(apolice => (
                <tr className={`${linha} bg-slate-50/60 dark:bg-slate-800/35`} key={apolice.chave}>
                  <th scope="row" className={`${celula} pl-10 font-normal`}>
                    {apolice.chave === grupo.chave ? 'Sem número de apólice' : apolice.nome}
                  </th>
                  <Celulas valores={[...(podeEditar ? [null] : []), ...valoresCarteira(apolice.totais),
                    '—', '—', '—', '—', ...valoresComplementares(apolice.totais, apolice.participacao)]} />
                </tr>
              ))}
            </Fragment>
          );
        })}
      </Tabela>
    </>
  );
}

const cores = ['bg-indigo-500 dark:bg-indigo-400', 'bg-emerald-600 dark:bg-emerald-400'];

function Legenda({ carteira }: { carteira: boolean }) {
  return (
    <div className="flex flex-wrap gap-4 text-xs text-slate-600 dark:text-slate-300">
      {carteira && <span className="inline-flex items-center gap-1.5"><i className={`size-2.5 rounded-sm ${cores[0]}`} /> Carteira</span>}
      <span className="inline-flex items-center gap-1.5"><i className={`size-2.5 rounded-sm ${cores[1]}`} /> Valor quitado</span>
    </div>
  );
}

function GraficoGrupos({ grupos }: { grupos: GrupoIndicadores[] }) {
  const maximo = grupos.reduce((max, grupo) => Math.max(max, grupo.totais.carteira), 1);
  return (
    <section className={`${painel} min-w-0 p-5`}>
      <h2 className="mb-2 font-semibold">Carteira e quitações por estipulante</h2>
      <Legenda carteira />
      {grupos.length === 0 && <p className="mt-6 text-sm text-slate-500 dark:text-slate-400">Sem carteira no período.</p>}
      <ul className="mt-4 max-h-72 space-y-3 overflow-y-auto pr-2">
        {grupos.map(grupo => (
          <li key={grupo.chave} aria-label={`${grupo.nome}, carteira ${moeda(grupo.totais.carteira)}, quitado ${moeda(grupo.totais.recuperado)}`}>
            <div className="mb-1 flex flex-wrap justify-between gap-x-2 text-xs">
              <span className="font-medium">{grupo.nome}</span>
              <span className="tabular-nums text-slate-600 dark:text-slate-300">{moeda(grupo.totais.carteira)} / {moeda(grupo.totais.recuperado)}</span>
            </div>
            {[grupo.totais.carteira, grupo.totais.recuperado].map((valor, indice) => (
              <div className="mb-0.5 h-1.5 rounded bg-slate-100 dark:bg-slate-800" key={indice} aria-hidden="true">
                <div className={`h-full rounded ${cores[indice]}`} style={{ width: `${100 * valor / maximo}%` }} />
              </div>
            ))}
          </li>
        ))}
      </ul>
    </section>
  );
}

export function GraficoDias({ dias, carteira = false }: { dias: DiaIndicadores[]; carteira?: boolean }) {
  const maximo = dias.reduce((max, d) => Math.max(max, d.recuperado, carteira ? d.carteira : 0), 0);
  return (
    <section className={`${painel} min-w-0 p-5`}>
      <h2 className="mb-2 font-semibold">{carteira ? 'Carteira recebida e quitações' : 'Quitações da carteira por dia'}</h2>
      <Legenda carteira={carteira} />
      {maximo === 0 ? (
        <p className="mt-6 text-sm text-slate-500 dark:text-slate-400">Sem valores no período.</p>
      ) : (
        <div className="mt-4 overflow-x-auto" tabIndex={0} role="region" aria-label="Gráfico diário com rolagem">
          <ol className="flex min-w-full w-max gap-1 border-b border-slate-200 dark:border-slate-700">
            {dias.map(dia => {
              const descricao = `${dataBr(dia.data)} · ${carteira ? `Carteira ${moeda(dia.carteira)} · ` : ''}Quitado ${moeda(dia.recuperado)}`;
              const barras = carteira ? [[dia.carteira, cores[0]], [dia.recuperado, cores[1]]] as const : [[dia.recuperado, cores[1]]] as const;
              return (
                <li key={dia.data} title={descricao} aria-label={descricao} className="flex min-w-9 flex-1 flex-col items-center">
                  <div className="flex h-36 w-full items-end justify-center gap-0.5 px-0.5" aria-hidden="true">
                    {barras.map(([valor, cor]) => (
                      <div key={cor} className={`w-2.5 rounded-t ${cor}`} style={{ height: `${100 * valor / maximo}%` }} />
                    ))}
                  </div>
                  <span className="py-1 text-[10px] text-slate-500 dark:text-slate-400">{dataBr(dia.data).slice(0, 5)}</span>
                </li>
              );
            })}
          </ol>
        </div>
      )}
    </section>
  );
}

function AjudaIndicador({ nome, texto, recorte }: { nome: string; texto: string; recorte: string }) {
  const id = useId();
  return (
    <>
      <button type="button" popoverTarget={id} aria-label={`Como é calculado: ${nome}`}
        className="grid size-6 shrink-0 place-items-center rounded-full border border-indigo-300/70 bg-indigo-100 text-indigo-800 hover:bg-indigo-200/80 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-500 motion-safe:transition-colors dark:border-indigo-700/80 dark:bg-indigo-900/60 dark:text-indigo-100 dark:hover:bg-indigo-800/80">
        <CircleHelp aria-hidden="true" size={14} strokeWidth={2.25} />
      </button>
      <div id={id} popover="auto" role="note" aria-label={nome}
        style={{ positionArea: 'bottom span-left', positionTryFallbacks: 'flip-block, flip-inline, flip-block flip-inline' }}
        className="m-auto w-72 max-w-[calc(100vw-1.5rem)] rounded-xl border border-indigo-100 bg-white p-3 text-left text-xs font-normal leading-relaxed text-slate-700 shadow-lg supports-[position-area:bottom]:inset-auto supports-[position-area:bottom]:m-0 dark:border-indigo-800 dark:bg-slate-900 dark:text-slate-200">
        <p className="font-semibold text-slate-900 dark:text-slate-100">{nome}</p>
        <p className="mt-1">{texto}</p>
        <p className="mt-2 border-t border-slate-100 pt-2 text-slate-600 dark:border-slate-800 dark:text-slate-300">{recorte}</p>
      </div>
    </>
  );
}

export function VisaoGeral({ relatorio: r }: { relatorio: RelatorioIndicadores }) {
  const t = r.totais;
  const metasEspecificas = r.grupos.some(grupo => grupo.metaEspecifica);
  const mes = r.mesCobranca === 'Todos' ? 'Todos os meses de cobrança' : `Mês de Cobrança ${formatarPeriodo(r.mesCobranca)}`;
  const recorteAtual = `${mes} · Mais filtros · Sem negócios ocultos`;
  const recorteAteCorte = `${mes} · Mais filtros · Até ${dataBr(r.corte)} · Sem negócios ocultos`;
  const cards = [
    { nome: 'Carteira importada ou criada', valor: moeda(t.carteira),
      texto: 'Soma o valor de cada negócio importado ou criado manualmente que faz parte da carteira.', recorte: recorteAtual },
    { nome: 'Valor de negócios quitados', valor: moeda(t.recuperado), cor: 'border-l-emerald-500 dark:border-l-emerald-400',
      texto: 'Soma o valor integral dos negócios que estavam na etapa Quitado, conforme o histórico do Kanban.', recorte: recorteAteCorte },
    { nome: 'Saldo em aberto', valor: moeda(t.pendente),
      texto: 'Subtrai do valor da carteira o valor quitado e o valor encerrado sem pagamento. O saldo mínimo é zero.', recorte: recorteAteCorte },
    { nome: 'Encerrado sem pagamento', valor: moeda(t.encerradoSemPagamento), cor: 'border-l-amber-500 dark:border-l-amber-400',
      texto: 'Soma o valor dos negócios que estavam na etapa Encerrado sem pagamento, conforme o histórico do Kanban.', recorte: recorteAteCorte },
    { nome: 'Taxa de recuperação', valor: percentual(t.percentualRecuperacao),
      texto: 'Divide o valor dos negócios quitados pelo valor total da mesma carteira e multiplica por 100.', recorte: recorteAteCorte },
    { nome: metasEspecificas ? 'Atingimento das metas' : `Atingimento da meta de ${percentual(r.metaPercentual)}`,
      valor: percentual(t.atingimentoMeta), texto: metasEspecificas
        ? `Divide o valor quitado pela meta total de ${moeda(t.meta)} e multiplica por 100. O total soma as metas por empresa e aplica ${percentual(r.metaPercentual)} da carteira às empresas sem meta própria.`
        : `Divide o valor quitado pela meta de ${moeda(t.meta)} (${percentual(r.metaPercentual)} da carteira) e multiplica por 100.`,
      recorte: recorteAteCorte },
    { nome: 'Ticket médio por quitação', valor: moeda(t.ticketMedio),
      texto: 'Divide o valor total quitado pela quantidade de negócios que estavam na etapa Quitado.', recorte: recorteAteCorte },
    { nome: 'Negócios na carteira', valor: quantidade(t.negocios),
      texto: 'Conta uma vez cada negócio importado ou criado manualmente que faz parte da carteira, mesmo quando já foi quitado ou encerrado.', recorte: recorteAtual },
    { nome: 'Negócios quitados', valor: quantidade(t.quitados),
      texto: 'Conta os negócios da carteira que estavam na etapa Quitado, conforme o histórico do Kanban.', recorte: recorteAteCorte },
    { nome: 'Tentativas de contato', valor: quantidade(r.contatos.total),
      texto: 'Conta as tentativas registradas no CRM por ligação, WhatsApp ou SMS. Se um registro manual coincidir em até dois minutos com a integração, para o mesmo negócio, pessoa, canal e dia, vale o registro da integração.', recorte: recorteAteCorte },
    { nome: 'Negócios com etiqueta Boleto enviado', valor: quantidade(t.boletos),
      texto: 'Conta os negócios da carteira que têm atualmente a etiqueta Boleto enviado.', recorte: recorteAtual },
    { nome: 'Estipulantes com tentativas', valor: quantidade(r.estipulantesAtendidos),
      texto: 'Conta uma vez cada estipulante da carteira com pelo menos uma tentativa registrada. O estipulante vem do texto de origem do negócio.', recorte: recorteAteCorte },
    { nome: 'Cobradores com tentativas', valor: quantidade(r.cobradores),
      texto: 'Conta uma vez cada pessoa que registrou pelo menos uma tentativa em um negócio da carteira. A contagem usa quem fez a ação.', recorte: recorteAteCorte },
  ];
  return (
    <>
      <dl className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        {cards.map(({ nome, valor, texto, recorte, cor }) => (
          <div className={`${painel} relative border-l-4 p-4 ${cor ?? 'border-l-indigo-400 dark:border-l-indigo-500'}`} key={nome}>
            <dt className="pr-7 text-xs font-medium text-slate-600 dark:text-slate-300">
              {nome}
              <div className="absolute right-3 top-3">
                <AjudaIndicador nome={nome} texto={texto} recorte={recorte} />
              </div>
            </dt>
            <dd className="mt-1 text-xl font-semibold tabular-nums">{valor}</dd>
          </div>
        ))}
      </dl>
      <div className="grid gap-4 xl:grid-cols-2">
        <GraficoGrupos grupos={r.grupos} />
        <GraficoDias dias={r.dias} />
      </div>
    </>
  );
}

export function TabelaDiaria({ dias, totais }: { dias: DiaIndicadores[]; totais: RelatorioIndicadores['totaisDiarios'] }) {
  const colunas = ['Dia', 'Carteira recebida', 'Valor de negócios quitados', 'Tentativas de contato', 'Negócios quitados'];
  const valores = (dia: Omit<DiaIndicadores, 'data'>) => [
    moeda(dia.carteira), moeda(dia.recuperado), quantidade(dia.contatos), quantidade(dia.quitados),
  ];
  return (
    <Tabela colunas={colunas} titulo="Quitações registradas por dia" rodape={
      <tr><th scope="row" className={celula}>Total</th><Celulas valores={valores(totais)} /></tr>
    }>
      {dias.map(dia => (
        <tr key={dia.data} className={linha}>
          <th scope="row" className={`${celula} font-medium`}>{dataBr(dia.data)}</th>
          <Celulas valores={valores(dia)} />
        </tr>
      ))}
    </Tabela>
  );
}

function valoresProdutividade(t: TotaisIndicadores, c: ContatosIndicadores) {
  return [moeda(t.carteira), moeda(t.recuperado), percentual(t.percentualRecuperacao), moeda(t.ticketMedio),
    quantidade(t.negocios), quantidade(t.quitados), quantidade(c.ligacao), quantidade(c.whatsApp),
    quantidade(c.sms), quantidade(c.total)];
}

export function TabelaProdutividade({ relatorio: r }: { relatorio: RelatorioIndicadores }) {
  const colunas = ['Cobrador', 'Carteira atribuída', 'Valor quitado da carteira', '% recuperação', 'Ticket médio',
    'Negócios', 'Quitados', 'Ligações', 'WhatsApp', 'SMS', 'Tentativas do autor'];
  return (
    <Tabela colunas={colunas} titulo="Produtividade por cobrador" rodape={
      <tr><th scope="row" className={celula}>Total</th><Celulas valores={valoresProdutividade(r.totais, r.contatos)} /></tr>
    }>
      {r.produtividade.length === 0 && <Vazio colunas={colunas.length} />}
      {r.produtividade.map(p => (
        <tr key={p.cobradorId ?? 'sem-responsavel'} className={linha}>
          <th scope="row" className={`${celula} font-medium`}>{p.cobrador}</th>
          <Celulas valores={valoresProdutividade(p.totais, p.contatos)} />
        </tr>
      ))}
    </Tabela>
  );
}

export function TabelaEtiquetas({ relatorio: r }: { relatorio: RelatorioIndicadores }) {
  const colunas = ['Cliente', 'Etapa atual', 'Responsável', 'Estipulante', 'Apólice / grupo', 'Competência',
    'Valor', 'Etiqueta atual', 'Entrada no CRM'];
  return (
    <Tabela colunas={colunas} titulo="Negócios por etiqueta" rodape={
      <tr><th scope="row" colSpan={6} className={celula}>Total · {quantidade(r.totais.negocios)} negócios</th>
        <td className={celula}>{moeda(r.totais.carteira)}</td><td colSpan={2} />
      </tr>
    }>
      {r.negocios.length === 0 && <Vazio colunas={colunas.length} />}
      {r.negocios.map(n => (
        <tr key={n.publicId} className={linha}>
          <th scope="row" className="min-w-32 px-3 py-3 align-middle font-semibold">
            {n.nomeCliente}
            {n.referencia && <span className="mt-0.5 block text-xs font-normal text-slate-500 dark:text-slate-400">{n.referencia}</span>}
          </th>
          <Celulas valores={[n.etapa, n.cobrador, n.estipulante, n.apolice, competenciaBr(n.competencia),
            moeda(n.valor), n.etiqueta ?? 'Sem etiqueta', dataBr(n.liberadoEm)]} />
        </tr>
      ))}
    </Tabela>
  );
}
