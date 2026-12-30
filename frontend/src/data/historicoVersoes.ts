export const rotulosCategorias = {
  novidade: 'Novidade',
  melhoria: 'Melhoria',
  correcao: 'Correção',
  outros: 'Outros',
} as const;

export type CategoriaVersao = keyof typeof rotulosCategorias;

export interface ImagemVersao {
  src: string;
  legenda?: string;
}

export interface ItemVersao {
  categoria: CategoriaVersao;
  /** Título curto, opcional. Sem ele, a nota usa só o texto. */
  titulo?: string;
  texto: string;
  imagens?: ImagemVersao[];
}

export interface Versao {
  versao?: string;
  /** Data de lançamento no formato ISO YYYY-MM-DD. */
  data: string;
  titulo?: string;
  itens: ItemVersao[];
}

// Insira cada nova entrada no topo. A tela segue a ordem do arquivo, da mais nova à mais antiga.
// Use data ISO YYYY-MM-DD e informe versao apenas se houver um número oficial.
// Categorias dos itens: novidade, melhoria, correcao e outros.
// Guarde os prints em frontend/public/versoes/<data-ISO>/ e adicione em imagens o src /versoes/<data-ISO>/<arquivo> e uma legenda opcional.
export const historicoVersoes: Versao[] = [
  {
    data: '2026-12-30',
    titulo: 'Cadastro de clientes e organização da cobrança',
    itens: [
      {
        categoria: 'novidade',
        titulo: 'Cadastre clientes a partir de outros sistemas',
        texto: 'Em Integrações → Webhooks, administradores podem configurar o Cadastro de clientes para receber cadastros de outros sistemas, um por vez ou em lote. Em Tokens de acesso, gere ou revogue as chaves que autorizam os envios. O botão “Copiar prompt para IA” copia instruções prontas para pedir ajuda na configuração.',
        imagens: [
          {
            src: '/versoes/2026-12-30/integracoes-webhooks-cadastro-clientes.png',
            legenda: 'Na aba Webhooks, encontre o Cadastro de clientes, o botão “Copiar prompt para IA” e os Tokens de acesso.',
          },
        ],
      },
      {
        categoria: 'melhoria',
        titulo: 'Veja a ligação em todas as parcelas abertas do mês',
        texto: 'Quando a Sisnetsul aceita uma ligação feita pelo Discador VoIP a partir de um negócio, o registro aparece nesse negócio e nas outras parcelas abertas e visíveis do cliente no mesmo mês de cobrança. Nos Indicadores, a ligação conta uma única vez.',
      },
      {
        categoria: 'melhoria',
        titulo: 'O sininho some quando você responde no WhatsApp',
        texto: 'Depois que você envia uma resposta ao cliente, o sininho da conversa deixa de aparecer como pendente. Isso vale tanto ao responder pelo CRM quanto diretamente na Sisnetsul.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Veja os dados do cliente e do negócio em seções separadas',
        texto: 'A ficha tem as seções Dados do cliente e Dados do negócio. Em Dados do cliente, você pode editar uma observação que acompanha o cliente em todas as suas parcelas e meses de cobrança. A observação do negócio continua separada e ligada à cobrança daquele mês.',
        imagens: [
          {
            src: '/versoes/2026-12-30/ficha-dados-cliente-e-negocio.png',
            legenda: 'A ficha separa Dados do cliente e Dados do negócio. Edite a Observação do cliente na primeira seção.',
          },
        ],
      },
      {
        categoria: 'melhoria',
        titulo: 'Abra a observação pela lista de Contatos',
        texto: 'Clique no ícone de observação ao lado do nome do cliente para consultar ou editar a mesma nota que aparece na ficha do negócio. A lista de Contatos reúne os clientes sem filtro de mês e sem a coluna Total em débito.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Escolha o mês de cobrança',
        texto: 'Use o seletor Mês de Cobrança em Negócios e Indicadores para consultar o mês que você quer acompanhar. Os seletores mostram apenas o mês e o ano, como 12/2026.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Veja as atividades dos meses anteriores',
        texto: 'No cartão do Kanban, o relógio 🕘 mostra quantas atividades existem nos meses anteriores. Clique nele para abrir a aba “Meses anteriores” no Histórico de atividades e ver os registros agrupados por mês. Use a aba “Este mês” para voltar às atividades do mês selecionado.',
        imagens: [
          {
            src: '/versoes/2026-12-30/kanban-icone-atividades-anteriores.png',
            legenda: 'O número ao lado do relógio no cartão indica quantas atividades há nos meses anteriores.',
          },
          {
            src: '/versoes/2026-12-30/historico-atividades-meses-anteriores.png',
            legenda: 'Na aba “Meses anteriores”, as atividades aparecem agrupadas por mês. Neste exemplo, outubro de 2026.',
          },
        ],
      },
      {
        categoria: 'melhoria',
        titulo: 'Veja o desempenho dos usuários por mês de cobrança',
        texto: 'Na tela Usuários, o seletor Mês de Cobrança já abre no mês mais recente. Ao escolher outro mês, a tabela Desempenho por Usuário e os cartões de resumo no topo mostram apenas os números do mês escolhido.',
        imagens: [
          {
            src: '/versoes/2026-12-30/usuarios-desempenho-mes-cobranca.png',
            legenda: 'Em Usuários, escolha o Mês de Cobrança para ver o desempenho de cada pessoa naquele mês.',
          },
        ],
      },
      {
        categoria: 'melhoria',
        titulo: 'Escolha o mês ao criar um negócio manualmente',
        texto: 'Em Criar Novo Negócio, escolha o período no campo Mês de Cobrança. Depois de salvar, o negócio aparece no Kanban do mês escolhido. O histórico de importações mostra apenas as cargas de planilhas e outras operações feitas na tela de importação.',
      },
      {
        categoria: 'novidade',
        titulo: 'Confirme o fechamento do mês para importação',
        texto: 'Ao importar uma cobrança mais recente, o CRM avisa qual mês será fechado para novas importações. Marque “Entendi” na etapa Confirmar para continuar. Em Negócios, ao escolher um mês anterior, aparece o aviso “Fechado para importação”. Para ver quem fechou o mês e quando, consulte Meses de cobrança na ficha do negócio.',
        imagens: [
          {
            src: '/versoes/2026-12-30/importacao-aviso-mes-anterior-fechado.png',
            legenda: 'Na tela de importação, o aviso aparece quando o mês escolhido já está fechado para novas importações.',
          },
        ],
      },
      {
        categoria: 'melhoria',
        titulo: 'Continue trabalhando nos meses anteriores',
        texto: 'Mesmo fechado para importação, o mês continua disponível para o trabalho do dia a dia. Você pode registrar atividades, mover negócios entre etapas, dar baixa, editar observações e trocar o responsável. Os disparos em massa de WhatsApp ficam no mês de cobrança mais recente.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Confira o que será excluído em Limpar e importar',
        texto: 'Na etapa Confirmar, um alerta vermelho mostra o mês, quantos negócios serão excluídos e os valores total e em aberto. Se você escolheu limpar só alguns estipulantes, o alerta também mostra quais são. Os negócios cadastrados manualmente são preservados. Marque a confirmação de que entendeu a exclusão para continuar.',
        imagens: [
          {
            src: '/versoes/2026-12-30/limpar-e-importar-alerta-exclusao.png',
            legenda: 'Na etapa Confirmar, o alerta vermelho mostra quantos negócios serão excluídos da cobrança e os valores envolvidos.',
          },
        ],
      },
      {
        categoria: 'correcao',
        titulo: 'Leia motivos longos na análise da importação',
        texto: 'Na análise da planilha, o texto do campo Motivo quebra em linhas para facilitar a leitura. Clique no motivo para abrir os detalhes.',
      },
    ],
  },
  {
    data: '2026-12-18',
    titulo: 'Etiquetas, personalizações e comunicação',
    itens: [
      {
        categoria: 'novidade',
        titulo: 'Edite etiquetas de todas as parcelas de uma vez',
        texto: 'Passe o mouse sobre um cartão agrupado no Kanban para ver o botão “+ Todos” na linha do telefone, alinhado aos botões “+ Tag” das parcelas. Use-o para aplicar, trocar ou remover uma etiqueta em todas as parcelas do cartão de uma vez.',
        imagens: [
          {
            src: '/versoes/2026-12-18/kanban-etiqueta-todos.png',
            legenda: 'O botão “+ Todos” fica na linha do telefone do cartão agrupado.',
          },
        ],
      },
      {
        categoria: 'novidade',
        titulo: 'Gerencie atividades em Personalizações',
        texto: 'Em Administração, logo abaixo de Integrações, administradores encontram a nova área Personalizações. Na aba Tipos de atividade, cadastre ou edite tipos. E-mail e SMS já estão na lista. Use a aba Atividades rápidas para gerenciar os atalhos e o menu rápido para usá-los no dia a dia.',
        imagens: [
          {
            src: '/versoes/2026-12-18/personalizacoes-tipos-atividade.png',
            legenda: 'Na aba Tipos de atividade, cadastre e edite os tipos disponíveis no CRM.',
          },
        ],
      },
      {
        categoria: 'novidade',
        titulo: 'Ligações do Discador VoIP entram no histórico',
        texto: 'Ao iniciar uma ligação pelo Discador VoIP na ficha de um negócio, a atividade é registrada automaticamente assim que a Sisnetsul aceita a ligação. Ela aparece na hora na aba Atividades e conta uma única vez nos Indicadores.',
      },
      {
        categoria: 'correcao',
        titulo: 'Histórico de SMS volta a carregar',
        texto: 'Corrigimos o erro que impedia o carregamento da aba Histórico na tela de disparos de SMS.',
        imagens: [
          {
            src: '/versoes/2026-12-18/sms-historico.png',
            legenda: 'Abra a aba Histórico na tela de SMS para consultar os disparos.',
          },
        ],
      },
    ],
  },
  {
    data: '2026-12-17',
    titulo: 'Negócios ocultos e respostas em destaque',
    itens: [
      {
        categoria: 'novidade',
        titulo: 'Oculte negócios pela ficha',
        texto: 'Administradores podem abrir Dados Operacionais na ficha do negócio e clicar em Visibilidade → Ocultar. Antes de confirmar, confira o período de cobrança, o valor do negócio e o total dos negócios ativos do cliente. Você pode ocultar só esse negócio ou todos os negócios ativos do cliente. Informar o motivo é opcional. Os negócios ocultos saem do Kanban principal e dos Indicadores e ficam bloqueados para envios de WhatsApp e SMS. A ação fica registrada no histórico, e os negócios continuam ocultos mesmo após novas importações. Para restaurá-los, use o filtro Ocultos e clique em Reexibir.',
        imagens: [
          {
            src: '/versoes/2026-12-17/ocultar-visibilidade.png',
            legenda: 'Na ficha do negócio, abra Dados Operacionais e clique em Visibilidade → Ocultar.',
          },
          {
            src: '/versoes/2026-12-17/ocultar-modal.png',
            legenda: 'Confira o período de cobrança e os valores antes de ocultar um negócio ou todos os negócios ativos do cliente.',
          },
        ],
      },
      {
        categoria: 'novidade',
        titulo: 'Veja primeiro quem respondeu no WhatsApp',
        texto: 'No Kanban de Negócios, abra Ordenar e escolha “Responderam primeiro”. Em cada coluna, os cartões com respostas pendentes no WhatsApp ficam no topo, da resposta mais recente à mais antiga.',
      },
    ],
  },
  {
    data: '2026-12-17',
    titulo: 'Alertas de resposta do WhatsApp',
    itens: [
      {
        categoria: 'novidade',
        titulo: 'Veja quem respondeu no Kanban',
        texto: 'Quando um cliente responde pelo WhatsApp da Sisnetsul, aparece um sino laranja ao lado do ícone do WhatsApp no cartão. Passe o mouse sobre o sino para ver a data e a hora da resposta, o agente, a fila e um aviso se a resposta veio de um disparo do CRM. Clicar no sino ou no número de telefone abre a conversa na Sisnetsul e faz o sino sumir. A resposta fica registrada no histórico do negócio.',
        imagens: [
          {
            src: '/versoes/2026-12-17/alertas-sininho-card.png',
            legenda: 'O sino laranja ao lado do ícone do WhatsApp indica uma resposta pendente.',
          },
        ],
      },
      {
        categoria: 'novidade',
        titulo: 'Abra as respostas pendentes pelo sino no topo',
        texto: 'O sino no topo da tela mostra quantas respostas estão pendentes. Clique nele para ver a lista e escolha uma resposta para abrir o negócio.',
        imagens: [
          {
            src: '/versoes/2026-12-17/alertas-sininho-topo.png',
            legenda: 'Abra o sino no topo da tela para ver a lista de respostas pendentes.',
          },
        ],
      },
      {
        categoria: 'novidade',
        titulo: 'Filtre os negócios que receberam resposta',
        texto: 'Na barra de Negócios, clique em “Responderam” para ver só os negócios com respostas pendentes.',
        imagens: [
          {
            src: '/versoes/2026-12-17/alertas-botao-responderam.png',
            legenda: 'O botão “Responderam” fica na barra de Negócios.',
          },
        ],
      },
    ],
  },
  {
    data: '2026-12-17',
    itens: [
      {
        categoria: 'melhoria',
        titulo: 'WhatsApp usa o agente e a fila de cada operador',
        texto: 'Os envios pela Sisnetsul usam o agente vinculado ao operador e a fila escolhida para ele. Se não houver uma fila escolhida, vale a fila padrão da integração. Quem estiver sem vínculo não pode enviar e recebe um aviso na tela de WhatsApp.',
      },
      {
        categoria: 'novidade',
        titulo: 'Configure a Sisnetsul em um só lugar',
        texto: 'Em Integrações → Sisnetsul, use Conexão para configurar a integração e a fila padrão. Em Modelos, gerencie os modelos de mensagem e importe arquivos CSV. Em Usuários e filas, escolha o agente e a fila de cada operador. A lista salva as mudanças automaticamente e mostra “Salvando…” e depois “Salvo ✓”.',
        imagens: [
          {
            src: '/versoes/2026-12-17/sisnetsul-conexao.png',
            legenda: 'Na aba Conexão, ajuste a integração e escolha a fila padrão.',
          },
          {
            src: '/versoes/2026-12-17/sisnetsul-usuarios-filas.png',
            legenda: 'Na aba Usuários e filas, escolha o agente e a fila de cada operador.',
          },
        ],
      },
      {
        categoria: 'melhoria',
        titulo: 'Atualize modelos, usuários e filas da Sisnetsul',
        texto: 'O CRM busca os dados direto na Sisnetsul todos os dias às 02h00, no horário de Brasília. Em Modelos ou Usuários e filas, clique em Sincronizar com Sisnetsul para atualizar na hora. A barra mostra quando foi a última atualização e o que mudou.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Telas de Usuários e WhatsApp mais simples',
        texto: 'O botão de vínculo saiu da tela de Usuários. Os vínculos agora ficam em Integrações → Sisnetsul, e a tela de WhatsApp reúne o disparo em massa e o histórico de envios.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Veja os detalhes de uma falha',
        texto: 'Quando houver uma falha na Sisnetsul, Comtele (SMS), Assertiva ou no Discador VoIP, clique em Detalhes do erro para saber mais. O chat de suporte também mostra os detalhes quando há uma falha no envio ao assistente e essas informações estão disponíveis.',
      },
      {
        categoria: 'novidade',
        titulo: 'O CRM recebe respostas do WhatsApp pela Sisnetsul',
        texto: 'O CRM já pode receber e registrar as respostas dos clientes pela Sisnetsul. Os alertas dessas respostas no CRM ficam para uma próxima etapa.',
      },
    ],
  },
  {
    data: '2026-12-11',
    itens: [
      {
        categoria: 'melhoria',
        titulo: 'Filtre negócios por etapa',
        texto: 'Em Mais filtros, escolha uma ou mais etapas do pipeline para ver os negócios correspondentes na Lista e no Kanban.',
        imagens: [
          {
            src: '/versoes/2026-12-11/negocios-filtro-etapas.png',
            legenda: 'Em Mais filtros, selecione as etapas que deseja ver no Kanban e na Lista.',
          },
        ],
      },
      {
        categoria: 'melhoria',
        titulo: 'Escolha os estipulantes ao substituir uma importação',
        texto: 'Ao substituir uma importação, você pode escolher os estipulantes que serão substituídos e manter a cobrança dos demais como está. A opção de substituir o mês inteiro continua disponível.',
        imagens: [
          {
            src: '/versoes/2026-12-11/importacao-escopo-substituicao.png',
            legenda: 'Na etapa Escopo da substituição, escolha se quer substituir só os estipulantes marcados ou o mês inteiro.',
          },
        ],
      },
    ],
  },
  {
    data: '2026-12-10',
    itens: [
      {
        categoria: 'melhoria',
        titulo: 'Corrija o estipulante pela ficha do negócio',
        texto: 'Administradores podem editar o campo Origem na ficha, escolhendo um estipulante da lista ou digitando um novo. A alteração aparece no histórico.',
        imagens: [
          {
            src: '/versoes/2026-12-10/corrigir-estipulante-ficha.png',
            legenda: 'Na ficha do negócio, use o campo Origem para escolher um estipulante da lista ou digitar um novo.',
          },
        ],
      },
      {
        categoria: 'melhoria',
        titulo: 'Exclua atividades lançadas por engano',
        texto: 'Quem registrou a atividade ou um administrador pode excluí-la. Informe o motivo na confirmação. A exclusão fica registrada no histórico do negócio.',
        imagens: [
          {
            src: '/versoes/2026-12-10/excluir-atividade-1-icone.png',
            legenda: 'No histórico de atividades do cartão, a lixeira fica ao lado da atividade.',
          },
          {
            src: '/versoes/2026-12-10/excluir-atividade-2-motivo.png',
            legenda: 'Informe o motivo da exclusão na janela de confirmação.',
          },
          {
            src: '/versoes/2026-12-10/excluir-atividade-3-historico.png',
            legenda: 'Na aba Histórico do negócio, o registro “Atividade excluída” mostra a descrição original e o motivo.',
          },
        ],
      },
      {
        categoria: 'melhoria',
        titulo: 'Escolha os telefones no envio rápido de WhatsApp',
        texto: 'Ao enviar uma mensagem pelo cartão do negócio, o telefone principal já vem marcado. Você pode escolher outros números do cliente, ver as observações de cada um e conferir o resultado por telefone.',
        imagens: [
          {
            src: '/versoes/2026-12-10/whatsapp-escolher-telefones.png',
            legenda: 'Na janela Enviar mensagem inicial, o telefone principal já vem marcado e você pode escolher outros números.',
          },
        ],
      },
      {
        categoria: 'melhoria',
        titulo: 'Vários estipulantes no mesmo disparo',
        texto: 'No envio em massa de WhatsApp e SMS, você pode buscar e marcar mais de um estipulante antes de escolher os clientes. Se não marcar nenhum, aparecem todos.',
        imagens: [
          {
            src: '/versoes/2026-12-10/whatsapp-varios-estipulantes.png',
            legenda: 'Use a busca do filtro de estipulantes e marque quantos quiser para o mesmo disparo.',
          },
        ],
      },
    ],
  },
  {
    data: '2026-12-09',
    itens: [
      {
        categoria: 'correcao',
        titulo: 'Envio de mensagens no chat de suporte',
        texto: 'A mensagem nova do chat de suporte é enviada inteira antes do histórico, mesmo em conversas longas.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Contagem no histórico de atividades',
        texto: 'O total no topo do histórico agora conta todas as atividades do cartão. Cada linha agrupada mostra ao lado quantos lançamentos reúne.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Menu do botão + reorganizado',
        texto: 'No cartão de Negócios, o menu do botão + agora começa por Registrar atividade rápida, depois Cadastrar atividade e por último Enviar WhatsApp.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Tela de Negócios abre mais rápido',
        texto: 'A tela abre no mês de cobrança mais recente e carrega só os negócios desse mês. Você ainda pode escolher outro mês, Todos ou Ocultos.',
      },
    ],
  },
  {
    data: '2026-12-08',
    itens: [
      {
        categoria: 'melhoria',
        titulo: 'Histórico de atividades sem repetições',
        texto: 'Quando a mesma atividade é lançada para vários negócios do cliente, ela aparece uma vez no histórico do cartão, com a indicação de quantos negócios receberam o lançamento.',
      },
      {
        categoria: 'correcao',
        titulo: 'Aviso de modelo no envio em massa do WhatsApp',
        texto: 'O aviso só aparece quando o modelo escolhido não pode ser usado no envio em massa e explica o motivo.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Entenda os números dos Indicadores',
        texto: 'Clique no ponto de interrogação de um cartão da Visão geral para saber de onde vem o valor e como ele é calculado.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Encontre negócios que saíram da planilha',
        texto: 'Quem saiu de todas as planilhas de cobrança fica em Ocultos, no fim do filtro Mês de Cobrança. Em Todos, você continua vendo os negócios das cargas ativas e os cadastrados à parte. A etapa, o histórico e as atividades ficam guardados. Enquanto estiverem em Ocultos, esses negócios ficam fora dos envios de WhatsApp e SMS.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Selecione clientes de WhatsApp e SMS com mais facilidade',
        texto: 'As parcelas de um cliente com o mesmo telefone aparecem juntas. Basta selecionar uma linha para incluir as parcelas exibidas. O SMS também abre no mês de cobrança mais recente.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Filtros mais compactos nos Indicadores',
        texto: 'Os filtros da carteira ficam na mesma linha em telas largas. No Diário, você ainda pode escolher as datas dos eventos ou usar Hoje.',
      },
      {
        categoria: 'melhoria',
        titulo: 'WhatsApp abre no mês de cobrança mais recente',
        texto: 'No Novo disparo, a lista abre no último mês de cobrança importado. Você pode escolher outro mês ou ver todos.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Revise o preenchimento dos modelos de WhatsApp',
        texto: 'Administradores podem escolher quais dados entram em cada campo da mensagem. O envio em massa usa modelos com os campos confirmados e prontos para preencher automaticamente.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Envio rápido de WhatsApp pelo cartão do negócio',
        texto: 'No menu + do cartão, escolha um modelo, confira a mensagem e envie na mesma tela.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Envio em massa de WhatsApp em dois passos',
        texto: 'Escolha o modelo e confira a mensagem antes de enviar, sem passar por outra tela de revisão. A lista de clientes começa fechada. Clique na quantidade selecionada para ver quem vai receber e quem ficou de fora.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Mais espaço para acompanhar os Indicadores',
        texto: 'Os Indicadores abrem no Mês de Cobrança mais recente. Use Mais filtros para refinar a consulta e o botão de ajuda para entender os números. A lista por etiqueta e o Excel mostram o nome do cliente e a referência, quando disponível.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Mais espaço para ver seus negócios',
        texto: 'A tela de Negócios abre no mês de cobrança mais recente. Use Mais filtros para ver as opções adicionais. Os filtros aplicados aparecem abaixo da barra e podem ser removidos pelo X.',
      },
    ],
  },
  {
    data: '2026-12-07',
    itens: [
      {
        categoria: 'melhoria',
        titulo: 'Envio de WhatsApp em três passos',
        texto: 'Escolha o modelo, confira a prévia e revise todas as mensagens antes de confirmar. Você pode voltar um passo para fazer ajustes.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Abra o Kanban de negócios mais rápido',
        texto: 'As colunas mostram os primeiros cartões e você pode ver os próximos com Carregar mais. Os filtros e os totais continuam considerando todos os negócios da coluna.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Confira as mensagens antes de enviar pelo WhatsApp',
        texto: 'Ao trocar de modelo, os dados disponíveis são preenchidos automaticamente. A mensagem pode reunir várias parcelas e mostrar os nomes dos seguros sem os códigos das apólices. No envio em massa, use Todas as mensagens para buscar e conferir o texto de cada cliente.',
      },
      {
        categoria: 'novidade',
        titulo: 'Acompanhe a cobrança em Indicadores',
        texto: 'Escolha o Mês de Cobrança para ver carteira e quitações por estipulante e apólice, acompanhar o que foi quitado no dia e encontrar negócios por etiqueta. Administradores podem definir metas com prazo por empresa e mês e baixar os relatórios em Excel.',
      },
      {
        categoria: 'novidade',
        titulo: 'Etiquetas coloridas nos negócios',
        texto: 'Passe o mouse sobre um cartão do Kanban e clique em + Tag na linha do negócio. Você pode escolher uma etiqueta ou criar uma nova. A etiqueta fica visível no cartão e você pode usar o filtro Etiqueta para encontrar os negócios marcados.',
      },
      {
        categoria: 'correcao',
        titulo: 'Mensagens e prints no chat de suporte',
        texto: 'O chat de suporte agora envia ao atendimento só as mensagens mais recentes da conversa, para que a sua mensagem nova chegue completa. Você também pode colar prints com Ctrl+V em qualquer parte do chat.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Mensagens do WhatsApp com os dados de cada cliente',
        texto: 'Ao enviar para vários clientes, o WhatsApp preenche o nome, a parcela e o seguro com os dados de cada pessoa. Esses campos ficam travados para evitar que todos recebam o mesmo texto. Ao enviar para uma pessoa só, você ainda pode ajustar a mensagem.',
      },
    ],
  },
  {
    data: '2026-12-04',
    itens: [
      {
        categoria: 'novidade',
        titulo: 'Escolher a mensagem inicial do WhatsApp',
        texto: 'Na ficha do negócio ou em WhatsApp > Novo disparo, escolha um modelo de mensagem. Confira a prévia e ajuste os campos antes de enviar.',
      },
      {
        categoria: 'novidade',
        titulo: 'Importar modelos de WhatsApp',
        texto: 'Para administradores. Na página WhatsApp, use Importar templates (CSV) para carregar modelos de mensagem.',
      },
      {
        categoria: 'correcao',
        titulo: 'WhatsApp de clientes com DDD 55',
        texto: 'O botão do WhatsApp agora abre a conversa no número correto para clientes com DDD 55, como no Rio Grande do Sul.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Escolher em quais negócios registrar a atividade',
        texto: 'Ao cadastrar uma atividade para um cliente com mais de um negócio, todos começam marcados e a lista fica fechada. Clique na seta em Negócios de destino para abrir a lista e escolher só os que devem receber a atividade. Isso também vale para as atividades rápidas.',
        imagens: [
          { src: '/versoes/2026-12-04/atividade-negocios-lista.png', legenda: 'Resumo fechado, com todos os negócios marcados e a seta para abrir a lista' },
          { src: '/versoes/2026-12-04/atividade-negocios-lista-aberta.png', legenda: 'Lista aberta para escolher os negócios, com rolagem quando há muitos' },
        ],
      },
      {
        categoria: 'melhoria',
        titulo: 'Editar as observações do negócio',
        texto: 'Na ficha do negócio, clique no lápis ao lado de Observações para escrever, alterar ou apagar o texto. Clique em Salvar para registrar a alteração no histórico do negócio.',
        imagens: [
          { src: '/versoes/2026-12-04/ficha-observacoes-lapis.png', legenda: 'Lápis ao lado de Observações na ficha do negócio' },
          { src: '/versoes/2026-12-04/ficha-observacoes-edicao.png', legenda: 'Campo para escrever ou apagar as observações, com os botões Cancelar e Salvar' },
          { src: '/versoes/2026-12-04/ficha-observacoes-historico.png', legenda: 'Histórico do negócio com o registro de observações alteradas' },
        ],
      },
      {
        categoria: 'melhoria',
        titulo: 'Anexar planilhas no chat do suporte',
        texto: 'No chat do Suporte você também pode anexar planilhas Excel e CSV (.xlsx, .xls e .csv), além de imagens e PDF. A planilha aparece na conversa com o nome do arquivo, pronta para baixar.',
        imagens: [
          { src: '/versoes/2026-12-04/suporte-anexo-planilha.png', legenda: 'Planilha anexada no chat do suporte' },
        ],
      },
      {
        categoria: 'melhoria',
        titulo: 'Conferência do nome na importação',
        texto: 'Na importação, quando o CPF já está cadastrado e o nome da planilha é diferente, a linha aparece como rejeitada. O motivo mostra o nome da planilha e o nome cadastrado para facilitar a correção. As outras linhas seguem normalmente.',
        imagens: [
          { src: '/versoes/2026-12-04/importacao-nome-divergente.png', legenda: 'Linha rejeitada com o nome da planilha e o nome cadastrado' },
        ],
      },
    ],
  },
  {
    data: '2026-12-03',
    itens: [
      {
        categoria: 'novidade',
        titulo: 'Editar o valor do negócio',
        texto: 'Se você é administrador, clique no lápis ao lado do valor na ficha do negócio para alterar e salvar. O histórico mostra o valor anterior, o novo valor e quem fez a alteração.',
        imagens: [
          { src: '/versoes/2026-12-03/ficha-valor-lapis.png', legenda: 'Lápis ao lado do valor na ficha do negócio' },
          { src: '/versoes/2026-12-03/ficha-valor-edicao.png', legenda: 'Campo para informar o novo valor, com os botões Cancelar e Confirmar' },
          { src: '/versoes/2026-12-03/ficha-valor-historico.png', legenda: 'Histórico do negócio com o valor anterior, o novo valor e quem alterou' },
        ],
      },
    ],
  },
  {
    data: '2026-12-03',
    titulo: 'Cadastro de cliente e telefone na tela Contatos',
    itens: [
      {
        categoria: 'novidade',
        titulo: 'Novo cliente na tela Contatos',
        texto: 'Na tela Contatos, o botão Novo cliente abre um formulário para cadastrar a pessoa com CPF ou CNPJ, nome, data de nascimento, telefone e e-mail. Assim não é preciso sair do CRM para incluir um cliente novo.',
        imagens: [
          { src: '/versoes/2026-12-03/novo-cliente-botao.webp', legenda: 'Botão Novo cliente no alto da tela Contatos' },
          { src: '/versoes/2026-12-03/novo-cliente-formulario.png', legenda: 'Formulário para cadastrar o cliente' },
        ],
      },
      {
        categoria: 'novidade',
        titulo: 'Cadastrar cliente na importação',
        texto: 'Na importação, se o CPF da planilha ainda não estiver cadastrado, a linha rejeitada ganha o botão Cadastrar cliente. O formulário já vem com o CPF e o nome da planilha. Depois de salvar, a planilha é conferida de novo e a linha fica liberada, se os outros dados estiverem certos.',
        imagens: [
          { src: '/versoes/2026-12-03/importacao-cadastrar-cliente.webp', legenda: 'Botão Cadastrar cliente na linha rejeitada, no passo Analisar' },
          { src: '/versoes/2026-12-03/importacao-modal-cadastro.webp', legenda: 'Formulário aberto pela importação, com CPF e nome já preenchidos' },
        ],
      },
      {
        categoria: 'melhoria',
        titulo: 'Telefone na tela Contatos',
        texto: 'Na tela Contatos, o telefone ficou verde e clicável, como na ficha do negócio, e abre no WhatsApp da Sisnetsul. Ao lado, a engrenagem abre o gerenciador de telefones. Se o cliente ainda não tem número, aparece o botão Adicionar. O botão WhatsApp da coluna de ações foi retirado para as linhas ficarem mais finas.',
        imagens: [
          { src: '/versoes/2026-12-03/contatos-telefone-verde.webp', legenda: 'Telefone verde com engrenagem, e Adicionar quando não há número' },
          { src: '/versoes/2026-12-03/contatos-gerenciar-telefones.webp', legenda: 'Gerenciador de telefones aberto pela engrenagem' },
        ],
      },
    ],
  },

  {
    data: '2026-12-03',
    itens: [
      {
        categoria: 'novidade',
        titulo: 'Avisos do suporte na tela',
        texto: 'Quando você entra no CRM e tem um aviso ou uma resposta nova do suporte, o chat abre sozinho e mostra a mensagem em destaque.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Mudar a etapa pela ficha do negócio',
        texto: 'Agora você pode mudar a etapa do negócio direto na ficha. Em Dados Operacionais, escolha a nova etapa no campo Mudar Etapa do Pipeline. A mudança aparece no Kanban e no histórico do negócio.',
        imagens: [{
          src: '/versoes/2026-12-03/ficha-etapa-e-email.png',
          legenda: 'Ficha do negócio com a engrenagem do e-mail e o campo Mudar Etapa do Pipeline',
        }],
      },
      {
        categoria: 'novidade',
        titulo: 'Filtro por estipulante',
        texto: 'No WhatsApp e no envio em massa de SMS, clique em Todos os estipulantes para escolher quais negócios quer ver antes de disparar.',
        imagens: [
          {
            src: '/versoes/2026-12-03/filtro-estipulante-whatsapp.png',
            legenda: 'Filtro Todos os estipulantes na tela de WhatsApp',
          },
          {
            src: '/versoes/2026-12-03/filtro-estipulante-sms.png',
            legenda: 'Filtro Todos os estipulantes no envio em massa de SMS',
          },
        ],
      },
      {
        categoria: 'melhoria',
        titulo: 'Estipulante na mensagem do WhatsApp',
        texto: 'Na mensagem inicial do WhatsApp, o nome do seguro passou a ser o estipulante de cada negócio, e não mais um texto fixo. Antes de enviar, dá para conferir e, se precisar, alterar a parcela e o estipulante. No envio em massa, se esses campos forem deixados em branco, cada cliente recebe os dados do próprio negócio.',
        imagens: [
          {
            src: '/versoes/2026-12-03/mensagem-whatsapp-individual.png',
            legenda: 'Envio individual, com os campos de parcela e estipulante preenchidos com os dados do negócio',
          },
          {
            src: '/versoes/2026-12-03/mensagem-whatsapp-massa.png',
            legenda: 'Envio em massa, com os campos opcionais para parcela e estipulante',
          },
        ],
      },
      {
        categoria: 'novidade',
        titulo: 'E-mail do cliente na ficha',
        texto: 'Na Visão geral, ao lado do e-mail, clique na engrenagem para incluir ou alterar o e-mail do cliente. Na aba Assertiva, cada e-mail encontrado ganhou o botão Adicionar ao cadastro, no mesmo estilo dos telefones. Se o cliente já tiver outro e-mail, o sistema pede confirmação antes de substituir.',
        imagens: [
          {
            src: '/versoes/2026-12-03/engrenagem-email.png',
            legenda: 'Engrenagem ao lado do e-mail, na Visão geral da ficha',
          },
          {
            src: '/versoes/2026-12-03/dialogo-email.png',
            legenda: 'Janela para incluir ou alterar o e-mail do cliente',
          },
          {
            src: '/versoes/2026-12-03/assertiva-adicionar-email.png',
            legenda: 'Aba Assertiva, com o botão Adicionar ao cadastro nos e-mails encontrados',
          },
          {
            src: '/versoes/2026-12-03/assertiva-confirmar-email.png',
            legenda: 'Confirmação antes de substituir o e-mail já cadastrado',
          },
        ],
      },
      {
        titulo: 'Importação mais clara',
        texto: 'Na análise da importação, cada problema agora aparece separado, dizendo qual coluna precisa de ajuste. Linhas rejeitadas ficam em vermelho. A matrícula deixou de ser obrigatória: quando estiver vazia, a linha é importada e aparece um aviso em amarelo.',
        categoria: 'melhoria',
      },
    ],
  },
  {
    data: '2026-12-02',
    itens: [
      {
        categoria: 'novidade',
        titulo: 'Chat de suporte',
        texto: 'No alto da tela, ao lado do ícone de histórico, tem o botão Suporte. Ele abre uma janelinha no canto da tela, que fica aberta enquanto você usa o CRM. Escolha Tirar uma dúvida ou Relatar um problema ou sugerir melhoria. Você pode anexar imagens e PDF, colar um print com Ctrl+V ou usar o botão Capturar tela para mandar uma foto da tela do CRM.',
      },
      {
        categoria: 'novidade',
        titulo: 'Histórico de versões',
        texto: 'No alto da tela, ao lado do botão Escuro, tem um ícone de histórico. Clique nele para ver o que mudou em cada versão.',
        imagens: [{
          src: '/versoes/2026-12-02/historico-de-versoes.png',
          legenda: 'Página de histórico de versões, aberta pelo ícone ao lado do botão Escuro',
        }],
      },
      {
        categoria: 'novidade',
        titulo: 'E-mail do cliente',
        texto: 'O e-mail agora aparece na Visão geral da ficha. Se tiver e-mail, clique para abrir uma mensagem. Se não tiver, aparece um traço.',
        imagens: [{
          src: '/versoes/2026-12-02/email-na-ficha.png',
          legenda: 'E-mail do cliente na Visão geral da ficha',
        }],
      },
      {
        categoria: 'novidade',
        titulo: 'Incluir e editar telefones',
        texto: 'Na Visão geral, ao lado do telefone principal, clique na engrenagem para incluir ou alterar os telefones do cliente.',
        imagens: [{
          src: '/versoes/2026-12-02/gerenciar-telefones.png',
          legenda: 'Engrenagem ao lado do telefone e janela para gerenciar os números',
        }],
      },
      {
        categoria: 'novidade',
        titulo: 'Observação no telefone',
        texto: 'Ao incluir ou editar um telefone, você pode escrever uma observação, por exemplo para lembrar de quem é aquele número.',
        imagens: [{
          src: '/versoes/2026-12-02/observacao-telefone.png',
          legenda: 'Campo Observação em cada telefone do cliente',
        }],
      },
      {
        categoria: 'novidade',
        titulo: 'Atividade para todos os negócios',
        texto: 'Quando o cliente tem vários negócios juntos no quadro, você pode lançar a mesma atividade para todos de uma vez. Também dá para escolher só um, se preferir.',
        imagens: [{
          src: '/versoes/2026-12-02/atividade-todos-negocios.png',
          legenda: 'Cadastro de atividade com a opção Todos os negócios',
        }],
      },
      {
        categoria: 'novidade',
        titulo: 'Data fim da cobrança',
        texto: 'Na Visão geral da ficha aparece a data fim da cobrança. Em Negócios, use o filtro Fim da cobrança para ver só uma data, ou os que ainda não têm data.',
        imagens: [{
          src: '/versoes/2026-12-02/filtro-fim-cobranca.png',
          legenda: 'Filtro Fim da cobrança na tela de Negócios',
        }],
      },
      {
        categoria: 'novidade',
        titulo: 'Escolher quais clientes importar',
        texto: 'Para administradores. Na importação, no passo Analisar, você pode marcar só os clientes que quiser importar.',
        imagens: [{
          src: '/versoes/2026-12-02/selecao-clientes-importacao.png',
          legenda: 'Passo Analisar da importação, com a lista para marcar os clientes',
        }],
      },
      {
        categoria: 'novidade',
        titulo: 'Data fim da cobrança na importação',
        texto: 'Para administradores. Depois da distribuição, a importação pede a data fim da cobrança de cada apólice. Sem essa data, não dá para continuar.',
        imagens: [{
          src: '/versoes/2026-12-02/data-fim-importacao.png',
          legenda: 'Passo Fim da cobrança na importação, com a data de cada apólice',
        }],
      },
      {
        categoria: 'novidade',
        titulo: 'Planilha de pendências',
        texto: 'Para administradores. Se a importação tiver registros com problema, o sistema gera uma planilha de pendências. É só clicar em Baixar planilha de pendências.',
        imagens: [{
          src: '/versoes/2026-12-02/planilha-pendencias.png',
          legenda: 'Tela de importação concluída, com o botão para baixar a planilha de pendências',
        }],
      },
      {
        categoria: 'novidade',
        titulo: 'Trocar o cobrador responsável',
        texto: 'Para administradores. Na ficha, ao lado do responsável atual, clique no lápis para trocar o cobrador do negócio.',
        imagens: [{
          src: '/versoes/2026-12-02/alterar-cobrador.png',
          legenda: 'Lápis ao lado do responsável atual, na Visão geral da ficha',
        }],
      },
      {
        categoria: 'novidade',
        titulo: 'Envio de SMS',
        texto: 'Quem tiver permissão vê o menu SMS e a aba SMS na ficha do cliente, para enviar mensagem e ver o histórico. Também é possível enviar para vários clientes de uma vez.',
        imagens: [{
          src: '/versoes/2026-12-02/sms-na-ficha.png',
          legenda: 'Aba SMS na ficha, com envio e histórico do cliente',
        }],
      },
      {
        categoria: 'novidade',
        titulo: 'Ligar pelo Discador VoIP',
        texto: 'Na ficha, abra a aba Discador VoIP, informe o ramal e o telefone e clique em Ligar agora. Se der erro, você pode ver os detalhes e copiar para pedir ajuda. No final da aba, clique em Ver histórico de ligações para ver as chamadas já feitas para aquele cliente.',
        imagens: [{
          src: '/versoes/2026-12-02/historico-ligacoes-voip.png',
          legenda: 'Aba Discador VoIP, com Ligar agora e o histórico de ligações',
        }],
      },
      {
        categoria: 'novidade',
        titulo: 'Busca na Assertiva',
        texto: 'Na ficha, a aba Assertiva mostra telefones e e-mails encontrados. Se quiser colocar um telefone no cadastro, clique em Adicionar ao cadastro — o sistema pede confirmação, um de cada vez. Essa busca também pode ser feita pela tela de Contatos.',
        imagens: [{
          src: '/versoes/2026-12-02/assertiva-na-ficha.png',
          legenda: 'Aba Assertiva na ficha, com telefones, e-mails e o botão Adicionar ao cadastro',
        }],
      },
      {
        categoria: 'novidade',
        titulo: 'Limpar e rebalancear a carga',
        texto: 'Para administradores. Na importação, o modo Limpar e importar novamente redistribui os negócios em que ainda não houve atendimento. Na etapa Distribuição, use Rebalancear para passar clientes de uma cobradora para outra.',
      },
      {
        categoria: 'melhoria',
        titulo: 'Valores na ficha',
        texto: 'A ficha mostra o valor daquele negócio. Se o cliente tiver mais de um negócio no mês, aparece também o total em aberto. A ficha sempre abre na Visão geral.',
        imagens: [{
          src: '/versoes/2026-12-02/valores-na-ficha.png',
          legenda: 'Cabeçalho da ficha com o valor do negócio e o total em aberto do cliente',
        }],
      },
      {
        categoria: 'melhoria',
        titulo: 'Nova organização da ficha',
        texto: 'As abas ficaram mais fáceis de usar. Os botões Ver Cadastro, WhatsApp e Discador VoIP ficam logo abaixo do valor.',
        imagens: [{
          src: '/versoes/2026-12-02/layout-da-ficha.png',
          legenda: 'Ficha com as abas em formato de pílula e os botões abaixo do valor',
        }],
      },
      {
        categoria: 'melhoria',
        titulo: 'Prévia da distribuição',
        texto: 'Para administradores. Na importação, a prévia da distribuição mostra quem já tinha responsável e o que foi distribuído entre as cobradoras.',
      },
      {
        categoria: 'correcao',
        titulo: 'WhatsApp e a fila do negócio',
        texto: 'Ao enviar WhatsApp, o negócio só muda de fila se estiver em Nova Posição. Nesse caso, ele vai para Contato em Andamento. Se já estiver em outra fila, permanece onde está.',
      },
    ],
  },
  {
    data: '2026-11-26',
    itens: [
      { categoria: 'novidade', texto: 'Listagem de negócios do cliente com totalizador' },
      {
        categoria: 'novidade',
        texto: 'Atalho para ver o cadastro do cliente',
        imagens: [{
          src: '/versoes/2026-11-26/listagem-negocios-e-ver-cadastro.png',
          legenda: 'Aba Negócios da ficha, com totalizador e atalho Ver Cadastro',
        }],
      },
      {
        categoria: 'novidade',
        texto: 'Ordenação por prioridade na lista de negócios',
        imagens: [{
          src: '/versoes/2026-11-26/ordenacao-por-prioridade.png',
          legenda: 'Menu Ordenar com a opção Prioridade',
        }],
      },
      {
        categoria: 'melhoria',
        texto: 'Melhorias na ordenação dos negócios agrupados',
        imagens: [{
          src: '/versoes/2026-11-26/ordenacao-negocios-agrupados.png',
          legenda: 'Card agrupado com competências ordenadas',
        }],
      },
      {
        categoria: 'novidade',
        texto: 'Filtro de origem permite selecionar mais de uma origem',
        imagens: [{
          src: '/versoes/2026-11-26/filtro-origens-multipla-selecao.png',
          legenda: 'Filtro Origens com seleção de várias origens',
        }],
      },
      {
        categoria: 'melhoria',
        texto: 'Rolagem com a roda do mouse no Kanban: ao rolar para baixo é possível ver todas as filas',
        imagens: [{
          src: '/versoes/2026-11-26/kanban-rolagem-filas.png',
          legenda: 'Kanban com rolagem para ver todas as filas',
        }],
      },
      { categoria: 'outros', texto: 'Ajuste no cadastro da Helena' },
      { categoria: 'outros', texto: 'Cadastro da usuária Ymalaia com senha temporária' },
      { categoria: 'outros', texto: 'Cadastro da usuária Elisandra com senha temporária' },
    ],
  },
];

export function obterVersaoAtual(): Versao | null {
  return historicoVersoes[0] ?? null;
}

const formatosData = {
  longo: new Intl.DateTimeFormat('pt-BR', { dateStyle: 'long', timeZone: 'UTC' }),
  curto: new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeZone: 'UTC' }),
};

export function formatarDataVersao(data: string, formato: keyof typeof formatosData = 'longo'): string {
  return formatosData[formato].format(new Date(data));
}
