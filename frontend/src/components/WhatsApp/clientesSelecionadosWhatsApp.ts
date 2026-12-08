import type { WhatsAppPreviewDto } from '../../services/whatsappService';
import type { GrupoDisparo } from '../Negocios/gruposDisparo';

export function resumirClientesSelecionados(grupos: GrupoDisparo[], preview: Pick<WhatsAppPreviewDto, 'destinatarios' | 'itensExcluidos'>) {
  const aptos = new Set(preview.destinatarios.map(item => item.negocioPublicId));
  const excluidos = new Map(preview.itensExcluidos.map(item => [item.negocioPublicId, item.motivo.split(';', 1)[0]]));

  return grupos.map(({ chave, cliente, negocios }) => {
    const apto = negocios.some(item => aptos.has(item.publicId));
    const motivos = new Set<string>();
    for (const item of negocios) {
      const motivo = excluidos.get(item.publicId);
      if (motivo === 'Telefone repetido na mesma campanha') {
        if (!apto) motivos.add('Telefone compartilhado com outro cliente.');
      } else if (motivo) {
        motivos.add(motivo);
      }
    }
    return { chave, nome: cliente.nomeCliente, apto, motivos: [...motivos] };
  });
}
