import { getWhatsAppLink } from '../../utils.ts';
import type { SisnetsulAlerta } from '../../services/sisnetsulAlertasService';

const opcoesDataHora = { timeZone: 'America/Sao_Paulo', day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' } as const;
const formatoResposta = new Intl.DateTimeFormat('pt-BR', { ...opcoesDataHora, year: 'numeric' });
const formatoDisparo = new Intl.DateTimeFormat('pt-BR', opcoesDataHora);

export function dataRespostaSisnetsul(data: string) {
  return formatoResposta.format(new Date(data)).replace(',', '');
}

export function detalhesRespostaSisnetsul(alerta: SisnetsulAlerta) {
  return [
    `Cliente respondeu no WhatsApp em ${dataRespostaSisnetsul(alerta.ocorridoEm)}`,
    `Agente: ${alerta.agente ?? 'Não informado'}`,
    `Fila: ${alerta.fila ?? 'Não informada'}`,
    alerta.disparoEm ? `resposta ao disparo de ${formatoDisparo.format(new Date(alerta.disparoEm)).replace(',', '')}` : null,
  ].filter(Boolean).join('\n');
}

export function linkConversaSisnetsul(alerta: SisnetsulAlerta) {
  return getWhatsAppLink(alerta.numero, undefined, { sisnetsulAtiva: true, canalOrigem: alerta.canal });
}

export function linkNegocioDoAlerta(alerta: SisnetsulAlerta) {
  return `/negocios?negocio=${encodeURIComponent(alerta.negocioId)}`;
}

export function agruparAlertasPorNegocio(alertas: SisnetsulAlerta[]) {
  const porNegocio = new Map<string, SisnetsulAlerta>();
  for (const alerta of alertas) {
    const anterior = porNegocio.get(alerta.negocioId);
    if (!anterior || new Date(alerta.ocorridoEm) > new Date(anterior.ocorridoEm)) {
      porNegocio.set(alerta.negocioId, alerta);
    }
  }
  return porNegocio;
}
