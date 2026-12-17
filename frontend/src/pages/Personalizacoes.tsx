import { useEffect, useState } from 'react';
import { ListChecks, SlidersHorizontal } from 'lucide-react';
import { listarTiposAtividade } from '../services/atividadeTiposService';
import { AtividadesRapidasAdmin } from '../components/Personalizacoes/AtividadesRapidasAdmin';
import { TiposAtividadeAdmin } from '../components/Personalizacoes/TiposAtividadeAdmin';
import { mensagemPersonalizacoes } from '../components/Personalizacoes/CamposPersonalizacoes';
import type { AtividadeTipo } from '../components/Negocios/tiposAtividade';

const abas = [
  { id: 'tipos', titulo: 'Tipos de atividade', Icone: SlidersHorizontal },
  { id: 'rapidas', titulo: 'Atividades rápidas', Icone: ListChecks },
] as const;

export function PersonalizacoesPage() {
  const [aba, setAba] = useState<(typeof abas)[number]['id']>('tipos');
  const [tipos, setTipos] = useState<AtividadeTipo[]>([]);
  const [estado, setEstado] = useState<{ carregando: boolean; erro?: string }>({ carregando: true });
  const [versaoConsulta, setVersaoConsulta] = useState(0);

  useEffect(() => {
    const consulta = new AbortController();
    void listarTiposAtividade(true, consulta.signal).then(tipos => {
      if (consulta.signal.aborted) return;
      setTipos(tipos);
      setEstado({ carregando: false });
    }).catch(erro => {
      if (!consulta.signal.aborted) setEstado({
        carregando: false,
        erro: mensagemPersonalizacoes(erro, 'Não foi possível carregar os tipos de atividade.'),
      });
    });
    return () => consulta.abort();
  }, [versaoConsulta]);

  function atualizarTipo(tipo: AtividadeTipo) {
    setTipos(atuais => [...atuais.filter(item => item.publicId !== tipo.publicId), tipo]
      .sort((a, b) => a.ordem - b.ordem || a.nome.localeCompare(b.nome, 'pt-BR')));
  }

  return (
    <div className="mx-auto w-full max-w-6xl space-y-4">
      <header className="flex items-center gap-3">
        <div className="grid size-10 place-items-center rounded-xl bg-indigo-50 text-indigo-600 dark:bg-indigo-950 dark:text-indigo-300">
          <SlidersHorizontal aria-hidden="true" className="size-5" />
        </div>
        <h1 className="font-display text-2xl font-bold tracking-tight text-slate-900 dark:text-slate-100">Personalizações</h1>
      </header>
      <div role="tablist" aria-label="Personalizações" className="flex flex-wrap gap-1 border-b border-slate-200 dark:border-slate-800"
        onKeyDown={evento => {
          if (!['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(evento.key)) return;
          evento.preventDefault();
          const destino = evento.key === 'Home' ? abas[0] : evento.key === 'End' ? abas[1] : abas.find(item => item.id !== aba);
          if (!destino) return;
          setAba(destino.id);
          evento.currentTarget.querySelector<HTMLButtonElement>(`#personalizacoes-aba-${destino.id}`)?.focus();
        }}>
        {abas.map(({ id, titulo, Icone }) => (
          <button type="button" role="tab" key={id} id={`personalizacoes-aba-${id}`} aria-controls={`personalizacoes-painel-${id}`}
            aria-selected={id === aba} tabIndex={id === aba ? 0 : -1} onClick={() => setAba(id)}
            className={`inline-flex items-center gap-2 border-b-2 px-3 py-2 text-sm font-semibold ${id === aba
              ? 'border-indigo-500 text-indigo-700 dark:text-indigo-300'
              : 'border-transparent text-slate-500 hover:text-slate-900 dark:text-slate-400 dark:hover:text-white'}`}>
            <Icone aria-hidden="true" className="size-4" /> {titulo}
          </button>
        ))}
      </div>
      {estado.carregando && <p role="status" className="text-sm text-slate-500">Carregando personalizações…</p>}
      {estado.erro && (
        <div className="flex flex-wrap items-center gap-3">
          <p role="alert" className="text-sm text-rose-700 dark:text-rose-300">{estado.erro}</p>
          <button type="button" className="text-sm font-semibold text-indigo-700 dark:text-indigo-300" onClick={() => {
            setEstado({ carregando: true });
            setVersaoConsulta(atual => atual + 1);
          }}>Tentar novamente</button>
        </div>
      )}
      {abas.map(({ id }) => (
        <div role="tabpanel" key={id} hidden={id !== aba} id={`personalizacoes-painel-${id}`} aria-labelledby={`personalizacoes-aba-${id}`}>
          {!estado.carregando && !estado.erro && (id === 'tipos'
            ? <TiposAtividadeAdmin tipos={tipos} onAlterar={atualizarTipo}
                onExcluir={publicId => setTipos(atuais => atuais.filter(tipo => tipo.publicId !== publicId))} />
            : aba === id && <AtividadesRapidasAdmin tipos={tipos} />)}
        </div>
      ))}
    </div>
  );
}
