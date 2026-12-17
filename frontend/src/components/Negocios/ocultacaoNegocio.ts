import type { NegocioDto } from '../../services/negociosService';

export function acaoOcultacaoNegocio(isAdmin: boolean, ocultadoManualmente?: boolean) {
  if (!isAdmin) return null;
  return ocultadoManualmente ? 'Reexibir' : 'Ocultar';
}

export function opcoesParaOcultar(totalAtivos: number) {
  return [
    { todosDoCliente: false, rotulo: 'Ocultar só este' },
    ...(totalAtivos > 1
      ? [{ todosDoCliente: true, rotulo: `Ocultar todos os ${totalAtivos} negócios ativos deste cliente` }]
      : []),
  ];
}

export function avisoNegocioOculto(negocio: Pick<NegocioDto, 'oculto' | 'ocultadoManualmente'>) {
  if (!negocio.oculto) return null;
  return negocio.ocultadoManualmente
    ? 'Este negócio foi ocultado manualmente. O envio de WhatsApp e SMS está bloqueado.'
    : 'Este negócio está oculto porque está fora de qualquer carga ativa. O envio de WhatsApp e SMS está bloqueado.';
}
