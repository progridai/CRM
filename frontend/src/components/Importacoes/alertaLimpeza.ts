import { formatCurrency } from '../../utils.ts';
import type { ImportacaoPlanilhaAnaliseDto, ModoImportacao } from '../../services/importacoesService';

type Alerta = NonNullable<ImportacaoPlanilhaAnaliseDto['alertaLimpeza']>;

export function textosLimpeza(periodo: string, alerta: Alerta, limitado: boolean) {
  const total = formatCurrency(alerta.valorTotal);
  const aberto = formatCurrency(alerta.valorEmAberto);
  return {
    titulo: `Serão EXCLUÍDOS ${alerta.negocios.toLocaleString('pt-BR')} negócios da cobrança ${periodo}, com valor total de ${total} (${aberto} em aberto).`,
    aviso: limitado
      ? 'A planilha substituirá os vínculos importados dos estipulantes selecionados. Os demais estipulantes manterão seus vínculos, e os cadastros manuais serão preservados.'
      : 'A planilha substituirá os vínculos importados do mês. Os cadastros manuais serão preservados.',
    orientacao: 'Para mexer só nos clientes da planilha, use a opção Substituir.',
    checkbox: `Entendi que os negócios acima serão excluídos da cobrança ${periodo}.`,
  };
}

export function confirmacaoImportacao(
  modo: ModoImportacao,
  analise: Pick<ImportacaoPlanilhaAnaliseDto, 'revisao' | 'alertaLimpeza' | 'mesAFechar'> | null,
  revisaoLimpezaAceita: string | undefined,
  mesFechamentoAceito: string | undefined,
) {
  const limpezaAceita = modo === 'limpar' && analise?.alertaLimpeza && analise.revisao &&
    analise.revisao === revisaoLimpezaAceita ? analise.revisao : undefined;
  return {
    limpezaAceita,
    bloqueada: (modo === 'limpar' && !limpezaAceita) || Boolean(analise?.mesAFechar && !mesFechamentoAceito),
  };
}
