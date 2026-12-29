import { formatCurrency } from '../../utils';
import { formatarPeriodo } from '../Negocios/negociosIndicators';
import { X } from 'lucide-react';
import { useEffect, useId, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { obterContatoPorCliente, type ClienteObservacao, type ContatoDto } from '../../services/contatosService';
import { ObservacaoDoCliente } from './ObservacaoDoCliente';

interface Props {
  contato: ContatoDto;
  nome: string;
  documento: string;
  mesCobranca?: string;
  rotuloMes?: string;
  onClose: () => void;
  onObservacaoSalva: (observacao: ClienteObservacao | null) => void;
}

export function DetalhesClienteModal({ contato, nome, documento, mesCobranca, rotuloMes, onClose, onObservacaoSalva }: Props) {
  const dialog = useRef<HTMLDialogElement>(null);
  const titulo = useId();

  useEffect(() => {
    const elemento = dialog.current;
    elemento?.showModal();
    return () => elemento?.close();
  }, []);

  const [parcelas, setParcelas] = useState<ContatoDto['parcelasAbertas']>();
  const [erroParcelas, setErroParcelas] = useState(false);
  useEffect(() => {
    const consulta = new AbortController();
    obterContatoPorCliente(contato.clientePublicId, consulta.signal, mesCobranca)
      .then(dados => { if (!consulta.signal.aborted) setParcelas(dados.parcelasAbertas ?? []); })
      .catch(() => { if (!consulta.signal.aborted) setErroParcelas(true); });
    return () => consulta.abort();
  }, [contato.clientePublicId, mesCobranca]);

  return createPortal(
    <dialog ref={dialog} aria-labelledby={titulo} onCancel={event => { event.preventDefault(); onClose(); }}
      className="m-auto max-h-[calc(100dvh-2rem)] w-[calc(100%-2rem)] max-w-lg overflow-y-auto rounded-2xl border border-slate-200 bg-white p-5 text-slate-900 shadow-xl backdrop:bg-slate-900/45 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100">
      <header className="mb-4 flex items-start justify-between gap-3">
        <div className="min-w-0">
          <h2 id={titulo} className="wrap-anywhere font-display text-lg font-bold">{nome}</h2>
          <p className="text-xs text-slate-500 dark:text-slate-400">{documento}</p>
        </div>
        <button type="button" aria-label="Fechar detalhes do cliente" onClick={onClose}
          className="shrink-0 rounded-lg p-1.5 hover:bg-slate-100 dark:hover:bg-slate-800">
          <X className="size-5" aria-hidden="true" />
        </button>
      </header>
      <p className="mb-4 text-sm text-slate-600 dark:text-slate-300">
        {mesCobranca && `${rotuloMes ?? formatarPeriodo(mesCobranca)} · `}
        {contato.negociosEmAberto ?? 0} negócios em aberto · {formatCurrency(contato.totalEmDebito)}
      </p>
      {erroParcelas && <p role="alert" className="mb-3 text-xs text-rose-600">Não foi possível carregar as parcelas em aberto.</p>}
      {!!parcelas?.length && (
        <ul aria-label="Parcelas em aberto" className="mb-4 max-h-28 divide-y divide-slate-200 overflow-y-auto text-xs dark:divide-slate-700">
          {parcelas.map(parcela => (
            <li key={parcela.publicId} className="flex justify-between gap-2 py-1.5">
              <span>Competência {String(parcela.competenciaMes).padStart(2, '0')}/{parcela.competenciaAno}</span>
              <span>{formatCurrency(parcela.valor)}</span>
            </li>
          ))}
        </ul>
      )}
      <ObservacaoDoCliente clienteId={contato.clientePublicId} observacao={contato.observacaoCliente}
        onSalvo={onObservacaoSalva} mostrarEditor />
    </dialog>,
    document.body,
  );
}
