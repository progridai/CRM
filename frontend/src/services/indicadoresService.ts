import type { FechamentoCobranca } from '../components/Negocios/fechamentoCobranca';
import { api } from './api';

export type AbaIndicadores = 'visao-geral' | 'estipulantes' | 'diario' | 'produtividade' | 'etiquetas';

export interface IndicadoresFiltro {
  inicio: string;
  fim: string;
  estipulante: string;
  apolice: string;
  cobrador: string;
  etiqueta: string;
  competencia: string;
  mesCobranca: string;
  etapas: string[];
}

export interface IndicadoresOpcao {
  valor: string;
  nome: string;
}

interface OpcoesIndicadores {
  estipulantes: IndicadoresOpcao[];
  apolices: IndicadoresOpcao[];
  cobradores: IndicadoresOpcao[];
  etiquetas: IndicadoresOpcao[];
  competencias: number[];
  mesesCobranca: string[];
  fechamentos?: FechamentoCobranca[];
}

export interface TotaisIndicadores {
  carteira: number;
  recuperado: number;
  pendente: number;
  encerradoSemPagamento: number;
  percentualRecuperacao: number | null;
  meta: number;
  atingimentoMeta: number | null;
  ticketMedio: number | null;
  negocios: number;
  quitados: number;
  boletos: number;
  prazoInicial: string | null;
  prazoFinal: string | null;
  semPrazo: number;
}

export interface MetaEstipulante {
  valor: number | null;
  percentual: number | null;
  prazo: string | null;
}

export interface GrupoIndicadores {
  chave: string;
  nome: string;
  totais: TotaisIndicadores;
  participacao: number | null;
  apolices: GrupoIndicadores[];
  metaEspecifica: MetaEstipulante | null;
  diasParaMeta: number | null;
}

export interface DiaIndicadores {
  data: string;
  carteira: number;
  recuperado: number;
  contatos: number;
  quitados: number;
}

export interface ContatosIndicadores {
  ligacao: number;
  whatsApp: number;
  sms: number;
  total: number;
}

interface ProdutividadeIndicadores {
  cobradorId: number | null;
  cobrador: string;
  totais: TotaisIndicadores;
  contatos: ContatosIndicadores;
}

interface NegocioIndicadores {
  publicId: string;
  nomeCliente: string;
  referencia: string | null;
  etapa: string;
  cobrador: string;
  estipulante: string;
  apolice: string;
  competencia: number;
  valor: number;
  etiqueta: string | null;
  liberadoEm: string;
}

export interface RelatorioIndicadores {
  inicio: string | null;
  corte: string;
  metaPercentual: number;
  totais: TotaisIndicadores;
  contatos: ContatosIndicadores;
  estipulantesAtendidos: number;
  cobradores: number;
  opcoes: OpcoesIndicadores;
  grupos: GrupoIndicadores[];
  dias: DiaIndicadores[];
  totaisDiarios: Omit<DiaIndicadores, 'data'>;
  produtividade: ProdutividadeIndicadores[];
  negocios: NegocioIndicadores[];
  pagina: number;
  totalPaginas: number;
  mesCobranca: string;
}

function parametros(aba: AbaIndicadores, filtro: IndicadoresFiltro) {
  return {
    inicio: filtro.inicio || undefined,
    fim: filtro.fim || undefined,
    estipulante: filtro.estipulante || undefined,
    apolice: filtro.apolice || undefined,
    cobrador: filtro.cobrador || undefined,
    etiqueta: filtro.etiqueta || undefined,
    competencia: filtro.competencia || undefined,
    mesCobranca: filtro.mesCobranca,
    etapas: aba === 'etiquetas' && filtro.etapas.length > 0 ? filtro.etapas.join(',') : undefined,
  };
}

export async function consultarIndicadores(aba: AbaIndicadores, filtro: IndicadoresFiltro, pagina: number, signal: AbortSignal) {
  const { data } = await api.get<RelatorioIndicadores>(`/api/indicadores/${aba}`, {
    params: { ...parametros(aba, filtro), pagina },
    signal,
  });
  return data;
}

export async function exportarIndicadores(aba: AbaIndicadores, filtro: IndicadoresFiltro, corte: string) {
  const { data } = await api.get<Blob>(`/api/indicadores/${aba}/excel`, {
    params: parametros(aba, filtro),
    responseType: 'blob',
  });
  const url = URL.createObjectURL(data);
  const link = document.createElement('a');
  link.href = url;
  link.download = `indicadores-${aba}-${corte}.xlsx`;
  link.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

export async function salvarMetaIndicadores(percentual: number) {
  await api.put('/api/indicadores/meta', { percentual });
}


export async function salvarMetaEstipulante(chaveEmpresa: string, mesCobranca: string, meta: MetaEstipulante) {
  await api.put('/api/indicadores/meta-estipulante', { chaveEmpresa, mesCobranca, ...meta });
}

export async function removerMetaEstipulante(chaveEmpresa: string, mesCobranca: string) {
  await api.delete('/api/indicadores/meta-estipulante', { params: { chaveEmpresa, mesCobranca } });
}
