import { useState, type FormEvent } from 'react';
import { Plus } from 'lucide-react';
import { alterarStatusTipoAtividade, criarTipoAtividade, editarTipoAtividade, excluirTipoAtividade } from '../../services/atividadeTiposService';
import { classeCampoTipo, coresAtividade, IconeTipoAtividade, iconesAtividade } from '../Negocios/TipoAtividadeCampos';
import type { AtividadeTipo, SalvarAtividadeTipo } from '../Negocios/tiposAtividade';
import { classeAcao, classePainel, classePrincipal, mensagemPersonalizacoes } from './CamposPersonalizacoes';

const novoTipo: SalvarAtividadeTipo = { nome: '', icone: 'anotacao', cor: 'indigo' };

export function TiposAtividadeAdmin({ tipos, onAlterar, onExcluir }: {
  tipos: readonly AtividadeTipo[];
  onAlterar: (tipo: AtividadeTipo) => void;
  onExcluir: (publicId: string) => void;
}) {
  const [formulario, setFormulario] = useState<{ publicId?: string; dados: SalvarAtividadeTipo }>();
  const [ocupado, setOcupado] = useState(false);
  const [erro, setErro] = useState('');
  const [aviso, setAviso] = useState('');

  function abrir(tipo?: AtividadeTipo) {
    setErro('');
    setAviso('');
    setFormulario(tipo
      ? { publicId: tipo.publicId, dados: { nome: tipo.nome, icone: tipo.icone, cor: tipo.cor } }
      : { dados: novoTipo });
  }

  async function executar(acao: () => Promise<void>, sucesso: string) {
    setOcupado(true);
    setErro('');
    setAviso('');
    try {
      await acao();
      setAviso(sucesso);
    } catch (erro) {
      setErro(mensagemPersonalizacoes(erro, 'Não foi possível alterar o tipo de atividade.'));
    } finally {
      setOcupado(false);
    }
  }

  function salvar(evento: FormEvent) {
    evento.preventDefault();
    if (!formulario || ocupado) return;
    void executar(async () => {
      const { publicId, dados } = formulario;
      onAlterar(publicId ? await editarTipoAtividade(publicId, dados) : await criarTipoAtividade(dados));
      setFormulario(undefined);
    }, 'Tipo de atividade salvo.');
  }

  function excluir(tipo: AtividadeTipo) {
    if (!window.confirm(`Excluir o tipo “${tipo.nome}”?`)) return;
    void executar(async () => {
      await excluirTipoAtividade(tipo.publicId);
      onExcluir(tipo.publicId);
    }, 'Tipo de atividade excluído.');
  }

  return (
    <section className={`space-y-4 ${classePainel}`} aria-label="Cadastro de tipos de atividade">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 className="text-sm font-bold">Tipos de atividade</h2>
        <button type="button" disabled={ocupado || !!formulario} onClick={() => abrir()} className={`inline-flex items-center gap-1.5 ${classePrincipal}`}>
          <Plus aria-hidden="true" className="size-4" /> Novo tipo
        </button>
      </div>
      {erro && <p role="alert" className="text-sm text-rose-700 dark:text-rose-300">{erro}</p>}
      {aviso && <p role="status" className="text-sm text-emerald-700 dark:text-emerald-300">{aviso}</p>}
      {formulario && (
        <form onSubmit={salvar} className="rounded-lg border border-slate-200 p-3 dark:border-slate-700">
          <fieldset disabled={ocupado} className="grid gap-3 sm:grid-cols-3">
            <legend className="mb-3 text-sm font-semibold">{formulario.publicId ? 'Editar tipo' : 'Novo tipo'}</legend>
            <label className="space-y-1 text-xs font-semibold">Nome
              <input autoFocus required maxLength={100} value={formulario.dados.nome} className={classeCampoTipo}
                onChange={evento => setFormulario({ ...formulario, dados: { ...formulario.dados, nome: evento.target.value } })} />
            </label>
            <label className="space-y-1 text-xs font-semibold">Ícone
              <select value={formulario.dados.icone} className={classeCampoTipo}
                onChange={evento => setFormulario({ ...formulario, dados: { ...formulario.dados, icone: evento.target.value } })}>
                {iconesAtividade.map(icone => <option key={icone.codigo} value={icone.codigo}>{icone.nome}</option>)}
              </select>
            </label>
            <label className="space-y-1 text-xs font-semibold">Cor
              <select value={formulario.dados.cor} className={classeCampoTipo}
                onChange={evento => setFormulario({ ...formulario, dados: { ...formulario.dados, cor: evento.target.value } })}>
                {coresAtividade.map(cor => <option key={cor.codigo} value={cor.codigo}>{cor.nome}</option>)}
              </select>
            </label>
            <div className="flex items-center gap-2 sm:col-span-3">
              <IconeTipoAtividade {...formulario.dados} nome="Prévia do ícone e da cor" />
              <button className={classePrincipal} type="submit">Salvar</button>
              <button className={classeAcao} type="button" onClick={() => setFormulario(undefined)}>Cancelar</button>
            </div>
          </fieldset>
        </form>
      )}
      {tipos.length === 0 && <p className="text-sm text-slate-500">Nenhum tipo de atividade cadastrado.</p>}
      <ul className="divide-y divide-slate-100 dark:divide-slate-800">
        {tipos.map(tipo => (
          <li key={tipo.publicId} className="flex flex-wrap items-center justify-between gap-3 py-3">
            <div className="flex min-w-0 items-center gap-2.5">
              <IconeTipoAtividade {...tipo} />
              <div>
                <p className="break-all text-sm font-semibold">{tipo.nome}</p>
                <p className="break-all text-xs text-slate-500 dark:text-slate-400">{tipo.codigo}</p>
              </div>
              {tipo.protegido && (
                <span className="rounded-full bg-indigo-50 px-2 py-0.5 text-xs text-indigo-700 dark:bg-indigo-950 dark:text-indigo-300">
                  {tipo.sistema ? 'Sistema · Protegido' : 'Protegido'}
                </span>
              )}
              <span className="text-xs text-slate-500 dark:text-slate-400">{tipo.ativo ? 'Ativo' : 'Inativo'}</span>
            </div>
            <div className="flex flex-wrap gap-1.5">
              <button type="button" disabled={ocupado || !!formulario} className={classeAcao}
                aria-label={`Editar ${tipo.nome}`} onClick={() => abrir(tipo)}>Editar</button>
              {!tipo.sistema && (
                <button type="button" disabled={ocupado || !!formulario} className={classeAcao}
                  aria-label={`${tipo.ativo ? 'Desativar' : 'Ativar'} ${tipo.nome}`}
                  onClick={() => void executar(async () => {
                    onAlterar(await alterarStatusTipoAtividade(tipo.publicId, !tipo.ativo));
                  }, tipo.ativo ? 'Tipo desativado.' : 'Tipo ativado.')}>
                  {tipo.ativo ? 'Desativar' : 'Ativar'}
                </button>
              )}
              {!tipo.protegido && (
                <button type="button" disabled={ocupado || !!formulario} className={classeAcao}
                  aria-label={`Excluir ${tipo.nome}`} onClick={() => excluir(tipo)}>Excluir</button>
              )}
            </div>
          </li>
        ))}
      </ul>
    </section>
  );
}
