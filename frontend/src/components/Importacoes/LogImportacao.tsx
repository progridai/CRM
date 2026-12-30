import { useLayoutEffect, useMemo, useRef, useState } from 'react';
import { Download } from 'lucide-react';
import type { ImportacaoNegociosLogDto } from '../../services/importacoesService';
import { calcularJanelaLog } from './janelaLogImportacao';

const rotulos = { sucesso: 'Novo', vinculado: 'Existente', nao_importado: 'Rejeitado' };
const erro = 'bg-red-50 text-red-800 dark:bg-red-950 dark:text-red-200';
const aviso = 'bg-amber-50 text-amber-800 dark:bg-amber-950 dark:text-amber-200';
const badge = 'w-fit rounded px-1.5 font-semibold';
const botao = 'inline-flex min-h-9 items-center gap-2 rounded-xl border border-slate-200 px-4 py-2 text-xs font-semibold hover:bg-slate-100 disabled:opacity-50 dark:border-slate-700 dark:hover:bg-slate-800';
const campo = 'rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950';
const alturaLinha = 56;
const alturaJanela = 392;
const margemLinhas = 4;

interface SelecaoClientes {
  chaves: ReadonlySet<string>;
  totalClientes: number;
  totalRegistros: number;
  registrosSelecionados: number;
  desabilitada: boolean;
  alternar: (chave: string) => void;
  selecionarTodos: (marcar: boolean) => void;
}

function baixarLog(logs: ImportacaoNegociosLogDto[]) {
  const celula = (valor: unknown) => {
    const texto = String(valor ?? '');
    const seguro = /^[\s]*[=+\-@]/.test(texto) ? "'" + texto : texto;
    return '"' + seguro.replaceAll('"', '""') + '"';
  };
  const linhas = [
    ['Status', 'Aba', 'Linha', 'Cliente', 'CPF', 'Referência', 'Competência', 'Valor', 'Motivo'],
    ...logs.map(log => [log.alertas?.length ? `${rotulos[log.status]} (alerta)` : rotulos[log.status],
      log.aba, log.linha, log.nome, log.cpf, log.referencia, competenciaExibida(log), log.valor, motivoExibido(log)]),
  ];
  const url = URL.createObjectURL(new Blob(['\uFEFF', linhas.map(linha => linha.map(celula).join(';')).join('\r\n')],
    { type: 'text/csv;charset=utf-8' }));
  const link = document.createElement('a');
  link.href = url;
  link.download = 'log-importacao.csv';
  link.click();
  URL.revokeObjectURL(url);
}

const normalizarNome = (nome: string) => nome.normalize('NFD').replace(/\p{M}/gu, '').toLocaleLowerCase('pt-BR');
const chaveCompetencia = (competencia: ImportacaoNegociosLogDto['competencia']) => competencia
  ? `${competencia.ano}-${String(competencia.mes).padStart(2, '0')}` : '';
const rotuloCompetencia = (chave: string) => chave.split('-').reverse().join('/');
const competenciaExibida = (log: ImportacaoNegociosLogDto) =>
  rotuloCompetencia(chaveCompetencia(log.competencia)) || log.competenciaTexto?.trim() || '—';
const motivoExibido = (log: ImportacaoNegociosLogDto) => [...(log.alertas ?? []), log.mensagem].join(' ');

