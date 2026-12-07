import type { WhatsAppPreviewDestinatarioDto, WhatsAppTemplateDto, WhatsAppTemplateVariavelDto } from '../../services/whatsappService.ts';

const limparTexto = (texto: string) => texto.replace(/^\p{White_Space}+|\p{White_Space}+$/gu, '');

const normalizarBusca = (texto: string) =>
  texto.normalize('NFD').replace(/\p{Mark}/gu, '').toLocaleLowerCase('pt-BR').replace(/_/g, ' ');

export function filtrarTemplates(templates: WhatsAppTemplateDto[], busca: string) {
  const termos = normalizarBusca(limparTexto(busca)).split(/\s+/).filter(Boolean);
  return templates.filter((template) => {
    const texto = normalizarBusca([template.nome, template.cabecalho, template.corpo, template.rodape].join(' '));
    return termos.every((termo) => texto.includes(termo));
  });
}

export function filtrarMensagens(destinatarios: WhatsAppPreviewDestinatarioDto[], busca: string) {
  const termo = normalizarBusca(limparTexto(busca));
  if (!termo) return destinatarios;
  const digitos = /^[+()\d.\s-]+$/.test(termo) ? termo.replace(/\D/g, '') : '';
  return destinatarios.filter(({ nome, numero, mensagem }) =>
    normalizarBusca(nome).includes(termo) || normalizarBusca(mensagem).includes(termo) ||
    (digitos && numero.includes(digitos)));
}

export function rotuloVariavel(variavel: WhatsAppTemplateVariavelDto): string {
  switch (variavel.campoPadrao) {
    case 'nome_cliente': return 'Nome do cliente';
    case 'nome_operador': return 'Nome do operador';
    case 'parcela': return 'Parcela / competência';
    case 'seguro': return 'Seguro / estipulante';
  }

  const { chave } = variavel;
  return /^\d+$/.test(chave) ? `Variável ${chave}` : chave[0].toLocaleUpperCase('pt-BR') + chave.slice(1).replace(/_/g, ' ');
}

export function formatarAvisoPreviewEmMassa(aptos: number, variaveis: WhatsAppTemplateVariavelDto[]): string {
  const rotulos = variaveis.map(rotuloVariavel).join(', ');
  const destinatarios = `Cada um dos ${aptos} clientes selecionados vai receber a mensagem`;
  const orientacao = 'Use Anterior e Próximo para conferir.';

  return rotulos
    ? `Esta prévia é só um exemplo com os dados de um cliente. ${destinatarios} com os próprios dados (${rotulos}). ${orientacao}`
    : `Esta prévia é só um exemplo da mensagem. ${destinatarios} deste modelo. ${orientacao}`;
}

export function limiteVariavel(variavel: WhatsAppTemplateVariavelDto): number {
  switch (variavel.campoPadrao) {
    case 'parcela': return 60;
    case 'seguro': return 150;
    default: return 1024;
  }
}

export function motivoBloqueioTemplate(template: WhatsAppTemplateDto, destinatariosAptos: number) {
  if (destinatariosAptos > 1 && template.variaveis.some(({ campoPadrao }) => !campoPadrao?.trim())) {
    return 'Tem variável sem preenchimento automático. Use só no envio individual.';
  }
}

export function obterSobrescritas(
  edicoes: Record<string, string>, valoresPadrao: Record<string, string>, destinatariosAptos: number,
): Record<string, string> {
  if (destinatariosAptos !== 1) return {};
  return Object.fromEntries(Object.entries(edicoes).flatMap(([chave, texto]) => {
    const valor = limparTexto(texto);
    return valor && valor !== valoresPadrao[chave] ? [[chave, valor]] : [];
  }));
}

export function renderizarMensagem(
  texto: string, valores: Record<string, string>, nomeLegado = false,
): string {
  return texto.replace(/\{\{\s*([a-zA-Z0-9_]+)\s*\}\}/g, (marcador, chave: string) => {
    const variavel = nomeLegado && chave.toLowerCase() === 'nome' ? '1' : chave;
    return Object.hasOwn(valores, variavel) && limparTexto(valores[variavel]) ? valores[variavel] : marcador;
  });
}
