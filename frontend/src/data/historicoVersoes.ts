export const rotulosCategorias = {
  novidade: 'Novidade',
  melhoria: 'Melhoria',
  correcao: 'Correção',
} as const;

export type CategoriaVersao = keyof typeof rotulosCategorias;

export interface ItemVersao {
  categoria: CategoriaVersao;
  texto: string;
}

export interface Versao {
  versao: string;
  /** Data de lançamento no formato ISO YYYY-MM-DD. */
  data: string;
  titulo?: string;
  itens: ItemVersao[];
}

// Insira cada nova versão no topo. A tela segue a ordem do arquivo, da mais nova à mais antiga.
export const historicoVersoes: Versao[] = [];

export function obterVersaoAtual(): string | null {
  return historicoVersoes[0]?.versao ?? null;
}

const formatoData = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'long', timeZone: 'UTC' });

export function formatarDataVersao(data: string): string {
  return formatoData.format(new Date(data));
}
