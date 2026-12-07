/**
 * Cor fixa do círculo com a inicial do cobrador (responsável) nos negócios.
 *
 * A cor vem de um hash do identificador do cobrador (operadorId), nunca do nome
 * nem da posição dele numa lista. Assim o mesmo cobrador tem sempre a mesma cor,
 * em qualquer tela, e ela não muda quando outros cobradores entram ou saem.
 * Quando o negócio não traz o id, usamos o nome normalizado como reserva.
 */

export interface TomCobrador {
  fundo: string;
  texto: string;
  borda: string;
}

export interface CorCobrador {
  chave: string;
  nome: string;
  claro: TomCobrador;
  escuro: TomCobrador;
}

const tom = (fundo: string, texto: string, borda: string): TomCobrador => ({ fundo, texto, borda });

/** 10 cores em tons pastel (claro) e profundos (escuro), todas com contraste ≥ 6:1 entre letra e fundo. */
export const paletaCobradores: readonly CorCobrador[] = [
  { chave: 'azul', nome: 'Azul', claro: tom('#dbeafe', '#1e3a8a', '#93c5fd'), escuro: tom('#1e3a5f', '#bfdbfe', '#3b82f6') },
  { chave: 'turquesa', nome: 'Turquesa', claro: tom('#ccfbf1', '#115e59', '#5eead4'), escuro: tom('#134e4a', '#99f6e4', '#0d9488') },
  { chave: 'violeta', nome: 'Violeta', claro: tom('#ede9fe', '#5b21b6', '#c4b5fd'), escuro: tom('#4c1d95', '#ddd6fe', '#8b5cf6') },
  { chave: 'ambar', nome: 'Âmbar', claro: tom('#fef3c7', '#92400e', '#fcd34d'), escuro: tom('#78350f', '#fde68a', '#d97706') },
  { chave: 'rosa', nome: 'Rosa', claro: tom('#fce7f3', '#9d174d', '#f9a8d4'), escuro: tom('#831843', '#fbcfe8', '#db2777') },
  { chave: 'indigo', nome: 'Índigo', claro: tom('#e0e7ff', '#3730a3', '#a5b4fc'), escuro: tom('#312e81', '#c7d2fe', '#6366f1') },
  { chave: 'lima', nome: 'Lima', claro: tom('#ecfccb', '#3f6212', '#bef264'), escuro: tom('#365314', '#d9f99d', '#65a30d') },
  { chave: 'laranja', nome: 'Laranja', claro: tom('#ffedd5', '#9a3412', '#fdba74'), escuro: tom('#7c2d12', '#fed7aa', '#ea580c') },
  { chave: 'ciano', nome: 'Ciano', claro: tom('#cffafe', '#155e75', '#67e8f9'), escuro: tom('#164e63', '#a5f3fc', '#0891b2') },
  { chave: 'fucsia', nome: 'Fúcsia', claro: tom('#fae8ff', '#86198f', '#f0abfc'), escuro: tom('#701a75', '#f5d0fe', '#c026d3') },
];

/** Negócio sem responsável: cinza neutro, fora da paleta. */
export const corSemCobrador: CorCobrador = {
  chave: 'sem-cobrador',
  nome: 'Sem responsável',
  claro: tom('#f1f5f9', '#475569', '#e2e8f0'),
  escuro: tom('#1e293b', '#cbd5e1', '#334155'),
};

/** FNV-1a de 32 bits. */
export function hashEstavel(texto: string): number {
  let hash = 0x811c9dc5;
  for (let i = 0; i < texto.length; i++) {
    hash ^= texto.charCodeAt(i);
    hash = Math.imul(hash, 0x01000193);
  }
  return hash >>> 0;
}

function normalizarNome(nome?: string | null): string {
  return (nome ?? '').trim().replace(/\s+/g, ' ').toLocaleLowerCase('pt-BR');
}

/** Chave usada no hash: `id:<operadorId>` quando há id; senão `nome:<nome normalizado>`; null sem responsável. */
export function chaveCobrador(operadorId?: number | null, nomeOperador?: string | null): string | null {
  if (operadorId != null && Number.isFinite(operadorId)) return `id:${operadorId}`;
  const nome = normalizarNome(nomeOperador);
  return nome ? `nome:${nome}` : null;
}

export function corDoCobrador(operadorId?: number | null, nomeOperador?: string | null): CorCobrador {
  const chave = chaveCobrador(operadorId, nomeOperador);
  if (chave === null) return corSemCobrador;
  return paletaCobradores[hashEstavel(chave) % paletaCobradores.length];
}
