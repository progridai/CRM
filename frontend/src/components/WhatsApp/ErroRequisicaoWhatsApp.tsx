import { ErroRequisicaoAviso } from '../Erros/ErroRequisicaoAviso';
import type { ErroWhatsApp } from './erroWhatsApp';

export function ErroRequisicaoWhatsApp({ erro }: { erro: ErroWhatsApp }) {
  return <ErroRequisicaoAviso erro={erro} />;
}
