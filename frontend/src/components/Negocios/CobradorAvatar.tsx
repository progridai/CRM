import type { CSSProperties } from 'react';
import { getNameInitial } from '../../utils';
import { corDoCobrador } from './corCobrador';
import './cobradorAvatar.css';

interface CobradorAvatarProps {
  operadorId?: number | null;
  nomeOperador?: string | null;
  /** Tamanho e tipografia do círculo (ex.: "w-5 h-5 text-[10px]"). */
  className?: string;
}

/** Círculo com a inicial do cobrador, na cor fixa dele. Mostra o nome completo ao passar o mouse e para leitores de tela. */
export function CobradorAvatar({ operadorId, nomeOperador, className = '' }: CobradorAvatarProps) {
  const nome = nomeOperador?.trim() || 'Sem responsável';
  const cor = corDoCobrador(operadorId, nomeOperador);
  const rotulo = `Responsável: ${nome}`;
  const estilo = {
    '--cobrador-bg-claro': cor.claro.fundo,
    '--cobrador-fg-claro': cor.claro.texto,
    '--cobrador-bd-claro': cor.claro.borda,
    '--cobrador-bg-escuro': cor.escuro.fundo,
    '--cobrador-fg-escuro': cor.escuro.texto,
    '--cobrador-bd-escuro': cor.escuro.borda,
  } as CSSProperties;

  return (
    <span
      role="img"
      aria-label={rotulo}
      title={rotulo}
      data-cor-cobrador={cor.chave}
      className={`cobrador-avatar flex shrink-0 items-center justify-center rounded-full border font-bold ${className}`}
      style={estilo}
    >
      <span aria-hidden="true">{getNameInitial(nomeOperador)}</span>
    </span>
  );
}
