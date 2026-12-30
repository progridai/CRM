import type { FechamentoCobranca } from '../components/Negocios/fechamentoCobranca';
import type { ClienteObservacao } from './contatosService';
import type { EtiquetaNegocio } from '../components/Negocios/etiquetasNegocio';
import { api } from './api';

// ─── DTOs ────────────────────────────────────────────────────────────────────

export interface EtapaDto {
  id: number;
  publicId: string;
  codigo: string;
  nome: string;
  classificacao: string;
  corHex: string | null;
}

export interface NegocioCriadoDto {
  publicId: string;
  nomeCliente: string;
  etapaNome: string;
  etapaCodigo: string;
  valor: number;
  competenciaMes: number;
  competenciaAno: number;
}

export interface CriarNegocioPayload {
  clientePublicId: string;
  valor: number;
  referencia?: string;
  dataVencimento: string; // ISO date format YYYY-MM-DD
  competenciaMes: number;
  competenciaAno: number;
  mesCobranca?: string;
  origem?: string;
  etapaPublicId: string;
  operadorId?: number;
  notas?: string;
}

export interface NegocioDto {
  publicId: string;
  clientePublicId: string;
  idadeCliente?: number | null;
  valor: number;
  referencia?: string;
  competenciaMes: number;
  competenciaAno: number;
  mesesCobranca: string[];
  oculto?: boolean;
  ocultadoManualmente?: boolean;
  ocultadoEm?: string | null;
  ocultadoPor?: number | null;
  nomeOcultadoPor?: string | null;
  motivoOcultacao?: string | null;
  origem?: string;
  notas?: string;
  observacaoCliente?: ClienteObservacao | null;
  dataVencimento?: string;
  dataFimCobranca: string | null;
  recuperadoEm?: string;
  etapaCodigo: string;
  nomeCliente: string;
  documento?: string;
  telefonePrincipal?: string;
  emailPrincipal?: string | null;
  operadorId?: number;
  nomeOperador?: string;
  atividadesCount: number;
  atividadesMesesAnterioresCount?: number;
  etiqueta?: EtiquetaNegocio | null;
}

export interface NegocioImportacaoDto {
  publicId: string;
  mesCobranca: number;
  anoCobranca: number;
  nomeArquivo?: string;
  dataHora: string;
  aba: string;
  linha: number;
  encerrado: boolean;
}

export async function listarImportacoesNegocio(publicId: string): Promise<NegocioImportacaoDto[]> {
  const { data } = await api.get<NegocioImportacaoDto[]>(`/api/negocios/${publicId}/importacoes`);
  return data;
}


// ─── API Calls ────────────────────────────────────────────────────────────────

export async function listarEtapas(signal?: AbortSignal): Promise<EtapaDto[]> {
  const { data } = await api.get<EtapaDto[]>('/api/negocios/etapas', { signal });
  return data;
}

export interface MesesCobrancaDto {
  meses: string[];
  maisRecente: string | null;
  fechamentos?: FechamentoCobranca[];
}

export async function listarMesesCobrancaNegocios(signal?: AbortSignal): Promise<MesesCobrancaDto> {
  const { data } = await api.get<MesesCobrancaDto>('/api/negocios/meses-cobranca', { signal });
  return data;
}

export async function listarNegocios(
  signal?: AbortSignal, mesCobranca?: string, opcoes?: { incluirOcultos?: boolean; recorte?: 'ocultos' | 'sem-mes' | 'todos' | 'whatsapp'; estipulantes?: string[] },
): Promise<NegocioDto[]> {
  const { data } = await api.get<NegocioDto[]>('/api/negocios', {
    signal,
    params: {
      mesCobranca: mesCobranca || undefined,
      incluirOcultos: opcoes?.incluirOcultos || undefined,
      recorte: opcoes?.recorte,
      estipulantes: opcoes?.estipulantes,
    },
    paramsSerializer: { indexes: null },
  });
  return data;
}

export async function listarCarteiraCliente(
  publicId: string, signal?: AbortSignal, params?: { mesCobranca?: string; todos?: boolean },
): Promise<NegocioDto[]> {
  const { data } = await api.get<NegocioDto[]>(`/api/negocios/${encodeURIComponent(publicId)}/carteira-cliente`, { signal, params });
  return data;
}

export async function criarNegocio(
  payload: CriarNegocioPayload,
): Promise<NegocioCriadoDto> {
  const { data } = await api.post<NegocioCriadoDto>('/api/negocios', payload);
  return data;
}

export async function moverEtapa(negocioPublicId: string, novaEtapaPublicId: string): Promise<void> {
  await api.patch(`/api/negocios/${negocioPublicId}/etapa`, { novaEtapaPublicId });
}

export async function alterarOperador(negocioPublicId: string, operadorId: number): Promise<void> {
  await api.patch(`/api/negocios/${negocioPublicId}/operador`, { operadorId });
}

