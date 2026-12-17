import { useEffect, useRef, useState } from 'react';
import {
  listarOperadoresSisnetsul, ROTA_OPERADORES_SISNETSUL, salvarVinculoSisnetsul,
  type SisnetsulDiretorio, type SisnetsulFila, type SisnetsulOperador,
} from '../../services/sisnetsulService';
import { ErroRequisicaoAviso } from '../Erros/ErroRequisicaoAviso';
import { detalharErroRequisicao, type ErroRequisicao } from '../Erros/erroRequisicao';
import { filasDoAgente } from './sisnetsulVinculos';

const classeSelect = 'w-full rounded-lg border border-slate-200 bg-white p-2 text-sm disabled:opacity-60 dark:border-slate-700 dark:bg-slate-950';

export function SisnetsulOperadores({ diretorio, filaPadrao, revisao }: {
  diretorio: SisnetsulDiretorio;
  filaPadrao?: SisnetsulFila;
  revisao: number;
}) {
  const [operadores, setOperadores] = useState<SisnetsulOperador[] | null>(null);
  const [somenteSemVinculo, setSomenteSemVinculo] = useState(false);
  const [erro, setErro] = useState<ErroRequisicao | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    listarOperadoresSisnetsul(controller.signal).then(dados => {
      if (controller.signal.aborted) return;
      setOperadores(dados);
      setErro(null);
    }).catch(falha => {
      if (!controller.signal.aborted) setErro(detalharErroRequisicao(falha,
        'Não foi possível carregar os usuários e seus vínculos com a Sisnetsul.', ROTA_OPERADORES_SISNETSUL, 'GET'));
    });
    return () => controller.abort();
  }, [revisao]);

  const agentesAtivos = new Set(diretorio.agentes.map(agente => agente.id));
  const temVinculoAtivo = (item: SisnetsulOperador) => item.agenteId !== null && agentesAtivos.has(item.agenteId);
  const temExibidos = operadores?.some(item => !somenteSemVinculo || !temVinculoAtivo(item));

  function registrarSalvo(operador: SisnetsulOperador) {
    setOperadores(anteriores => anteriores?.map(item => item.usuarioId === operador.usuarioId ? operador : item) ?? null);
  }

  return (
    <section className="space-y-3 rounded-2xl border border-slate-200 bg-white p-5 dark:border-slate-800 dark:bg-slate-900">
      <h2 className="text-sm font-semibold">Usuários e filas</h2>
      <p className="text-sm text-slate-600 dark:text-slate-300">Vincule cada usuário a um agente Sisnetsul. Escolha uma fila do agente ou mantenha a fila padrão da integração.</p>
      <label className="flex w-fit items-center gap-2 text-sm">
        <input type="checkbox" checked={somenteSemVinculo} onChange={evento => setSomenteSemVinculo(evento.target.checked)} />
        Somente sem vínculo
      </label>
      {erro && <ErroRequisicaoAviso erro={erro} />}
      {!operadores && !erro && <p role="status" className="text-sm text-slate-500">Carregando usuários…</p>}
      {operadores && !temExibidos && <p className="text-sm text-slate-500">Nenhum usuário encontrado.</p>}
      {operadores && (
        <div className="overflow-x-auto" hidden={!temExibidos}>
          <table className="w-full min-w-[630px] table-fixed text-left text-sm">
            <thead className="bg-slate-50 text-xs text-slate-600 dark:bg-slate-800 dark:text-slate-300">
              <tr>{['Usuário do Progrid+', 'Agente Sisnetsul', 'Fila do disparo', 'Status'].map(titulo =>
                <th key={titulo} scope="col" className={titulo === 'Status' ? 'w-24 p-2' : 'p-2'}>{titulo}</th>)}</tr>
            </thead>
            {operadores.map(operador => {
              const vinculoAtivo = temVinculoAtivo(operador);
              return <LinhaOperador key={operador.usuarioId}
                operador={operador} diretorio={diretorio} filaPadrao={filaPadrao}
                vinculoAtivo={vinculoAtivo} oculto={somenteSemVinculo && vinculoAtivo} aoSalvar={registrarSalvo} />;
            })}
          </table>
        </div>
      )}
    </section>
  );
}

