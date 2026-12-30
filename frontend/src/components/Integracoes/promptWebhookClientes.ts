import type { CriarClienteRequest } from '../../services/contatosService';

export const exemploCliente: CriarClienteRequest = {
  tipoPessoa: 'F', documento: '529.982.247-25', nome: 'Cliente Exemplo', dataNascimento: '1990-01-01',
};

export const exemploEmpresa: CriarClienteRequest = {
  tipoPessoa: 'J', documento: '11.222.333/0001-81', nome: 'Empresa Exemplo', dataNascimento: '2010-05-20',
};

export async function copiarPromptWebhookClientes(endereco: string, clipboard: Pick<Clipboard, 'writeText'>) {
  const prompt = `Implemente um serviço pequeno para rodar em uma VM Windows. A equipe cadastra clientes em um sistema antigo com SQL Server. O serviço deve detectar clientes novos ou alterados no SQL Server e enviá-los ao webhook do Progrid+.

Antes de mapear os campos ou escrever a consulta, pergunte quais são as tabelas, colunas, chaves e campos de data de alteração do SQL Server. Pergunte também como distinguir pessoa física de jurídica. Não invente nomes de tabelas nem colunas.

Endpoint e autenticação
POST ${endereco}
Content-Type: application/json
X-Webhook-Token: <seu-token>

Como alternativa ao X-Webhook-Token, use Authorization: Bearer <seu-token>. Envie somente um dos dois cabeçalhos de autenticação.

Payload
Envie um objeto de cliente, um array JSON de clientes ou um objeto com o array "clientes". Campos obrigatórios: tipoPessoa ("F" para pessoa física, "J" para pessoa jurídica), documento (CPF ou CNPJ válido), nome e dataNascimento (AAAA-MM-DD; para pessoa jurídica, é a data de fundação). Campos opcionais: sexo (1 ou 2, somente para pessoa física), telefone e email.

Exemplo de um cliente:
${JSON.stringify(exemploCliente, null, 2)}

Exemplo de lote:
${JSON.stringify({ clientes: [exemploCliente, exemploEmpresa] }, null, 2)}

Resposta
HTTP 200 traz traceId, total, criados, jaExistentes, errosValidacao e resultados[]. Cada resultado traz indice (posição no lote, começando em 0) e status: criado, ja_existente ou erro_validacao. Um item criado traz clientePublicId; itens ja_existente e erro_validacao trazem mensagem. Inspecione cada item mesmo com HTTP 200.
HTTP 401 indica token ausente, inválido ou revogado. HTTP 400 indica JSON ou formato do corpo inválido. Dados inválidos de um cliente dentro de um corpo aceito são informados como erro_validacao por item.
O webhook é idempotente por CPF/CNPJ. Reenviar o mesmo documento não duplica o cadastro. Se os dados forem válidos e o CPF/CNPJ já existir no cadastro compartilhado, o webhook responde ja_existente e não atualiza os dados. O serviço pode detectar alterações na origem, mas este endpoint não as propaga a clientes existentes.

Implementação
- Use um Serviço Windows ou uma tarefa agendada a cada poucos minutos. Leia só os campos necessários do SQL Server, com um usuário somente leitura.
- Guarde um checkpoint em arquivo local (último Id para novos registros, ou DataAlteracao e Id como desempate para incluir alterações). Avance o checkpoint após tratar de forma durável o lote e seus resultados.
- Não há limite explícito de quantidade de itens no webhook. Use lotes pequenos, por exemplo até 100 registros, para controlar o tempo e o tamanho das requisições.
- Faça novas tentativas com backoff em erro de rede ou HTTP 5xx. Trate criado e ja_existente como resultados concluídos. Registre erros de validação para correção e não os reenvie em loop. Em HTTP 400 ou 401, registre a falha e corrija o formato ou a configuração antes de tentar de novo.
- Guarde o token em variável de ambiente ou arquivo protegido, fora do código. Nunca grave o token nem cabeçalhos de autenticação nos logs.
- Disponibilize uma tela ou log simples de acompanhamento, com contagens, erros por item e o traceId das respostas quando disponível. Evite registrar dados pessoais desnecessários.`;
  await clipboard.writeText(prompt);
}
