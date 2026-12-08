import type { MesesCobrancaDto, NegocioDto } from '../../services/negociosService';
import { normalizarTelefoneWhatsApp } from '../../utils.ts';

export interface GrupoDisparo {
  chave: string;
  cliente: NegocioDto;
  negocios: NegocioDto[];
}

export function negociosDisponiveisParaDisparo(negocios: NegocioDto[]): NegocioDto[] {
  return negocios.filter(negocio => !negocio.oculto);
}

export function agruparNegociosDisparo(negocios: NegocioDto[]): GrupoDisparo[] {
  const grupos = new Map<string, GrupoDisparo>();
  for (const negocio of negocios) {
    const numero = normalizarTelefoneWhatsApp(negocio.telefonePrincipal ?? '');
    const telefone = numero.startsWith('55') && (numero.length === 12 || numero.length === 13) ? numero : '';
    const chave = `${negocio.clientePublicId}:${telefone}`;
    const grupo = grupos.get(chave);
    if (grupo) grupo.negocios.push(negocio);
    else grupos.set(chave, { chave, cliente: negocio, negocios: [negocio] });
  }
  return [...grupos.values()];
}

const formatadorPeriodos = new Intl.ListFormat('pt-BR');

export function formatarCompetenciasDisparo(negocios: NegocioDto[]): string {
  const mesesPorAno = new Map<number, Set<number>>();
  for (const { competenciaAno, competenciaMes } of negocios) {
    const meses = mesesPorAno.get(competenciaAno);
    if (meses) meses.add(competenciaMes);
    else mesesPorAno.set(competenciaAno, new Set([competenciaMes]));
  }
  const periodos = [...mesesPorAno].sort(([a], [b]) => a - b).map(([ano, meses]) => {
    const lista = [...meses].sort((a, b) => a - b).map(mes => String(mes).padStart(2, '0'));
    return `${formatadorPeriodos.format(lista)}/${ano}`;
  });
  return formatadorPeriodos.format(periodos);
}

export function resolverMesCobrancaDisparo(catalogo: MesesCobrancaDto, escolha?: string): string {
  if (escolha === '') return '';
  if (escolha && catalogo.meses.includes(escolha)) return escolha;
  return catalogo.maisRecente ?? catalogo.meses[0] ?? '';
}