function LinhaOperador({ operador, diretorio, filaPadrao, vinculoAtivo, oculto, aoSalvar }: {
  operador: SisnetsulOperador;
  diretorio: SisnetsulDiretorio;
  filaPadrao?: SisnetsulFila;
  vinculoAtivo: boolean;
  oculto: boolean;
  aoSalvar: (operador: SisnetsulOperador) => void;
}) {
  const [pendente, setPendente] = useState<Pick<SisnetsulOperador, 'agenteId' | 'filaId'> | null>(null);
  const [salvo, setSalvo] = useState(false);
  const [erro, setErro] = useState<ErroRequisicao | null>(null);
  const requisicaoEmCurso = useRef(false);
  const { agenteId, filaId } = pendente ?? operador;
  const agente = diretorio.agentes.find(item => item.id === agenteId);
  const filas = filasDoAgente(diretorio.filas, agente);
  const filaValida = filaId === null || filas.some(fila => fila.id === filaId);
  const nome = operador.nome || operador.login;

  useEffect(() => {
    if (!salvo) return;
    const timer = window.setTimeout(() => setSalvo(false), 3000);
    return () => window.clearTimeout(timer);
  }, [salvo]);

  function trocarAgente(valor: string) {
    const id = valor ? Number(valor) : null;
    const novoAgente = diretorio.agentes.find(item => item.id === id);
    const novaFila = filasDoAgente(diretorio.filas, novoAgente).some(fila => fila.id === filaId) ? filaId : null;
    void salvar(id, novaFila);
  }

  async function salvar(novoAgenteId: number | null, novaFilaId: number | null) {
    if (requisicaoEmCurso.current || (novoAgenteId === operador.agenteId && novaFilaId === operador.filaId)) return;
    const novoAgente = diretorio.agentes.find(item => item.id === novoAgenteId);
    requisicaoEmCurso.current = true;
    setPendente({ agenteId: novoAgenteId, filaId: novaFilaId });
    setSalvo(false);
    setErro(null);
    try {
      await salvarVinculoSisnetsul(operador.usuarioId, novoAgenteId, novaFilaId);
      aoSalvar({ ...operador, agenteId: novoAgenteId, agenteNome: novoAgente?.nome ?? null, filaId: novaFilaId });
      setSalvo(true);
    } catch (falha) {
      setErro(detalharErroRequisicao(falha, 'Não foi possível salvar o vínculo com a Sisnetsul.',
        `${ROTA_OPERADORES_SISNETSUL}/${operador.usuarioId}`, 'PUT'));
    } finally {
      setPendente(null);
      requisicaoEmCurso.current = false;
    }
  }

  return (
    <tbody hidden={oculto} className="border-b border-slate-100 dark:border-slate-800">
      <tr>
        <th scope="row" className="p-2 align-middle">
          <span className="block break-words font-semibold">{nome}</span>
          {operador.nome && <span className="block break-words text-xs font-normal text-slate-500">{operador.login}</span>}
          {!vinculoAtivo && <span className="mt-1 inline-block rounded-full bg-amber-100 px-2 py-0.5 text-xs text-amber-900 dark:bg-amber-950 dark:text-amber-200">
            {operador.agenteId === null ? 'Sem vínculo' : 'Sem vínculo ativo'}
          </span>}
        </th>
        <td className="p-2">
          <select aria-label={`Agente Sisnetsul de ${nome}`} className={classeSelect}
            value={agenteId ?? ''} disabled={!!pendente} onChange={evento => trocarAgente(evento.target.value)}>
            <option value="">Sem agente</option>
            {!agente && agenteId !== null && <option value={agenteId} disabled>{operador.agenteNome || 'Agente'} (indisponível)</option>}
            {diretorio.agentes.map(item => <option key={item.id} value={item.id}>{item.nome}</option>)}
          </select>
        </td>
        <td className="p-2">
          <select aria-label={`Fila de ${nome}`} className={classeSelect}
            value={filaId ?? ''} disabled={!!pendente || !agente}
            onChange={evento => void salvar(agenteId, evento.target.value ? Number(evento.target.value) : null)}>
            <option value="">{filaPadrao ? `${filaPadrao.nome} (padrão)` : 'Sem fila padrão configurada'}</option>
            {!filaValida && <option value={filaId ?? ''} disabled>Fila salva indisponível</option>}
            {filas.map(fila => <option key={fila.id} value={fila.id}>{fila.nome}</option>)}
          </select>
        </td>
        <td className="p-2">
          <span role="status" className={salvo ? 'text-xs text-emerald-700 dark:text-emerald-300' : 'text-xs text-slate-500'}>
            {pendente ? 'Salvando…' : salvo ? 'Salvo ✓' : ''}
          </span>
        </td>
      </tr>
      {erro && <tr><td colSpan={4} className="px-2 pb-2"><ErroRequisicaoAviso erro={erro} /></td></tr>}
    </tbody>
  );
}
