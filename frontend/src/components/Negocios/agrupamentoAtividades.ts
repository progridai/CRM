import type { AtividadeDto } from '../../services/negociosService';

export interface AtividadeAgrupada {
  atividade: AtividadeDto;
  negocios: string[];
}

export function agruparAtividades(atividades: readonly AtividadeDto[]): AtividadeAgrupada[] {
  const resultado: AtividadeAgrupada[] = [];
  const porChave = new Map<string, { linhas: AtividadeAgrupada[]; porNegocio: Map<string, number> }>();

  for (const atividade of atividades) {
    const { usuarioId, tipo, titulo, descricao, ocorridoEm, negocioPublicId } = atividade;
    const minuto = Math.floor(Date.parse(ocorridoEm) / 60_000);
    if (!usuarioId || !negocioPublicId || !Number.isFinite(minuto)) {
      resultado.push({ atividade, negocios: [negocioPublicId] });
      continue;
    }

    const chave = JSON.stringify([usuarioId, tipo, titulo, descricao ?? '', minuto]);
    const grupo = porChave.get(chave) ?? { linhas: [], porNegocio: new Map<string, number>() };
    porChave.set(chave, grupo);

    // Cada linha representa no máximo uma atividade de cada negócio.
    const indice = grupo.porNegocio.get(negocioPublicId) ?? 0;
    grupo.porNegocio.set(negocioPublicId, indice + 1);
    const linha = grupo.linhas[indice];
    if (linha) {
      linha.negocios.push(negocioPublicId);
    } else {
      const nova = { atividade, negocios: [negocioPublicId] };
      grupo.linhas.push(nova);
      resultado.push(nova);
    }
  }

  return resultado;
}
