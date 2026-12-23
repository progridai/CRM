import type { ClienteObservacao } from '../../services/contatosService';
import { formatarDataHoraSaoPaulo } from '../../utils.ts';

export const LIMITE_OBSERVACAO_CLIENTE = 2000;

export function textoDaObservacao(entrada: string) {
  return entrada.trim() || null;
}

export function observacaoPodeSalvar(entrada: string, observacao?: ClienteObservacao | null) {
  return entrada.trim().length <= LIMITE_OBSERVACAO_CLIENTE
    && textoDaObservacao(entrada) !== (observacao?.texto ?? null);
}

export function autoriaDaObservacao(observacao: ClienteObservacao) {
  const data = formatarDataHoraSaoPaulo(observacao.atualizadoEm);
  return observacao.atualizadoPor
    ? `Editada por ${observacao.atualizadoPor} em ${data}`
    : `Editada em ${data}`;
}
