export interface SalvarAtividadeTipo {
  nome: string;
  icone: string;
  cor: string;
}

export interface AtividadeTipo extends SalvarAtividadeTipo {
  publicId: string;
  codigo: string;
  ativo: boolean;
  protegido: boolean;
  sistema: boolean;
  ordem: number;
}

interface TipoHistorico {
  tipo: string;
  tipoNome?: string;
  tipoIcone?: string;
  tipoCor?: string;
}

const tiposPadrao = new Map<string, SalvarAtividadeTipo>([
  ['whatsapp', { nome: 'WhatsApp', icone: 'mensagem', cor: 'verde' }],
  ['ligacao', { nome: 'Ligação', icone: 'telefone', cor: 'azul' }],
  ['pagamento', { nome: 'Pagamento', icone: 'pagamento', cor: 'cinza' }],
  ['anotacao', { nome: 'Anotação', icone: 'anotacao', cor: 'ambar' }],
  ['email', { nome: 'E-mail', icone: 'email', cor: 'roxo' }],
  ['sms', { nome: 'SMS', icone: 'mensagem', cor: 'turquesa' }],
  ['sistema', { nome: 'Sistema', icone: 'sistema', cor: 'cinza' }],
]);

export function tiposParaRegistro(tipos: readonly AtividadeTipo[]) {
  return tipos.filter(tipo => tipo.ativo && !tipo.sistema);
}

export function resolverTipoSelecionado(tiposManuais: readonly AtividadeTipo[], selecionado: string) {
  return tiposManuais.some(tipo => tipo.codigo === selecionado) ? selecionado : tiposManuais[0]?.codigo ?? '';
}

export function apresentacaoAtividade(atividade: TipoHistorico, tipos: readonly AtividadeTipo[]) {
  const cadastrado = tipos.find(tipo => tipo.codigo === atividade.tipo);
  const padrao = tiposPadrao.get(atividade.tipo);
  return {
    nome: cadastrado?.nome || atividade.tipoNome || padrao?.nome || atividade.tipo || 'Tipo desconhecido',
    icone: cadastrado?.icone || atividade.tipoIcone || padrao?.icone || 'anotacao',
    cor: cadastrado?.cor || atividade.tipoCor || padrao?.cor || 'cinza',
  };
}

export function opcoesFiltroAtividade(tipos: readonly AtividadeTipo[], atividades: readonly TipoHistorico[]) {
  const opcoes = new Map(tipos.map(tipo => [tipo.codigo, tipo.nome]));
  for (const atividade of atividades) {
    if (!opcoes.has(atividade.tipo)) opcoes.set(atividade.tipo, apresentacaoAtividade(atividade, tipos).nome);
  }
  return [...opcoes].map(([codigo, nome]) => ({ codigo, nome }));
}
