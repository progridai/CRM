import { useEffect, useState, type FormEvent } from 'react';
import { Plus } from 'lucide-react';
import { atualizarAtalho, criarAtalho, excluirAtalho, listarAtalhos, type AtividadeAtalhoDto, type SalvarAtividadeAtalhoCommand } from '../../services/negociosService';
import { classeCampoTipo, IconeTipoAtividade, SeletorTipoAtividade } from '../Negocios/TipoAtividadeCampos';
import { apresentacaoAtividade, tiposParaRegistro, type AtividadeTipo } from '../Negocios/tiposAtividade';
import { classeAcao, classePainel, classePrincipal, mensagemPersonalizacoes } from './CamposPersonalizacoes';

export function AtividadesRapidasAdmin({ tipos }: { tipos: readonly AtividadeTipo[] }) {
  const tiposManuais = tiposParaRegistro(tipos);
  const [atalhos, setAtalhos] = useState<AtividadeAtalhoDto[]>();
  const [formulario, setFormulario] = useState<{ publicId?: string; dados: SalvarAtividadeAtalhoCommand }>();
  const [ocupado, setOcupado] = useState(false);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');
  const tipoSelecionado = tiposManuais.some(tipo => tipo.codigo === formulario?.dados.tipo)
    ? formulario?.dados.tipo ?? '' : '';

  useEffect(() => {
    const consulta = new AbortController();
    void listarAtalhos(false, consulta.signal).then(setAtalhos).catch(erro => {
      if (!consulta.signal.aborted) setErro(mensagemPersonalizacoes(erro, 'Não foi possível carregar as atividades rápidas.'));
    });
    return () => consulta.abort();
  }, []);

  function abrir(atalho?: AtividadeAtalhoDto) {
    setErro('');
    setAviso('');
    if (atalho) {
      const { publicId, ...dados } = atalho;
      setFormulario({ publicId, dados });
      return;
    }
    setFormulario({ dados: { nome: '', tipo: tiposManuais[0]?.codigo ?? '', tituloPadrao: '', ordem: 0, ativo: true } });
  }

  function alterar(dados: Partial<SalvarAtividadeAtalhoCommand>) {
    setFormulario(atual => atual && { ...atual, dados: { ...atual.dados, ...dados } });
  }

  async function executar(acao: () => Promise<void>, sucesso: string) {
    setOcupado(true);
    setErro('');
    setAviso('');
    try {
      await acao();
      setAviso(sucesso);
    } catch (erro) {
      setErro(mensagemPersonalizacoes(erro, 'Não foi possível alterar a atividade rápida.'));
    } finally {
      setOcupado(false);
    }
  }

  function salvar(evento: FormEvent) {
    evento.preventDefault();
    if (!formulario || !tipoSelecionado || ocupado) return;
    void executar(async () => {
      const { publicId, dados } = formulario;
      if (publicId) {
        await atualizarAtalho(publicId, dados);
        setAtalhos(atuais => atuais?.map(atalho => atalho.publicId === publicId ? { publicId, ...dados } : atalho));
      } else {
        const criado = await criarAtalho(dados);
        setAtalhos(atuais => [...(atuais ?? []), { ...criado, ...dados }]);
      }
      setFormulario(undefined);
    }, 'Atividade rápida salva.');
  }

  function excluir(atalho: AtividadeAtalhoDto) {
    if (!window.confirm(`Excluir a atividade rápida “${atalho.nome}”?`)) return;
    void executar(async () => {
      await excluirAtalho(atalho.publicId);
      setAtalhos(atuais => atuais?.filter(item => item.publicId !== atalho.publicId));
    }, 'Atividade rápida excluída.');
  }

  return (
    <section className={`space-y-4 ${classePainel}`} aria-label="Cadastro de atividades rápidas">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 className="text-sm font-bold">Atividades rápidas</h2>
        <button type="button" disabled={ocupado || !!formulario || !atalhos || !tiposManuais.length} onClick={() => abrir()}
          className={`inline-flex items-center gap-1.5 ${classePrincipal}`}>
          <Plus aria-hidden="true" className="size-4" /> Nova atividade rápida
        </button>
      </div>
      {!tiposManuais.length && <p className="text-sm text-slate-500">Ative um tipo de atividade para cadastrar atalhos.</p>}
      {erro && <p role="alert" className="text-sm text-rose-700 dark:text-rose-300">{erro}</p>}
      {aviso && <p role="status" className="text-sm text-emerald-700 dark:text-emerald-300">{aviso}</p>}
      {!atalhos && !erro && <p role="status" className="text-sm text-slate-500">Carregando atividades rápidas…</p>}
      {formulario && (
        <form onSubmit={salvar} className="rounded-lg border border-slate-200 p-3 dark:border-slate-700">
          <fieldset disabled={ocupado} className="grid gap-3 sm:grid-cols-2">
            <legend className="mb-3 text-sm font-semibold">{formulario.publicId ? 'Editar atividade rápida' : 'Nova atividade rápida'}</legend>
            <label className="space-y-1 text-xs font-semibold">Nome do atalho
              <input autoFocus required maxLength={100} value={formulario.dados.nome} className={classeCampoTipo}
                onChange={evento => alterar({ nome: evento.target.value })} />
            </label>
            <SeletorTipoAtividade tipos={tiposManuais} valor={tipoSelecionado} onChange={tipo => alterar({ tipo })} />
            {formulario.dados.tipo && !tipoSelecionado && (
              <p className="text-xs text-amber-700 dark:text-amber-300 sm:col-span-2">O tipo atual está indisponível. Selecione um tipo ativo para salvar.</p>
            )}
            <label className="space-y-1 text-xs font-semibold">Título da atividade
              <input required maxLength={150} value={formulario.dados.tituloPadrao} className={classeCampoTipo}
                onChange={evento => alterar({ tituloPadrao: evento.target.value })} />
            </label>
            <label className="space-y-1 text-xs font-semibold">Ordem
              <input type="number" required value={formulario.dados.ordem} className={classeCampoTipo}
                onChange={evento => alterar({ ordem: Number(evento.target.value) })} />
            </label>
            <label className="space-y-1 text-xs font-semibold sm:col-span-2">Descrição da atividade
              <textarea rows={2} value={formulario.dados.descricaoPadrao ?? ''} className={`py-2 ${classeCampoTipo}`}
                onChange={evento => alterar({ descricaoPadrao: evento.target.value })} />
            </label>
            <label className="flex items-center gap-2 text-xs font-semibold">
              <input type="checkbox" checked={formulario.dados.ativo} onChange={evento => alterar({ ativo: evento.target.checked })} />
              Atalho ativo
            </label>
            <div className="flex flex-wrap items-center gap-2 sm:col-span-2">
              <button type="submit" disabled={!tipoSelecionado} className={classePrincipal}>Salvar</button>
              <button type="button" className={classeAcao} onClick={() => setFormulario(undefined)}>Cancelar</button>
            </div>
          </fieldset>
        </form>
      )}
      {atalhos?.length === 0 && <p className="text-sm text-slate-500">Nenhuma atividade rápida cadastrada.</p>}
      <ul className="divide-y divide-slate-100 dark:divide-slate-800">
        {atalhos?.toSorted((a, b) => a.ordem - b.ordem || a.nome.localeCompare(b.nome, 'pt-BR')).map(atalho => {
          const visual = apresentacaoAtividade(atalho, tipos);
          const tipoDisponivel = tiposManuais.some(tipo => tipo.codigo === atalho.tipo);
          return (
            <li key={atalho.publicId} className="flex flex-wrap items-center justify-between gap-3 py-3">
              <div className="flex items-center gap-2.5">
                <IconeTipoAtividade {...visual} />
                <div>
                  <p className="text-sm font-semibold">{atalho.nome}</p>
                  <p className="text-xs text-slate-500 dark:text-slate-400">
                    {visual.nome} · {atalho.tituloPadrao} · {atalho.ativo ? 'Ativo' : 'Inativo'}
                    {!tipoDisponivel && ' · Tipo indisponível'}
                  </p>
                </div>
              </div>
              <div className="flex gap-1.5">
                <button type="button" disabled={ocupado || !!formulario} className={classeAcao}
                  aria-label={`Editar ${atalho.nome}`} onClick={() => abrir(atalho)}>Editar</button>
                <button type="button" disabled={ocupado || !!formulario} className={classeAcao}
                  aria-label={`Excluir ${atalho.nome}`} onClick={() => excluir(atalho)}>Excluir</button>
              </div>
            </li>
          );
        })}
      </ul>
    </section>
  );
}
