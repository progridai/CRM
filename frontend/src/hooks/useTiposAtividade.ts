import { useEffect, useState } from 'react';
import { listarTiposAtividade } from '../services/atividadeTiposService';
import type { AtividadeTipo } from '../components/Negocios/tiposAtividade';

export function useTiposAtividade() {
  const [tipos, setTipos] = useState<AtividadeTipo[]>([]);
  const [erro, setErro] = useState(false);

  useEffect(() => {
    const consulta = new AbortController();
    void listarTiposAtividade(false, consulta.signal)
      .then(setTipos)
      .catch(() => { if (!consulta.signal.aborted) setErro(true); });
    return () => consulta.abort();
  }, []);

  return { tipos, erro };
}
