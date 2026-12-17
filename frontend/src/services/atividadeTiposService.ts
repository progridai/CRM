import { api } from './api';
import type { AtividadeTipo, SalvarAtividadeTipo } from '../components/Negocios/tiposAtividade';

const rota = '/api/atividade-tipos';

export async function listarTiposAtividade(incluirInativos = false, signal?: AbortSignal) {
  const { data } = await api.get<AtividadeTipo[]>(incluirInativos ? rota + '/todos' : rota, { signal });
  return data;
}

export async function criarTipoAtividade(dados: SalvarAtividadeTipo) {
  const { data } = await api.post<AtividadeTipo>(rota, dados);
  return data;
}

export async function editarTipoAtividade(publicId: string, dados: SalvarAtividadeTipo) {
  const { data } = await api.put<AtividadeTipo>(`${rota}/${publicId}`, dados);
  return data;
}

export async function alterarStatusTipoAtividade(publicId: string, ativo: boolean) {
  const { data } = await api.patch<AtividadeTipo>(`${rota}/${publicId}/status`, { ativo });
  return data;
}

export async function excluirTipoAtividade(publicId: string) {
  await api.delete(`${rota}/${publicId}`);
}