export async function listarOrigens(signal?: AbortSignal): Promise<string[]> {
  const { data } = await api.get<string[]>('/api/negocios/origens', { signal });
  return data;
}

export async function alterarOrigem(negocioPublicId: string, origem: string): Promise<void> {
  await api.patch(`/api/negocios/${negocioPublicId}/origem`, { origem });
}

export async function alterarValor(negocioPublicId: string, valor: number): Promise<void> {
  await api.patch(`/api/negocios/${negocioPublicId}/valor`, { valor });
}

export async function ocultarNegocio(publicId: string, todosDoCliente: boolean, motivo: string | null): Promise<void> {
  await api.patch(`/api/negocios/${encodeURIComponent(publicId)}/ocultar`, { todosDoCliente, motivo });
}

export async function reexibirNegocio(publicId: string): Promise<void> {
  await api.patch(`/api/negocios/${encodeURIComponent(publicId)}/reexibir`);
}

export async function alterarNotas(negocioPublicId: string, notas: string | null): Promise<void> {
  await api.patch(`/api/negocios/${negocioPublicId}/notas`, { notas });
}

export interface AtividadeDto {
  publicId: string;
  tipo: string;
  titulo: string;
  descricao?: string;
  ocorridoEm: string;
  nomeUsuario: string;
  negocioPublicId: string;
  usuarioId?: string;
  podeExcluir?: boolean;
  tipoNome?: string;
  tipoIcone?: string;
  tipoCor?: string;
}

export interface RegistrarAtividadePayload {
  tipo: string;
  titulo: string;
  descricao?: string;
}

export interface AtividadeCiclo {
  id: string;
  mesCobranca: string;
  titulo: string;
  descricao?: string | null;
  ocorridoEm: string;
  nomeUsuario?: string | null;
  responsavel?: string | null;
}

export async function listarAtividadesAnteriores(publicId: string, mesCobranca: string, signal?: AbortSignal) {
  const { data } = await api.get<AtividadeCiclo[]>(`/api/negocios/${publicId}/atividades-anteriores`, {
    params: { mesCobranca }, signal,
  });
  return data;
}

export async function listarAtividades(negocioIds: string[], signal?: AbortSignal, mesCobranca?: string): Promise<AtividadeDto[]> {
  const { data } = await api.get<AtividadeDto[]>('/api/negocios/atividades', {
    params: { negocioIds: negocioIds.join(','), mesCobranca },
    signal,
  });
  return data;
}

export async function excluirAtividade(negocioPublicId: string, atividadePublicId: string, motivo: string): Promise<void> {
  await api.delete(`/api/negocios/${negocioPublicId}/atividades/${atividadePublicId}`, { data: { motivo } });
}

export async function registrarAtividade(negocioPublicId: string, payload: RegistrarAtividadePayload): Promise<AtividadeDto> {
  const { data } = await api.post<AtividadeDto>(`/api/negocios/${negocioPublicId}/atividades`, payload);
  return data;
}

export async function registrarAtividadeLote(
  negocioIds: string[],
  payload: RegistrarAtividadePayload,
): Promise<AtividadeDto[]> {
  const { data } = await api.post<AtividadeDto[]>('/api/negocios/atividades', { ...payload, negocioIds });
  return data;
}

export interface HistoricoDto {
  id: number;
  tipoEvento: string;
  descricao?: string;
  ocorridoEm: string;
  nomeUsuario: string;
  etapaAnteriorNome?: string;
  etapaNovaNome?: string;
}

export async function listarHistorico(negocioPublicId: string): Promise<HistoricoDto[]> {
  const { data } = await api.get<HistoricoDto[]>(`/api/negocios/${negocioPublicId}/historico`);
  return data;
}

export interface AtividadeAtalhoDto {
  publicId: string;
  nome: string;
  tipo: string;
  tituloPadrao: string;
  descricaoPadrao?: string;
  ordem: number;
  ativo: boolean;
}

export interface SalvarAtividadeAtalhoCommand {
  nome: string;
  tipo: string;
  tituloPadrao: string;
  descricaoPadrao?: string;
  ordem: number;
  ativo: boolean;
}

export async function listarAtalhos(somenteAtivos = true, signal?: AbortSignal): Promise<AtividadeAtalhoDto[]> {
  const { data } = await api.get<AtividadeAtalhoDto[]>(`/api/atividadesrapidas?somenteAtivos=${somenteAtivos}`, { signal });
  return data;
}

export async function criarAtalho(cmd: SalvarAtividadeAtalhoCommand): Promise<{ publicId: string }> {
  const { data } = await api.post<{ publicId: string }>('/api/atividadesrapidas', cmd);
  return data;
}

export async function atualizarAtalho(publicId: string, cmd: SalvarAtividadeAtalhoCommand): Promise<void> {
  await api.put(`/api/atividadesrapidas/${publicId}`, cmd);
}

export async function excluirAtalho(publicId: string): Promise<void> {
  await api.delete(`/api/atividadesrapidas/${publicId}`);
}
