export const passosWhatsApp = ['Modelo', 'Variáveis e prévia'] as const;

export type PassoWhatsApp = 1 | 2;

interface EstadoModelo {
  titulo: string;
  carregando: boolean;
  falhou: boolean;
  temModelo: boolean;
  aptos: number;
  restricao?: string;
}

export function bloqueioModelo({ titulo, carregando, falhou, temModelo, aptos, restricao }: EstadoModelo) {
  if (falhou) return 'Confira o erro de preparação antes de avançar.';
  if (carregando) return 'Aguarde a preparação do disparo.';
  if (!temModelo) return 'Escolha um modelo disponível para avançar.';
  if (restricao) return 'Escolha um modelo compatível com o envio em massa.';
  if (aptos === 0) return 'Nenhum destinatário está apto para receber a mensagem.';
  if (!titulo.trim()) return 'Informe o título da campanha.';
}

export function bloqueioPasso(
  passo: PassoWhatsApp, motivoModelo: string | undefined, pendentes: string[], emMassa: boolean,
) {
  if (motivoModelo || passo === 1 || !pendentes.length) return motivoModelo;
  const campos = pendentes.join(', ');
  return emMassa ? `Confira os dados de ${campos} nos cadastros.` : `Preencha ${campos} para enviar.`;
}

export function rotuloClientesSelecionados(quantidade: number): string {
  return quantidade === 1 ? '1 cliente selecionado' : `${quantidade} clientes selecionados`;
}
