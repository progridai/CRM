const ALERTAS_ALTERADOS = 'crm:sisnetsul-alertas-alterados';

type Navegador = Pick<Window, 'addEventListener' | 'removeEventListener' | 'setInterval' | 'clearInterval'>;

export function avisarAlteracaoAlertasSisnetsul(destino: EventTarget = window) {
  destino.dispatchEvent(new Event(ALERTAS_ALTERADOS));
}

export function avisarEnvioWhatsAppAceito(status: string, destino: EventTarget = window) {
  if (status === 'aceito_fornecedor') avisarAlteracaoAlertasSisnetsul(destino);
}

export function observarAlertasSisnetsul(atualizar: () => void, navegador: Navegador = window) {
  atualizar();
  const timer = navegador.setInterval(atualizar, 30_000);
  navegador.addEventListener('focus', atualizar);
  navegador.addEventListener(ALERTAS_ALTERADOS, atualizar);
  return () => {
    navegador.clearInterval(timer);
    navegador.removeEventListener('focus', atualizar);
    navegador.removeEventListener(ALERTAS_ALTERADOS, atualizar);
  };
}
