import { isAxiosError } from 'axios';
import { Pencil } from 'lucide-react';
import { useEffect, useId, useRef, useState, type FormEvent, type KeyboardEvent } from 'react';
import { alterarOrigem, listarOrigens, type NegocioDto } from '../../services/negociosService';

interface OrigemDoNegocioProps {
  negocio: NegocioDto;
  podeAlterar: boolean;
  onAtualizado: () => Promise<void>;
}

const normalizarBusca = (texto: string) =>
  texto.trim().normalize('NFD').replace(/\p{M}/gu, '').toLocaleLowerCase('pt-BR').replace(/\s+/g, ' ');

export function OrigemDoNegocio({ negocio, podeAlterar, onAtualizado }: OrigemDoNegocioProps) {
  const [aberto, setAberto] = useState(false);
  const [entrada, setEntrada] = useState('');
  const [lista, setLista] = useState<string[] | null>(null);
  const [falhaLista, setFalhaLista] = useState(false);
  const [buscando, setBuscando] = useState(false);
  const [mostrarOpcoes, setMostrarOpcoes] = useState(true);
  const [destaque, setDestaque] = useState(-1);
  const [erro, setErro] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);
  const enviando = useRef(false);
  const botaoEditar = useRef<HTMLButtonElement>(null);
  const campo = useRef<HTMLInputElement>(null);
  const editorId = useId();
  const listaId = useId();
  const dicaId = useId();

  const origem = entrada.trim();
  const longaDemais = [...origem].length > 150;
  const podeConfirmar = !!origem && !longaDemais && origem !== negocio.origem?.trim();
  const busca = buscando ? normalizarBusca(entrada) : '';
  const opcoes = (lista ?? []).filter(item => normalizarBusca(item).includes(busca));
  const listaVisivel = mostrarOpcoes && opcoes.length > 0;

  useEffect(() => {
    if (!aberto || !podeAlterar) return;
    campo.current?.select();
    const consulta = new AbortController();
    listarOrigens(consulta.signal)
      .then(origens => { if (!consulta.signal.aborted) setLista(origens); })
      .catch(() => { if (!consulta.signal.aborted) setFalhaLista(true); });
    return () => consulta.abort();
  }, [aberto, podeAlterar]);

  function fechar() {
    setAberto(false);
    botaoEditar.current?.focus();
  }

  function abrir() {
    setEntrada(negocio.origem ?? '');
    setLista(null);
    setFalhaLista(false);
    setBuscando(false);
    setMostrarOpcoes(true);
    setDestaque(-1);
    setErro(null);
    setAberto(true);
  }

  function escolher(valor: string) {
    setEntrada(valor);
    setBuscando(false);
    setMostrarOpcoes(false);
    setDestaque(-1);
    setErro(null);
    campo.current?.focus();
  }

  function navegarOpcoes(event: KeyboardEvent<HTMLInputElement>) {
    if (!opcoes.length) return;
    if (event.key === 'Enter' && listaVisivel && destaque >= 0) {
      event.preventDefault();
      escolher(opcoes[destaque]);
      return;
    }
    if (event.key !== 'ArrowUp' && event.key !== 'ArrowDown') return;

    event.preventDefault();
    const proximo = event.key === 'ArrowDown'
      ? (destaque + 1) % opcoes.length
      : (destaque > 0 ? destaque - 1 : opcoes.length - 1);
    setMostrarOpcoes(true);
    setDestaque(proximo);
    document.getElementById(`${listaId}-${proximo}`)?.scrollIntoView({ block: 'nearest' });
  }

  async function confirmar(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!podeAlterar || !podeConfirmar || enviando.current) return;

    enviando.current = true;
    setSalvando(true);
    setErro(null);
    try {
      await alterarOrigem(negocio.publicId, origem);
      await onAtualizado();
    } catch (error) {
      const resposta = isAxiosError<{ message?: string }>(error) ? error.response : undefined;
      setErro(resposta?.status === 403
        ? 'Você não tem permissão para alterar o estipulante.'
        : resposta?.data?.message ?? 'Não foi possível alterar o estipulante.');
      return;
    } finally {
      enviando.current = false;
      setSalvando(false);
    }

    fechar();
  }

  return (
    <div className="col-span-2 min-w-0">
      <div className="flex items-center gap-1.5">
        <span className="text-[11px] text-slate-500 dark:text-slate-400">Origem</span>
        {podeAlterar && (
          <button
            ref={botaoEditar}
            type="button"
            onClick={aberto ? fechar : abrir}
            disabled={salvando}
            aria-expanded={aberto}
            aria-controls={aberto ? editorId : undefined}
            aria-label="Alterar estipulante do negócio"
            title="Alterar estipulante do negócio"
            className="inline-flex size-6 shrink-0 items-center justify-center rounded text-slate-500 transition-colors hover:bg-slate-200 hover:text-slate-800 focus-visible:ring-2 focus-visible:ring-indigo-500 dark:text-slate-400 dark:hover:bg-slate-700 dark:hover:text-slate-100"
          >
            <Pencil aria-hidden="true" className="size-3.5" />
          </button>
        )}
      </div>
      <span className="mt-0.5 block wrap-anywhere text-xs font-medium leading-5 text-slate-800 dark:text-slate-200">
        {negocio.origem || '—'}
      </span>
      {podeAlterar && aberto && (
        <form
          id={editorId}
          onSubmit={confirmar}
          onKeyDown={event => {
            if (event.key !== 'Escape' || salvando) return;
            event.stopPropagation();
            fechar();
          }}
          className="mt-2 flex flex-col gap-2 rounded-lg border border-slate-200 bg-white p-2.5 dark:border-slate-700 dark:bg-slate-900"
        >
          <label className="flex flex-col gap-1 text-xs font-medium text-slate-600 dark:text-slate-300">
            Estipulante
            <input
              ref={campo}
              role="combobox"
              aria-autocomplete="list"
              aria-expanded={listaVisivel}
              aria-controls={listaVisivel ? listaId : undefined}
              aria-activedescendant={listaVisivel && destaque >= 0 ? `${listaId}-${destaque}` : undefined}
              aria-describedby={dicaId}
              aria-invalid={longaDemais}
              autoFocus
              autoComplete="off"
              disabled={salvando}
              value={entrada}
              onChange={event => {
                setEntrada(event.target.value);
                setErro(null);
                setBuscando(true);
                setMostrarOpcoes(true);
                setDestaque(-1);
              }}
              onClick={() => setMostrarOpcoes(true)}
              onKeyDown={navegarOpcoes}
              placeholder="Buscar ou digitar estipulante"
              className="min-w-0 rounded-md border border-slate-200 bg-white p-1.5 text-sm text-slate-800 focus-visible:ring-2 focus-visible:ring-indigo-500 dark:border-slate-700 dark:bg-slate-800 dark:text-slate-100"
            />
          </label>
          <p id={dicaId} className="text-xs text-slate-500 dark:text-slate-400">
            Escolha um estipulante da lista ou digite um novo.
          </p>
          {listaVisivel && (
            <div id={listaId} role="listbox" aria-label="Estipulantes existentes"
              className="max-h-36 overflow-y-auto rounded-md border border-slate-200 p-1 dark:border-slate-700">
              {opcoes.map((opcao, indice) => (
                <button
                  key={opcao}
                  id={`${listaId}-${indice}`}
                  type="button"
                  role="option"
                  tabIndex={-1}
                  aria-selected={indice === destaque}
                  disabled={salvando}
                  onClick={() => escolher(opcao)}
                  className="block w-full cursor-pointer wrap-anywhere rounded px-2 py-1 text-left text-xs text-slate-700 hover:bg-indigo-50 aria-selected:bg-indigo-50 dark:text-slate-200 dark:hover:bg-indigo-950 dark:aria-selected:bg-indigo-950"
                >
                  {opcao}
                </button>
              ))}
            </div>
          )}
          {falhaLista && <p role="status" className="text-xs text-slate-500 dark:text-slate-400">Não foi possível carregar a lista.</p>}
          {!falhaLista && lista === null && <p role="status" className="text-xs text-slate-500 dark:text-slate-400">Carregando estipulantes…</p>}
          {mostrarOpcoes && lista !== null && opcoes.length === 0 && (
            <p role="status" className="text-xs text-slate-500 dark:text-slate-400">Nenhum estipulante encontrado.</p>
          )}
          {longaDemais && <p role="alert" className="text-xs text-rose-600 dark:text-rose-400">Use até 150 caracteres.</p>}
          {erro && <p role="alert" className="text-xs text-rose-600 dark:text-rose-400">{erro}</p>}
          <div className="flex justify-end gap-1">
            <button type="button" onClick={fechar} disabled={salvando} className="rounded px-2 py-1 text-xs text-slate-600 dark:text-slate-300">
              Cancelar
            </button>
            <button type="submit" disabled={!podeConfirmar || salvando}
              className="rounded bg-indigo-600 px-2 py-1 text-xs font-semibold text-white hover:bg-indigo-700 disabled:opacity-50">
              {salvando ? 'Salvando…' : 'Confirmar'}
            </button>
          </div>
        </form>
      )}
    </div>
  );
}
