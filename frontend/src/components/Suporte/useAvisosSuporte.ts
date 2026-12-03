import { useCallback, useEffect, useEffectEvent, useRef, useState } from 'react';
import { listarNaoLidasSuporte, marcarLidasSuporte } from '../../services/suporteService';
import type { MensagemNaoLidaSuporte } from '../../services/suporteService';

const INTERVALO_AVISOS = 60_000;

export function useAvisosSuporte(aoConsultar: (avisos: MensagemNaoLidaSuporte[]) => void) {
  const [abaVisivel, setAbaVisivel] = useState(() => document.visibilityState === 'visible');
  const [naoLidas, setNaoLidas] = useState<MensagemNaoLidaSuporte[]>([]);
  const [vistas, setVistas] = useState<ReadonlySet<string>>(() => new Set());
  const idsVistos = useRef(new Set<string>());
  const leiturasPendentes = useRef(new Set<string>());
  const envio = useRef<AbortController>(undefined);
  const aoConsultarAtual = useEffectEvent(aoConsultar);

  const enviarLeituras = useCallback(async () => {
    if (envio.current || !leiturasPendentes.current.size) return;
    const controller = new AbortController();
    envio.current = controller;
    try {
      while (!controller.signal.aborted && leiturasPendentes.current.size && document.visibilityState === 'visible') {
        const lote = Array.from(leiturasPendentes.current).slice(0, 100);
        await marcarLidasSuporte(lote, controller.signal);
        lote.forEach((id) => leiturasPendentes.current.delete(id));
      }
    } catch {
      // A próxima consulta visível tenta registrar as leituras pendentes.
    } finally {
      if (envio.current === controller) envio.current = undefined;
    }
  }, []);

  const registrarVistas = useCallback((ids: string[]) => {
    if (document.visibilityState !== 'visible') return;
    const novas = ids.filter((id) => !idsVistos.current.has(id));
    if (!novas.length) return;
    for (const id of novas) {
      idsVistos.current.add(id);
      leiturasPendentes.current.add(id);
    }
    const atualizadas = new Set(idsVistos.current);
    setVistas(atualizadas);
    setNaoLidas((avisos) => avisos.filter((aviso) => !atualizadas.has(aviso.id)));
    void enviarLeituras();
  }, [enviarLeituras]);

  useEffect(() => {
    let consulta: AbortController | undefined;
    let intervalo: number | undefined;

    async function consultar() {
      if (document.visibilityState !== 'visible' || consulta) return;
      const controller = new AbortController();
      consulta = controller;
      try {
        await enviarLeituras();
        if (controller.signal.aborted) return;
        const dados = await listarNaoLidasSuporte(controller.signal);
        if (controller.signal.aborted || document.visibilityState !== 'visible') return;
        const avisos = dados.filter((aviso) => !idsVistos.current.has(aviso.id));
        setNaoLidas(avisos);
        aoConsultarAtual(avisos);
      } catch {
        // A consulta de avisos não deve interromper o uso do CRM.
      } finally {
        if (consulta === controller) consulta = undefined;
      }
    }

    function ativarConsultas() {
      void consultar();
      intervalo = window.setInterval(consultar, INTERVALO_AVISOS);
    }

    function atualizarVisibilidade() {
      const visivel = document.visibilityState === 'visible';
      setAbaVisivel(visivel);
      window.clearInterval(intervalo);
      if (visivel) {
        ativarConsultas();
      } else {
        consulta?.abort();
        consulta = undefined;
      }
    }

    if (document.visibilityState === 'visible') ativarConsultas();
    document.addEventListener('visibilitychange', atualizarVisibilidade);
    window.addEventListener('focus', consultar);
    return () => {
      consulta?.abort();
      envio.current?.abort();
      envio.current = undefined;
      window.clearInterval(intervalo);
      document.removeEventListener('visibilitychange', atualizarVisibilidade);
      window.removeEventListener('focus', consultar);
    };
  }, [enviarLeituras]);

  return { abaVisivel, naoLidas, vistas, registrarVistas };
}
