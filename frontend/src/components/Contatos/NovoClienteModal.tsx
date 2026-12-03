import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { isAxiosError } from 'axios';
import { Loader2 } from 'lucide-react';
import { criarCliente, type ClienteCriadoDto, type CriarClienteRequest } from '../../services/contatosService';

const campo = 'w-full rounded-lg border border-slate-300 bg-transparent px-3 py-2 focus-visible:ring-2 focus-visible:ring-indigo-500 dark:border-slate-600';
const digitos = (texto: string) => texto.replace(/\D/g, '');

function mascaraDocumento(valor: string, pj: boolean) {
  return pj
    ? valor.replace(/^(\d{2})(\d)/, '$1.$2').replace(/^(\d{2}\.\d{3})(\d)/, '$1.$2')
        .replace(/(\.\d{3})(\d)/, '$1/$2').replace(/(\/\d{4})(\d)/, '$1-$2')
    : valor.replace(/^(\d{3})(\d)/, '$1.$2').replace(/(\.\d{3})(\d)/, '$1.$2').replace(/(\.\d{3}\.\d{3})(\d)/, '$1-$2');
}

function documentoValido(numero: string, pj: boolean) {
  if (numero.length !== (pj ? 14 : 11) || /^([0-9])\1+$/.test(numero)) return false;
  const primeiro = numero.length - 2;
  return [primeiro, primeiro + 1].every(posicao => {
    const soma = [...numero.slice(0, posicao)].reduce((total, digito, indice) => {
      const distancia = posicao - indice - 1;
      return total + Number(digito) * (2 + (pj ? distancia % 8 : distancia));
    }, 0);
    const resto = soma % 11;
    return Number(numero[posicao]) === (resto < 2 ? 0 : 11 - resto);
  });
}

function mascaraTelefone(numero: string) {
  const pais = numero.length > 11 && numero.startsWith('55') ? '+55 ' : '';
  const local = pais ? numero.slice(2) : numero;
  if (local.length < 3) return pais + local;
  const parte = local.slice(2);
  return pais + '(' + local.slice(0, 2) + ') ' + (parte.length > 4
    ? parte.slice(0, -4) + '-' + parte.slice(-4) : parte);
}

function hojeCadastro() {
  const partes = new Intl.DateTimeFormat('pt-BR', {
    year: 'numeric', month: '2-digit', day: '2-digit', timeZone: 'America/Sao_Paulo',
  }).formatToParts(new Date());
  return ['year', 'month', 'day'].map(tipo => partes.find(parte => parte.type === tipo)?.value).join('-');
}

