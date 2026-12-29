import { api } from './api';

export interface CriarClienteRequest {
  tipoPessoa: 'F' | 'J';
  documento: string;
  nome: string;
  dataNascimento: string;
  sexo?: 1 | 2;
  telefone?: string;
  email?: string;
}

export interface ClienteCriadoDto {
  clientePublicId: string;
  pessoaId: number;
  nome: string;
  documento: string;
}

export async function criarCliente(cliente: CriarClienteRequest): Promise<ClienteCriadoDto> {
  const { data } = await api.post<ClienteCriadoDto>('/api/contatos', cliente);
  return data;
}

export interface ClienteObservacao {
  texto: string;
  atualizadoEm: string;
  atualizadoPor: string | null;
}

export async function salvarObservacaoCliente(clienteId: string, texto: string | null): Promise<ClienteObservacao | null> {
  const { data } = await api.put<{ observacao: ClienteObservacao | null }>(
    `/api/contatos/${encodeURIComponent(clienteId)}/observacao`, { texto },
  );
  return data.observacao;
}

export interface ContatoDto {
  pessoaId: number;
  clientePublicId: string;
  nome: string;
  documento: string;
  tipoPessoa: number;     // 1 = Física, 2 = Jurídica
  telefonePrincipal: string;
  telefones: ContatoTelefoneDto[];
  origem: string;
  totalEmDebito: number;
  negociosEmAberto?: number;
  parcelasAbertas?: { publicId: string; competenciaAno: number; competenciaMes: number; valor: number }[] | null;
  statusGeral: string;
  statusCodigo: string;
  statusCorHex?: string;
  observacaoCliente?: ClienteObservacao | null;
}

export type TipoTelefone = 'CELULAR' | 'TELEFONE';

export interface ContatoTelefoneDto {
  id: number;
  tipo: TipoTelefone;
  valor: string;
  principal: boolean;
  observacao?: string | null;
}

export interface TelefoneInput {
  id?: number;
  tipo: TipoTelefone;
  valor: string;
  principal: boolean;
  observacao?: string | null;
}

export interface ContatosPaginadosDto {
  total: number;
  pagina: number;
  tamanhoPagina: number;
  itens: ContatoDto[];
}

export async function listarContatos(
  busca        = '',
  pagina       = 1,
  tamanhoPagina = 50,
  signal?: AbortSignal,
  mesCobranca?: string,
): Promise<ContatosPaginadosDto> {
  const params = new URLSearchParams({
    busca,
    pagina:        String(pagina),
    tamanhoPagina: String(tamanhoPagina),
  });
  if (mesCobranca) params.set('mesCobranca', mesCobranca);
  const { data } = await api.get<ContatosPaginadosDto>(`/api/contatos?${params}`, { signal });
  return data;
}

export async function atualizarTelefones(
  pessoaId: number,
  telefones: TelefoneInput[],
): Promise<void> {
  await api.put(`/api/contatos/${pessoaId}/telefones`, { telefones });
}

export async function obterContatoPorCliente(clientePublicId: string, signal?: AbortSignal, mesCobranca?: string): Promise<ContatoDto> {
  const { data } = await api.get<ContatoDto>(`/api/contatos/por-cliente/${encodeURIComponent(clientePublicId)}`, { signal, params: { mesCobranca } });
  return data;
}

export interface ContatoEmailDto {
  emailCrm: string | null;
  emailPrincipal: string | null;
}

export async function obterEmailCliente(clienteId: string, signal: AbortSignal): Promise<ContatoEmailDto> {
  const { data } = await api.get<ContatoEmailDto>(`/api/contatos/${encodeURIComponent(clienteId)}/email`, { signal });
  return data;
}

export async function atualizarEmailCliente(clienteId: string, email: string): Promise<void> {
  await api.put(`/api/contatos/${encodeURIComponent(clienteId)}/email`, { email });
}

export async function buscarContatos(
  termo: string,
  limite = 8,
  signal?: AbortSignal,
): Promise<ContatoDto[]> {
  const params = new URLSearchParams({ termo, limite: String(limite) });
  const { data } = await api.get<ContatoDto[]>(`/api/contatos/busca?${params}`, { signal });
  return data;
}
