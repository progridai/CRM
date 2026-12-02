import { useMemo, useRef, useState } from 'react';
import { Download } from 'lucide-react';
import type { ImportacaoNegociosLogDto } from '../../services/importacoesService';

const rotulos = { sucesso: 'Novo', vinculado: 'Existente', nao_importado: 'Rejeitado' };
const botao = 'inline-flex min-h-9 items-center gap-2 rounded-xl border border-slate-200 px-4 py-2 text-xs font-semibold hover:bg-slate-100 disabled:opacity-50 dark:border-slate-700 dark:hover:bg-slate-800';
const campo = 'rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950';
const alturaLinha = 44;
const alturaJanela = 308;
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
    ['Status', 'Aba', 'Linha', 'Cliente', 'CPF', 'Referência', 'Valor', 'Motivo'],
    ...logs.map(log => [rotulos[log.status], log.aba, log.linha, log.nome, log.cpf, log.referencia, log.valor, log.mensagem]),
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

export function LogImportacao({ logs, selecao }: { logs: ImportacaoNegociosLogDto[]; selecao?: SelecaoClientes }) {
  const janela = useRef<HTMLDivElement>(null);
  const [busca, setBusca] = useState('');
  const [competencia, setCompetencia] = useState('');
  const [primeiraLinha, setPrimeiraLinha] = useState(0);
  const competencias = useMemo(() => [...new Set(logs.map(log => chaveCompetencia(log.competencia)).filter(Boolean))].sort().reverse(), [logs]);
  const filtrados = useMemo(() => {
    const termo = busca.trim();
    const nome = normalizarNome(termo);
    const cpf = /^[\d.\s-]+$/.test(termo) ? termo.replace(/\D/g, '').slice(-5) : '';
    return logs.filter(log =>
      (!competencia || chaveCompetencia(log.competencia) === competencia) &&
      (!termo || normalizarNome(log.nome ?? '').includes(nome) || (cpf && log.cpf?.replace(/\D/g, '').includes(cpf))));
  }, [busca, competencia, logs]);

  const inicio = Math.max(0, Math.min(primeiraLinha, filtrados.length - 1) - margemLinhas);
  const fim = Math.min(filtrados.length, inicio + Math.ceil(alturaJanela / alturaLinha) + margemLinhas * 2);
  const colunas = selecao ? 6 : 5;
  const todos = Boolean(selecao?.totalClientes && selecao.chaves.size === selecao.totalClientes);

  function voltarAoTopo() {
    if (janela.current) janela.current.scrollTop = 0;
    setPrimeiraLinha(0);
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
      onScroll={event => setPrimeiraLinha(Math.floor(event.currentTarget.scrollTop / alturaLinha))}
      className="overflow-auto rounded-xl border border-slate-200 dark:border-slate-700" style={{ maxHeight: alturaJanela }}>
      <table className="w-full min-w-[760px] table-fixed border-separate border-spacing-0 text-left text-xs" aria-rowcount={filtrados.length + 1}>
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
            <th scope="col" className="w-20 p-2">Situação</th>
            <th scope="col" className="p-2">Motivo</th>
          </tr>
        </thead>
        <tbody>
          {inicio > 0 && <tr aria-hidden="true"><td colSpan={colunas} style={{ height: inicio * alturaLinha }} /></tr>}
          {filtrados.slice(inicio, fim).map((log, indice) => {
            const chave = log.status !== 'nao_importado' ? log.clienteChave : null;
            const marcado = Boolean(chave && selecao?.chaves.has(chave));
            const cliente = log.nome || log.cpf || '—';
            return <tr key={log.ordem} aria-rowindex={inicio + indice + 2} style={{ height: alturaLinha }}
              className="[&>td]:border-t [&>td]:border-slate-100 [&>td]:px-2 dark:[&>td]:border-slate-800">
              {selecao && <td>
                <input type="checkbox" checked={marcado} disabled={!chave || selecao.desabilitada}
                  aria-label={`Selecionar cliente ${cliente}, linha ${log.linha}`}
                  onChange={() => { if (chave) selecao.alternar(chave); }} />
              </td>}
              <td className="truncate" title={log.aba}>{log.aba} · {log.linha}</td>
              <td><span className="block truncate" title={cliente}>{cliente}</span>
                {log.nome && log.cpf && <span className="block text-[10px] text-slate-500 dark:text-slate-400">{log.cpf}</span>}
              </td>
              <td>{rotuloCompetencia(chaveCompetencia(log.competencia)) || '—'}</td>
              <td>{rotulos[log.status]}</td>
              <td className="truncate" title={log.mensagem}>{log.mensagem}</td>
            </tr>;
          })}
          {fim < filtrados.length && <tr aria-hidden="true"><td colSpan={colunas} style={{ height: (filtrados.length - fim) * alturaLinha }} /></tr>}
          {!filtrados.length && <tr><td colSpan={colunas} className="p-3 text-slate-500">Nenhum registro encontrado.</td></tr>}
        </tbody>
      </table>
    </div>
  </div>;
}
