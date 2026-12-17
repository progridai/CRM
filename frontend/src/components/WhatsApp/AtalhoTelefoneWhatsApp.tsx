import type { ReactNode } from 'react';
import { useWhatsAppLink } from '../../hooks/useWhatsAppLink';

export function AtalhoTelefoneWhatsApp({ telefone, aoEnviar, className, children }: {
  telefone: string;
  aoEnviar?: (telefone: string) => void;
  className: string;
  children: ReactNode;
}) {
  const { sisnetsulAtiva, getWhatsAppLink } = useWhatsAppLink();

  if (sisnetsulAtiva && aoEnviar) {
    return <button type="button" className={className} title="Enviar WhatsApp" aria-label={`Enviar WhatsApp para ${telefone}`}
      onClick={evento => { evento.stopPropagation(); aoEnviar(telefone); }}>
      {children}
    </button>;
  }

  return <a href={getWhatsAppLink(telefone)} target="_blank" rel="noopener noreferrer"
    title="Conversar no WhatsApp" aria-label={`Conversar no WhatsApp pelo número ${telefone}`} className={className} onClick={evento => evento.stopPropagation()}>
    {children}
  </a>;
}
