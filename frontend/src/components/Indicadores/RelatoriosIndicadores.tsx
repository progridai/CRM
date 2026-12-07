import { Fragment, useState, type ReactNode } from 'react';
import { ChevronDown, ChevronRight } from 'lucide-react';
import type {
  ContatosIndicadores, DiaIndicadores, GrupoIndicadores, RelatorioIndicadores, TotaisIndicadores,
} from '../../services/indicadoresService';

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
const celula = 'px-4 py-3 align-middle whitespace-nowrap';
const total = 'border-t border-slate-200 bg-slate-50 font-semibold dark:border-slate-700 dark:bg-slate-800/60';

function Tabela({ colunas, children, rodape, titulo }: {
  colunas: string[];
  children: ReactNode;
  rodape?: ReactNode;
  titulo: string;
}) {
  return (
    <div className={`${painel} overflow-x-auto`} tabIndex={0} role="region" aria-label={titulo}>
      <table className="min-w-full text-left text-sm tabular-nums">
        <thead className="bg-slate-50 text-xs font-semibold text-slate-600 dark:bg-slate-800/70 dark:text-slate-300">
          <tr>{colunas.map(coluna => <th scope="col" className={celula} key={coluna}>{coluna}</th>)}</tr>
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

function valoresGrupo(t: TotaisIndicadores, participacao: number | null): ReactNode[] {
  return [moeda(t.carteira), moeda(t.recuperado), moeda(t.pendente), moeda(t.encerradoSemPagamento),
    percentual(t.percentualRecuperacao), percentual(participacao), quantidade(t.negocios), quantidade(t.quitados),
    <Prazo totais={t} />, moeda(t.meta)];
}

export function TabelaEstipulantes({ relatorio }: { relatorio: RelatorioIndicadores }) {
  const [abertos, setAbertos] = useState<Set<string>>(new Set());
  const colunas = ['Estipulante / Apólice', 'Carteira', 'Valor quitado', 'Saldo em aberto', 'Encerrado sem pagamento',
    '% recuperação', '% da carteira', 'Negócios', 'Quitados', 'Prazo', 'Meta'];
  return (
    <Tabela colunas={colunas} titulo="Resultado por estipulante e apólice" rodape={
      <tr><th scope="row" className={celula}>Total</th>
        <Celulas valores={valoresGrupo(relatorio.totais, relatorio.totais.carteira > 0 ? 100 : null)} />
      </tr>
    }>
      {relatorio.grupos.length === 0 && <Vazio colunas={colunas.length} />}
      {relatorio.grupos.map(grupo => {
        const aberto = abertos.has(grupo.chave);
        return (
          <Fragment key={grupo.chave}>
            <tr className={linha}>
              <th scope="row" className={celula}>
                <button type="button" aria-expanded={aberto} className="flex items-center gap-2 font-semibold hover:text-indigo-600 dark:hover:text-indigo-300"
                  onClick={() => setAbertos(atuais => {
                    const proximos = new Set(atuais);
                    if (proximos.has(grupo.chave)) proximos.delete(grupo.chave);
                    else proximos.add(grupo.chave);
                    return proximos;
                  })}>
                  {aberto ? <ChevronDown size={16} /> : <ChevronRight size={16} />}
                  {grupo.nome}
                </button>
              </th>
              <Celulas valores={valoresGrupo(grupo.totais, grupo.participacao)} />
            </tr>
            {aberto && grupo.apolices.map(apolice => (
              <tr className={`${linha} bg-slate-50/60 dark:bg-slate-800/35`} key={apolice.chave}>
                <th scope="row" className={`${celula} pl-10 font-normal`}>{apolice.nome}</th>
                <Celulas valores={valoresGrupo(apolice.totais, apolice.participacao)} />
              </tr>
            ))}
          </Fragment>
        );
      })}
    </Tabela>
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

export function VisaoGeral({ relatorio: r }: { relatorio: RelatorioIndicadores }) {
  const t = r.totais;
  const cards = [
    ['Carteira importada ou criada', moeda(t.carteira)],
    ['Valor de negócios quitados', moeda(t.recuperado)],
    ['Saldo em aberto', moeda(t.pendente)],
    ['Encerrado sem pagamento', moeda(t.encerradoSemPagamento)],
    ['Taxa de recuperação', percentual(t.percentualRecuperacao)],
    [`Atingimento da meta de ${percentual(r.metaPercentual)}`, percentual(t.atingimentoMeta)],
    ['Ticket médio por quitação', moeda(t.ticketMedio)],
    ['Negócios na carteira', quantidade(t.negocios)],
    ['Negócios quitados', quantidade(t.quitados)],
    ['Tentativas de contato', quantidade(r.contatos.total)],
    ['Negócios com etiqueta Boleto enviado', quantidade(t.boletos)],
    ['Estipulantes com tentativas', quantidade(r.estipulantesAtendidos)],
    ['Cobradores com tentativas', quantidade(r.cobradores)],
  ];
  return (
    <>
      <dl className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        {cards.map(([nome, valor], indice) => (
          <div className={`${painel} border-l-4 p-4 ${indice === 3 ? 'border-l-amber-500 dark:border-l-amber-400' : indice === 1 ? 'border-l-emerald-500 dark:border-l-emerald-400' : 'border-l-indigo-400 dark:border-l-indigo-500'}`} key={nome}>
            <dt className="text-xs font-medium text-slate-600 dark:text-slate-300">{nome}</dt>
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
  const colunas = ['ID público', 'Etapa atual', 'Responsável', 'Estipulante', 'Apólice / grupo', 'Competência',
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
          <th scope="row" className={`${celula} font-mono text-xs font-normal`}>{n.publicId}</th>
          <Celulas valores={[n.etapa, n.cobrador, n.estipulante, n.apolice, competenciaBr(n.competencia),
            moeda(n.valor), n.etiqueta ?? 'Sem etiqueta', dataBr(n.liberadoEm)]} />
        </tr>
      ))}
    </Tabela>
  );
}