export function LogImportacao({ logs, selecao, onCadastrarCliente }: {
  logs: ImportacaoNegociosLogDto[];
  selecao?: SelecaoClientes;
  onCadastrarCliente?: (cliente: { documento: string; nome: string }) => void;
}) {
  const janela = useRef<HTMLDivElement>(null);
  const tabela = useRef<HTMLTableElement>(null);
  const dialogo = useRef<HTMLDialogElement>(null);
  const [busca, setBusca] = useState('');
  const [competencia, setCompetencia] = useState('');
  const [topo, setTopo] = useState(0);
  const [medidas, setMedidas] = useState<{
    logs: ImportacaoNegociosLogDto[];
    largura: number;
    alturas: Map<number, number>;
  }>();
  const [detalhe, setDetalhe] = useState<ImportacaoNegociosLogDto | null>(null);
  const competencias = useMemo(() => [...new Set(logs.map(log => chaveCompetencia(log.competencia)).filter(Boolean))].sort().reverse(), [logs]);
  const filtrados = useMemo(() => {
    const termo = busca.trim();
    const nome = normalizarNome(termo);
    const cpf = /^[\d.\s-]+$/.test(termo) ? termo.replace(/\D/g, '').slice(-5) : '';
    return logs.filter(log =>
      (!competencia || chaveCompetencia(log.competencia) === competencia) &&
      (!termo || normalizarNome(log.nome ?? '').includes(nome) || (cpf && log.cpf?.replace(/\D/g, '').includes(cpf))));
  }, [busca, competencia, logs]);

  const posicoes = useMemo(() => {
    const alturas = medidas?.logs === logs ? medidas.alturas : undefined;
    const acumuladas = [0];
    for (const log of filtrados) {
      acumuladas.push(acumuladas[acumuladas.length - 1] + (alturas?.get(log.ordem) ?? alturaLinha));
    }
    return acumuladas;
  }, [filtrados, logs, medidas]);
  const { inicio, fim } = calcularJanelaLog(posicoes, topo, alturaJanela, margemLinhas);

  useLayoutEffect(() => {
    const elemento = tabela.current;
    if (!elemento) return;

    const linhas = Array.from(elemento.querySelectorAll<HTMLTableRowElement>('tr[data-log-ordem]'));
    const medir = () => {
      const largura = elemento.offsetWidth;
      const alturasVisiveis = linhas.map(linha => [Number(linha.dataset.logOrdem), linha.offsetHeight] as const);
      setMedidas(anteriores => {
        const cache = anteriores?.logs === logs && anteriores.largura === largura ? anteriores : undefined;
        if (cache && alturasVisiveis.every(([ordem, altura]) => (cache.alturas.get(ordem) ?? alturaLinha) === altura)) {
          return cache;
        }
        const alturas = new Map(cache?.alturas);
        for (const [ordem, altura] of alturasVisiveis) {
          if (altura === alturaLinha) alturas.delete(ordem);
          else alturas.set(ordem, altura);
        }
        return { logs, largura, alturas };
      });
    };

    medir();
    const observer = new ResizeObserver(medir);
    observer.observe(elemento);
    for (const linha of linhas) observer.observe(linha);
    return () => observer.disconnect();
  }, [filtrados, inicio, fim, logs]);
  const colunas = selecao ? 6 : 5;
  const todos = Boolean(selecao?.totalClientes && selecao.chaves.size === selecao.totalClientes);

  function voltarAoTopo() {
    if (janela.current) janela.current.scrollTop = 0;
    setTopo(0);
  }

  return <div className="space-y-3">
    <div className="flex flex-wrap items-end gap-3">
      {selecao && <>
        <label className="flex flex-col gap-1 text-xs font-semibold">Cliente
          <input className={campo} type="search" placeholder="Nome ou final do CPF" value={busca}
            onChange={event => { setBusca(event.target.value); voltarAoTopo(); }} />
        </label>
        <label className="flex flex-col gap-1 text-xs font-semibold">Competência
          <select className={campo} value={competencia}
            onChange={event => { setCompetencia(event.target.value); voltarAoTopo(); }}>
            <option value="">Todas</option>
            {competencias.map(chave => <option key={chave} value={chave}>{rotuloCompetencia(chave)}</option>)}
          </select>
        </label>
        <button type="button" className={botao} disabled={selecao.desabilitada || !selecao.chaves.size}
          onClick={() => selecao.selecionarTodos(false)}>Limpar seleção</button>
      </>}
      <button type="button" className={botao} onClick={() => baixarLog(logs)}><Download className="size-4" /> Baixar log</button>
    </div>
    {selecao && <div className="text-xs text-slate-600 dark:text-slate-300">
      <p role="status" className="font-semibold">{selecao.chaves.size} cliente(s) ({selecao.registrosSelecionados} registro(s)) selecionado(s) de {selecao.totalClientes} cliente(s) aptos ({selecao.totalRegistros} registros aptos).</p>
      <p>Marcar uma linha seleciona todos os registros aptos do cliente, inclusive os fora dos filtros.</p>
    </div>}
    <div ref={janela} role="region" aria-label="Registros da planilha" tabIndex={0}
      onScroll={event => setTopo(event.currentTarget.scrollTop)}
      className="overflow-auto rounded-xl border border-slate-200 dark:border-slate-700" style={{ maxHeight: alturaJanela }}>
      <table ref={tabela} className="w-full min-w-[760px] table-fixed border-separate border-spacing-0 text-left text-xs" aria-rowcount={filtrados.length + 1}>
        <thead className="sticky top-0 z-10 bg-slate-50 text-slate-600 dark:bg-slate-900 dark:text-slate-300">
          <tr>
            {selecao && <th scope="col" className="w-28 px-2 py-1">
              <label className="flex items-center gap-1.5 text-[11px] leading-tight">
                <input type="checkbox" checked={todos} disabled={selecao.desabilitada || !selecao.totalClientes}
                  ref={input => { if (input) input.indeterminate = !todos && selecao.chaves.size > 0; }}
                  onChange={event => selecao.selecionarTodos(event.target.checked)} />
                Todos os clientes da carga
              </label>
            </th>}
            <th scope="col" className="w-28 p-2">Linha</th>
            <th scope="col" className="w-1/4 p-2">Cliente</th>
            <th scope="col" className="w-24 p-2">Competência</th>
            <th scope="col" className="w-28 p-2">Situação</th>
            <th scope="col" className="p-2">Motivo</th>
          </tr>
        </thead>
        <tbody>
          {inicio > 0 && <tr aria-hidden="true"><td colSpan={colunas} style={{ height: posicoes[inicio] }} /></tr>}
          {filtrados.slice(inicio, fim).map((log, indice) => {
            const rejeitado = log.status === 'nao_importado';
            const comAlerta = Boolean(log.alertas?.length);
            const chave = rejeitado ? null : log.clienteChave;
            const marcado = Boolean(chave && selecao?.chaves.has(chave));
            const cliente = log.nome || log.cpf || '—';
            const periodo = competenciaExibida(log);
            const motivo = motivoExibido(log);
            const documentoCadastro = rejeitado && log.clienteNaoEncontrado ? log.cpfParaCadastro : null;
            return <tr key={log.ordem} data-log-ordem={log.ordem} aria-rowindex={inicio + indice + 2} style={{ height: alturaLinha }}
              className="[&>td]:border-t [&>td]:border-slate-100 [&>td]:px-2 [&>td]:py-2 dark:[&>td]:border-slate-800">
              {selecao && <td>
                <input type="checkbox" checked={marcado} disabled={!chave || selecao.desabilitada}
                  aria-label={`Selecionar cliente ${cliente}, linha ${log.linha}`}
                  onChange={() => { if (chave) selecao.alternar(chave); }} />
              </td>}
              <td className="wrap-anywhere" title={log.aba}>{log.aba} · {log.linha}</td>
              <td><span className="block wrap-anywhere" title={cliente}>{cliente}</span>
                {log.nome && log.cpf && <span className="block text-[10px] text-slate-500 dark:text-slate-400">{log.cpf}</span>}
              </td>
              <td className="wrap-anywhere" title={periodo}>{periodo}</td>
              <td><div className="flex flex-col items-start gap-0.5">
                <span className={rejeitado ? `${badge} ${erro}` : ''}>{rotulos[log.status]}</span>
                {comAlerta && <span className={`${badge} ${aviso}`}>Alerta</span>}
              </div></td>
              <td className={rejeitado ? erro : comAlerta ? aviso : ''}>
                <button type="button" className="block w-full whitespace-pre-wrap wrap-anywhere text-left hover:underline focus-visible:underline" title={motivo}
                  aria-label={`Ver motivo da linha ${log.linha}: ${motivo}`} onClick={() => {
                    setDetalhe(log);
                    dialogo.current?.showModal();
                  }}>{motivo}</button>
                {documentoCadastro && onCadastrarCliente && <button type="button" disabled={selecao?.desabilitada}
                  className="block w-fit font-semibold text-indigo-800 underline disabled:opacity-50 dark:text-indigo-200"
                  onClick={() => onCadastrarCliente({ documento: documentoCadastro, nome: log.nome ?? '' })}>
                  Cadastrar cliente
                </button>}
              </td>
            </tr>;
          })}
          {fim < filtrados.length && <tr aria-hidden="true"><td colSpan={colunas} style={{ height: posicoes[filtrados.length] - posicoes[fim] }} /></tr>}
          {!filtrados.length && <tr><td colSpan={colunas} className="p-3 text-slate-500">Nenhum registro encontrado.</td></tr>}
        </tbody>
      </table>
    </div>
    <dialog ref={dialogo} aria-labelledby="motivo-importacao-titulo"
      className="m-auto w-[min(32rem,calc(100%-2rem))] rounded-xl border border-slate-200 bg-white p-4 text-slate-900 backdrop:bg-black/50 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100">
      <h2 id="motivo-importacao-titulo" className="font-semibold">Motivo da linha {detalhe?.linha}</h2>
      {detalhe && <p className={`mt-2 whitespace-pre-wrap break-words rounded p-2 text-sm ${detalhe.status === 'nao_importado'
        ? erro : detalhe.alertas?.length ? aviso : ''}`}>{motivoExibido(detalhe)}</p>}
      <form method="dialog" className="mt-3"><button className={botao}>Fechar</button></form>
    </dialog>
  </div>;
}
