import type { NegocioDto } from '../../services/negociosService';
import { formatCurrency } from '../../utils.ts';
import { formatarPeriodo, getCompetenceValue } from './negociosIndicators.ts';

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

function descreverPeriodos(negocios: readonly NegocioDto[]) {
  const formatarMeses = (meses: string[]) => [...new Set(meses)].sort().map(formatarPeriodo).join(', ');
  const cobranca = formatarMeses(negocios.flatMap(negocio => negocio.mesesCobranca));
  const competenciasSemCobranca = formatarMeses(negocios
    .filter(negocio => !negocio.mesesCobranca.length)
    .map(getCompetenceValue));

  return [
    cobranca && `Cobrança ${cobranca}`,
    competenciasSemCobranca && `Competência ${competenciasSemCobranca} (sem mês de cobrança)`,
  ].filter(Boolean).join(' · ');
}

export function resumirNegociosParaOcultar(negocio: NegocioDto, negociosAtivos: readonly NegocioDto[]) {
  const outros = negociosAtivos.filter(item => item.publicId !== negocio.publicId);

  return {
    este: `${formatCurrency(negocio.valor)} · ${descreverPeriodos([negocio])}`,
    grupo: outros.length ? {
      periodosOutros: descreverPeriodos(outros),
      valorTotal: formatCurrency(outros.reduce((total, item) => total + item.valor, negocio.valor)),
      quantidade: outros.length + 1,
    } : null,
  };
}

export function avisoNegocioOculto(negocio: Pick<NegocioDto, 'oculto' | 'ocultadoManualmente'>) {
  if (!negocio.oculto) return null;
  return negocio.ocultadoManualmente
    ? 'Este negócio foi ocultado manualmente. O envio de WhatsApp e SMS está bloqueado.'
    : 'Este negócio está oculto porque está fora de qualquer carga ativa. O envio de WhatsApp e SMS está bloqueado.';
}
