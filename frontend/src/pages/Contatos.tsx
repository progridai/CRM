import { rotuloMesCobranca, type FechamentoCobranca } from '../components/Negocios/fechamentoCobranca';
import { listarMesesCobrancaNegocios } from '../services/negociosService';
import { resolverMesCobranca } from '../components/Negocios/negociosIndicators';
import React, { useState, useEffect, useCallback, useRef } from 'react';
import { Search, User, Phone, FileText, Loader2, AlertCircle, RefreshCw, ExternalLink, Plus, X } from 'lucide-react';
import { useSearchParams } from 'react-router-dom';
import { listarContatos } from '../services/contatosService';
import type { ContatoDto } from '../services/contatosService';
import { formatCurrency } from '../utils';
import { DetalhesClienteModal } from '../components/Contatos/DetalhesClienteModal';
import { NovoClienteModal } from '../components/Contatos/NovoClienteModal';
import { TelefoneDoCliente } from '../components/Contatos/TelefoneDoCliente';
import { getWebApoliceClienteUrl } from '../config/webApolice';
import { useAuth } from '../auth/AuthProvider';
import { AssertivaFicha } from '../components/Assertiva/AssertivaFicha';

// ─── Formatadores ──────────────────────────────────────────────────────────────

/** Formata CPF: 000.000.000-00 */
function formatCpf(doc: string): string {
  const d = doc.replace(/\D/g, '');
  if (d.length !== 11) return doc;
  return `${d.slice(0,3)}.${d.slice(3,6)}.${d.slice(6,9)}-${d.slice(9)}`;
}

/** Formata CNPJ: 00.000.000/0000-00 */
function formatCnpj(doc: string): string {
  const d = doc.replace(/\D/g, '');
  if (d.length !== 14) return doc;
  return `${d.slice(0,2)}.${d.slice(2,5)}.${d.slice(5,8)}/${d.slice(8,12)}-${d.slice(12)}`;
}

function formatDocumento(doc: string, tipoPessoa: number): string {
  if (!doc) return '—';
  const limpo = doc.replace(/\D/g, '');
  if (tipoPessoa === 1 && limpo.length === 11) return formatCpf(limpo);
  if (tipoPessoa === 2 && limpo.length === 14) return formatCnpj(limpo);
  return doc; // já formatado ou desconhecido
}

function withOpacity(color: string, opacity: string): string {
  return /^#[0-9a-f]{6}$/i.test(color) ? `${color}${opacity}` : color;
}

/** Capitaliza o nome (todas as palavras com >= 3 letras) */
function formatNome(nome: string): string {
  const artigos = new Set(['de','da','do','das','dos','e','a','o','em','na','no']);
  return nome
    .toLowerCase()
    .split(' ')
    .map((p, i) => (i === 0 || !artigos.has(p)) ? p.charAt(0).toUpperCase() + p.slice(1) : p)
    .join(' ');
}

// ─── Constantes ────────────────────────────────────────────────────────────────

const TAMANHO_PAGINA = 50;
const DEBOUNCE_MS    = 350;

// ─── Componente ───────────────────────────────────────────────────────────────

