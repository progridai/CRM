import { ErroRequisicaoAviso } from '../Erros/ErroRequisicaoAviso';
import { detalharErroRequisicao, type ErroRequisicao } from '../Erros/erroRequisicao';
import { useEffect, useState } from 'react';
import { erroVoip, obterHistoricoVoip, type VoipHistorico } from '../../services/voipService';
import { formatarDataHoraSaoPaulo } from '../../utils';
import { botaoPagina, statusChamada, tamanhoPagina } from './voipHistoricoApresentacao';

export function DiscadorVoipHistorico({ clienteId, tentativas }: { clienteId?: string | null; tentativas: number }) {
  const [aberto, setAberto] = useState(false);

  return (
    <div className="mt-4 space-y-2 border-t border-slate-200 pt-3 text-xs dark:border-slate-800">
      <button
        type="button"
        aria-expanded={aberto}
        onClick={() => setAberto((valor) => !valor)}
        className="font-semibold text-indigo-700 dark:text-indigo-300"
      >
        {aberto ? 'Ocultar' : 'Ver'} histórico de ligações
      </button>
      {aberto && (clienteId
        ? <Historico key={tentativas} clienteId={clienteId} />
        : <p className="text-slate-500">Nenhuma ligação registrada para este cliente.</p>)}
    </div>
  );
}

function Historico({ clienteId }: { clienteId: string }) {
  const [pagina, setPagina] = useState(1);
  const [itens, setItens] = useState<VoipHistorico[] | null>(null);
  const [erro, setErro] = useState<ErroRequisicao | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    obterHistoricoVoip(clienteId, pagina, controller.signal)
      .then((dados) => {
        if (!controller.signal.aborted) setItens(dados);
      })
      .catch((error) => {
        if (!controller.signal.aborted) setErro(detalharErroRequisicao(error, erroVoip(error, 'Falha ao carregar o histórico de ligações.')));
      });
    return () => controller.abort();
  }, [clienteId, pagina]);

  function navegar(novaPagina: number) {
    setItens(null);
    setErro(null);
    setPagina(novaPagina);
  }

  return (
    <>
      {erro && <ErroRequisicaoAviso erro={erro} />}
      {!itens && !erro && <p role="status" className="text-slate-500">Carregando histórico…</p>}
      {itens?.length === 0 && (
        <p className="text-slate-500">
          {pagina === 1 ? 'Nenhuma ligação registrada para este cliente.' : 'Nenhuma ligação nesta página.'}
        </p>
      )}
      {!!itens?.length && (
        <ul className="divide-y divide-slate-100 text-xs dark:divide-slate-800">
          {itens.map((item) => (
            <li key={item.id} className="space-y-1 py-2">
              <p>
                <span className="font-semibold">{statusChamada[item.status]}</span>
                {' · '}{formatarDataHoraSaoPaulo(item.dataHora)}{' · '}{item.cobrador}
              </p>
              <p>Ramal {item.ramal} · Destino {item.destino}</p>
              {item.mensagemErro && <p className="text-rose-700 dark:text-rose-300">{item.mensagemErro}</p>}
            </li>
          ))}
        </ul>
      )}
      {(pagina > 1 || itens?.length === tamanhoPagina) && (
        <div className="flex items-center gap-2">
          <button type="button" className={botaoPagina} disabled={pagina === 1} onClick={() => navegar(pagina - 1)}>Anterior</button>
          <span>Página {pagina}</span>
          <button type="button" className={botaoPagina} disabled={itens?.length !== tamanhoPagina} onClick={() => navegar(pagina + 1)}>Próxima</button>
        </div>
      )}
    </>
  );
}
