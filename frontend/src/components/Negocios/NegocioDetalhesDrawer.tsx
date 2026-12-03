import React, { useState, useEffect, useRef } from 'react';
import { X, Phone, FileText, MessageCircle, Plus, MessageSquare, Loader2, CreditCard, Trash2, ChevronRight, UserRound, ExternalLink, Settings } from 'lucide-react';
import { getWebApoliceClienteUrl } from '../../config/webApolice';
import { listarImportacoesNegocio, type NegocioDto, type EtapaDto, type NegocioImportacaoDto } from '../../services/negociosService';
import { obterContatoPorCliente, type ContatoDto } from '../../services/contatosService';
import { GerenciarTelefonesModal } from '../Contatos/GerenciarTelefonesModal';
import { DealHistoryTimeline } from './DealHistoryTimeline';
import { NegociosDoCliente } from './NegociosDoCliente';
import { formatarPeriodo, getCompetenceValue } from './negociosIndicators';
import { formatCurrency, formatarData } from '../../utils';
import { useWhatsAppLink } from '../../hooks/useWhatsAppLink';
import { useAuth } from '../../auth/AuthProvider';
import { SmsFicha } from '../Sms/SmsFicha';
import { AssertivaFicha } from '../Assertiva/AssertivaFicha';
import { DiscadorVoipChamada } from './DiscadorVoipChamada';
import { ResponsavelAtualNegocio } from './ResponsavelAtualNegocio';

interface NegocioDetalhesDrawerProps {
  negocio: NegocioDto | null;
  negociosCliente: NegocioDto[];
  mesCobrancaDaTela: string;
  etapas: EtapaDto[];
  isOpen: boolean;
  onClose: () => void;
  onUpdateEtapa: (negocioPublicId: string, etapaCodigo: string) => Promise<boolean>;
  onAtividadeRegistrada?: () => void;
  onTelefonesAtualizados: () => Promise<void> | void;
  onResponsavelAtualizado: () => Promise<void> | void;
}

type AbaFicha = 'geral' | 'negocios' | 'atividades' | 'historico' | 'assertiva' | 'voip' | 'sms';

function AbaPill({
  active,
  label,
  count,
  onClick,
}: {
  active: boolean;
  label: string;
  count?: number;
  onClick: () => void;
}) {
  return (
    <button
      type="button"
      role="tab"
      aria-selected={active}
      onClick={onClick}
      className={`inline-flex cursor-pointer items-center gap-1.5 rounded-full border px-3 py-1.5 text-xs font-semibold transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#5A52FF]/40 ${
        active
          ? 'border-[#5A52FF] bg-[#5A52FF] text-white shadow-sm dark:border-indigo-400 dark:bg-indigo-500'
          : 'border-slate-200 bg-white text-slate-600 hover:border-slate-300 hover:bg-slate-50 hover:text-slate-800 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-300 dark:hover:border-slate-600 dark:hover:bg-slate-800 dark:hover:text-slate-100'
      }`}
    >
      <span>{label}</span>
      {count !== undefined && (
        <span
          className={`inline-flex h-4 min-w-4 items-center justify-center rounded-full px-1 text-[10px] font-bold leading-none ${
            active
              ? 'bg-white/25 text-white'
              : 'bg-slate-100 text-slate-500 dark:bg-slate-800 dark:text-slate-300'
          }`}
        >
          {count}
        </span>
      )}
    </button>
  );
}

function TelefonePrincipal({ clientePublicId, telefone, onSaved }: {
  clientePublicId: string;
  telefone?: string;
  onSaved: () => Promise<void> | void;
}) {
  const { getWhatsAppLink } = useWhatsAppLink();
  const [contato, setContato] = useState<ContatoDto | null>(null);
  const [carregando, setCarregando] = useState(false);
  const [erro, setErro] = useState(false);
  const consulta = useRef<AbortController | null>(null);
  const botao = useRef<HTMLButtonElement>(null);

  useEffect(() => () => consulta.current?.abort(), []);

  const abrirEditor = async () => {
    if (consulta.current) return;
    const requisicao = new AbortController();
    consulta.current = requisicao;
    setCarregando(true);
    setErro(false);
    try {
      const dados = await obterContatoPorCliente(clientePublicId, requisicao.signal);
      if (!requisicao.signal.aborted) setContato(dados);
    } catch {
      if (!requisicao.signal.aborted) setErro(true);
    } finally {
      if (!requisicao.signal.aborted) {
        consulta.current = null;
        setCarregando(false);
      }
    }
  };

  return (
    <div className="flex flex-col">
      <span className="text-[11px] text-slate-500 dark:text-slate-400">Telefone Principal</span>
      <div className="flex items-center gap-1.5 mt-0.5">
        {telefone?.trim() ? (
          <a
            href={getWhatsAppLink(telefone)}
            target="_blank"
            rel="noopener noreferrer"
            className="text-xs font-semibold text-emerald-600 hover:text-emerald-700 dark:text-emerald-400 dark:hover:text-emerald-300 transition-colors flex items-center gap-1"
          >
            {telefone}
          </a>
        ) : (
          <span className="text-xs font-semibold text-slate-800 dark:text-slate-200">Telefone não informado</span>
        )}
        <button
          ref={botao}
          type="button"
          onClick={() => void abrirEditor()}
          disabled={carregando}
          aria-label="Gerenciar telefones"
          title="Gerenciar telefones"
          className="inline-flex size-6 shrink-0 items-center justify-center rounded text-slate-500 transition-colors hover:bg-slate-200 hover:text-slate-800 focus-visible:ring-2 focus-visible:ring-indigo-500 dark:text-slate-400 dark:hover:bg-slate-700 dark:hover:text-slate-100"
        >
          {carregando ? <Loader2 aria-hidden="true" className="size-3.5 animate-spin" /> : <Settings aria-hidden="true" className="size-3.5" />}
        </button>
      </div>
      {carregando && <span role="status" className="sr-only">Carregando telefones…</span>}
      {erro && <p role="alert" className="mt-1 text-[11px] text-rose-600 dark:text-rose-400">Não foi possível carregar os telefones. Tente novamente.</p>}
      <GerenciarTelefonesModal
        contato={contato}
        onClose={() => {
          setContato(null);
          botao.current?.focus();
        }}
        onSaved={onSaved}
      />
    </div>
  );
}

