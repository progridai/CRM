import { useState } from 'react';
import { Bell } from 'lucide-react';
import { Link } from 'react-router-dom';
import { useAlertasSisnetsul } from '../hooks/useAlertasSisnetsul';
import { ErroRequisicaoAviso } from './Erros/ErroRequisicaoAviso';
import { dataRespostaSisnetsul, linkNegocioDoAlerta } from './Negocios/alertasSisnetsul';

export function NotificacoesSisnetsul() {
  const [aberto, setAberto] = useState(false);
  const { alertas, erro } = useAlertasSisnetsul(false);

  return (
    <div className="relative" onKeyDown={evento => { if (evento.key === 'Escape') setAberto(false); }}
      onBlur={evento => { if (!evento.currentTarget.contains(evento.relatedTarget)) setAberto(false); }}>
      <button type="button" aria-expanded={aberto} title="Respostas da Sisnetsul"
        aria-label={`Respostas da Sisnetsul, ${alertas.length} pendentes`}
        onClick={() => setAberto(atual => !atual)}
        className="relative flex size-7 items-center justify-center rounded-full border border-slate-200 text-slate-600 hover:bg-slate-100 focus-visible:outline-2 focus-visible:outline-indigo-500 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800">
        <Bell aria-hidden="true" className="size-3.5" />
        {alertas.length > 0 && (
          <span aria-hidden="true" className="absolute -right-1 -top-1 min-w-4 rounded-full bg-orange-600 px-1 text-center text-[10px] font-semibold text-white">
            {alertas.length}
          </span>
        )}
      </button>
      {aberto && (
        <section aria-label="Respostas da Sisnetsul"
          className="absolute right-0 z-50 mt-2 w-72 max-w-[85vw] rounded-xl border border-slate-200 bg-white p-2 shadow-xl dark:border-slate-700 dark:bg-slate-900">
          {erro && <ErroRequisicaoAviso erro={erro} />}
          {!erro && alertas.length === 0 && (
            <p className="p-2 text-xs text-slate-500 dark:text-slate-400">Nenhuma resposta pendente.</p>
          )}
          <ul className="max-h-80 overflow-y-auto">
            {alertas.map(alerta => (
              <li key={alerta.id}>
                <Link to={linkNegocioDoAlerta(alerta)} onClick={() => setAberto(false)}
                  className="block rounded-lg px-2 py-2 text-sm hover:bg-orange-50 focus-visible:outline-2 focus-visible:outline-orange-500 dark:hover:bg-orange-950/40">
                  <span className="block font-medium">{alerta.nomeCliente} respondeu</span>
                  <time dateTime={alerta.ocorridoEm} className="text-xs text-slate-500 dark:text-slate-400">
                    {dataRespostaSisnetsul(alerta.ocorridoEm)}
                  </time>
                </Link>
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  );
}