export function NovoClienteModal({ documentoInicial = '', nomeInicial = '', onClose, onCreated }: {
  documentoInicial?: string;
  nomeInicial?: string;
  onClose: () => void;
  onCreated: (cliente: ClienteCriadoDto) => void;
}) {
  const dialogo = useRef<HTMLDialogElement>(null);
  const tituloId = useId();
  const [tipoPessoa, setTipoPessoa] = useState<CriarClienteRequest['tipoPessoa']>(digitos(documentoInicial).length === 14 ? 'J' : 'F');
  const [documento, setDocumento] = useState(() => digitos(documentoInicial));
  const [nome, setNome] = useState(nomeInicial);
  const [dataNascimento, setDataNascimento] = useState('');
  const [sexo, setSexo] = useState<1 | 2>();
  const [telefone, setTelefone] = useState('');
  const [email, setEmail] = useState('');
  const [salvando, setSalvando] = useState(false);
  const [erro, setErro] = useState('');
  const pj = tipoPessoa === 'J';

  useEffect(() => {
    const elemento = dialogo.current;
    elemento?.showModal();
    return () => elemento?.close();
  }, []);

  function fechar() {
    dialogo.current?.close();
    onClose();
  }

  async function salvar(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (salvando) return;
    if (!documentoValido(documento, pj)) {
      setErro(pj ? 'Informe um CNPJ válido.' : 'Informe um CPF válido.');
      return;
    }
    if (!nome.trim()) {
      setErro('Informe o nome.');
      return;
    }

    setSalvando(true);
    setErro('');
    let cliente: ClienteCriadoDto;
    try {
      cliente = await criarCliente({ tipoPessoa, documento, nome, dataNascimento, sexo: pj ? undefined : sexo,
        telefone: telefone || undefined, email: email.trim() || undefined });
    } catch (error) {
      const mensagem = isAxiosError<{ message?: string }>(error) ? error.response?.data?.message : undefined;
      setErro(mensagem ?? 'Não foi possível cadastrar o cliente. Tente novamente.');
      setSalvando(false);
      return;
    }
    fechar();
    onCreated(cliente);
  }

  return (
    <dialog ref={dialogo} aria-labelledby={tituloId}
      onCancel={event => { event.preventDefault(); if (!salvando) fechar(); }}
      className="m-auto max-h-[calc(100dvh-2rem)] w-[calc(100%-2rem)] max-w-lg overflow-y-auto rounded-2xl border border-slate-200 bg-white p-5 text-slate-900 shadow-xl backdrop:bg-slate-950/60 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100">
      <h2 id={tituloId} className="font-display text-base font-bold">Novo cliente</h2>
      <form onSubmit={event => void salvar(event)} className="mt-3 space-y-4 text-sm">
        <fieldset disabled={salvando} className="grid gap-3 sm:grid-cols-2">
          <label className="space-y-1 font-medium"><span>Tipo de pessoa</span>
            <select className={campo} value={tipoPessoa} onChange={event => {
              const tipo = event.target.value as CriarClienteRequest['tipoPessoa'];
              setTipoPessoa(tipo);
              setDocumento(atual => atual.slice(0, tipo === 'F' ? 11 : 14));
              setSexo(undefined);
              setErro('');
            }}>
              <option value="F">Física</option><option value="J">Jurídica</option>
            </select>
          </label>
          <label className="space-y-1 font-medium"><span>{pj ? 'CNPJ' : 'CPF'}</span>
            <input required inputMode="numeric" autoComplete="off" className={campo} value={mascaraDocumento(documento, pj)}
              onChange={event => setDocumento(digitos(event.target.value).slice(0, pj ? 14 : 11))} />
          </label>
          <label className="space-y-1 font-medium sm:col-span-2"><span>Nome</span>
            <input required maxLength={150} className={campo} value={nome} onChange={event => setNome(event.target.value)} />
          </label>
          <label className="space-y-1 font-medium"><span>{pj ? 'Data de fundação' : 'Data de nascimento'}</span>
            <input required type="date" min="1900-01-01" max={hojeCadastro()} className={campo} value={dataNascimento}
              onChange={event => setDataNascimento(event.target.value)} />
          </label>
          {!pj && <label className="space-y-1 font-medium"><span>Sexo (opcional)</span>
            <select className={campo} value={sexo ?? ''} onChange={event =>
              setSexo(event.target.value === '1' ? 1 : event.target.value === '2' ? 2 : undefined)}>
              <option value="">Não informado</option><option value="1">Masculino</option><option value="2">Feminino</option>
            </select>
          </label>}
          <label className="space-y-1 font-medium"><span>Telefone (opcional)</span>
            <input type="tel" className={campo} value={mascaraTelefone(telefone)}
              onChange={event => setTelefone(digitos(event.target.value).slice(0, 13))} />
          </label>
          <label className="space-y-1 font-medium"><span>E-mail (opcional)</span>
            <input type="email" maxLength={150} className={campo} value={email} onChange={event => setEmail(event.target.value)} />
          </label>
        </fieldset>
        {erro && <p role="alert" className="rounded-lg bg-rose-50 p-2 text-rose-800 dark:bg-rose-950 dark:text-rose-200">{erro}</p>}
        <div className="flex justify-end gap-2">
          <button type="button" onClick={fechar} disabled={salvando}
            className="rounded-lg border border-slate-300 px-3 py-2 font-semibold hover:bg-slate-100 disabled:opacity-50 dark:border-slate-600 dark:hover:bg-slate-800">Cancelar</button>
          <button type="submit" disabled={salvando}
            className="inline-flex items-center gap-2 rounded-lg bg-indigo-600 px-3 py-2 font-semibold text-white hover:bg-indigo-700 disabled:opacity-50">
            {salvando ? <><Loader2 aria-hidden="true" className="size-3.5 animate-spin" />Salvando…</> : 'Cadastrar cliente'}
          </button>
        </div>
      </form>
    </dialog>
  );
}
