import { isAxiosError } from 'axios';
import { Pencil } from 'lucide-react';
import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { alterarOperador, type NegocioDto } from '../../services/negociosService';
import { listarUsuarios, type UsuarioDto } from '../../services/usuariosService';
import { getNameInitial } from '../../utils';

interface ResponsavelAtualNegocioProps {
  negocio: NegocioDto;
  podeAlterar: boolean;
  onAtualizado: () => Promise<void>;
}

export function ResponsavelAtualNegocio({ negocio, podeAlterar, onAtualizado }: ResponsavelAtualNegocioProps) {
  const [aberto, setAberto] = useState(false);
  const [usuarios, setUsuarios] = useState<UsuarioDto[] | null>(null);
  const [operadorId, setOperadorId] = useState('');
  const [erro, setErro] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);
  const enviando = useRef(false);
  const botaoEditar = useRef<HTMLButtonElement>(null);
  const editorId = useId();
  const nomeOperador = negocio.nomeOperador?.trim() || 'Sem responsável';

  useEffect(() => {
    if (!aberto || !podeAlterar) return;
    let ativo = true;
    listarUsuarios()
      .then(({ itens }) => { if (ativo) setUsuarios(itens); })
      .catch(() => { if (ativo) setErro('Não foi possível carregar os responsáveis.'); });
    return () => { ativo = false; };
  }, [aberto, podeAlterar]);

  const fechar = () => {
    setAberto(false);
    botaoEditar.current?.focus();
  };

  const abrir = () => {
    setUsuarios(null);
    setOperadorId('');
    setErro(null);
    setAberto(true);
  };

  const destino = usuarios?.find(usuario => String(usuario.usuarioId) === operadorId);
  const podeConfirmar = destino != null && destino.usuarioId !== negocio.operadorId;

  const confirmar = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!podeAlterar || !podeConfirmar || enviando.current) return;

    enviando.current = true;
    setSalvando(true);
    setErro(null);
    try {
      await alterarOperador(negocio.publicId, destino.usuarioId);
    } catch (error) {
      const resposta = isAxiosError<{ message?: string }>(error) ? error.response : undefined;
      setErro(resposta?.status === 403
        ? 'Você não tem permissão para alterar o responsável.'
        : resposta?.data?.message ?? 'Não foi possível alterar o responsável.');
      return;
    } finally {
      enviando.current = false;
      setSalvando(false);
    }

    fechar();
    await onAtualizado();
  };

  return (
    <div className="flex min-w-0 flex-col">
      <span className="text-[11px] text-slate-500 dark:text-slate-400">Responsável Atual</span>
      <div className="mt-0.5 flex items-center gap-1.5">
        <div
          className="flex h-4 w-4 shrink-0 items-center justify-center rounded-full border border-indigo-200 bg-indigo-100 text-[9px] font-bold text-indigo-700"
          title={`Responsável: ${nomeOperador}`}
        >
          {getNameInitial(negocio.nomeOperador)}
        </div>
        <span className="break-words text-xs font-medium text-slate-800 dark:text-slate-200">{nomeOperador}</span>
        {podeAlterar && (
          <button
            ref={botaoEditar}
            type="button"
            onClick={aberto ? fechar : abrir}
            disabled={salvando}
            aria-expanded={aberto}
            aria-controls={aberto ? editorId : undefined}
            aria-label="Alterar responsável"
            title="Alterar responsável"
            className="inline-flex size-6 shrink-0 items-center justify-center rounded text-slate-500 transition-colors hover:bg-slate-200 hover:text-slate-800 focus-visible:ring-2 focus-visible:ring-indigo-500 dark:text-slate-400 dark:hover:bg-slate-700 dark:hover:text-slate-100"
          >
            <Pencil aria-hidden="true" className="size-3.5" />
          </button>
        )}
      </div>
      {podeAlterar && aberto && (
        <form
          id={editorId}
          onSubmit={confirmar}
          onKeyDown={event => {
            if (event.key === 'Escape' && !salvando) fechar();
          }}
          className="mt-2 flex min-w-0 flex-col gap-2 rounded-lg border border-slate-200 bg-white p-2 dark:border-slate-700 dark:bg-slate-900"
        >
          {usuarios === null && !erro && <p role="status" className="text-xs text-slate-500">Carregando responsáveis…</p>}
          {usuarios?.length === 0 && <p className="text-xs text-slate-500">Nenhum responsável ativo.</p>}
          {!!usuarios?.length && (
            <label className="flex min-w-0 flex-col gap-1 text-[11px] font-medium text-slate-600 dark:text-slate-300">
              Novo responsável
              <select
                autoFocus
                value={operadorId}
                disabled={salvando}
                onChange={event => {
                  setOperadorId(event.target.value);
                  setErro(null);
                }}
                className="min-w-0 rounded-md border border-slate-200 bg-white p-1.5 text-xs dark:border-slate-700 dark:bg-slate-800"
              >
                <option value="" disabled>Selecione</option>
                {usuarios.map(usuario => (
                  <option key={usuario.usuarioId} value={usuario.usuarioId}>
                    {usuario.nome.trim() || usuario.username.trim() || `Usuário ${usuario.usuarioId}`}
                  </option>
                ))}
              </select>
            </label>
          )}
          {erro && <p role="alert" className="text-[11px] text-rose-600 dark:text-rose-400">{erro}</p>}
          <div className="flex flex-wrap justify-end gap-1">
            <button type="button" onClick={fechar} disabled={salvando} className="rounded px-2 py-1 text-xs text-slate-600 dark:text-slate-300">
              Cancelar
            </button>
            <button
              type="submit"
              disabled={!podeConfirmar || salvando}
              className="rounded bg-indigo-600 px-2 py-1 text-xs font-semibold text-white hover:bg-indigo-700 disabled:opacity-50"
            >
              {salvando ? 'Salvando…' : 'Confirmar'}
            </button>
          </div>
        </form>
      )}
    </div>
  );
}
