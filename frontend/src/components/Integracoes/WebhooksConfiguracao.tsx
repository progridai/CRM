import { useEffect, useState, type FormEvent } from 'react';
import { Copy, KeyRound, Webhook } from 'lucide-react';
import {
  criarTokenWebhook, enderecoWebhookClientes, listarTokensWebhook, revogarTokenWebhook,
  ROTA_TOKENS_WEBHOOK, type WebhookToken, type WebhookTokenCriado,
} from '../../services/webhooksService';
import { copiarPromptWebhookClientes, exemploCliente, exemploEmpresa } from './promptWebhookClientes';
import { ErroRequisicaoAviso } from '../Erros/ErroRequisicaoAviso';
import { detalharErroRequisicao, type ErroRequisicao } from '../Erros/erroRequisicao';

const cartao = 'space-y-4 rounded-2xl border border-slate-200 bg-white p-5 shadow-2xs dark:border-slate-800 dark:bg-slate-900';
const botao = 'inline-flex items-center gap-2 rounded-lg border border-slate-200 px-3 py-2 text-xs font-semibold hover:bg-slate-50 disabled:opacity-50 dark:border-slate-700 dark:hover:bg-slate-800';
const codigo = 'overflow-x-auto rounded-lg bg-slate-100 p-3 text-xs dark:bg-slate-950';
function formatarData(valor: string | null) {
  return valor ? new Date(valor).toLocaleString('pt-BR', { timeZone: 'America/Sao_Paulo' }) : '—';
}

