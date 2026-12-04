import type { WhatsAppImportacaoTemplatesDto } from '../../services/whatsappService.ts';

export function formatarResultadoImportacaoTemplates(resultado: WhatsAppImportacaoTemplatesDto): string {
  const { inseridos, atualizados, ignorados, mensagem } = resultado;
  const formatar = (quantidade: number) => quantidade.toLocaleString('pt-BR');
  const resumo = `${formatar(inseridos)} inseridos, ${formatar(atualizados)} atualizados e ${formatar(ignorados)} ignorados.`;
  return mensagem?.trim() ? `${resumo} ${mensagem.trim()}` : resumo;
}
