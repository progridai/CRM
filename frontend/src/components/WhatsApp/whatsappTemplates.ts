import type { WhatsAppTemplateDto, WhatsAppTemplateVariavelDto } from '../../services/whatsappService.ts';
import { fontesVariaveis } from './whatsappDePara.ts';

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

export function rotuloVariavel(variavel: WhatsAppTemplateVariavelDto): string {
  if (variavel.fonte && variavel.fonte !== 'manual') return fontesVariaveis[variavel.fonte];
  switch (variavel.fonte ? null : variavel.campoPadrao) {
    case 'nome_cliente': return 'Nome do cliente';
    case 'nome_operador': return 'Nome do operador';
    case 'parcela': return 'Parcela / competência';
    case 'seguro': return 'Seguro / estipulante';
  }

  const { chave } = variavel;
  return /^\d+$/.test(chave) ? `Variável ${chave}` : chave[0].toLocaleUpperCase('pt-BR') + chave.slice(1).replace(/_/g, ' ');
}

export function limiteVariavel(variavel: WhatsAppTemplateVariavelDto): number {
  switch (variavel.fonte ?? variavel.campoPadrao) {
    case 'parcela':
    case 'competencia':
    case 'todas_competencias': return 60;
    case 'seguro': return 150;
    default: return 1024;
  }
}

export function motivoBloqueioTemplate(
  template: WhatsAppTemplateDto, destinatariosAptos: number, tipo?: 'individual' | 'massa',
) {
  if (tipo === 'massa' || destinatariosAptos > 1) {
    if (template.variaveis.some(({ confirmada }) => confirmada === false)) {
      return 'Este modelo ainda não tem todas as variáveis confirmadas. Confirme-as antes de enviar em massa.';
    }
    if (template.bloqueioMassa) return template.bloqueioMassa;
  }
  if (destinatariosAptos > 1 && template.variaveis.some(({ campoPadrao, fonte }) => !(fonte ?? campoPadrao)?.trim())) {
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

export function camposEsvaziados(edicoes: Record<string, string>, editavel: boolean): Record<string, string> {
  return editavel ? Object.fromEntries(Object.entries(edicoes).filter(([, texto]) => !limparTexto(texto))) : {};
}

const marcadorVariavel = /\{\{\s*([a-zA-Z0-9_]+)\s*\}\}/g;

function valorVariavel(chave: string, valores: Record<string, string>, nomeLegado: boolean) {
  const variavel = nomeLegado && chave.toLowerCase() === 'nome' ? '1' : chave;
  return Object.hasOwn(valores, variavel) && limparTexto(valores[variavel]) ? valores[variavel] : undefined;
}

export function renderizarMensagem(texto: string, valores: Record<string, string>, nomeLegado = false): string {
  return texto.replace(marcadorVariavel, (marcador, chave: string) => valorVariavel(chave, valores, nomeLegado) ?? marcador);
}

export function trechosPrevia(texto: string, valores: Record<string, string>, nomeLegado = false): (string | null)[] {
  const trechos: (string | null)[] = [];
  let inicio = 0;
  for (const marcador of texto.matchAll(marcadorVariavel)) {
    trechos.push(texto.slice(inicio, marcador.index), valorVariavel(marcador[1], valores, nomeLegado) ?? null);
    inicio = marcador.index + marcador[0].length;
  }
  trechos.push(texto.slice(inicio));
  return trechos;
}
