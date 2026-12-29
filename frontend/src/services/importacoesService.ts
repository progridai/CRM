import { api } from './api';

export type StatusLogImportacao = 'sucesso' | 'vinculado' | 'nao_importado';

export interface ImportacaoNegociosLogDto {
  ordem: number;
  aba: string;
  linha: number;
  status: StatusLogImportacao;
  mensagem: string;
  nome?: string;
  cpf?: string;
  referencia?: string;
  valor?: number;
  competencia: { mes: number; ano: number } | null;
  competenciaTexto: string;
  alertas: string[];
  clienteNaoEncontrado: boolean;
  cpfParaCadastro: string | null;
  clienteChave: string | null;
}

export interface ImportacaoNegociosResultadoDto {
  arquivo: string;
  mesCobranca: number;
  anoCobranca: number;
  abasLidas: string[];
  totalLinhas: number;
  inseridos: number;
  vinculados: number;
  naoImportados: number;
  valorImportado: number;
  logs: ImportacaoNegociosLogDto[];
  pendenciaGerada: ImportacaoPendenciaArquivoDto | null;
}

export interface ImportacaoPendenciaArquivoDto {
  codigo: string;
  nomeArquivo: string;
  quantidadeLinhas: number;
}

export interface ImportacaoPendenciaLoteDto extends ImportacaoPendenciaArquivoDto {
  criadoEm: string;
  usuarioNome: string | null;
  arquivoOrigem: string | null;
  dataOperacaoOrigem: string;
}

export interface ImportacaoApoliceDto {
  chave: string;
  rotulo: string;
  origens: string[];
  quantidadeNegocios: number;
  datasFimAtuais: string[];
}

export interface ImportacaoPlanilhaAnaliseDto {
  arquivo: string;
  competencias: { mes: number; ano: number }[];
  abasLidas: string[];
  totalLinhas: number;
  valorEncontrado: number;
  valorTotal: number;
  novos: number;
  existentes: number;
  rejeitados: number;
  semDistribuicao: number;
  vinculosEncerrados: number;
  logs: ImportacaoNegociosLogDto[];
  cobradoras: { id: number; nome: string }[];
  distribuicao: {
    cobradoraId: number | null;
    nome: string;
    clientes: number;
    negocios: number;
    valorTotal: number;
    existentes: number;
    planilha: number;
    distribuidos: number;
    rebalanceados: number;
  }[];
  apolices: ImportacaoApoliceDto[];
  estipulantes: { chave: string; nome: string; quantidadeLinhas: number }[];
  rebalanceamento: ImportacaoRebalanceamentoDto | null;
  revisao: string;
  mesAFechar?: string | null;
  alertaLimpeza?: { negocios: number; valorTotal: number; valorEmAberto: number } | null;
}

export type ParametrosRebalanceamento = { modo: 'equilibrar' } |
  { modo: 'transferir'; quantidadeClientes: number } | { modo: 'transferir'; percentual: number };

export interface ImportacaoRebalanceamentoDto {
  houveMovimentos: boolean;
  insuficiente: boolean;
  movimentos: { de: string; para: string; clientes: number; negocios: number; valor: number; outrosNegociosAfetados: number }[];
}

export type ModoImportacao = 'adicionar' | 'substituir' | 'limpar' | 'pendencias';

export type EscopoSubstituicao =
  | { tipo: 'estipulantes'; estipulantes: string[] }
  | { tipo: 'mes_inteiro' };

export interface ImportarNegociosParametros {
  arquivo: File;
  mesCobranca: number;
  anoCobranca: number;
  modo: ModoImportacao;
  participantes: number[];
  clientesSelecionados?: string[];
  codigoPendencia?: string;
  rebalanceamento?: ParametrosRebalanceamento;
  escopoSubstituicao?: EscopoSubstituicao;
  revisao?: string;
  mesFechamentoAceito?: string;
  revisaoLimpezaAceita?: string;
  datasFimCobranca?: Record<string, string>;
  onProgress?: (percentual: number) => void;
}

export type TipoOperacaoImportacao = 'IMPORTACAO' | 'EXCLUSAO_COMPETENCIA';
export type ResultadoOperacaoImportacao = 'SUCESSO' | 'ERRO';

export interface ImportacaoOperacaoDto {
  publicId: string;
  tipoOperacao: TipoOperacaoImportacao;
  mesCobranca: number | null;
  anoCobranca: number | null;
  competenciaLegadoMes: number | null;
  competenciaLegadoAno: number | null;
  nomeArquivo?: string;
  usuarioId?: number;
  usuarioNome?: string;
  dataHora: string;
  quantidadeRegistros: number;
  quantidadeInseridos: number;
  quantidadeVinculados: number;
  quantidadeAtualizados: number;
  quantidadeExcluidos: number;
  valorTotal: number;
  resultado: ResultadoOperacaoImportacao;
  mensagem?: string;
  dadosAdicionais?: string;
  codigoPendenciaReimportada: string | null;
  pendenciaGerada: ImportacaoPendenciaArquivoDto | null;
}