export const NegocioDetalhesDrawer: React.FC<NegocioDetalhesDrawerProps> = ({
  negocio,
  negociosCliente,
  mesCobrancaDaTela,
  etapas,
  isOpen,
  onClose,
  onUpdateEtapa,
  onAtividadeRegistrada,
  onTelefonesAtualizados,
  onResponsavelAtualizado,
}) => {
  const { getWhatsAppLink } = useWhatsAppLink();
  const { user } = useAuth();
  const clienteId = negocio?.clientePublicId;
  const exibirAssertiva = !!clienteId && user?.podeUsarAssertiva === true;
  const exibirSms = !!clienteId && user?.podeUsarComtele === true;
  const exibirDiscador = user?.podeUsarDiscadorVoip === true;
  const [aba, setActiveTab] = useState<AbaFicha>('geral');
  const activeTab = (aba === 'assertiva' && !exibirAssertiva) || (aba === 'voip' && !exibirDiscador)
    || (aba === 'sms' && !exibirSms) ? 'geral' : aba;
  const [showAddActivityForm, setShowAddActivityForm] = useState(false);
  const [mesEscolhido, setMesEscolhido] = useState<{ contexto: string; mes: string }>();
  const focarDiscador = useRef(false);
  const corpoRef = useRef<HTMLDivElement>(null);

  const fecharPainel = () => {
    setMesEscolhido(undefined);
    onClose();
  };

  const posicionarDiscador = () => {
    corpoRef.current?.scrollTo({ top: 0 });
    document.getElementById('discador-voip')?.scrollIntoView({ block: 'nearest' });
    const ramal = document.getElementById('discador-voip-ramal');
    if (ramal instanceof HTMLInputElement) ramal.focus();
  };

  const abrirDiscador = () => {
    if (activeTab === 'voip') {
      posicionarDiscador();
      return;
    }
    focarDiscador.current = true;
    setActiveTab('voip');
  };

  useEffect(() => {
    if (activeTab !== 'voip' || !focarDiscador.current) return;
    focarDiscador.current = false;
    posicionarDiscador();
  }, [activeTab]);

  const [atividades, setAtividades] = useState<any[]>([]);
  const [loadingAtividades, setLoadingAtividades] = useState(false);
  const [novaAtividadeTipo, setNovaAtividadeTipo] = useState('whatsapp');
  const [novaAtividadeTitulo, setNovaAtividadeTitulo] = useState('');
  const [novaAtividadeDescricao, setNovaAtividadeDescricao] = useState('');
  const [salvandoAtividade, setSalvandoAtividade] = useState(false);

  const [historico, setHistorico] = useState<any[]>([]);
  const [loadingHistorico, setLoadingHistorico] = useState(false);
  const consultaHistorico = useRef(0);
  const [salvandoEtapa, setSalvandoEtapa] = useState(false);
  const [erroEtapa, setErroEtapa] = useState(false);
  const [cargas, setCargas] = useState<{ negocioId: string; itens?: NegocioImportacaoDto[] }>();
  const negocioId = negocio?.publicId;

  const loadAtividades = async () => {
    if (!negocio) return;
    setLoadingAtividades(true);
    try {
      const { listarAtividades } = await import('../../services/negociosService');
      const data = await listarAtividades([negocio.publicId]);
      setAtividades(data);
    } catch (err) {
      console.error(err);
    } finally {
      setLoadingAtividades(false);
    }
  };

  const loadHistorico = async () => {
    if (!negocio) return;
    const consulta = ++consultaHistorico.current;
    setLoadingHistorico(true);
    try {
      const { listarHistorico } = await import('../../services/negociosService');
      const data = await listarHistorico(negocio.publicId);
      if (consulta === consultaHistorico.current) setHistorico(data);
    } catch (err) {
      console.error(err);
    } finally {
      if (consulta === consultaHistorico.current) setLoadingHistorico(false);
    }
  };

  const alterarEtapa = async (etapaCodigo: string) => {
    if (!negocio || salvandoEtapa || etapaCodigo === negocio.etapaCodigo) return;

    setSalvandoEtapa(true);
    setErroEtapa(false);
    try {
      if (await onUpdateEtapa(negocio.publicId, etapaCodigo)) {
        void loadHistorico();
      } else {
        setErroEtapa(true);
      }
    } catch {
      setErroEtapa(true);
    } finally {
      setSalvandoEtapa(false);
    }
  };

  useEffect(() => {
    if (isOpen && activeTab === 'atividades' && negocio) {
      loadAtividades();
    }
  }, [isOpen, activeTab, negocio?.publicId]);

  // Load historico immediately to get the count for the tab badge
  useEffect(() => {
    if (isOpen && negocio) {
      loadHistorico();
    }
  }, [isOpen, negocio?.publicId]);

  useEffect(() => {
    if (!isOpen || activeTab !== 'historico' || !negocioId) return;
    let ativo = true;
    listarImportacoesNegocio(negocioId)
      .then((itens) => { if (ativo) setCargas({ negocioId, itens }); })
      .catch(() => { if (ativo) setCargas({ negocioId }); });
    return () => { ativo = false; };
  }, [isOpen, activeTab, negocioId]);

  const handleRegistrarAtividade = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!negocio || !novaAtividadeTitulo.trim()) return;

    setSalvandoAtividade(true);
    try {
      const { registrarAtividade } = await import('../../services/negociosService');
      await registrarAtividade(negocio.publicId, {
        tipo: novaAtividadeTipo,
        titulo: novaAtividadeTitulo,
        descricao: novaAtividadeDescricao,
      });
      setNovaAtividadeTitulo('');
      setNovaAtividadeDescricao('');
      setShowAddActivityForm(false);
      loadAtividades();
      if (onAtividadeRegistrada) onAtividadeRegistrada();
    } catch (err) {
      console.error(err);
      alert('Erro ao registrar atividade.');
    } finally {
      setSalvandoAtividade(false);
    }
  };

  if (!isOpen || !negocio) return null;

  const etapasPorCodigo = new Map(etapas.map(etapa => [etapa.codigo, etapa]));
  const etapaAtual = etapasPorCodigo.get(negocio.etapaCodigo);
  const email = negocio.emailPrincipal?.trim();
  const separadorEmail = email?.lastIndexOf('@') ?? -1;
  const linkEmail = email && separadorEmail > 0 && separadorEmail < email.length - 1
    ? `mailto:${encodeURIComponent(email.slice(0, separadorEmail))}@${encodeURIComponent(email.slice(separadorEmail + 1))}`
    : null;
  const meses = [...negocio.mesesCobranca].sort().reverse();
  const contextoMes = `${negocio.publicId}|${mesCobrancaDaTela}`;
  const mesPadrao = meses.includes(mesCobrancaDaTela) ? mesCobrancaDaTela : meses[0];
  const mes = mesEscolhido?.contexto === contextoMes && meses.includes(mesEscolhido.mes)
    ? mesEscolhido.mes : mesPadrao;
  const negociosDoPeriodo = mes
    ? negociosCliente.filter(item => item.mesesCobranca.includes(mes))
    : negociosCliente;
  const abertos = negociosDoPeriodo.filter(item => etapasPorCodigo.get(item.etapaCodigo)?.classificacao === 'aberta');
  const totalEmAberto = abertos.reduce((total, item) => total + item.valor, 0);

  return (
    <>
      {/* Backdrop */}
      <div 
        className="fixed inset-0 z-40 bg-slate-900/40 backdrop-blur-sm animate-in fade-in duration-200"
        onClick={fecharPainel}
      />
      
      {/* Drawer */}
      <div 
        className="fixed inset-y-0 right-0 z-50 flex w-full max-w-[460px] flex-col bg-white shadow-2xl animate-in slide-in-from-right duration-300"
      >
        {/* Drawer Header */}
        <div className="flex flex-col gap-4 bg-white p-6 dark:bg-slate-900">
          <div className="flex items-start justify-between gap-3">
            <div className="min-w-0 flex-1">
              <span className="inline-flex rounded-full border border-indigo-200 bg-indigo-50 px-2.5 py-0.5 text-xs font-semibold text-indigo-700">
                {etapaAtual?.nome || 'Etapa desconhecida'}
              </span>
              <h2 className="mt-1.5 break-words font-display text-xl font-bold leading-snug tracking-tight text-slate-900 dark:text-slate-100">
                {negocio.nomeCliente}
              </h2>
            </div>
            <button
              type="button"
              onClick={fecharPainel}
              className="flex h-8 w-8 shrink-0 cursor-pointer items-center justify-center rounded-lg text-slate-400 transition-colors hover:bg-slate-100 hover:text-slate-700 dark:hover:bg-slate-800 dark:hover:text-slate-200"
            >
              <X className="h-5 w-5" />
            </button>
          </div>

          <div className="flex flex-col items-start gap-3">
            <div className="flex flex-wrap items-start gap-x-6 gap-y-2">
              <div>
                <span className="block text-xs font-medium text-slate-500 dark:text-slate-400">
                  Valor deste negócio
                </span>
                <span className="font-display text-3xl font-bold tracking-tight text-[#5A52FF] dark:text-indigo-400">
                  {formatCurrency(negocio.valor)}
                </span>
              </div>
              {negociosDoPeriodo.length > 1 && (
                <div>
                  <span className="block text-xs font-medium text-slate-500 dark:text-slate-400">
                    Total em aberto do cliente{mes && ` · ${formatarPeriodo(mes)}`}
                  </span>
                  <span className="font-display text-2xl font-bold tracking-tight text-slate-800 dark:text-slate-100">
                    {formatCurrency(totalEmAberto)}
                  </span>
                </div>
              )}
            </div>

            <div className="flex w-full flex-col items-start gap-2">
              <div aria-label="Ações do cliente" className="flex flex-wrap items-center justify-start gap-2">
                {negocio.clientePublicId && (
                  <a
                    href={getWebApoliceClienteUrl(negocio.clientePublicId)}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="inline-flex h-8 shrink-0 items-center gap-1.5 whitespace-nowrap rounded-lg border border-slate-200 bg-white px-3 text-xs font-bold text-indigo-600 shadow-xs transition-colors hover:border-indigo-300 hover:bg-indigo-50 dark:border-slate-700 dark:bg-slate-900 dark:text-indigo-300 dark:hover:border-indigo-500 dark:hover:bg-indigo-950/40"
                  >
                    <span>Ver Cadastro</span>
                    <ExternalLink className="h-3.5 w-3.5" aria-hidden="true" />
                  </a>
                )}

                {negocio.telefonePrincipal && negocio.telefonePrincipal.trim() && (
                  <a
                    href={getWhatsAppLink(negocio.telefonePrincipal)}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="inline-flex h-8 shrink-0 items-center gap-1.5 whitespace-nowrap rounded-lg bg-[#25D366] px-3 text-xs font-bold text-white shadow-xs transition-all hover:bg-[#20bd5a]"
                  >
                    <MessageCircle className="h-3.5 w-3.5 fill-white/20" />
                    <span>WhatsApp</span>
                  </a>
                )}

                {exibirDiscador && (
                  <button
                    type="button"
                    aria-controls="discador-voip"
                    onClick={abrirDiscador}
                    className="inline-flex h-8 shrink-0 cursor-pointer items-center gap-1.5 whitespace-nowrap rounded-lg bg-[#5A52FF] px-3 text-xs font-bold text-white shadow-xs transition-colors hover:bg-indigo-700"
                  >
                    <Phone className="h-3.5 w-3.5" aria-hidden="true" />
                    <span>Discador VoIP</span>
                  </button>
                )}
              </div>
            </div>
          </div>

          <div className="w-full border-t border-slate-200 dark:border-slate-700" aria-hidden="true" />

          <div role="tablist" aria-label="Seções da ficha do cliente" className="flex flex-wrap gap-2">
            <AbaPill active={activeTab === 'geral'} label="Visão geral" onClick={() => setActiveTab('geral')} />
            <AbaPill active={activeTab === 'negocios'} label="Negócios" onClick={() => setActiveTab('negocios')} />
            <AbaPill
              active={activeTab === 'atividades'}
              label="Atividades"
              count={negocio.atividadesCount || 0}
              onClick={() => setActiveTab('atividades')}
            />
            <AbaPill
              active={activeTab === 'historico'}
              label="Histórico"
              count={historico.length}
              onClick={() => setActiveTab('historico')}
            />
            {exibirAssertiva && (
              <AbaPill active={activeTab === 'assertiva'} label="Assertiva" onClick={() => setActiveTab('assertiva')} />
            )}
            {exibirSms && (
              <AbaPill active={activeTab === 'sms'} label="SMS" onClick={() => setActiveTab('sms')} />
            )}
            {exibirDiscador && (
              <AbaPill active={activeTab === 'voip'} label="Discador VoIP" onClick={() => setActiveTab('voip')} />
            )}
          </div>
        </div>

        {/* Content */}
        {/* Drawer Scrollable Body */}
        <div ref={corpoRef} className="flex-1 overflow-y-auto p-6 flex flex-col gap-6 custom-scrollbar">
          {activeTab === 'assertiva' && clienteId && <AssertivaFicha key={clienteId} clienteId={clienteId} />}
          {activeTab === 'sms' && clienteId && (
            <SmsFicha key={negocio.publicId} negocioId={negocio.publicId} clienteId={clienteId} />
          )}

          {activeTab === 'voip' && (
            <DiscadorVoipChamada key={negocio.publicId} negocio={negocio} usuarioId={user?.id} />
          )}

          {activeTab === 'negocios' && (
            <NegociosDoCliente
              meses={meses}
              mes={mes}
              onMesChange={periodo => setMesEscolhido({ contexto: contextoMes, mes: periodo })}
              negocios={negociosDoPeriodo}
              etapasPorCodigo={etapasPorCodigo}
              quantidadeEmAberto={abertos.length}
              totalEmAberto={totalEmAberto}
            />
          )}
          
          {activeTab === 'geral' && (
            <div className="flex flex-col gap-6">
            {/* Resumo Cadastral Grid */}
            <section className="flex flex-col gap-2">
              <span className="text-[11px] font-bold uppercase tracking-wider text-slate-500">
                Dados Operacionais
              </span>

              <div className="grid grid-cols-2 gap-3 bg-slate-50/80 dark:bg-slate-800/40 p-4 rounded-xl border border-slate-200/60 dark:border-slate-800">
                
                <TelefonePrincipal
                  key={negocio.clientePublicId}
                  clientePublicId={negocio.clientePublicId}
                  telefone={negocio.telefonePrincipal}
                  onSaved={onTelefonesAtualizados}
                />

                {/* Documento */}
                <div className="flex flex-col">
                  <span className="text-[11px] text-slate-500 dark:text-slate-400">Documento (CPF/CNPJ)</span>
                  <div className="flex items-center gap-1.5 mt-0.5">
                    <span className="font-mono text-xs font-medium text-slate-800 dark:text-slate-200">
                      {negocio.documento || '—'}
                    </span>
                  </div>
                </div>

                <div className="col-span-2 flex flex-col">
                  <span className="text-[11px] text-slate-500 dark:text-slate-400">E-mail</span>
                  {linkEmail ? (
                    <a
                      href={linkEmail}
                      className="mt-0.5 self-start max-w-full wrap-anywhere text-xs font-semibold text-emerald-600 hover:text-emerald-700 dark:text-emerald-400 dark:hover:text-emerald-300 transition-colors"
                    >
                      {email}
                    </a>
                  ) : (
                    <span className="mt-0.5 text-xs font-medium text-slate-800 dark:text-slate-200">—</span>
                  )}
                </div>

                {/* Matrícula */}
                <div className="flex flex-col">
                  <span className="text-[11px] text-slate-500 dark:text-slate-400">Matrícula</span>
                  <div className="flex items-center gap-1.5 mt-0.5">
                    <span className="text-xs font-semibold text-slate-800 dark:text-slate-200">
                      {negocio.referencia || '—'}
                    </span>
                  </div>
                </div>

                {/* Competência */}
                <div className="flex flex-col">
                  <span className="text-[11px] text-slate-500 dark:text-slate-400">Competência</span>
                  <div className="flex items-center gap-1.5 mt-0.5">
                    <span className="text-xs font-semibold text-slate-800 dark:text-slate-200">
                      {formatarPeriodo(getCompetenceValue(negocio))}
                    </span>
                  </div>
                </div>

                <div className="flex flex-col">
                  <span className="text-[11px] text-slate-500 dark:text-slate-400">Meses de cobrança</span>
                  <span className="mt-0.5 text-xs font-medium text-slate-800 dark:text-slate-200">
                    {negocio.mesesCobranca.map(formatarPeriodo).join(', ') || 'Sem vínculos com cargas'}
                  </span>
                </div>

                <div className="flex flex-col">
                  <span className="text-[11px] text-slate-500 dark:text-slate-400">Idade</span>
                  <span className="mt-0.5 text-xs font-semibold text-slate-800 dark:text-slate-200">
                    {negocio.idadeCliente == null ? 'Não informado' : `${negocio.idadeCliente} ${negocio.idadeCliente === 1 ? 'ano' : 'anos'}`}
                  </span>
                </div>

                <div className="flex flex-col gap-3">
                  <div className="flex flex-col">
                    <span className="text-[11px] text-slate-500 dark:text-slate-400">Data de Vencimento</span>
                    <span className="mt-0.5 text-xs font-medium text-slate-800 dark:text-slate-200">
                      {negocio.dataVencimento ? formatarData(negocio.dataVencimento) : '—'}
                    </span>
                  </div>
                  <div className="flex flex-col">
                    <span className="text-[11px] text-slate-500 dark:text-slate-400">Data fim da cobrança</span>
                    <span className="mt-0.5 text-xs font-medium text-slate-800 dark:text-slate-200">
                      {negocio.dataFimCobranca ? formatarData(negocio.dataFimCobranca) : '—'}
                    </span>
                  </div>
                </div>

                <ResponsavelAtualNegocio
                  key={negocio.publicId}
                  negocio={negocio}
                  podeAlterar={user?.isAdmin === true}
                  onAtualizado={async () => {
                    await Promise.all([onResponsavelAtualizado(), loadHistorico()]);
                  }}
                />

                {/* Origem */}
                <div className="col-span-2 flex min-w-0 flex-col">
                  <span className="text-[11px] text-slate-500 dark:text-slate-400">Origem</span>
                  <span className="mt-0.5 whitespace-normal break-words text-xs font-medium leading-5 text-slate-800 dark:text-slate-200">
                    {negocio.origem || '—'}
                  </span>
                </div>

                {/* Mudar Etapa do Pipeline */}
                <label className="flex flex-col col-span-2 mt-2">
                  <span className="text-[11px] text-slate-500 dark:text-slate-400 mb-1">Mudar Etapa do Pipeline</span>
                  <select
                    aria-label="Alterar etapa do pipeline"
                    value={negocio.etapaCodigo}
                    onChange={(event) => void alterarEtapa(event.target.value)}
                    disabled={salvandoEtapa || etapas.length === 0}
                    className="w-full h-9 px-2 text-xs font-medium border border-slate-200 dark:border-slate-700 rounded-lg bg-white dark:bg-slate-900 text-slate-700 dark:text-slate-200 cursor-pointer focus-visible:ring-2 focus-visible:ring-indigo-500 disabled:cursor-not-allowed disabled:opacity-80"
                  >
                    {!etapaAtual && <option value={negocio.etapaCodigo} disabled>Etapa atual indisponível</option>}
                    {etapas.map(etapa => <option key={etapa.publicId} value={etapa.codigo}>{etapa.nome}</option>)}
                  </select>
                  {salvandoEtapa && <span role="status" className="mt-1 text-xs text-slate-500 dark:text-slate-400">Salvando etapa…</span>}
                  {erroEtapa && <span role="alert" className="mt-1 text-xs text-rose-600 dark:text-rose-400">Não foi possível mover o negócio.</span>}
                </label>

                {/* Observações do negócio */}
                <div className="col-span-2 mt-1 flex flex-col gap-1.5 border-t border-slate-200/70 pt-3 dark:border-slate-700/70">
                  <div className="flex items-center gap-1.5 text-slate-500 dark:text-slate-400">
                    <FileText className="h-3.5 w-3.5" aria-hidden="true" />
                    <span className="text-[11px] font-medium">Observações</span>
                  </div>
                  <div className={`min-h-16 rounded-lg border px-3 py-2.5 text-xs leading-relaxed ${
                    negocio.notas?.trim()
                      ? 'border-slate-200 bg-white text-slate-700 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200'
                      : 'border-dashed border-slate-200 bg-white/60 text-slate-400 dark:border-slate-700 dark:bg-slate-900/50 dark:text-slate-500'
                  }`}>
                    <p className="whitespace-pre-wrap break-words">
                      {negocio.notas?.trim() || 'Nenhuma observação informada.'}
                    </p>
                  </div>
                </div>

              </div>
            </section>
          </div>
          )}

          {activeTab === 'atividades' && (
            <div className="flex flex-col gap-5">
              {!showAddActivityForm ? (
                <button
                  type="button"
                  onClick={() => setShowAddActivityForm(true)}
                  className="group flex w-full items-center gap-3 rounded-xl border border-indigo-200/80 bg-indigo-50/60 px-3.5 py-3 text-left transition-all hover:border-indigo-300 hover:bg-indigo-50 hover:shadow-sm dark:border-indigo-800/60 dark:bg-indigo-950/30 dark:hover:border-indigo-700 dark:hover:bg-indigo-950/50 cursor-pointer"
                >
                  <span className="flex h-8 w-8 shrink-0 items-center justify-center rounded-lg bg-white text-indigo-600 shadow-sm ring-1 ring-indigo-100 transition-transform group-hover:scale-105 dark:bg-indigo-500/10 dark:text-indigo-300 dark:ring-indigo-800">
                    <Plus className="h-4 w-4" />
                  </span>
                  <span className="min-w-0 flex-1">
                    <span className="block text-xs font-bold text-slate-800 dark:text-slate-100">Registrar atividade</span>
                    <span className="mt-0.5 block text-[11px] text-slate-500 dark:text-slate-400">Adicione uma interação ou atualização deste negócio</span>
                  </span>
                  <ChevronRight className="h-4 w-4 shrink-0 text-indigo-400 transition-transform group-hover:translate-x-0.5 dark:text-indigo-500" />
                </button>
              ) : (
                <form onSubmit={handleRegistrarAtividade} className="p-5 bg-white rounded-xl border border-slate-200 flex flex-col gap-4 dark:bg-[#101624] dark:border-slate-800 shadow-sm mb-4">
                  <div className="flex items-center justify-between pb-3 border-b border-slate-200 dark:border-slate-800">
                    <span className="text-[13px] font-bold text-slate-800 dark:text-slate-100">
                      Nova Interação / Atividade
                    </span>
                    <button
                      type="button"
                      onClick={() => setShowAddActivityForm(false)}
                      className="text-slate-400 hover:text-slate-600 dark:hover:text-slate-200 cursor-pointer transition-colors"
                    >
                      <X className="w-4 h-4" />
                    </button>
                  </div>
                  
                  <div className="flex flex-col gap-2">
                    <label className="text-[11px] font-semibold text-slate-500 dark:text-slate-400">Canal / Tipo de Contato</label>
                    <div className="grid grid-cols-2 sm:grid-cols-4 gap-2">
                      <button
                        type="button"
                        onClick={() => setNovaAtividadeTipo('whatsapp')}
                        className={`flex items-center justify-center gap-1.5 p-2 rounded-lg border text-[11px] font-bold transition-all ${
                          novaAtividadeTipo === 'whatsapp'
                            ? 'bg-emerald-500 border-emerald-500 text-white'
                            : 'bg-white dark:bg-slate-900 border-emerald-500 text-emerald-500 hover:bg-emerald-50 dark:hover:bg-emerald-500/10'
                        }`}
                      >
                        <MessageCircle className="w-3.5 h-3.5" />
                        WhatsApp
                      </button>
                      <button
                        type="button"
                        onClick={() => setNovaAtividadeTipo('ligacao')}
                        className={`flex items-center justify-center gap-1.5 p-2 rounded-lg border text-[11px] font-bold transition-all ${
                          novaAtividadeTipo === 'ligacao'
                            ? 'bg-[#1FB6FF] border-[#1FB6FF] text-white'
                            : 'bg-white dark:bg-slate-900 border-[#1FB6FF] text-[#1FB6FF] hover:bg-[#1FB6FF]/10'
                        }`}
                      >
                        <Phone className="w-3.5 h-3.5" />
                        Ligação
                      </button>
                      <button
                        type="button"
                        onClick={() => setNovaAtividadeTipo('pagamento')}
                        className={`flex items-center justify-center gap-1.5 p-2 rounded-lg border text-[11px] font-bold transition-all ${
                          novaAtividadeTipo === 'pagamento'
                            ? 'bg-slate-500 border-slate-500 text-white'
                            : 'bg-white dark:bg-slate-900 border-slate-500 text-slate-600 hover:bg-slate-50'
                        }`}
                      >
                        <CreditCard className="w-3.5 h-3.5" />
                        Pagamento
                      </button>
                      <button
                        type="button"
                        onClick={() => setNovaAtividadeTipo('anotacao')}
                        className={`flex items-center justify-center gap-1.5 p-2 rounded-lg border text-[11px] font-bold transition-all ${
                          novaAtividadeTipo === 'anotacao'
                            ? 'bg-amber-500 border-amber-500 text-white'
                            : 'bg-white dark:bg-slate-900 border-amber-400 text-amber-600 hover:bg-amber-50'
                        }`}
                      >
                        <FileText className="w-3.5 h-3.5" />
                        Anotação
                      </button>
                    </div>
                  </div>

                  <div className="flex flex-col gap-2">
                    <label className="text-[11px] font-semibold text-slate-500 dark:text-slate-400">Título da Atividade *</label>
                    <input
                      type="text"
                      value={novaAtividadeTitulo}
                      onChange={e => setNovaAtividadeTitulo(e.target.value)}
                      placeholder="Ex: Acordo aceito em 2x"
                      required
                      className="w-full h-10 px-3 text-sm border border-[#5A52FF]/50 dark:border-indigo-500/50 rounded-lg bg-white dark:bg-slate-900 focus:border-[#5A52FF] focus:ring-1 focus:ring-[#5A52FF] outline-none transition-all dark:text-slate-200 placeholder:text-slate-400"
                    />
                  </div>

                  <div className="flex flex-col gap-2">
                    <label className="text-[11px] font-semibold text-slate-500 dark:text-slate-400">Detalhamento do contato</label>
                    <textarea
                      value={novaAtividadeDescricao}
                      onChange={e => setNovaAtividadeDescricao(e.target.value)}
                      placeholder="Descreva o que foi acordado com o devedor..."
                      className="w-full min-h-[80px] p-3 text-sm border border-slate-200 dark:border-slate-700 rounded-lg bg-white dark:bg-slate-900 focus:border-indigo-500 focus:ring-1 focus:ring-indigo-500 outline-none transition-all resize-y dark:text-slate-200 placeholder:text-slate-400"
                    />
                  </div>

                  <div className="flex justify-end pt-3 gap-3 items-center">
                    <button
                      type="button"
                      onClick={() => setShowAddActivityForm(false)}
                      className="px-4 py-2 text-slate-600 dark:text-slate-400 text-sm font-semibold hover:bg-slate-100 dark:hover:bg-slate-800 rounded-lg transition-colors cursor-pointer"
                    >
                      Cancelar
                    </button>
                    <button
                      type="submit"
                      disabled={salvandoAtividade || !novaAtividadeTitulo.trim()}
                      className="flex items-center gap-1.5 px-6 py-2 bg-[#5A52FF] hover:bg-indigo-700 disabled:opacity-50 disabled:cursor-not-allowed text-white text-sm font-semibold rounded-lg shadow-sm transition-colors cursor-pointer"
                    >
                      {salvandoAtividade && <Loader2 className="w-3.5 h-3.5 animate-spin" />}
                      Registrar
                    </button>
                  </div>
                </form>
              )}

              {loadingAtividades ? (
                <div className="py-10 flex flex-col items-center justify-center gap-3">
                  <Loader2 className="w-6 h-6 animate-spin text-indigo-500" />
                  <span className="text-xs text-slate-500">Carregando histórico...</span>
                </div>
              ) : atividades.length === 0 ? (
                <div className="py-10 px-4 text-center rounded-xl border border-dashed border-slate-200 dark:border-slate-800 bg-slate-50/50 dark:bg-slate-900/30 flex flex-col items-center justify-center gap-2.5">
                  <div className="w-10 h-10 rounded-full bg-slate-100 dark:bg-slate-800 flex items-center justify-center text-slate-400 dark:text-slate-500">
                    <MessageSquare className="w-5 h-5" />
                  </div>
                  <div className="flex flex-col gap-1 max-w-xs">
                    <p className="text-xs font-semibold text-slate-700 dark:text-slate-300">
                      Nenhuma atividade registrada
                    </p>
                    <p className="text-[11px] text-slate-500 dark:text-slate-400 leading-normal">
                      Este cliente ainda não possui interações de contato registradas. Use o botão &quot;+ Registrar Nova Atividade&quot; acima.
                    </p>
                  </div>
                </div>
              ) : (
                <div className="relative flex flex-col">
                  {atividades.map((ativ, index) => {
                    const isLast = index === atividades.length - 1;
                    const activityMeta = ativ.tipo === 'whatsapp'
                      ? { label: 'WhatsApp', icon: MessageCircle, iconClass: 'bg-emerald-500 text-white', labelClass: 'text-emerald-600 dark:text-emerald-400' }
                      : ativ.tipo === 'ligacao'
                        ? { label: 'Ligação', icon: Phone, iconClass: 'bg-sky-500 text-white', labelClass: 'text-sky-600 dark:text-sky-400' }
                        : ativ.tipo === 'pagamento'
                          ? { label: 'Pagamento', icon: CreditCard, iconClass: 'bg-slate-600 text-white', labelClass: 'text-slate-600 dark:text-slate-300' }
                          : { label: 'Anotação', icon: FileText, iconClass: 'bg-amber-500 text-white', labelClass: 'text-amber-600 dark:text-amber-400' };
                    const ActivityIcon = activityMeta.icon;
                    const occurredAt = new Date(ativ.ocorridoEm).toLocaleString('pt-BR', {
                      timeZone: 'America/Sao_Paulo',
                      day: '2-digit',
                      month: 'short',
                      year: 'numeric',
                      hour: '2-digit',
                      minute: '2-digit',
                    });

                    return (
                    <article key={ativ.publicId} className={`group relative pl-11 ${isLast ? '' : 'pb-3'}`}>
                      {!isLast && (
                        <div className="absolute left-[15px] top-8 bottom-0 w-px bg-slate-200 dark:bg-slate-700" />
                      )}

                      <div className={`absolute left-0 top-3 flex h-8 w-8 items-center justify-center rounded-full shadow-sm ring-4 ring-white dark:ring-slate-900 ${activityMeta.iconClass}`}>
                        <ActivityIcon className="h-4 w-4" />
                      </div>

                      <div className="rounded-xl border border-slate-200/80 bg-white p-3.5 shadow-xs transition-colors hover:border-slate-300 dark:border-slate-800 dark:bg-slate-900/60 dark:hover:border-slate-700">
                        <div className="flex items-start justify-between gap-3">
                          <div className="min-w-0">
                            <span className={`block text-[10px] font-bold uppercase tracking-[0.08em] ${activityMeta.labelClass}`}>
                              {activityMeta.label}
                            </span>
                            <h4 className="mt-0.5 break-words text-[13px] font-bold leading-snug text-slate-900 dark:text-slate-100">
                              {ativ.titulo}
                            </h4>
                          </div>
                          <div className="flex shrink-0 items-start gap-1.5">
                            <time className="max-w-[82px] text-right text-[10px] font-medium leading-tight text-slate-400 dark:text-slate-500">
                              {occurredAt}
                            </time>
                            <button
                              type="button"
                              aria-label={`Excluir atividade ${ativ.titulo}`}
                              title="Excluir atividade"
                              className="-mr-1 -mt-1 rounded-md p-1 text-slate-300 opacity-70 transition-all hover:bg-red-50 hover:text-red-500 group-hover:opacity-100 dark:text-slate-600 dark:hover:bg-red-500/10 dark:hover:text-red-400 cursor-pointer"
                            >
                              <Trash2 className="h-3.5 w-3.5" />
                            </button>
                          </div>
                        </div>

                        {ativ.descricao && (
                          <p className="mt-2 whitespace-pre-wrap break-words text-xs leading-relaxed text-slate-600 dark:text-slate-300">
                            {ativ.descricao}
                          </p>
                        )}

                        <div className="mt-2.5 flex items-center gap-1.5 border-t border-slate-100 pt-2.5 text-[10px] font-medium text-slate-400 dark:border-slate-800 dark:text-slate-500">
                          <UserRound className="h-3 w-3" />
                          <span>Registrado por {ativ.nomeUsuario}</span>
                        </div>
                      </div>
                    </article>
                  )})}
                </div>
              )}
            </div>
          )}

          {activeTab === 'historico' && (
            <div className="flex flex-col gap-4">
              <section aria-live="polite" className="rounded-xl border border-slate-200 p-3 dark:border-slate-800">
                <h3 className="text-xs font-bold text-slate-800 dark:text-slate-200">Importações da parcela</h3>
                {cargas?.negocioId !== negocio.publicId ? (
                  <p className="mt-2 text-xs text-slate-500">Carregando importações…</p>
                ) : !cargas.itens ? (
                  <p className="mt-2 text-xs text-rose-600 dark:text-rose-300">Não foi possível carregar as importações.</p>
                ) : cargas.itens.length === 0 ? (
                  <p className="mt-2 text-xs text-slate-500">Sem vínculos com cargas.</p>
                ) : (
                  <ul className="mt-2 divide-y divide-slate-100 dark:divide-slate-800">
                    {cargas.itens.map((carga) => (
                      <li key={carga.publicId} className="py-2 text-xs text-slate-500 dark:text-slate-400">
                        <p className="break-words font-semibold text-slate-800 dark:text-slate-200">
                          {String(carga.mesCobranca).padStart(2, '0')}/{carga.anoCobranca} · {carga.nomeArquivo || 'Carga'}
                        </p>
                        <p>{new Date(carga.dataHora).toLocaleString('pt-BR', { timeZone: 'America/Sao_Paulo' })} · {carga.aba}, linha {carga.linha}{carga.encerrado ? ' · Vínculo encerrado' : ''}</p>
                      </li>
                    ))}
                  </ul>
                )}
              </section>
              {loadingHistorico ? (
                <div className="py-10 flex flex-col items-center justify-center gap-3">
                  <Loader2 className="w-6 h-6 animate-spin text-indigo-500" />
                  <span className="text-xs text-slate-500">Carregando histórico...</span>
                </div>
              ) : (
                <DealHistoryTimeline events={historico} />
              )}
            </div>
          )}

        </div>
        
        {/* Footer */}
        <div className="p-4 border-t border-slate-100 bg-slate-50 flex justify-end">
           <button 
             onClick={fecharPainel}
             className="px-4 py-2 bg-white border border-slate-200 text-slate-600 rounded-lg text-sm font-semibold hover:bg-slate-50 transition-colors shadow-sm"
           >
             Fechar Detalhes
           </button>
        </div>
      </div>
    </>
  );
};
