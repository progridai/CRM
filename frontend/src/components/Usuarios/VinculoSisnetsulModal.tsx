import { useEffect, useState } from 'react';
import type { UsuarioDto } from '../../services/usuariosService';
import {
  obterVinculoSisnetsul, ROTA_SISNETSUL, salvarVinculoSisnetsul, type SisnetsulDiretorio,
} from '../../services/sisnetsulService';

import { ErroRequisicaoAviso } from '../Erros/ErroRequisicaoAviso';
import { detalharErroRequisicao, type ErroRequisicao } from '../Erros/erroRequisicao';

const campo = 'mt-1 block h-10 w-full rounded-lg border border-slate-200 bg-white px-3 dark:border-slate-700 dark:bg-slate-950';

export function VinculoSisnetsulModal({ operador, diretorio, fechar }: {
  operador: UsuarioDto;
  diretorio: SisnetsulDiretorio;
  fechar: () => void;
}) {
  const [agenteId, setAgenteId] = useState<number | null>(null);
  const [filaId, setFilaId] = useState<number | null>(null);
  const [nomeSalvo, setNomeSalvo] = useState('');
  const [carregado, setCarregado] = useState(false);
  const [salvando, setSalvando] = useState(false);
  const [erro, setErro] = useState<ErroRequisicao | null>(null);
  const rota = `${ROTA_SISNETSUL}/operadores/${operador.usuarioId}`;

  useEffect(() => {
    const controller = new AbortController();
    obterVinculoSisnetsul(operador.usuarioId, controller.signal).then(vinculo => {
      if (controller.signal.aborted) return;
      setAgenteId(vinculo?.agenteId ?? null);
      setFilaId(vinculo?.filaId ?? null);
      setNomeSalvo(vinculo?.agenteNome ?? '');
      setCarregado(true);
    }).catch(falha => {
      if (!controller.signal.aborted)
        setErro(detalharErroRequisicao(falha, 'Não foi possível carregar o vínculo Sisnet.', rota, 'GET'));
    });
    return () => controller.abort();
  }, [operador.usuarioId, rota]);

  const agente = diretorio.agentes.find(item => item.id === agenteId);
  const filas = diretorio.filas.filter(item => agente?.filas.includes(item.nome));
  const filaInvalida = filaId !== null && !filas.some(item => item.id === filaId);
  const agenteInativo = agenteId !== null && !agente;

  async function salvar(event: React.FormEvent) {
    event.preventDefault();
    if (!carregado || salvando || agenteInativo || filaInvalida) return;
    setErro(null);
    setSalvando(true);
    try {
      await salvarVinculoSisnetsul(operador.usuarioId, agenteId, filaId);
      fechar();
    } catch (falha) {
      setErro(detalharErroRequisicao(falha, 'Não foi possível salvar o vínculo Sisnet.', rota, 'PUT'));
    } finally {
      setSalvando(false);
    }
  }

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/50 p-4"
      onKeyDown={event => { if (event.key === 'Escape' && !salvando) fechar(); }}>
      <form role="dialog" aria-modal="true" aria-labelledby="vinculo-sisnetsul" onSubmit={salvar}
        className="w-full max-w-md space-y-4 rounded-xl bg-white p-5 text-sm text-slate-800 shadow-xl dark:bg-slate-900 dark:text-slate-100">
        <div>
          <h2 id="vinculo-sisnetsul" className="font-semibold">Vínculo com Sisnet</h2>
          <p className="text-slate-500">{operador.nome}</p>
        </div>
        {erro && <ErroRequisicaoAviso erro={erro} />}
        {!carregado && !erro && <p role="status">Carregando vínculo…</p>}
        {carregado && (
          <>
            {diretorio.agentes.length === 0 && <p>Sincronize o catálogo em Integrações &gt; WhatsApp para carregar os agentes.</p>}
            <label className="block">Agente no Sisnet
              <select className={campo} disabled={salvando} value={agenteId ?? ''}
                onChange={event => { setAgenteId(event.target.value ? Number(event.target.value) : null); setFilaId(null); }}>
                <option value="">Sem vínculo</option>
                {agenteInativo && <option value={agenteId!} disabled>{nomeSalvo} (inativo)</option>}
                {diretorio.agentes.map(item => <option key={item.id} value={item.id}>{item.nome} (#{item.id})</option>)}
              </select>
            </label>
            <label className="block">Fila do operador
              <select className={campo} disabled={salvando || !agente} value={filaId ?? ''}
                onChange={event => setFilaId(event.target.value ? Number(event.target.value) : null)}>
                <option value="">Usar fila padrão da integração</option>
                {filaInvalida && <option value={filaId!} disabled>Fila atual indisponível</option>}
                {filas.map(item => <option key={item.id} value={item.id}>{item.nome}</option>)}
              </select>
            </label>
          </>
        )}
        <div className="flex justify-end gap-2">
          <button type="button" onClick={fechar} disabled={salvando} className="rounded-lg border border-slate-200 px-4 py-2 dark:border-slate-700">Cancelar</button>
          <button type="submit" disabled={!carregado || salvando || agenteInativo || filaInvalida}
            className="rounded-lg bg-indigo-600 px-4 py-2 font-semibold text-white disabled:opacity-50">{salvando ? 'Salvando…' : 'Salvar vínculo'}</button>
        </div>
      </form>
    </div>
  );
}
