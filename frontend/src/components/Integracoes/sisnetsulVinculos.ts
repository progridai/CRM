import type { SisnetsulAgente, SisnetsulFila } from '../../services/sisnetsulService';

export function filasDoAgente(filas: SisnetsulFila[], agente?: SisnetsulAgente) {
  return filas.filter(fila => agente?.filas.includes(fila.nome));
}

export function resolverFilaPadrao(filas: SisnetsulFila[], filaPadraoId?: number | null, filaLegada?: string) {
  if (filaPadraoId != null) return filas.find(fila => fila.id === filaPadraoId);
  const correspondentes = filas.filter(fila => fila.nome === filaLegada);
  return correspondentes.length === 1 ? correspondentes[0] : undefined;
}
