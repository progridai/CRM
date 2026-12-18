import { useEffect, useState } from 'react';
import { listarAtalhos, type AtividadeAtalhoDto } from '../services/negociosService';

export function useQuickActivityTemplates() {
  const [templates, setTemplates] = useState<AtividadeAtalhoDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [erro, setErro] = useState(false);

  useEffect(() => {
    const consulta = new AbortController();
    void listarAtalhos(true, consulta.signal)
      .then(setTemplates)
      .catch(() => { if (!consulta.signal.aborted) setErro(true); })
      .finally(() => { if (!consulta.signal.aborted) setLoading(false); });
    return () => consulta.abort();
  }, []);

  return { templates, loading, erro };
}

export type QuickActivityTemplates = ReturnType<typeof useQuickActivityTemplates>;