export function WebhooksConfiguracao() {
  const [tokens, setTokens] = useState<WebhookToken[]>([]);
  const [nome, setNome] = useState('');
  const [novo, setNovo] = useState<WebhookTokenCriado | null>(null);
  const [carregando, setCarregando] = useState(true);
  const [tentativa, setTentativa] = useState(0);
  const [operacao, setOperacao] = useState<string | null>(null);
  const [erro, setErro] = useState<ErroRequisicao | null>(null);
  const [aviso, setAviso] = useState('');
  const [avisoPrompt, setAvisoPrompt] = useState('');
  const endereco = enderecoWebhookClientes(window.location.href);

  useEffect(() => {
    const pedido = new AbortController();
    void listarTokensWebhook(pedido.signal).then(dados => {
      if (!pedido.signal.aborted) setTokens(dados);
    }).catch(falha => {
      if (!pedido.signal.aborted)
        setErro(detalharErroRequisicao(falha, 'Não foi possível listar os tokens.', ROTA_TOKENS_WEBHOOK, 'GET'));
    }).finally(() => {
      if (!pedido.signal.aborted) setCarregando(false);
    });
    return () => pedido.abort();
  }, [tentativa]);

  async function gerar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (!nome.trim() || novo || carregando || operacao) return;
    setOperacao('criar');
    setErro(null);
    setAviso('');
    try {
      const criado = await criarTokenWebhook(nome.trim());
      setTokens(atuais => [criado.credencial, ...atuais]);
      setNovo(criado);
      setNome('');
    } catch (falha) {
      setErro(detalharErroRequisicao(falha, 'Não foi possível gerar o token.', ROTA_TOKENS_WEBHOOK, 'POST'));
    } finally {
      setOperacao(null);
    }
  }

  async function revogar(token: WebhookToken) {
    if (operacao || !window.confirm(`Revogar o token de ${token.nome}? Ele perderá o acesso ao webhook.`)) return;
    setOperacao(token.id);
    setErro(null);
    setAviso('');
    try {
      const revogado = await revogarTokenWebhook(token.id);
      setTokens(atuais => atuais.map(item => item.id === revogado.id ? revogado : item));
      setNovo(atual => atual?.credencial.id === revogado.id ? null : atual);
      setAviso('Token revogado.');
    } catch (falha) {
      setErro(detalharErroRequisicao(falha, 'Não foi possível revogar o token.', `${ROTA_TOKENS_WEBHOOK}/${token.id}`, 'DELETE'));
    } finally {
      setOperacao(null);
    }
  }

  async function copiar(texto: string, mensagem: string) {
    try {
      await navigator.clipboard.writeText(texto);
      setAviso(mensagem);
    } catch {
      setAviso('Não foi possível copiar. Selecione o texto e copie manualmente.');
    }
  }

  async function copiarPrompt() {
    try {
      await copiarPromptWebhookClientes(endereco, navigator.clipboard);
      setAvisoPrompt('Prompt copiado');
    } catch {
      setAvisoPrompt('Não foi possível copiar o prompt. Tente novamente.');
    }
  }

  return (
    <div className="space-y-5 text-slate-800 dark:text-slate-100">
      <section className={cartao} aria-labelledby="webhook-clientes">
        <header className="flex flex-wrap items-center justify-between gap-2">
          <h2 id="webhook-clientes" className="flex items-center gap-2 font-display text-base font-bold">
            <Webhook className="h-5 w-5 text-indigo-600" /> Cadastro de clientes
          </h2>
          <button type="button" className={`ml-auto ${botao}`} onClick={() => void copiarPrompt()}>
            <Copy className="h-4 w-4" aria-hidden="true" /> Copiar prompt para IA
          </button>
        </header>
        <p role="status" className="text-right text-xs text-slate-600 empty:hidden dark:text-slate-300">{avisoPrompt}</p>
        <div className="flex flex-wrap items-center gap-2">
          <code className="min-w-0 break-all rounded-lg bg-slate-100 p-2 text-xs dark:bg-slate-950">{endereco}</code>
          <button type="button" className={botao} onClick={() => void copiar(endereco, 'Endereço copiado.')}>
            <Copy className="h-4 w-4" /> Copiar endereço
          </button>
        </div>
        <pre className={codigo}>{`POST ${endereco}\nContent-Type: application/json\nX-Webhook-Token: <seu-token>`}</pre>
        <p className="text-xs text-slate-600 dark:text-slate-300">
          Também é possível enviar <code>Authorization: Bearer &lt;seu-token&gt;</code> ou usar um array JSON diretamente para o lote.
        </p>
        <div className="grid gap-4 md:grid-cols-2">
          <div className="min-w-0 space-y-2">
            <h3 className="text-sm font-semibold">Um cliente</h3>
            <pre className={codigo}>{JSON.stringify(exemploCliente, null, 2)}</pre>
          </div>
          <div className="min-w-0 space-y-2">
            <h3 className="text-sm font-semibold">Lote de clientes</h3>
            <pre className={codigo}>{JSON.stringify({ clientes: [exemploCliente, exemploEmpresa] }, null, 2)}</pre>
          </div>
        </div>
      </section>

      <section className={cartao} aria-labelledby="webhook-tokens">
        <h2 id="webhook-tokens" className="flex items-center gap-2 font-display text-base font-bold">
          <KeyRound className="h-5 w-5 text-indigo-600" /> Tokens de acesso
        </h2>
        <form onSubmit={gerar} className="flex flex-wrap items-end gap-2">
          <label className="flex min-w-56 flex-1 flex-col gap-1 text-xs font-semibold sm:flex-none">
            Nome do serviço
            <input value={nome} onChange={event => setNome(event.target.value)} required maxLength={100}
              placeholder="Sincronizador VM Windows"
              className="h-9 rounded-lg border border-slate-200 bg-white px-3 focus:border-indigo-500 dark:border-slate-700 dark:bg-slate-950" />
          </label>
          <button type="submit" disabled={!nome.trim() || !!novo || carregando || operacao !== null}
            className="rounded-lg bg-indigo-600 px-3 py-2.5 text-xs font-bold text-white hover:bg-indigo-700 disabled:opacity-50">
            {operacao === 'criar' ? 'Gerando…' : 'Gerar token'}
          </button>
        </form>
        {novo && (
          <div className="space-y-2 rounded-xl border border-indigo-200 bg-indigo-50 p-3 dark:border-indigo-800 dark:bg-indigo-950/50">
            <p className="text-sm font-semibold">Copie o token agora. Ele não será exibido novamente.</p>
            <code className="block select-all break-all text-sm">{novo.token}</code>
            <div className="flex flex-wrap gap-2">
              <button type="button" className={botao} onClick={() => void copiar(novo.token, 'Token copiado.')}>
                <Copy className="h-4 w-4" /> Copiar token
              </button>
              <button type="button" className={botao} onClick={() => setNovo(null)}>Fechar</button>
            </div>
          </div>
        )}
        <p role="status" className="text-xs text-slate-600 empty:hidden dark:text-slate-300">{aviso}</p>
        {erro && <ErroRequisicaoAviso erro={erro} />}
        {carregando && <p role="status" className="text-sm text-slate-500">Carregando tokens…</p>}
        {erro?.metodo === 'GET' && (
          <button type="button" className={botao} onClick={() => {
            setCarregando(true);
            setErro(null);
            setTentativa(atual => atual + 1);
          }}>Recarregar tokens</button>
        )}
        {!carregando && !erro && tokens.length === 0 && <p className="text-sm text-slate-500">Nenhum token cadastrado.</p>}
        {tokens.length > 0 && (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-slate-200 text-xs text-slate-500 dark:border-slate-800 dark:text-slate-400">
                <tr>{['Serviço', 'Prefixo', 'Status', 'Criação', 'Último uso', 'Ações'].map(coluna =>
                  <th key={coluna} scope="col" className="px-3 py-2">{coluna}</th>)}</tr>
              </thead>
              <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
                {tokens.map(token => (
                  <tr key={token.id}>
                    <th scope="row" className="px-3 py-2 font-medium">{token.nome}</th>
                    <td className="px-3 py-2"><code>{token.prefixo}…</code></td>
                    <td className="px-3 py-2">
                      <span className={token.ativo ? 'text-emerald-700 dark:text-emerald-300' : 'text-slate-500 dark:text-slate-400'}>
                        {token.ativo ? 'Ativo' : 'Revogado'}
                      </span>
                    </td>
                    <td className="whitespace-nowrap px-3 py-2">{formatarData(token.criadoEm)}</td>
                    <td className="whitespace-nowrap px-3 py-2">{formatarData(token.ultimoUsoEm)}</td>
                    <td className="px-3 py-2">
                      {token.ativo && <button type="button" className={botao} disabled={operacao !== null || carregando}
                        aria-label={`Revogar ${token.nome}`} onClick={() => void revogar(token)}>
                        {operacao === token.id ? 'Revogando…' : 'Revogar'}
                      </button>}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </div>
  );
}
