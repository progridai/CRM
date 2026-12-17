import { isAxiosError } from 'axios';
import { api } from './api';

export interface WhatsAppAtalhoConfiguracaoDto {
  ativo: boolean;
  canal: string;
}

export interface WhatsAppConfiguracaoDto {
  publicId: string;
  nome: string;
  fornecedor: string;
  baseUrl: string;
  endpointDisparo: string;
  canal: string;
  templatePadrao: string;
  templateLanguage: string;
  mensagemTemplate: string;
  seguroPadrao: string;
  abrirAtendimento: boolean;
  filaDisparo?: string;
  filaPadraoId?: number | null;
  agenteDisparo?: string;
  timeoutSegundos: number;
  credencialConfigurada: boolean;
  atualizadoEm: string;
  atualizadoPor?: string;
}

export interface AtualizarWhatsAppConfiguracaoPayload {
  baseUrl: string;
  endpointDisparo: string;
  canal: string;
  templatePadrao: string;
  templateLanguage: string;
  mensagemTemplate: string;
  seguroPadrao: string;
  abrirAtendimento: boolean;
  filaDisparo?: string;
  filaPadraoId?: number | null;
  agenteDisparo?: string;
  timeoutSegundos: number;
}

export type WhatsAppFonteVariavel =
  | 'nome_cliente' | 'competencia' | 'todas_competencias' | 'valor_parcela' | 'valor_total' | 'data_vencimento'
  | 'seguro' | 'referencia' | 'nome_operador' | 'responsavel' | 'texto_fixo' | 'manual';

export type WhatsAppStatusMapeamento = 'confirmado' | 'sugerido' | 'incompleto';

export interface WhatsAppVariavelDeParaDto {
  chave: string;
  componentes: string[];
  exemplo: string | null;
  sugestao: WhatsAppFonteVariavel | null;
  configuracao: { fonte: WhatsAppFonteVariavel; textoFixo: string | null; confirmadoPor: number; confirmadoEm: string } | null;
}

export interface WhatsAppTemplateDeParaDto {
  template: WhatsAppTemplateDto;
  versao: string;
  status: WhatsAppStatusMapeamento;
  variaveis: WhatsAppVariavelDeParaDto[];
}

export interface WhatsAppSalvarVariavel {
  chave: string;
  fonte: WhatsAppFonteVariavel;
  textoFixo?: string;
}

export interface WhatsAppTemplateVariavelDto {
  chave: string;
  componente: 'header' | 'body';
  exemplo: string | null;
  campoPadrao: 'nome_cliente' | 'nome_operador' | 'parcela' | 'seguro' | null;
  fonte?: WhatsAppFonteVariavel | null;
  confirmada?: boolean;
}

export interface WhatsAppTemplateDto {
  publicId: string | null;
  nome: string;
  canal: string;
  idioma: string;
  categoria: string | null;
  parameterFormat: 'POSITIONAL' | 'NAMED';
  cabecalho: string | null;
  corpo: string;
  rodape: string | null;
  variaveis: WhatsAppTemplateVariavelDto[];
  padrao: boolean;
  bloqueioMassa?: string | null;
}

export interface WhatsAppImportacaoTemplatesDto {
  inseridos: number;
  atualizados: number;
  ignorados: number;
  mensagem?: string | null;
}

export interface CriarDisparoWhatsAppPayload {
  titulo: string;
  negocioIds: string[];
  tipo?: 'individual' | 'massa';
  parcela?: string;
  seguro?: string;
  templateId?: string;
  variaveis?: Record<string, string>;
  estipulantes?: string[];
  telefones?: WhatsAppTelefoneSelecionado[];
}

export interface WhatsAppTelefoneSelecionado {
  id: number;
  numero: string;
}

export interface WhatsAppTelefoneDto {
  id: number;
  tipo: 'CELULAR' | 'TELEFONE';
  valor: string;
  principal: boolean;
  observacao?: string | null;
  numero?: string | null;
  motivo?: string | null;
}

export interface WhatsAppResultadoNumeroDto {
  numero: string;
  disparoPublicId: string;
  status: 'aceito_fornecedor' | 'rejeitado' | 'resultado_incerto';
  erro?: string | null;
}

export interface WhatsAppPreviewDestinatarioDto {
  negocioPublicId: string;
  nome: string;
  numero: string;
  mensagem: string;
  parcela: string;
  seguro: string;
  variaveis: Record<string, string>;
}

export interface WhatsAppPreviewExcluidoDto {
  negocioPublicId: string;
  nome: string;
  numero?: string;
  motivo: string;
}

export interface WhatsAppPreviewDto {
  selecionados: number;
  aptos: number;
  excluidos: number;
  destinatarios: WhatsAppPreviewDestinatarioDto[];
  itensExcluidos: WhatsAppPreviewExcluidoDto[];
  mensagemTemplate: string;
  template: WhatsAppTemplateDto;
  variaveisPendentes: string[];
  telefones?: WhatsAppTelefoneDto[] | null;
}

