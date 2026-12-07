export const passosWhatsApp = ['Modelo', 'Variáveis e prévia', 'Todas as mensagens'] as const;

export type PassoWhatsApp = 1 | 2 | 3;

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

export function bloqueioVariaveis(pendentes: string[], emMassa: boolean) {
  if (!pendentes.length) return;
  const campos = pendentes.join(', ');
  return emMassa
    ? `Há clientes sem dados para ${campos}. Confira os cadastros antes de avançar.`
    : `Preencha ${campos} antes de avançar.`;
}