export interface MesCobrancaResumoDto {
  mesCobranca: number;
  anoCobranca: number;
  quantidade: number;
  valorTotal: number;
  pendenciasAbertas: number;
}

function criarFormulario(parametros: ImportarNegociosParametros) {
  const formData = new FormData();
  formData.append('arquivo', parametros.arquivo);
  formData.append('mesCobranca', String(parametros.mesCobranca));
  formData.append('anoCobranca', String(parametros.anoCobranca));
  formData.append('modo', parametros.modo);
  parametros.participantes.forEach((id) => formData.append('participantes', String(id)));
  if (parametros.clientesSelecionados !== undefined) {
    formData.append('clientesSelecionados', JSON.stringify(parametros.clientesSelecionados));
  }
  if (parametros.revisao) formData.append('revisao', parametros.revisao);
  if (parametros.mesFechamentoAceito) formData.append('mesFechamentoAceito', parametros.mesFechamentoAceito);
  if (parametros.revisaoLimpezaAceita) formData.append('revisaoLimpezaAceita', parametros.revisaoLimpezaAceita);
  if (parametros.codigoPendencia) formData.append('codigoPendencia', parametros.codigoPendencia);
  if (parametros.rebalanceamento) formData.append('rebalanceamento', JSON.stringify(parametros.rebalanceamento));
  if (parametros.escopoSubstituicao) formData.append('escopoSubstituicao', JSON.stringify(parametros.escopoSubstituicao));
  if (parametros.datasFimCobranca) formData.append('datasFimCobranca', JSON.stringify(parametros.datasFimCobranca));
  return formData;
}

export async function importarNegocios(
  parametros: ImportarNegociosParametros,
): Promise<ImportacaoNegociosResultadoDto> {
  const { data } = await api.post<ImportacaoNegociosResultadoDto>(
    '/api/importacoes/negocios',
    criarFormulario(parametros),
    {
      headers: { 'Content-Type': 'multipart/form-data' },
      onUploadProgress: (event) => {
        if (!parametros.onProgress || !event.total) return;
        parametros.onProgress(Math.min(95, Math.round((event.loaded / event.total) * 100)));
      },
    },
  );

  parametros.onProgress?.(100);
  return data;
}

export async function analisarPlanilhaNegocios(
  parametros: ImportarNegociosParametros,
): Promise<ImportacaoPlanilhaAnaliseDto> {
  const { data } = await api.post<ImportacaoPlanilhaAnaliseDto>(
    '/api/importacoes/negocios/analisar',
    criarFormulario(parametros),
    {
      headers: { 'Content-Type': 'multipart/form-data' },
      onUploadProgress: (event) => {
        if (!parametros.onProgress || !event.total) return;
        parametros.onProgress(Math.min(95, Math.round((event.loaded / event.total) * 100)));
      },
    },
  );

  parametros.onProgress?.(100);
  return data;
}

export async function listarHistoricoImportacoes(
  limite = 100,
): Promise<ImportacaoOperacaoDto[]> {
  const { data } = await api.get<ImportacaoOperacaoDto[]>('/api/importacoes/historico', {
    params: { limite },
  });
  return data;
}

export async function consultarResumoMesCobranca(
  ano: number,
  mes: number,
): Promise<MesCobrancaResumoDto> {
  const { data } = await api.get<MesCobrancaResumoDto>(
    `/api/importacoes/meses-cobranca/${ano}/${mes}/resumo`,
  );
  return data;
}

export async function listarPendenciasImportacao(ano: number, mes: number, signal?: AbortSignal) {
  const { data } = await api.get<ImportacaoPendenciaLoteDto[]>('/api/importacoes/pendencias', {
    params: { ano, mes }, signal,
  });
  return data;
}

export async function baixarPlanilhaPendencias(lote: ImportacaoPendenciaArquivoDto) {
  const { data } = await api.get<Blob>(`/api/importacoes/pendencias/${encodeURIComponent(lote.codigo)}/arquivo`, { responseType: 'blob' });
  const url = URL.createObjectURL(data);
  const link = document.createElement('a');
  link.href = url;
  link.download = lote.nomeArquivo;
  link.click();
  URL.revokeObjectURL(url);
}

export async function descartarPendenciaImportacao(codigo: string) {
  await api.post(`/api/importacoes/pendencias/${encodeURIComponent(codigo)}/descartar`);
}
