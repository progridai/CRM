import { useEffect, useRef, useState } from 'react';
import { Loader2, Plus, Settings } from 'lucide-react';
import { obterContatoPorCliente, type ContatoDto } from '../../services/contatosService';
import { AtalhoTelefoneWhatsApp } from '../WhatsApp/AtalhoTelefoneWhatsApp';
import { GerenciarTelefonesModal } from './GerenciarTelefonesModal';

interface TelefoneDoClienteProps {
  telefone?: string;
  clientePublicId?: string;
  contato?: ContatoDto | null;
  onSaved: () => Promise<void> | void;
  rotulo?: string | null;
  vazio?: 'nao-informado' | 'adicionar';
  whatsAppHabilitado?: boolean;
  onEnviarWhatsApp?: (telefone: string) => void;
}

export function TelefoneDoCliente({
  telefone,
  clientePublicId,
  contato: contatoInicial,
  onSaved,
  rotulo = 'Telefone Principal',
  vazio = 'nao-informado',
  whatsAppHabilitado = true,
  onEnviarWhatsApp,
}: TelefoneDoClienteProps) {
  const [contato, setContato] = useState<ContatoDto | null>(null);
  const [carregando, setCarregando] = useState(false);
  const [erro, setErro] = useState(false);
  const consulta = useRef<AbortController | null>(null);
  const botao = useRef<HTMLButtonElement>(null);
  const identificador = clientePublicId ?? contatoInicial?.clientePublicId;
  const numero = telefone?.trim() || contatoInicial?.telefonePrincipal?.trim() || '';

  useEffect(() => () => consulta.current?.abort(), []);

  const abrirEditor = async () => {
    if (consulta.current) return;
    if (contatoInicial) {
      setErro(false);
      setContato(contatoInicial);
      return;
    }
    if (!identificador) return;

    const requisicao = new AbortController();
    consulta.current = requisicao;
    setCarregando(true);
    setErro(false);
    try {
      const dados = await obterContatoPorCliente(identificador, requisicao.signal);
      if (!requisicao.signal.aborted) setContato(dados);
    } catch {
      if (!requisicao.signal.aborted) setErro(true);
    } finally {
      if (!requisicao.signal.aborted) {
        consulta.current = null;
        setCarregando(false);
      }
    }
  };

  const engrenagem = (
    <button
      ref={botao}
      type="button"
      onClick={() => void abrirEditor()}
      disabled={carregando}
      aria-label="Gerenciar telefones"
      title="Gerenciar telefones"
      className="inline-flex size-6 shrink-0 items-center justify-center rounded text-slate-500 transition-colors hover:bg-slate-200 hover:text-slate-800 focus-visible:ring-2 focus-visible:ring-indigo-500 dark:text-slate-400 dark:hover:bg-slate-700 dark:hover:text-slate-100"
    >
      {carregando ? <Loader2 aria-hidden="true" className="size-3.5 animate-spin" /> : <Settings aria-hidden="true" className="size-3.5" />}
    </button>
  );

  return (
    <div className="flex flex-col">
      {rotulo ? (
        <span className="text-[11px] text-slate-500 dark:text-slate-400">{rotulo}</span>
      ) : null}
      <div className={`flex items-center gap-1.5 ${rotulo ? 'mt-0.5' : ''}`}>
        {numero ? (
          <>
            {whatsAppHabilitado ? (
              <AtalhoTelefoneWhatsApp telefone={numero} aoEnviar={onEnviarWhatsApp}
                className="text-xs font-semibold text-emerald-600 hover:text-emerald-700 dark:text-emerald-400 dark:hover:text-emerald-300 transition-colors flex items-center gap-1"
              >
                {numero}
              </AtalhoTelefoneWhatsApp>
            ) : (
              <span className="text-xs font-semibold text-slate-800 dark:text-slate-200">{numero}</span>
            )}
            {engrenagem}
          </>
        ) : vazio === 'adicionar' ? (
          <button
            ref={botao}
            type="button"
            onClick={() => void abrirEditor()}
            disabled={carregando}
            className="inline-flex items-center gap-1 rounded-lg px-1.5 py-0.5 text-[11px] font-semibold text-indigo-500 transition-colors hover:bg-indigo-50 hover:text-indigo-700 focus-visible:ring-2 focus-visible:ring-indigo-500 dark:hover:bg-indigo-950/30"
          >
            {carregando ? <Loader2 aria-hidden="true" className="size-3.5 animate-spin" /> : <Plus className="h-3.5 w-3.5" />}
            Adicionar
          </button>
        ) : (
          <>
            <span className="text-xs font-semibold text-slate-800 dark:text-slate-200">Telefone não informado</span>
            {engrenagem}
          </>
        )}
      </div>
      {carregando && <span role="status" className="sr-only">Carregando telefones…</span>}
      {erro && (
        <p role="alert" className="mt-1 text-[11px] text-rose-600 dark:text-rose-400">
          Não foi possível carregar os telefones. Tente novamente.
        </p>
      )}
      <GerenciarTelefonesModal
        contato={contato}
        onClose={() => {
          setContato(null);
          botao.current?.focus();
        }}
        onSaved={onSaved}
      />
    </div>
  );
}
