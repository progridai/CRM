import { formatarPeriodo } from './negociosIndicators.ts';

export interface FechamentoCobranca {
  mes: string;
  fechadoPor: string;
  fechadoEm: string;
}

const dataSaoPaulo = new Intl.DateTimeFormat('pt-BR', {
  timeZone: 'America/Sao_Paulo',
  day: '2-digit',
  month: '2-digit',
});

export function rotuloMesCobranca(mes: string, fechamentos: FechamentoCobranca[] = [], maisRecente?: string) {
  const periodo = formatarPeriodo(mes);
  const fechamento = fechamentos.find(item => item.mes === mes);
  if (fechamento) {
    return `${periodo} · Fechado para importação em ${dataSaoPaulo.format(new Date(fechamento.fechadoEm))} por ${fechamento.fechadoPor}`;
  }
  return maisRecente && mes < maisRecente ? `${periodo} · Fechado para importação (sem registro)` : periodo;
}

export function avisoFechamentoCobranca(mes: string, mesAFechar: string) {
  return `Ao importar o mês ${formatarPeriodo(mes)}, o mês ${formatarPeriodo(mesAFechar)} será fechado para importação. Você poderá continuar trabalhando normalmente no mês anterior, registrando atividades, movendo negócios entre etapas, dando baixa, editando a observação e trocando o responsável. Esse mês não receberá novas importações.`;
}

export function mesFechamentoAceito(mesAFechar?: string | null, revisao?: string, revisaoAceita?: string) {
  return mesAFechar && revisao && revisaoAceita === revisao ? mesAFechar : undefined;
}
