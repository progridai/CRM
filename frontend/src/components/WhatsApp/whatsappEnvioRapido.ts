export function tituloEnvioRapido(referencia?: string, nomeCliente?: string): string {
  const identificacao = referencia?.trim() || nomeCliente?.trim() || 'Negócio';
  return `Envio rápido - ${identificacao.replace(/\s+/g, ' ')}`
    .slice(0, 200).replace(/[\uD800-\uDBFF]$/, '').trimEnd();
}

export function bloqueioDestinatarioRapido(aptos: number, motivoExclusao?: string): string | undefined {
  if (aptos === 0) return motivoExclusao || 'O cliente não está apto a receber a mensagem.';
  if (aptos !== 1) return 'O envio rápido precisa ter apenas um destinatário apto.';
}
