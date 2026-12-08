import type {
  WhatsAppFonteVariavel, WhatsAppSalvarVariavel, WhatsAppStatusMapeamento, WhatsAppVariavelDeParaDto,
} from '../../services/whatsappService.ts';

export const fontesVariaveis: Record<WhatsAppFonteVariavel, string> = {
  nome_cliente: 'Nome do cliente',
  competencia: 'Competência do negócio',
  todas_competencias: 'Todas as competências em aberto',
  valor_parcela: 'Valor da parcela',
  valor_total: 'Valor total em aberto',
  data_vencimento: 'Data de vencimento',
  seguro: 'Seguro / estipulante',
  referencia: 'Referência do negócio',
  nome_operador: 'Nome de quem envia',
  responsavel: 'Nome do responsável pelo negócio',
  texto_fixo: 'Texto fixo',
  manual: 'Preencher manualmente',
};

export const rotulosMapeamento: Record<WhatsAppStatusMapeamento, string> = {
  confirmado: 'Confirmado', sugerido: 'Sugerido', incompleto: 'Incompleto',
};

export function escolhaInicial(item: WhatsAppVariavelDeParaDto): WhatsAppSalvarVariavel | undefined {
  const fonte = item.configuracao?.fonte ?? item.sugestao;
  return fonte ? { chave: item.chave, fonte, textoFixo: item.configuracao?.textoFixo ?? undefined } : undefined;
}

export function motivoSalvarMapeamento(escolhas: WhatsAppSalvarVariavel[]): string | undefined {
  if (!escolhas.length) return 'Escolha ao menos uma origem.';
  if (escolhas.some(item => item.fonte === 'texto_fixo' && (!item.textoFixo?.trim() || item.textoFixo.trim().length > 1024))) {
    return 'Informe cada texto fixo com até 1.024 caracteres.';
  }
}

export function trechosDePara(texto: string) {
  const trechos: { texto: string; marcador: boolean }[] = [];
  let inicio = 0;
  for (const match of texto.matchAll(/\{\{\s*[a-zA-Z0-9_]+\s*\}\}/g)) {
    trechos.push({ texto: texto.slice(inicio, match.index), marcador: false }, { texto: match[0], marcador: true });
    inicio = match.index + match[0].length;
  }
  trechos.push({ texto: texto.slice(inicio), marcador: false });
  return trechos;
}
