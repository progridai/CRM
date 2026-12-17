import { ErroRequisicaoAviso } from '../Erros/ErroRequisicaoAviso';
import { detalharErroRequisicao, type ErroRequisicao } from '../Erros/erroRequisicao';
import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { Send } from 'lucide-react';
import { enviarSmsMassa, erroSms, resultadoSmsComFalha, prepararSmsMassa, type SmsDisparo, type SmsPrevia } from '../../services/comteleService';
import { botaoSms, resumoSms } from './smsApresentacao';
import { SmsMensagem } from './SmsComum';
import { SmsDialog } from './SmsDialog';

export function SmsDisparoModal({ negocioIds, estipulantes, fechar, concluir }: {
  negocioIds: string[];
  estipulantes: string[];
  fechar: () => void;
  concluir: () => void;
}) {
  const [previa, setPrevia] = useState<SmsPrevia | null>(null);
  const [texto, setTexto] = useState('');
  const [operacao, setOperacao] = useState<string | null>(null);
  const [erro, setErro] = useState<ErroRequisicao | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [resultado, setResultado] = useState<SmsDisparo | null>(null);

  useEffect(() => {
    let ativo = true;
    prepararSmsMassa(negocioIds, estipulantes).then(
      (dados) => { if (ativo) setPrevia(dados); },
      (falha: unknown) => { if (ativo) setErro(detalharErroRequisicao(falha, erroSms(falha))); },
    );
    return () => { ativo = false; };
  }, [negocioIds, estipulantes]);

  async function enviar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (!previa?.chaveConfigurada || !previa.totalValidos || enviando || resultado || !texto.trim()) return;
    const id = operacao ?? crypto.randomUUID();
    setOperacao(id);
    setEnviando(true);
    setErro(null);
    try {
      setResultado(await enviarSmsMassa(id, negocioIds, texto, previa.revisao, estipulantes));
      concluir();
    } catch (falha) {
      setErro(detalharErroRequisicao(falha, erroSms(falha)));
      const disparo = resultadoSmsComFalha(falha);
      if (disparo) {
        setResultado(disparo);
        concluir();
      }
    } finally {
      setEnviando(false);
    }
  }

  return (
    <SmsDialog titulo="Revisar disparo SMS" fechar={fechar} ocupado={enviando}>
      {erro && <ErroRequisicaoAviso erro={erro} />}
      {!previa && !erro && <p role="status" className="text-sm text-slate-500">Preparando destinatários…</p>}
      {previa && (
        <form onSubmit={enviar} className="space-y-4">
          <p className="text-sm text-slate-600 dark:text-slate-300">
            {previa.totalValidos} destinatário(s) · {previa.destinatarios.length - previa.totalValidos} excluído(s) · até {previa.totalLotes} lote(s).
            Cada lote envia a mesma mensagem para até 100 números.
          </p>
          {!previa.chaveConfigurada && <p className="text-sm text-amber-700 dark:text-amber-300">A chave de API da Comtele ainda precisa ser configurada.</p>}
          <ul aria-label="Prévia dos destinatários"
            className="max-h-60 divide-y divide-slate-100 overflow-y-auto rounded-xl border border-slate-200 dark:divide-slate-800 dark:border-slate-800">
            {previa.destinatarios.map((item) => (
              <li key={item.negocioPublicId} className="flex flex-wrap items-center justify-between gap-x-3 gap-y-1 px-3 py-2 text-sm">
                <span className="font-semibold">{item.nome}</span>
                <span className={item.motivo ? 'text-amber-700 dark:text-amber-300' : 'text-slate-500'}>
                  {item.telefone ?? 'Sem número'}{item.motivo && ` · ${item.motivo}`}
                </span>
              </li>
            ))}
          </ul>
          <SmsMensagem texto={texto} desabilitado={enviando || !!resultado}
            alterar={(valor) => { setTexto(valor); setOperacao(null); }} />
          {resultado ? (
            <p role="status" className="text-sm">
              {resumoSms(resultado)}. Consulte o histórico para ver o resultado por destinatário.
            </p>
          ) : (
            <button type="submit" className={botaoSms}
              disabled={enviando || !previa.chaveConfigurada || !previa.totalValidos || !texto.trim()}>
              <Send className="h-4 w-4" />
              {enviando ? 'Enviando lotes…' : operacao && erro ? 'Verificar ou tentar novamente' : 'Confirmar disparo'}
            </button>
          )}
        </form>
      )}
    </SmsDialog>
  );
}
