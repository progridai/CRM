export const rotulosCategorias = {
  novidade: 'Novidade',
  melhoria: 'Melhoria',
  correcao: 'Correção',
  outros: 'Outros',
} as const;

export type CategoriaVersao = keyof typeof rotulosCategorias;

export interface ImagemVersao {
  src: string;
  legenda?: string;
}

export interface ItemVersao {
  categoria: CategoriaVersao;
  texto: string;
  imagens?: ImagemVersao[];
}

export interface Versao {
  versao?: string;
  /** Data de lançamento no formato ISO YYYY-MM-DD. */
  data: string;
  titulo?: string;
  itens: ItemVersao[];
}

// Insira cada nova entrada no topo. A tela segue a ordem do arquivo, da mais nova à mais antiga.
// Use data ISO YYYY-MM-DD e informe versao apenas se houver um número oficial.
// Categorias dos itens: novidade, melhoria, correcao e outros.
// Guarde os prints em frontend/public/versoes/<data-ISO>/ e adicione em imagens o src /versoes/<data-ISO>/<arquivo> e uma legenda opcional.
export const historicoVersoes: Versao[] = [
  {
    data: '2026-11-26',
    itens: [
      { categoria: 'novidade', texto: 'Listagem de negócios do cliente com totalizador' },
      { categoria: 'novidade', texto: 'Atalho para ver o cadastro do cliente' },
      { categoria: 'novidade', texto: 'Ordenação por prioridade na lista de negócios' },
      { categoria: 'melhoria', texto: 'Melhorias na ordenação dos negócios agrupados' },
      { categoria: 'novidade', texto: 'Filtro de origem permite selecionar mais de uma origem' },
      { categoria: 'melhoria', texto: 'Rolagem com a roda do mouse no Kanban: ao rolar para baixo é possível ver todas as filas' },
      { categoria: 'outros', texto: 'Ajuste no cadastro da Helena' },
      { categoria: 'outros', texto: 'Cadastro da usuária Ymalaia com senha temporária' },
      { categoria: 'outros', texto: 'Cadastro da usuária Elisandra com senha temporária' },
    ],
  },
];

export function obterVersaoAtual(): Versao | null {
  return historicoVersoes[0] ?? null;
}

const formatosData = {
  longo: new Intl.DateTimeFormat('pt-BR', { dateStyle: 'long', timeZone: 'UTC' }),
  curto: new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeZone: 'UTC' }),
};

export function formatarDataVersao(data: string, formato: keyof typeof formatosData = 'longo'): string {
  return formatosData[formato].format(new Date(data));
}
