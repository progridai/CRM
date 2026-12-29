import { useEffect, useState } from 'react';
import { listarAtividadesAnteriores, type AtividadeCiclo } from '../../services/negociosService';
import { agruparAtividadesPorCiclo } from './atividadesPorCiclo';

export type AbaAtividadesCiclo = 'atual' | 'anteriores';

export function AbasAtividadesCiclo({ aba, onChange }: {
  aba: AbaAtividadesCiclo;
  onChange: (aba: AbaAtividadesCiclo) => void;
}) {
  return (
    <div role="group" aria-label="Mês de cobrança das atividades" className="flex flex-wrap gap-1">
      {(['atual', 'anteriores'] as const).map(item => (
        <button key={item} type="button" aria-pressed={item === aba}
          onClick={() => onChange(item)}
          className="rounded-lg border border-slate-200 px-2.5 py-1 text-xs font-semibold text-slate-600 aria-pressed:border-indigo-300 aria-pressed:bg-indigo-50 aria-pressed:text-indigo-700 dark:border-slate-700 dark:text-slate-300 dark:aria-pressed:border-indigo-700 dark:aria-pressed:bg-indigo-950 dark:aria-pressed:text-indigo-200">
          {item === 'atual' ? 'Este mês' : 'Meses anteriores'}
        </button>
      ))}
    </div>
  );
}

const periodo = new Intl.DateTimeFormat('pt-BR', { month: 'short', year: 'numeric', timeZone: 'UTC' });
const dataHora = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'short', timeZone: 'America/Sao_Paulo' });

export function ListaAtividadesAnteriores({ atividades }: { atividades: AtividadeCiclo[] }) {
  if (!atividades.length) return <p className="text-xs text-slate-500">Nenhuma atividade nos meses anteriores.</p>;
  return (
    <div className="space-y-3">
      {agruparAtividadesPorCiclo(atividades).map(([mes, itens]) => (
        <section key={mes} className="space-y-2">
          <h4 className="text-xs font-bold capitalize text-slate-700 dark:text-slate-200">
            {periodo.format(new Date(`${mes}-01T00:00:00Z`)).replace('. de ', '/').replace(' de ', '/')}
          </h4>
          <ul className="divide-y divide-slate-200 rounded-lg border border-slate-200 dark:divide-slate-700 dark:border-slate-700">
            {itens.map(item => (
              <li key={item.id} className="space-y-1 p-2.5 text-xs">
                <p className="font-semibold text-slate-800 dark:text-slate-100">{item.titulo}</p>
                <p className="text-slate-600 dark:text-slate-300">Responsável: {item.responsavel || 'Sem responsável'}</p>
                <p className="text-[10px] text-slate-500 dark:text-slate-400">
                  {item.nomeUsuario && `${item.nomeUsuario} · `}{dataHora.format(new Date(item.ocorridoEm))}
                </p>
                {item.descricao && <p className="whitespace-pre-wrap wrap-anywhere text-slate-600 dark:text-slate-300">{item.descricao}</p>}
              </li>
            ))}
          </ul>
        </section>
      ))}
    </div>
  );
}

export function HistoricoAtividadesAnteriores({ negocioId, mesCobranca }: { negocioId: string; mesCobranca: string }) {
  const [dados, setDados] = useState<AtividadeCiclo[]>();
  const [erro, setErro] = useState(false);

  useEffect(() => {
    const consulta = new AbortController();
    listarAtividadesAnteriores(negocioId, mesCobranca, consulta.signal)
      .then(itens => { if (!consulta.signal.aborted) setDados(itens); })
      .catch(() => { if (!consulta.signal.aborted) setErro(true); });
    return () => consulta.abort();
  }, [negocioId, mesCobranca]);

  if (erro) return <p role="alert" className="text-xs text-rose-600">Não foi possível carregar as atividades anteriores.</p>;
  if (!dados) return <p role="status" className="text-xs text-slate-500">Carregando meses anteriores…</p>;
  return <ListaAtividadesAnteriores atividades={dados} />;
}
