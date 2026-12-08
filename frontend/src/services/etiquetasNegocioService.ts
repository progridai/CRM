import type { CorEtiqueta, EtiquetaNegocio } from '../components/Negocios/etiquetasNegocio';
import { api } from './api';

const catalogo = '/api/etiquetas-negocio';

export async function listarEtiquetas(signal?: AbortSignal): Promise<EtiquetaNegocio[]> {
  const { data } = await api.get<EtiquetaNegocio[]>(catalogo, { signal });
  return data;
}

export async function criarEtiqueta(nome: string, cor: CorEtiqueta): Promise<EtiquetaNegocio> {
  const { data } = await api.post<EtiquetaNegocio>(catalogo, { nome, cor });
  return data;
}

export async function editarEtiqueta(publicId: string, nome: string, cor: CorEtiqueta): Promise<EtiquetaNegocio> {
  const { data } = await api.put<EtiquetaNegocio>(`${catalogo}/${publicId}`, { nome, cor });
  return data;
}

export async function desativarEtiqueta(publicId: string): Promise<void> {
  await api.delete(`${catalogo}/${publicId}`);
}

export async function aplicarEtiqueta(negocioPublicId: string, etiquetaPublicId: string): Promise<void> {
  await api.put(`/api/negocios/${negocioPublicId}/etiqueta`, { etiquetaPublicId });
}

export async function removerEtiqueta(negocioPublicId: string): Promise<void> {
  await api.delete(`/api/negocios/${negocioPublicId}/etiqueta`);
}
