import { useRef, useState, type ChangeEvent } from 'react';
import { FileUp, Loader2 } from 'lucide-react';
import { importarTemplatesWhatsApp } from '../../services/whatsappService';
import { formatarResultadoImportacaoTemplates } from '../WhatsApp/resultadoImportacaoTemplates';
import { ErroRequisicaoAviso } from '../Erros/ErroRequisicaoAviso';
import { detalharErroRequisicao, type ErroRequisicao } from '../Erros/erroRequisicao';

export function SisnetsulImportarCsv() {
  const arquivoCsv = useRef<HTMLInputElement>(null);
  const [importando, setImportando] = useState(false);
  const [aviso, setAviso] = useState('');
  const [validacao, setValidacao] = useState('');
  const [erro, setErro] = useState<ErroRequisicao | null>(null);

  async function importar(evento: ChangeEvent<HTMLInputElement>) {
    const arquivo = evento.currentTarget.files?.[0];
    evento.currentTarget.value = '';
    if (!arquivo || importando) return;

    setAviso('');
    setValidacao('');
    setErro(null);
    if (!/\.csv$/i.test(arquivo.name)) {
      setValidacao('Selecione um arquivo no formato CSV.');
      return;
    }

    setImportando(true);
    try {
      setAviso(formatarResultadoImportacaoTemplates(await importarTemplatesWhatsApp(arquivo)));
    } catch (falha) {
      setErro(detalharErroRequisicao(falha, 'Não foi possível importar os modelos da Sisnetsul.', '/api/whatsapp/templates/importar', 'POST'));
    } finally {
      setImportando(false);
    }
  }

  return (
    <section className="space-y-3 rounded-2xl border border-slate-200 bg-white p-5 dark:border-slate-800 dark:bg-slate-900">
      <h2 className="text-sm font-semibold">Importar modelos por CSV</h2>
      <p className="text-sm text-slate-600 dark:text-slate-300">Use um arquivo CSV de até 5 MB como alternativa à sincronização com a Sisnetsul.</p>
      <input ref={arquivoCsv} type="file" accept=".csv,text/csv" hidden onChange={evento => void importar(evento)} />
      <button type="button" disabled={importando} aria-busy={importando} onClick={() => arquivoCsv.current?.click()}
        className="inline-flex items-center gap-2 rounded-lg bg-indigo-600 px-4 py-2 text-xs font-semibold text-white disabled:opacity-50">
        {importando ? <Loader2 aria-hidden="true" className="h-4 w-4 animate-spin" /> : <FileUp aria-hidden="true" className="h-4 w-4" />}
        {importando ? 'Importando…' : 'Importar templates (CSV)'}
      </button>
      {validacao && <p role="alert" className="text-sm text-rose-700 dark:text-rose-300">{validacao}</p>}
      {erro && <ErroRequisicaoAviso erro={erro} />}
      {aviso && <p role="status" className="text-sm text-slate-700 dark:text-slate-200">{aviso}</p>}
    </section>
  );
}
