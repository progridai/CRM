import { CalendarDays, CircleCheck, CreditCard, FileText, Mail, MessageCircle, Phone, Settings } from 'lucide-react';
import { opcoesFiltroAtividade, type AtividadeTipo } from './tiposAtividade';
import type { AtividadeDto } from '../../services/negociosService';

export const iconesAtividade = [
  { codigo: 'mensagem', nome: 'Mensagem', Icone: MessageCircle },
  { codigo: 'telefone', nome: 'Telefone', Icone: Phone },
  { codigo: 'pagamento', nome: 'Pagamento', Icone: CreditCard },
  { codigo: 'anotacao', nome: 'Anotação', Icone: FileText },
  { codigo: 'email', nome: 'E-mail', Icone: Mail },
  { codigo: 'sistema', nome: 'Sistema', Icone: Settings },
  { codigo: 'calendario', nome: 'Calendário', Icone: CalendarDays },
  { codigo: 'tarefa', nome: 'Tarefa', Icone: CircleCheck },
];

export const coresAtividade = [
  { codigo: 'indigo', nome: 'Índigo', classe: 'bg-indigo-100 text-indigo-700 dark:bg-indigo-950 dark:text-indigo-300' },
  { codigo: 'azul', nome: 'Azul', classe: 'bg-sky-100 text-sky-700 dark:bg-sky-950 dark:text-sky-300' },
  { codigo: 'verde', nome: 'Verde', classe: 'bg-emerald-100 text-emerald-700 dark:bg-emerald-950 dark:text-emerald-300' },
  { codigo: 'ambar', nome: 'Âmbar', classe: 'bg-amber-100 text-amber-800 dark:bg-amber-950 dark:text-amber-300' },
  { codigo: 'roxo', nome: 'Roxo', classe: 'bg-violet-100 text-violet-700 dark:bg-violet-950 dark:text-violet-300' },
  { codigo: 'rosa', nome: 'Rosa', classe: 'bg-pink-100 text-pink-700 dark:bg-pink-950 dark:text-pink-300' },
  { codigo: 'turquesa', nome: 'Turquesa', classe: 'bg-teal-100 text-teal-700 dark:bg-teal-950 dark:text-teal-300' },
  { codigo: 'cinza', nome: 'Cinza', classe: 'bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-300' },
];

export const classeCampoTipo = 'min-h-9 w-full rounded-lg border border-slate-200 bg-white px-2.5 text-xs text-slate-800 outline-none focus-visible:ring-2 focus-visible:ring-indigo-400 disabled:opacity-60 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100';

export function IconeTipoAtividade({ icone, cor, nome, className = 'size-7' }: {
  icone: string; cor: string; nome: string; className?: string;
}) {
  const Icone = iconesAtividade.find(item => item.codigo === icone)?.Icone ?? FileText;
  const classeCor = coresAtividade.find(item => item.codigo === cor)?.classe ?? coresAtividade.at(-1)?.classe;
  return (
    <span title={nome} className={`inline-flex shrink-0 items-center justify-center rounded-lg ${classeCor} ${className}`}>
      <Icone aria-hidden="true" className="size-1/2" />
    </span>
  );
}

export function SeletorTipoAtividade({ tipos, valor, onChange, desabilitado }: {
  tipos: readonly AtividadeTipo[];
  valor: string;
  onChange: (codigo: string) => void;
  desabilitado?: boolean;
}) {
  return (
    <label className="flex flex-col gap-1 text-xs font-semibold">
      Tipo de atividade
      <select value={valor} onChange={e => onChange(e.target.value)} disabled={desabilitado || !tipos.length}
        required className={classeCampoTipo}>
        <option value="" disabled>{tipos.length ? 'Selecione um tipo' : 'Nenhum tipo disponível'}</option>
        {tipos.map(tipo => <option key={tipo.codigo} value={tipo.codigo}>{tipo.nome}</option>)}
      </select>
    </label>
  );
}

export function FiltroTipoAtividade({ tipos, atividades, valor, onChange }: {
  tipos: readonly AtividadeTipo[];
  atividades: readonly AtividadeDto[];
  valor: string | null;
  onChange: (codigo: string | null) => void;
}) {
  const opcoes = opcoesFiltroAtividade(tipos, atividades);
  const indice = opcoes.findIndex(opcao => opcao.codigo === valor);
  return (
    <label className="flex items-center gap-2 text-xs font-semibold">
      Filtrar atividades
      <select value={indice} onChange={e => onChange(opcoes[Number(e.target.value)]?.codigo ?? null)} className={classeCampoTipo}>
        <option value={-1}>Todos os tipos</option>
        {opcoes.map((tipo, index) => <option key={tipo.codigo} value={index}>{tipo.nome}</option>)}
      </select>
    </label>
  );
}
