import { normalizarTelefoneWhatsApp } from '../../utils.ts';
import type { WhatsAppTelefoneDto, WhatsAppTelefoneSelecionado } from '../../services/whatsappService';

export function tituloEnvioRapido(referencia?: string, nomeCliente?: string): string {
  const identificacao = referencia?.trim() || nomeCliente?.trim() || 'Negócio';
  return `Envio rápido - ${identificacao.replace(/\s+/g, ' ')}`
    .slice(0, 200).replace(/[\uD800-\uDBFF]$/, '').trimEnd();
}

export function telefonesMarcados(
  telefones: WhatsAppTelefoneDto[], escolha: WhatsAppTelefoneSelecionado[] | null, telefoneInicial?: string,
): WhatsAppTelefoneSelecionado[] {
  if (telefoneInicial !== undefined) {
    const numero = normalizarTelefoneWhatsApp(telefoneInicial);
    const telefone = telefones.find(item => numero && item.numero === numero && !item.motivo);
    return telefone ? [{ id: telefone.id, numero }] : [];
  }

  return telefones.flatMap(({ id, principal, numero, motivo }) => {
    if (!numero || motivo) return [];
    if (escolha === null ? principal : escolha.some(item => item.id === id && item.numero === numero)) {
      return [{ id, numero }];
    }
    return [];
  });
}

export function bloqueioDestinatarioRapido(telefones: WhatsAppTelefoneDto[], marcados: number): string | undefined {
  if (!telefones.length) return 'O cliente não tem telefone cadastrado.';
  if (!telefones.some(item => item.numero && !item.motivo)) return 'O cliente não tem um número válido para WhatsApp.';
  if (marcados === 0) return 'Marque pelo menos um número para enviar.';
  if (marcados > 10) return 'Marque até 10 números para enviar.';
}
