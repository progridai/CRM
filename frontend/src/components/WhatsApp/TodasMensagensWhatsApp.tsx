import { useMemo, useState } from 'react';
import type { WhatsAppPreviewDestinatarioDto } from '../../services/whatsappService';
import { filtrarMensagens } from './whatsappTemplates';

export function TodasMensagensWhatsApp({ destinatarios }: { destinatarios: WhatsAppPreviewDestinatarioDto[] }) {
  const [aberto, setAberto] = useState(true);
  const [busca, setBusca] = useState('');
  const resultados = useMemo(() => aberto ? filtrarMensagens(destinatarios, busca) : [], [aberto, destinatarios, busca]);

  return (
    <section className="rounded-xl border border-slate-200 dark:border-slate-800">
      <button type="button" aria-expanded={aberto} onClick={() => setAberto(!aberto)}
        className="flex w-full justify-between gap-2 px-4 py-3 text-left text-xs font-bold text-slate-800 dark:text-slate-100"
      >
        Todas as mensagens
        <span className="text-xs font-normal text-slate-500 dark:text-slate-400">{destinatarios.length}</span>
      </button>
      {aberto && (
        <div className="space-y-2 border-t border-slate-200 p-3 dark:border-slate-800">
          <input type="search" aria-label="Buscar nas mensagens" placeholder="Buscar por nome, telefone ou texto"
            value={busca} onChange={(event) => setBusca(event.target.value)}
            className="h-9 w-full rounded-lg border border-slate-200 bg-white px-3 text-xs text-slate-800 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100"
          />
          <p role="status" className="text-xs text-slate-500 dark:text-slate-400">
            {resultados.length === 0 ? 'Nenhuma mensagem encontrada.' : `${resultados.length} de ${destinatarios.length} mensagens`}
          </p>
          {resultados.length > 0 && (
            <ul className="max-h-72 divide-y divide-slate-200 overflow-auto rounded-lg border border-slate-200 dark:divide-slate-800 dark:border-slate-800">
              {resultados.map((item) => (
                <li key={item.numero} className="space-y-1 p-3 text-xs [contain-intrinsic-size:auto_6rem] [content-visibility:auto]">
                  <div className="flex flex-wrap justify-between gap-1">
                    <span className="font-semibold text-slate-900 dark:text-slate-100">{item.nome}</span>
                    <span className="text-slate-500 dark:text-slate-400">+{item.numero}</span>
                  </div>
                  <p className="whitespace-pre-wrap break-words leading-5 text-slate-700 dark:text-slate-300">{item.mensagem}</p>
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </section>
  );
}
