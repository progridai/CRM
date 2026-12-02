import type { ImportacaoRebalanceamentoDto, ParametrosRebalanceamento } from '../../services/importacoesService';
import { formatCurrency } from '../../utils';

const campo = 'rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950';

export function PainelRebalanceamento({ parametros, processando, onChange }: {
  parametros: ParametrosRebalanceamento;
  processando: boolean;
  onChange: (parametros: ParametrosRebalanceamento | null) => void;
}) {
  const percentual = 'percentual' in parametros;
  return <fieldset disabled={processando} className="space-y-3 rounded-xl border border-slate-200 p-3 text-sm dark:border-slate-800">
    <legend className="px-1 font-semibold">Rebalancear clientes</legend>
    <label className="flex items-center gap-2">
      <input type="radio" name="modo-rebalanceamento" checked={parametros.modo === 'equilibrar'}
        onChange={() => onChange({ modo: 'equilibrar' })} /> Equilibrar por valor entre as marcadas
    </label>
    <label className="flex items-center gap-2">
      <input type="radio" name="modo-rebalanceamento" checked={parametros.modo === 'transferir'}
        onChange={() => onChange({ modo: 'transferir', quantidadeClientes: 1 })} /> Transferir para quem está sem carga
    </label>
    {parametros.modo === 'transferir' && <div className="flex flex-wrap items-end gap-2">
      <label className="flex flex-col gap-1">Meta por cobradora sem carga
        <select className={campo} value={percentual ? 'percentual' : 'quantidade'}
          onChange={event => onChange(event.target.value === 'percentual'
            ? { modo: 'transferir', percentual: 10 } : { modo: 'transferir', quantidadeClientes: 1 })}>
          <option value="quantidade">Quantidade de clientes</option>
          <option value="percentual">Percentual do valor da carga</option>
        </select>
      </label>
      <label className="flex flex-col gap-1">{percentual ? 'Percentual (1–50)' : 'Quantidade de clientes'}
        <input className={campo + ' w-32'} type="number" min={1} max={percentual ? 50 : 2_147_483_647} step={1}
          value={(percentual ? parametros.percentual : parametros.quantidadeClientes) || ''}
          onChange={event => {
            const valor = event.target.valueAsNumber || 0;
            onChange(percentual ? { modo: 'transferir', percentual: valor } : { modo: 'transferir', quantidadeClientes: valor });
          }} />
      </label>
    </div>}
    <button type="button" onClick={() => onChange(null)}
      className="inline-flex min-h-9 items-center rounded-xl border border-slate-200 px-4 text-xs font-semibold hover:bg-slate-100 disabled:opacity-50 dark:border-slate-700 dark:hover:bg-slate-800">
      Remover rebalanceamento
    </button>
  </fieldset>;
}

export function ResumoRebalanceamento({ resumo }: { resumo: ImportacaoRebalanceamentoDto }) {
  return <section className="space-y-2 rounded-xl border border-slate-200 p-3 text-sm dark:border-slate-800">
    <h3 className="font-semibold">Prévia do rebalanceamento</h3>
    {resumo.insuficiente && <p className="text-amber-700 dark:text-amber-300">Não há clientes suficientes para rebalancear conforme a configuração.</p>}
    {resumo.houveMovimentos ? <ul className="space-y-1">
      {resumo.movimentos.map((m, indice) => <li key={indice}>
        {m.de} → {m.para} · {m.clientes} {m.clientes === 1 ? 'cliente' : 'clientes'} · {m.negocios} {m.negocios === 1 ? 'negócio' : 'negócios'} · {formatCurrency(m.valor)}
        <span className="block text-xs text-slate-500">{m.outrosNegociosAfetados} {m.outrosNegociosAfetados === 1
          ? 'outro negócio afetado fora da carga' : 'outros negócios afetados fora da carga'}</span>
      </li>)}
    </ul> : <p>Nenhum cliente será transferido.</p>}
    <p className="text-xs text-slate-500">Aplicado somente ao confirmar a importação.</p>
  </section>;
}
