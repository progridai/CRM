import { useState } from 'react';
import { Download, Loader2 } from 'lucide-react';
import { baixarPlanilhaPendencias, type ImportacaoPendenciaArquivoDto } from '../../services/importacoesService';

export function BaixarPendencia({ lote, rotulo = 'Baixar planilha de pendências' }: {
  lote: ImportacaoPendenciaArquivoDto;
  rotulo?: string;
}) {
  const [baixando, setBaixando] = useState(false);
  const [erro, setErro] = useState(false);

  async function baixar() {
    setBaixando(true);
    setErro(false);
    try {
      await baixarPlanilhaPendencias(lote);
    } catch {
      setErro(true);
    } finally {
      setBaixando(false);
    }
  }

  return <div>
    <button type="button" disabled={baixando} onClick={() => void baixar()}
      className="inline-flex min-h-8 items-center gap-1.5 rounded-lg border border-slate-200 px-2.5 py-1 text-xs font-semibold hover:bg-slate-100 disabled:opacity-50 dark:border-slate-700 dark:hover:bg-slate-800">
      {baixando ? <Loader2 className="size-3.5 animate-spin" /> : <Download className="size-3.5" />}
      {rotulo}
    </button>
    {erro && <p role="alert" className="mt-1 text-xs text-rose-600 dark:text-rose-400">Não foi possível baixar a planilha.</p>}
  </div>;
}
