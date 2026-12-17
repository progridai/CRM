import { ErroRequisicaoAviso } from '../Erros/ErroRequisicaoAviso';
import { formatarDetalhesIntegracao } from '../Erros/erroRequisicao';
import type { Dispatch, Ref, SetStateAction } from 'react';
import { AlertCircle, CheckCircle2, XCircle } from 'lucide-react';
import type { WhatsAppDisparoResumoDto, WhatsAppTemplateVariavelDto } from '../../services/whatsappService';
import { limiteVariavel, rotuloVariavel, trechosPrevia } from './whatsappTemplates';

export const classeCampo = 'h-10 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm text-slate-800 outline-none focus:border-emerald-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100';

interface PropsCampos {
  variaveis: WhatsAppTemplateVariavelDto[];
  valoresPadrao: Record<string, string>;
  edicoes: Record<string, string>;
  setEdicoes: Dispatch<SetStateAction<Record<string, string>>>;
  editavel: boolean;
  emMassa: boolean;
  sending: boolean;
}

export function CamposVariaveisWhatsApp({ variaveis, valoresPadrao, edicoes, setEdicoes, editavel, emMassa, sending }: PropsCampos) {
  if (!variaveis.length) return null;

  return (
    <div>
      <div className="grid gap-3 sm:grid-cols-2">
        {variaveis.map((variavel) => {
          const { chave, exemplo } = variavel;
          const valorPadrao = Object.hasOwn(valoresPadrao, chave) ? valoresPadrao[chave] : '';
          const campoEditavel = editavel && variavel.fonte !== 'nome_operador';
          const editado = campoEditavel && Object.hasOwn(edicoes, chave);
          const exibirSugestao = editavel && !!valorPadrao.trim() && !editado &&
            !!variavel.fonte && variavel.fonte !== 'manual' && !variavel.confirmada;
          return (
            <label key={chave} className="flex flex-col">
              <span className="mb-1.5 flex flex-1 flex-wrap content-start items-center gap-1.5 text-[11px] font-bold text-slate-500 dark:text-slate-400">
                <span className="uppercase tracking-wider">{rotuloVariavel(variavel)}</span>
                {exibirSugestao && <span className="rounded bg-sky-100 px-1.5 py-0.5 text-sky-800 dark:bg-sky-950 dark:text-sky-200">Sugerido</span>}
              </span>
              <input
                value={editado ? edicoes[chave] : valorPadrao}
                onChange={(event) => setEdicoes({ ...edicoes, [chave]: event.target.value })}
                maxLength={limiteVariavel(variavel)}
                placeholder={campoEditavel ? exemplo ?? undefined : undefined}
                readOnly={!campoEditavel}
                disabled={sending}
                className={`${classeCampo} shrink-0 read-only:bg-slate-100 dark:read-only:bg-slate-800`}
              />
              {emMassa && <span className="mt-1 block text-[11px] text-slate-500 dark:text-slate-400">Preenchido por cliente</span>}
            </label>
          );
        })}
      </div>
    </div>
  );
}

export function PreviaTextoWhatsApp({ mensagem, modelo, valores, nomeLegado }: {
  mensagem?: string;
  modelo: string;
  valores: Record<string, string>;
  nomeLegado?: boolean;
}) {
  const trechos = trechosPrevia(modelo, valores, nomeLegado);
  return (
    <p className="mt-2 whitespace-pre-wrap break-words text-xs leading-5 text-slate-700 dark:text-slate-300">
      {trechos.includes(null)
        ? trechos.map((trecho, indice) => trecho ?? (
          <strong key={indice} className="rounded bg-amber-100 px-1 text-amber-900 dark:bg-amber-900/70 dark:text-amber-100">[preencher]</strong>
        ))
        : mensagem}
    </p>
  );
}

export function ResultadoDisparoWhatsApp({ resultado, tituloRef }: {
  resultado: WhatsAppDisparoResumoDto;
  tituloRef: Ref<HTMLHeadingElement>;
}) {
  const accepted = resultado.status === 'aceito_fornecedor';
  const uncertain = resultado.status === 'resultado_incerto';

  return (
    <div className={`rounded-2xl border p-5 ${accepted ? 'border-emerald-200 bg-emerald-50 dark:border-emerald-800 dark:bg-emerald-950/30' : uncertain ? 'border-amber-200 bg-amber-50 dark:border-amber-800 dark:bg-amber-950/30' : 'border-rose-200 bg-rose-50 dark:border-rose-800 dark:bg-rose-950/30'}`}>
      <div className="flex items-start gap-3">
        {accepted ? <CheckCircle2 className="h-6 w-6 shrink-0 text-emerald-600" /> : uncertain ? <AlertCircle className="h-6 w-6 shrink-0 text-amber-600" /> : <XCircle className="h-6 w-6 shrink-0 text-rose-600" />}
        <div>
          <h3 ref={tituloRef} tabIndex={-1} className="font-bold text-slate-900 outline-none dark:text-slate-100">{accepted ? 'Campanha aceita pela Sisnetsul' : uncertain ? 'Envio sem confirmação' : 'Envio rejeitado pela Sisnetsul'}</h3>
          <p className="mt-1 text-xs leading-5 text-slate-600 dark:text-slate-300">{resultado.mensagemRetorno || resultado.erro || 'Consulte o histórico para mais detalhes.'}</p>
          <FalhasDisparoWhatsApp resultado={resultado} />
          {resultado.campanhaIdExterno && <p className="mt-2 text-[11px] font-semibold text-slate-500">Campanha externa #{resultado.campanhaIdExterno}</p>}
        </div>
      </div>
    </div>
  );
}


export function FalhasDisparoWhatsApp({ resultado }: { resultado: WhatsAppDisparoResumoDto }) {
  const detalhesIntegracao = formatarDetalhesIntegracao(resultado.falhasIntegracao);
  if (!detalhesIntegracao) return null;

  return <ErroRequisicaoAviso erro={{
    mensagem: 'Consultar falhas da integração Sisnetsul',
    endpoint: '/api/whatsapp/disparos',
    metodo: 'POST',
    status: resultado.status === 'aceito_fornecedor' ? 201 : 502,
    traceId: resultado.falhasIntegracao?.[0]?.traceId,
    horario: resultado.concluidoEm ?? resultado.criadoEm,
    mensagemBackend: resultado.erro,
    detalhesIntegracao,
  }} />;
}
