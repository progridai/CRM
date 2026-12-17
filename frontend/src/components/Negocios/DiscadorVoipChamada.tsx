import { ErroRequisicaoAviso } from '../Erros/ErroRequisicaoAviso';
import { detalharErroRequisicao, type ErroRequisicao } from '../Erros/erroRequisicao';
import { useEffect, useRef, useState } from 'react';
import { Loader2, Phone } from 'lucide-react';
import { buscarContatos } from '../../services/contatosService';
import { erroVoip, ligarVoip } from '../../services/voipService';
import type { NegocioDto } from '../../services/negociosService';
import { DiscadorVoipHistorico } from './DiscadorVoipHistorico';

const chaveRamal = (usuarioId?: string) =>
  usuarioId ? `progridmais:voip:ramal:${usuarioId}` : 'progridmais:voip:ramal';

const lerRamal = (usuarioId?: string) => {
  try {
    return localStorage.getItem(chaveRamal(usuarioId)) ?? '';
  } catch {
    return '';
  }
};

const gravarRamal = (usuarioId: string | undefined, ramal: string) => {
  try {
    localStorage.setItem(chaveRamal(usuarioId), ramal);
  } catch {
    // O ramal continua utilizável nesta ligação mesmo sem armazenamento local.
  }
};

export function DiscadorVoipChamada({
  negocio,
  usuarioId,
  onLigacaoIniciada,
}: {
  negocio: NegocioDto;
  usuarioId?: string;
  onLigacaoIniciada?: () => void;
}) {
  const principal = negocio.telefonePrincipal?.trim() ?? '';
  const [ramal, setRamal] = useState(() => lerRamal(usuarioId));
  const [destino, setDestino] = useState(principal);
  const [opcoes, setOpcoes] = useState<string[]>(() => principal ? [principal] : []);
  const [ocupado, setOcupado] = useState(false);
  const [erro, setErro] = useState<ErroRequisicao | null>(null);
  const [validacao, setValidacao] = useState('');
  const [mensagem, setMensagem] = useState('');
  const [tentativas, setTentativas] = useState(0);
  const fichaAtual = useRef(negocio.publicId);
  useEffect(() => {
    if (fichaAtual.current === negocio.publicId) return;
    fichaAtual.current = negocio.publicId;
    setErro(null);
    setValidacao('');
    setMensagem('');
  }, [negocio.publicId]);

  useEffect(() => {
    const termo = negocio.documento?.replace(/\D/g, '') || negocio.nomeCliente.trim();
    if (!termo) return;
    const controller = new AbortController();
    buscarContatos(termo, 8, controller.signal)
      .then((itens) => {
        const contato = itens.find((item) => item.clientePublicId === negocio.clientePublicId);
        const numeros = [
          principal,
          ...(contato?.telefones ?? []).map((telefone) => telefone.valor.trim()),
        ].filter(Boolean);
        setOpcoes([...new Set(numeros)]);
      })
      .catch(() => {});
    return () => controller.abort();
  }, [negocio.clientePublicId, negocio.documento, negocio.nomeCliente, principal]);

  async function ligar() {
    const ramalInformado = ramal.trim();
    setErro(null);
    setValidacao('');
    setMensagem('');
    if (!ramalInformado.replace(/\D/g, '') || !destino.replace(/\D/g, '')) {
      setValidacao('Informe o ramal e o telefone de destino.');
      return;
    }

    gravarRamal(usuarioId, ramalInformado);
    setOcupado(true);
    try {
      const resposta = await ligarVoip(ramalInformado, destino, negocio.publicId);
      setMensagem(resposta.mensagem);
    } catch (error) {
      setErro(detalharErroRequisicao(error, erroVoip(error, 'Não foi possível iniciar a ligação.'), '/api/voip/ligar', 'POST'));
      return;
    } finally {
      setOcupado(false);
      setTentativas((total) => total + 1);
    }
    onLigacaoIniciada?.();
  }

  return (
    <section id="discador-voip" aria-labelledby="discador-voip-titulo" className="rounded-xl border border-slate-200 p-4 text-sm dark:border-slate-800">
      <div className="mb-4">
        <h3 id="discador-voip-titulo" className="font-semibold text-slate-900 dark:text-slate-100">Discador VoIP</h3>
        <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">A ligação sai pelo seu ramal na Sisnetsul.</p>
      </div>

      <div className="grid gap-4">
        <label className="block">
          <span className="mb-1 block text-[11px] font-semibold text-slate-500">Seu ramal</span>
          <input
            id="discador-voip-ramal"
            value={ramal}
            onChange={(event) => setRamal(event.target.value)}
            inputMode="numeric"
            autoComplete="off"
            maxLength={12}
            className="h-9 w-full rounded-lg border border-slate-200 bg-white px-3 text-sm text-slate-800 outline-none focus:border-indigo-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100"
          />
          <span className="mt-1 block text-[10px] text-slate-400">Salvo neste navegador</span>
        </label>

        {opcoes.length > 1 && (
          <label className="block">
            <span className="mb-1 block text-[11px] font-semibold text-slate-500">Telefones da ficha</span>
            <select
              value={opcoes.includes(destino) ? destino : ''}
              onChange={(event) => { if (event.target.value) setDestino(event.target.value); }}
              className="h-9 w-full rounded-lg border border-slate-200 bg-white px-2 text-sm text-slate-800 outline-none focus:border-indigo-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100"
            >
              {!opcoes.includes(destino) && <option value="">Número informado</option>}
              {opcoes.map((telefone) => <option key={telefone} value={telefone}>{telefone}</option>)}
            </select>
          </label>
        )}

        <label className="block">
          <span className="mb-1 block text-[11px] font-semibold text-slate-500">Telefone de destino</span>
          <input
            value={destino}
            onChange={(event) => setDestino(event.target.value)}
            inputMode="tel"
            autoComplete="off"
            maxLength={20}
            className="h-9 w-full rounded-lg border border-slate-200 bg-white px-3 text-sm text-slate-800 outline-none focus:border-indigo-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100"
          />
        </label>
      </div>

      {erro && <ErroRequisicaoAviso erro={erro} />}
      {validacao && <p role="alert" className="mt-4 text-xs text-rose-700 dark:text-rose-300">{validacao}</p>}
      {mensagem && <p role="status" className="mt-4 text-xs font-semibold text-emerald-700 dark:text-emerald-300">{mensagem}</p>}

      <button
        type="button"
        onClick={() => void ligar()}
        disabled={ocupado}
        className="mt-4 inline-flex h-9 w-full items-center justify-center gap-1.5 rounded-lg bg-[#5A52FF] text-xs font-bold text-white hover:bg-indigo-700 disabled:opacity-60"
      >
        {ocupado ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <Phone className="h-3.5 w-3.5" />}
        {ocupado ? 'Ligando…' : 'Ligar agora'}
      </button>

      <DiscadorVoipHistorico key={negocio.clientePublicId} clienteId={negocio.clientePublicId} tentativas={tentativas} />
    </section>
  );
}