export interface WhatsAppDisparoResumoDto {
  publicId: string;
  tipo: 'individual' | 'massa';
  titulo: string;
  template: string;
  status: 'pendente' | 'aceito_fornecedor' | 'rejeitado' | 'resultado_incerto';
  totalSelecionados: number;
  totalDestinatarios: number;
  totalExcluidos: number;
  endpointFornecedor: string;
  httpStatusFornecedor?: number;
  campanhaIdExterno?: number;
  mensagemRetorno?: string;
  erro?: string;
  criadoEm: string;
  concluidoEm?: string;
  operadorNome: string;
  resultadosPorNumero?: WhatsAppResultadoNumeroDto[] | null;
  falhasIntegracao?: { traceId?: string }[] | null;
}

export interface WhatsAppDisparoDestinatarioDto {
  negocioPublicId?: string;
  nome: string;
  numero?: string;
  mensagem?: string;
  status: string;
  erro?: string;
}

export interface WhatsAppDisparoDetalheDto {
  disparo: WhatsAppDisparoResumoDto;
  destinatarios: WhatsAppDisparoDestinatarioDto[];
}

export async function obterConfiguracaoWhatsApp(): Promise<WhatsAppConfiguracaoDto> {
  const { data } = await api.get<WhatsAppConfiguracaoDto>('/api/integracoes/whatsapp');
  return data;
}

export async function obterConfiguracaoAtalhoWhatsApp(): Promise<WhatsAppAtalhoConfiguracaoDto> {
  const { data } = await api.get<WhatsAppAtalhoConfiguracaoDto>('/api/whatsapp/atalho-configuracao');
  return data;
}

export async function atualizarConfiguracaoWhatsApp(
  payload: AtualizarWhatsAppConfiguracaoPayload,
): Promise<WhatsAppConfiguracaoDto> {
  const { data } = await api.put<WhatsAppConfiguracaoDto>('/api/integracoes/whatsapp', payload);
  return data;
}

export async function importarTemplatesWhatsApp(arquivo: File): Promise<WhatsAppImportacaoTemplatesDto> {
  const form = new FormData();
  form.append('arquivo', arquivo);
  const { data } = await api.post<WhatsAppImportacaoTemplatesDto>('/api/whatsapp/templates/importar', form, {
    headers: { 'Content-Type': 'multipart/form-data' },
  });
  return data;
}

export async function listarDeParaWhatsApp(signal?: AbortSignal): Promise<WhatsAppTemplateDeParaDto[]> {
  const { data } = await api.get<WhatsAppTemplateDeParaDto[]>('/api/whatsapp/templates/mapeamentos', { signal });
  return data;
}

export async function salvarDeParaWhatsApp(
  id: string, versao: string, variaveis?: WhatsAppSalvarVariavel[], confirmarSugestoes = false,
): Promise<WhatsAppTemplateDeParaDto> {
  const { data } = await api.put<WhatsAppTemplateDeParaDto>(
    `/api/whatsapp/templates/mapeamentos/${id}`, { versao, variaveis, confirmarSugestoes },
  );
  return data;
}

export async function listarTemplatesWhatsApp(signal?: AbortSignal): Promise<WhatsAppTemplateDto[]> {
  const { data } = await api.get<WhatsAppTemplateDto[]>('/api/whatsapp/templates', { signal });
  return data;
}

export async function prepararDisparoWhatsApp(
  payload: CriarDisparoWhatsAppPayload,
  signal?: AbortSignal,
): Promise<WhatsAppPreviewDto> {
  const { data } = await api.post<WhatsAppPreviewDto>('/api/whatsapp/disparos/preview', payload, { signal });
  return data;
}

export async function obterNegocioWhatsAppDoContato(clienteId: string, signal: AbortSignal) {
  const { data, status } = await api.get<{ publicId: string; referencia?: string }>(
    `/api/whatsapp/contatos/${encodeURIComponent(clienteId)}/negocio`, { signal });
  return status === 204 ? null : data;
}

export async function criarDisparoWhatsApp(
  payload: CriarDisparoWhatsAppPayload,
): Promise<WhatsAppDisparoResumoDto> {
  try {
    const { data } = await api.post<WhatsAppDisparoResumoDto>('/api/whatsapp/disparos', payload);
    return data;
  } catch (erro) {
    if (isAxiosError<Partial<WhatsAppDisparoResumoDto> & {
      disparo?: WhatsAppDisparoResumoDto;
      detalhes?: WhatsAppDisparoResumoDto['falhasIntegracao'];
    }>(erro)) {
      const dados = erro.response?.data;
      if (dados?.disparo) return { ...dados.disparo, falhasIntegracao: dados.detalhes };
      if (dados?.publicId) return dados as WhatsAppDisparoResumoDto;
    }
    throw erro;
  }
}

export async function listarDisparosWhatsApp(limite = 100, signal?: AbortSignal): Promise<WhatsAppDisparoResumoDto[]> {
  const { data } = await api.get<WhatsAppDisparoResumoDto[]>(`/api/whatsapp/disparos?limite=${limite}`, { signal });
  return data;
}

export async function obterDisparoWhatsApp(publicId: string): Promise<WhatsAppDisparoDetalheDto> {
  const { data } = await api.get<WhatsAppDisparoDetalheDto>(`/api/whatsapp/disparos/${publicId}`);
  return data;
}