export const ContatosPage: React.FC = () => {
  const { user } = useAuth();
  const [searchParams] = useSearchParams();
  const buscaInicial = searchParams.get('busca')?.trim() ?? '';
  const [busca, setBusca]           = useState(buscaInicial);
  const [buscaInput, setBuscaInput] = useState(buscaInicial);
  const [contatos, setContatos]     = useState<ContatoDto[]>([]);
  const [total, setTotal]           = useState(0);
  const [pagina, setPagina]         = useState(1);
  const [fechamentos, setFechamentos] = useState<FechamentoCobranca[]>([]);
  const [meses, setMeses] = useState<string[]>();
  const [mesSolicitado, setMesSolicitado] = useState<string>();
  const [erroMeses, setErroMeses] = useState(false);
  const mesCobranca = resolverMesCobranca(meses ?? [], mesSolicitado);
  useEffect(() => {
    const consulta = new AbortController();
    listarMesesCobrancaNegocios(consulta.signal)
      .then(({ meses, fechamentos }) => {
        if (consulta.signal.aborted) return;
        setMeses(meses);
        setFechamentos(fechamentos ?? []);
      })
      .catch(() => {
        if (!consulta.signal.aborted) { setErroMeses(true); setMeses([]); }
      });
    return () => consulta.abort();
  }, []);

  const [carregando, setCarregando] = useState(false);
  const [erro, setErro]             = useState<string | null>(null);
  const [novoClienteAberto, setNovoClienteAberto] = useState(false);
  const [nomeCadastrado, setNomeCadastrado] = useState('');
  const [clienteDetalhesId, setClienteDetalhesId] = useState<string>();
  const contatoDetalhes = contatos.find(contato => contato.clientePublicId === clienteDetalhesId);
  const [contatoAssertiva, setContatoAssertiva] = useState<ContatoDto | null>(null);
  const dialogAssertiva = useRef<HTMLDialogElement>(null);
  const mostrarAssertiva = user?.podeUsarAssertiva === true && contatoAssertiva !== null;

  useEffect(() => {
    const dialog = dialogAssertiva.current;
    if (mostrarAssertiva && dialog && !dialog.open) dialog.showModal();
    if (!mostrarAssertiva && dialog?.open) dialog.close();
  }, [mostrarAssertiva]);

  const debounceRef = useRef<ReturnType<typeof setTimeout> | null>(null);

  useEffect(() => {
    setBusca(buscaInicial);
    setBuscaInput(buscaInicial);
    setPagina(1);
  }, [buscaInicial]);

  // ── Busca com debounce ────────────────────────────────────────────────────
  const handleBuscaChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const valor = e.target.value;
    setBuscaInput(valor);
    if (debounceRef.current) clearTimeout(debounceRef.current);
    debounceRef.current = setTimeout(() => {
      setBusca(valor.trim());
      setPagina(1);
    }, DEBOUNCE_MS);
  };

  // ── Carregamento ─────────────────────────────────────────────────────────
  const consultaContatos = useRef<AbortController | null>(null);
  const carregar = useCallback(async () => {
    if (!meses) return;
    consultaContatos.current?.abort();
    const consulta = new AbortController();
    consultaContatos.current = consulta;
    setCarregando(true);
    setErro(null);
    try {
      const resultado = await listarContatos(busca, pagina, TAMANHO_PAGINA, consulta.signal, mesCobranca);
      if (consulta.signal.aborted) return;
      setContatos(resultado.itens);
      setTotal(resultado.total);
    } catch (err: any) {
      if (!consulta.signal.aborted) setErro(err?.response?.data?.message ?? 'Falha ao carregar contatos. Verifique a conexão com a API.');
    } finally {
      if (!consulta.signal.aborted) setCarregando(false);
    }
  }, [busca, pagina, meses, mesCobranca]);

  useEffect(() => { void carregar(); return () => consultaContatos.current?.abort(); }, [carregar]);

  const totalPaginas = Math.ceil(total / TAMANHO_PAGINA);

  // ── Render ────────────────────────────────────────────────────────────────
  return (
    <div className="flex flex-col gap-6 max-w-7xl mx-auto">

      {/* ── Cabeçalho da Página ── */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
        <div>
          <h1 className="font-display text-2xl font-bold text-slate-900 dark:text-slate-100 tracking-tight">
            Contatos
          </h1>
          <p className="text-xs text-slate-500 dark:text-slate-400 mt-0.5">
            {carregando
              ? 'Carregando…'
              : `${total.toLocaleString('pt-BR')} ${total === 1 ? 'contato encontrado' : 'contatos encontrados'}`}
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-3 sm:flex-nowrap">
        <div className="relative min-w-52 flex-1 sm:w-80">
          <Search className="w-4 h-4 text-slate-400 dark:text-slate-500 absolute left-3 top-2.5 pointer-events-none" />
          <input
            id="input-busca-contatos"
            type="text"
            placeholder="Buscar por nome, CPF/CNPJ ou telefone"
            value={buscaInput}
            onChange={handleBuscaChange}
            className="w-full h-9 pl-9 pr-3 rounded-xl
                       bg-white dark:bg-slate-900
                       border border-slate-200 dark:border-slate-700
                       text-xs text-slate-800 dark:text-slate-100
                       placeholder:text-slate-400 dark:placeholder:text-slate-500
                       outline-none focus:border-indigo-500 shadow-2xs transition-colors"
          />
        </div>
        <label className="flex h-9 items-center gap-2 rounded-lg border border-slate-200 px-2 text-xs dark:border-slate-700">
          Mês de Cobrança
          <select value={mesCobranca ?? ''} disabled={!meses || !meses.length}
            onChange={event => { setMesSolicitado(event.target.value); setPagina(1); }}
            className="bg-transparent font-semibold dark:[color-scheme:dark]">
            {!mesCobranca && <option value="">{erroMeses ? 'Catálogo indisponível' : meses ? 'Sem mês de cobrança' : 'Carregando…'}</option>}
            {meses?.map(mes => <option key={mes} value={mes}>{rotuloMesCobranca(mes, fechamentos, meses[0])}</option>)}
          </select>
        </label>
        <button type="button" onClick={() => setNovoClienteAberto(true)}
          className="inline-flex h-9 shrink-0 items-center gap-2 rounded-xl bg-indigo-600 px-3 text-sm font-semibold text-white hover:bg-indigo-700">
          <Plus aria-hidden="true" className="size-4" /> Novo cliente
        </button>
        </div>
      </div>

      {nomeCadastrado && <p role="status" className="rounded-xl bg-emerald-50 p-3 text-sm text-emerald-800 dark:bg-emerald-950 dark:text-emerald-200">
        Cliente {nomeCadastrado} cadastrado com sucesso.
      </p>}

      {/* ── Estado de Erro ── */}
      {erro && (
        <div className="flex items-start gap-3 rounded-xl bg-rose-50 border border-rose-200 dark:border-rose-800 p-4">
          <AlertCircle className="w-5 h-5 text-rose-500 shrink-0 mt-0.5" />
          <div className="flex-1">
            <p className="text-sm font-medium text-rose-800 dark:text-rose-300">{erro}</p>
          </div>
          <button
            onClick={carregar}
            className="flex items-center gap-1 text-xs font-medium text-rose-600 hover:text-rose-800 transition-colors cursor-pointer"
          >
            <RefreshCw className="w-3.5 h-3.5" />
            Tentar novamente
          </button>
        </div>
      )}

      {/* ── Tabela ── */}
      <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 shadow-2xs overflow-hidden">

        {/* Loading overlay na tabela */}
        {carregando && (
          <div className="flex items-center justify-center py-20 gap-3 text-slate-400">
            <Loader2 className="w-5 h-5 animate-spin text-indigo-500" />
            <span className="text-sm">Carregando contatos…</span>
          </div>
        )}

        {/* Tabela de dados */}
        {!carregando && !erro && (
          <div className="overflow-x-auto">
          <table className="w-full min-w-[1100px] text-left border-collapse text-xs">
            <thead>
              <tr className="bg-slate-50 dark:bg-slate-800/80 border-b border-slate-200 dark:border-slate-700
                             text-slate-500 dark:text-slate-400 font-semibold uppercase tracking-wider text-[10px]">
                <th className="px-3 py-2 pl-4">
                  <div className="flex items-center gap-1.5">
                    <User className="w-3 h-3" />
                    Nome Completo / Razão Social
                  </div>
                </th>
                <th className="px-3 py-2">
                  <div className="flex items-center gap-1.5">
                    <FileText className="w-3 h-3" />
                    CPF / CNPJ
                  </div>
                </th>
                <th className="px-3 py-2">
                  <div className="flex items-center gap-1.5">
                    <Phone className="w-3 h-3" />
                    Telefones
                  </div>
                </th>
                <th className="px-3 py-2">Origem</th>
                <th className="px-3 py-2">Status Geral</th>
                <th className="px-3 py-2">Total em Débito</th>
                <th className="px-3 py-2 text-left whitespace-nowrap">Ações</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
              {contatos.length === 0 ? (
                <tr>
                    <td colSpan={7} className="py-16 text-center text-sm text-slate-400 dark:text-slate-500">
                    {busca
                      ? `Nenhum contato encontrado para "${busca}".`
                      : 'Nenhum contato cadastrado.'}
                  </td>
                </tr>
              ) : (
                contatos.map((c) => {
                  const statusColor = c.statusCorHex || '#6366f1';
                  const telefonePrincipal = c.telefones?.find((telefone) => telefone.principal)?.valor
                    ?? c.telefones?.[0]?.valor
                    ?? c.telefonePrincipal
                    ?? '';

                  return (
                  <tr key={c.pessoaId} className="hover:bg-slate-50/70 dark:hover:bg-slate-800/50 transition-colors">
                    {/* Nome */}
                    <td className="px-3 py-2 pl-4 font-semibold text-slate-900 dark:text-slate-100 max-w-xs">
                      <div className="flex min-w-0 items-center gap-1.5">
                        <button type="button" aria-label={`Abrir detalhes de ${formatNome(c.nome)}`}
                          onClick={() => setClienteDetalhesId(c.clientePublicId)}
                          className="min-w-0 truncate text-left leading-5 hover:text-indigo-600 focus-visible:outline-2 focus-visible:outline-indigo-500 dark:hover:text-indigo-300">
                          {formatNome(c.nome)}
                        </button>
                        <button type="button" aria-label={`Ver observações de ${formatNome(c.nome)}`}
                          title={c.observacaoCliente?.texto || 'Ver observações'}
                          onClick={() => setClienteDetalhesId(c.clientePublicId)}
                          className={`inline-flex size-6 shrink-0 items-center justify-center rounded hover:bg-indigo-50 focus-visible:outline-2 focus-visible:outline-indigo-500 dark:hover:bg-indigo-900/50 ${
                            c.observacaoCliente?.texto
                              ? 'text-indigo-600 dark:text-indigo-300'
                              : 'text-slate-500 dark:text-slate-400'
                          }`}>
                          <FileText className="size-3.5" aria-hidden="true" />
                        </button>
                      </div>
                      {/* Badge tipo pessoa */}
                      <span className={`block w-fit mt-0.5 text-[9px] font-medium px-1.5 py-px rounded-full ${
                        c.tipoPessoa === 2
                          ? 'bg-violet-50 text-violet-600 dark:bg-violet-950/40 dark:text-violet-300'
                          : 'bg-slate-100 text-slate-500 dark:bg-slate-800 dark:text-slate-400'
                      }`}>
                        {c.tipoPessoa === 2 ? 'Jurídica' : 'Física'}
                      </span>
                    </td>

                    {/* Documento */}
                    <td className="px-3 py-2 font-mono text-sm text-slate-600 dark:text-slate-400 whitespace-nowrap">
                      {formatDocumento(c.documento, c.tipoPessoa)}
                    </td>

                    {/* Telefone */}
                    <td className="px-3 py-2 text-slate-600 dark:text-slate-300 whitespace-nowrap">
                      <TelefoneDoCliente
                        telefone={telefonePrincipal}
                        contato={c}
                        rotulo={null}
                        vazio="adicionar"
                        onSaved={carregar}
                      />
                    </td>

                    {/* Origem do negócio mais recente */}
                    <td className="px-3 py-2 text-slate-600 dark:text-slate-300 max-w-[180px] truncate" title={c.origem || undefined}>
                      {c.origem || '—'}
                    </td>

                    {/* Status do negócio mais recente */}
                    <td className="px-3 py-2">
                      {c.statusCodigo ? (
                        <span
                          className="inline-flex whitespace-nowrap rounded-full border px-2 py-0.5 text-[10px] font-semibold"
                          style={{
                            color: statusColor,
                            borderColor: withOpacity(statusColor, '55'),
                            backgroundColor: withOpacity(statusColor, '18'),
                          }}
                        >
                          {c.statusGeral}
                        </span>
                      ) : (
                        <span className="text-slate-400 dark:text-slate-600">Sem negócio</span>
                      )}
                    </td>

                    {/* Negócios em aberto no ciclo selecionado */}
                    <td className="px-3 py-2 font-bold text-slate-900 dark:text-slate-100 whitespace-nowrap">
                      {formatCurrency(c.totalEmDebito ?? 0)}
                      <span className="block text-[10px] font-normal text-slate-500 dark:text-slate-400">
                        {c.negociosEmAberto ?? 0} em aberto
                      </span>
                    </td>

                    {/* Ações externas */}
                    <td className="px-3 py-2">
                      <div className="flex flex-wrap items-center justify-start gap-2">
                        <a
                          href={getWebApoliceClienteUrl(c.clientePublicId)}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="inline-flex items-center gap-1 rounded-lg border border-slate-200 px-3 py-1.5 text-xs font-semibold text-indigo-600 transition-colors hover:border-indigo-300 hover:bg-indigo-50/60 dark:border-slate-700 dark:text-indigo-400 dark:hover:border-indigo-600 dark:hover:bg-indigo-950/50"
                          title={`Abrir cadastro de ${formatNome(c.nome)} no WebApólice`}
                        >
                          <span>Ver Cadastro</span>
                          <ExternalLink className="h-3.5 w-3.5" aria-hidden="true" />
                        </a>

                        {user?.podeUsarAssertiva && c.clientePublicId && (
                          <button type="button" onClick={() => setContatoAssertiva(c)}
                            className="rounded-lg border border-slate-200 px-3 py-1.5 text-xs font-semibold text-indigo-600 hover:border-indigo-400 dark:border-slate-700 dark:text-indigo-300">
                            Assertiva
                          </button>
                        )}

                      </div>
                    </td>
                  </tr>
                  );
                })
              )}
            </tbody>
          </table>
          </div>
        )}
      </div>

      {/* ── Paginação ── */}
      {!carregando && !erro && totalPaginas > 1 && (
        <div className="flex items-center justify-between text-xs text-slate-500 dark:text-slate-400">
          <span>
            Página {pagina} de {totalPaginas} —{' '}
            {((pagina - 1) * TAMANHO_PAGINA + 1).toLocaleString('pt-BR')} a{' '}
            {Math.min(pagina * TAMANHO_PAGINA, total).toLocaleString('pt-BR')} de{' '}
            {total.toLocaleString('pt-BR')}
          </span>

          <div className="flex items-center gap-2">
            <button
              id="btn-pagina-anterior"
              disabled={pagina <= 1}
              onClick={() => setPagina((p) => p - 1)}
              className="px-3 py-1.5 rounded-lg border border-slate-200 dark:border-slate-700
                         bg-white dark:bg-slate-900 font-medium text-slate-600 dark:text-slate-300
                         hover:bg-slate-50 dark:hover:bg-slate-800 disabled:opacity-40
                         disabled:cursor-not-allowed transition-colors cursor-pointer"
            >
              ← Anterior
            </button>
            <button
              id="btn-proxima-pagina"
              disabled={pagina >= totalPaginas}
              onClick={() => setPagina((p) => p + 1)}
              className="px-3 py-1.5 rounded-lg border border-slate-200 dark:border-slate-700
                         bg-white dark:bg-slate-900 font-medium text-slate-600 dark:text-slate-300
                         hover:bg-slate-50 dark:hover:bg-slate-800 disabled:opacity-40
                         disabled:cursor-not-allowed transition-colors cursor-pointer"
            >
              Próxima →
            </button>
          </div>
        </div>
      )}

      {contatoDetalhes && (
        <DetalhesClienteModal key={contatoDetalhes.clientePublicId} contato={contatoDetalhes}
          rotuloMes={mesCobranca && rotuloMesCobranca(mesCobranca, fechamentos, meses?.[0])}
          mesCobranca={mesCobranca} nome={formatNome(contatoDetalhes.nome)} documento={formatDocumento(contatoDetalhes.documento, contatoDetalhes.tipoPessoa)}
          onClose={() => setClienteDetalhesId(undefined)}
          onObservacaoSalva={observacaoCliente => setContatos(atuais => atuais.map(contato =>
            contato.clientePublicId === contatoDetalhes.clientePublicId ? { ...contato, observacaoCliente } : contato))}
        />
      )}
      {novoClienteAberto && <NovoClienteModal onClose={() => setNovoClienteAberto(false)}
        onCreated={cliente => { setNomeCadastrado(cliente.nome); void carregar(); }} />}
      <dialog ref={dialogAssertiva} aria-labelledby="contato-assertiva-titulo" onClose={() => setContatoAssertiva(null)}
        className="m-auto max-h-[90dvh] w-[calc(100%-2rem)] max-w-lg overflow-y-auto rounded-2xl border border-slate-200 bg-white p-5 text-slate-900 shadow-xl backdrop:bg-slate-900/45 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100">
        {mostrarAssertiva && (
          <>
            <div className="mb-4 flex items-start justify-between gap-3">
              <h2 id="contato-assertiva-titulo" className="font-display text-lg font-bold">Assertiva · {formatNome(contatoAssertiva.nome)}</h2>
              <button type="button" aria-label="Fechar Assertiva" onClick={() => dialogAssertiva.current?.close()} className="rounded-lg p-1.5 hover:bg-slate-100 dark:hover:bg-slate-800">
                <X className="h-5 w-5" />
              </button>
            </div>
            <AssertivaFicha key={contatoAssertiva.clientePublicId} clienteId={contatoAssertiva.clientePublicId}
              onTelefoneAdicionado={() => void carregar()} />
          </>
        )}
      </dialog>
    </div>
  );
};
