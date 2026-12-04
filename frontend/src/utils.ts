export const formatarData = (data: string) =>
  new Date(data.slice(0, 10)).toLocaleDateString('pt-BR', { timeZone: 'UTC' });

const dataHoraSaoPaulo = new Intl.DateTimeFormat('pt-BR', {
  dateStyle: 'short', timeStyle: 'medium', timeZone: 'America/Sao_Paulo',
});
export const formatarDataHoraSaoPaulo = (data: string) => dataHoraSaoPaulo.format(new Date(data));

export const formatCurrency = (value: number) => {
  return new Intl.NumberFormat('pt-BR', {
    style: 'currency',
    currency: 'BRL'
  }).format(value);
};

export function formatarMoedaInput(valor: string): string {
  // Remove tudo que não é dígito
  const soDigitos = valor.replace(/\D/g, '');
  if (!soDigitos) return '';
  const numero = parseInt(soDigitos, 10) / 100;
  return numero.toLocaleString('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

export function parseMoeda(valor: string): number {
  const limpo = valor.replace(/\./g, '').replace(',', '.');
  return parseFloat(limpo) || 0;
}

export const getNameInitial = (name?: string | null) => {
  const normalizedName = name?.trim();

  return normalizedName
    ? normalizedName.charAt(0).toLocaleUpperCase('pt-BR')
    : '?';
};

export interface WhatsAppLinkOptions {
  sisnetsulAtiva?: boolean;
  canalOrigem?: string;
}

export function normalizarTelefoneWhatsApp(telefone: string): string {
  const digitos = telefone.replace(/\D/g, '');
  return digitos.length === 10 || digitos.length === 11 ? `55${digitos}` : digitos;
}

export const getWhatsAppLink = (
  phone: string,
  text?: string,
  options?: WhatsAppLinkOptions,
) => {
  const internationalNumber = normalizarTelefoneWhatsApp(phone);

  if (options?.sisnetsulAtiva && options.canalOrigem?.trim()) {
    const canalOrigem = options.canalOrigem.replace(/\D/g, '');
    return `https://whats.sisnetsul.com.br:4299/chat/${internationalNumber}/${canalOrigem}`;
  }

  const encodedText = text ? encodeURIComponent(text) : '';

  return `https://wa.me/${internationalNumber}${encodedText ? `?text=${encodedText}` : ''}`;
};
