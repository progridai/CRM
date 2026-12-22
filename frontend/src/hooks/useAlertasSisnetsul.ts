import { useEffect, useState } from 'react';
import { detalharErroRequisicao, type ErroRequisicao } from '../components/Erros/erroRequisicao';
import { listarAlertasSisnetsul, marcarAlertaSisnetsulVisto, type SisnetsulAlerta } from '../services/sisnetsulAlertasService';

import { avisarAlteracaoAlertasSisnetsul, observarAlertasSisnetsul } from '../services/atualizacaoAlertasSisnetsul';

export function useAlertasSisnetsul(kanban: boolean) {
  const [alertas, setAlertas] = useState<SisnetsulAlerta[]>([]);
  const [erroLista, setErroLista] = useState<ErroRequisicao>();
  const [erroVisto, setErroVisto] = useState<ErroRequisicao>();

  useEffect(() => {
    let consulta: AbortController | undefined;
    function atualizar() {
      consulta?.abort();
      const atual = new AbortController();
      consulta = atual;
      void listarAlertasSisnetsul(kanban, atual.signal)
        .then(itens => {
          if (atual.signal.aborted) return;
          setAlertas(itens);
          setErroLista(undefined);
        })
        .catch(erro => {
          if (!atual.signal.aborted) {
            setErroLista(detalharErroRequisicao(erro, 'Não foi possível carregar os alertas da Sisnetsul.'));
          }
        });
    }

    const parar = observarAlertasSisnetsul(atualizar);
    return () => {
      consulta?.abort();
      parar();
    };
  }, [kanban]);

  async function marcarVisto(id: string) {
    setErroVisto(undefined);
    try {
      await marcarAlertaSisnetsulVisto(id);
      avisarAlteracaoAlertasSisnetsul();
    } catch (erro) {
      setErroVisto(detalharErroRequisicao(erro, 'Não foi possível marcar o alerta da Sisnetsul como visto.'));
    }
  }

  return { alertas, erro: erroVisto ?? erroLista, marcarVisto };
}
