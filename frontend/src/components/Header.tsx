import React, { useEffect, useState } from 'react';
import { Search, LogOut, Moon, Sun, ChevronDown, History } from 'lucide-react';
import { NavLink } from 'react-router-dom';
import { useAuth } from '../auth/AuthProvider';
import { CommandPalette } from './CommandPalette';
import { NotificacoesSisnetsul } from './NotificacoesSisnetsul';

interface HeaderProps {
  isDarkMode: boolean;
  onToggleDarkMode: () => void;
  suporteAberto: boolean;
  onAbrirSuporte: () => void;
}

function BotaoSuporte({ usuarioId, aberto, onAbrir }: {
  usuarioId?: string;
  aberto: boolean;
  onAbrir: () => void;
}) {
  const chaveSuporte = usuarioId ? `crm_suporte_visitado:${usuarioId}` : undefined;
  const [suporteVisitado, setSuporteVisitado] = useState(() => {
    try {
      return !!chaveSuporte && localStorage.getItem(chaveSuporte) === 'true';
    } catch {
      return false;
    }
  });

  function abrirSuporte() {
    setSuporteVisitado(true);
    if (chaveSuporte) {
      try {
        localStorage.setItem(chaveSuporte, 'true');
      } catch {
        // O indicador continua oculto nesta sessão se o armazenamento estiver indisponível.
      }
    }
    onAbrir();
  }

  return (
    <button
      type="button"
      title="Fale com o suporte"
      aria-label="Suporte"
      aria-expanded={aberto}
      onClick={abrirSuporte}
      className="relative inline-flex size-7 shrink-0 cursor-pointer items-center justify-center gap-1.5 rounded-full bg-linear-to-r from-[#5A52FF] to-violet-700 text-xs font-semibold text-white shadow-sm transition-shadow hover:shadow-md focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-500 dark:focus-visible:outline-indigo-300 md:w-auto md:px-3"
    >
      <svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8"
        strokeLinecap="round" strokeLinejoin="round" className="size-[18px] shrink-0">
        <path d="M3.5 13v-2a8.5 8.5 0 0 1 17 0v2M12 6v3" />
        <rect x="7" y="9" width="10" height="9" rx="2" />
        <path d="M7 11.5H4.5a1 1 0 0 0-1 1V15a1 1 0 0 0 1 1H7m10-4.5h2.5a1 1 0 0 1 1 1V17a4 4 0 0 1-4 4H14m-3.5-5.5h3" />
        <path d="M10 12.5h.01m3.99 0h.01" strokeWidth="2.2" />
      </svg>
      <span className="hidden md:inline">Suporte</span>
      {chaveSuporte && !suporteVisitado && !aberto && (
        <span aria-hidden="true" className="absolute right-0.5 top-0.5 flex size-1.5">
          <span className="absolute inset-0 rounded-full bg-emerald-300/80 motion-safe:animate-ping" />
          <span className="relative size-full rounded-full bg-emerald-300" />
        </span>
      )}
    </button>
  );
}

export const Header: React.FC<HeaderProps> = ({ isDarkMode, onToggleDarkMode, suporteAberto, onAbrirSuporte }) => {
  const { user, logout } = useAuth();
  const [showProfileMenu, setShowProfileMenu] = useState(false);
  const [isCommandPaletteOpen, setIsCommandPaletteOpen] = useState(false);

  useEffect(() => {
    const handleKeyDown = (event: KeyboardEvent) => {
      if ((event.ctrlKey || event.metaKey) && event.key.toLocaleLowerCase('pt-BR') === 'k') {
        event.preventDefault();
        setIsCommandPaletteOpen((current) => !current);
      }
    };

    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, []);

  // Gera as iniciais do nome do usuário para o avatar
  const initials = (user?.name ?? '?')
    .split(' ')
    .slice(0, 2)
    .map((p) => p[0]?.toUpperCase() ?? '')
    .join('');

  return (
    <header
      className="fixed top-0 left-60 right-0 h-14
                 bg-white/90 dark:bg-slate-900/90 backdrop-blur-xl
                 border-b border-slate-200/80 dark:border-slate-800
                 shadow-[0_1px_8px_rgba(0,0,0,0.02)] z-30
                 flex items-center justify-between gap-1 px-2 sm:gap-2 sm:px-6
                 transition-colors duration-200"
    >
      {/* ── Barra de Busca Global ── */}
      <div className="flex w-80 min-w-0 items-center sm:w-96 md:w-[440px]">
        <button
          type="button"
          onClick={() => {
            setShowProfileMenu(false);
            setIsCommandPaletteOpen(true);
          }}
          className="group flex w-full cursor-pointer items-center gap-2 overflow-hidden rounded-lg px-2 py-1.5 text-left sm:px-3
                        bg-slate-100/90 hover:bg-slate-200/70 dark:bg-slate-800/80 dark:hover:bg-slate-800
                        border border-slate-200/60 dark:border-slate-700
                        text-slate-500 dark:text-slate-400 transition-all">
          <Search className="w-4 h-4 text-slate-400 dark:text-slate-500 group-hover:text-slate-600 dark:group-hover:text-slate-300 shrink-0" />
          <span className="w-full truncate text-xs text-slate-400 dark:text-slate-500 font-normal">
            Buscar contato, documento ou telefone…
          </span>
        </button>
      </div>

      {/* ── Ações à Direita ── */}
      <div className="flex shrink-0 items-center gap-1 sm:gap-2">
        <NavLink
          to="/versoes"
          end
          title="Histórico de versões"
          aria-label="Histórico de versões"
          className={({ isActive }) =>
            `flex size-7 items-center justify-center rounded-full border transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-500 ${
              isActive
                ? 'border-indigo-200 bg-indigo-50 text-indigo-700 dark:border-indigo-800 dark:bg-indigo-950/60 dark:text-indigo-300'
                : 'border-slate-200/90 text-slate-600 hover:bg-slate-100 hover:text-slate-900 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800 dark:hover:text-white'
            }`
          }
        >
          <History aria-hidden="true" className="size-3.5" />
        </NavLink>

        <BotaoSuporte key={user?.id} usuarioId={user?.id} aberto={suporteAberto} onAbrir={onAbrirSuporte} />

        <NotificacoesSisnetsul />

        {/* Toggle Dark / Light */}
        <button
          type="button"
          id="btn-toggle-dark-mode"
          onClick={onToggleDarkMode}
          title={isDarkMode ? 'Mudar para modo claro' : 'Mudar para modo escuro'}
          aria-label="Alternar modo escuro"
          className="flex items-center gap-1.5 px-2.5 py-1.5 rounded-full
                     border border-slate-200/90 dark:border-slate-700
                     text-slate-600 dark:text-slate-200
                     hover:text-slate-900 dark:hover:text-white
                     hover:bg-slate-100 dark:hover:bg-slate-800
                     transition-all cursor-pointer shadow-2xs text-xs font-medium"
        >
          {isDarkMode ? (
            <>
              <Sun className="w-3.5 h-3.5 text-amber-400" />
              <span className="text-[11px] font-medium hidden md:inline text-slate-200">Claro</span>
            </>
          ) : (
            <>
              <Moon className="w-3.5 h-3.5 text-indigo-500" />
              <span className="text-[11px] font-medium hidden md:inline text-slate-600">Escuro</span>
            </>
          )}
        </button>

        {/* Perfil do Usuário */}
        <div className="relative">
          <button
            id="btn-profile-menu"
            onClick={() => setShowProfileMenu((v) => !v)}
            className="flex items-center gap-2 pl-1 pr-2.5 py-1 rounded-full
                       hover:bg-slate-100 dark:hover:bg-slate-800
                       transition-colors cursor-pointer"
          >
            {/* Avatar */}
            <div className="w-8 h-8 rounded-full bg-indigo-600 text-white
                            flex items-center justify-center text-xs font-bold
                            shadow-sm shadow-indigo-200 dark:shadow-none">
              {initials}
            </div>
            <span className="text-xs font-semibold text-slate-700 dark:text-slate-200 hidden sm:inline max-w-[120px] truncate">
              {user?.name ?? '—'}
            </span>
            <ChevronDown className="w-3 h-3 text-slate-400 hidden sm:inline" />
          </button>

          {/* Dropdown */}
          {showProfileMenu && (
            <div
              className="absolute right-0 mt-2 w-56
                         bg-white dark:bg-slate-900 rounded-xl
                         shadow-xl border border-slate-200 dark:border-slate-800
                         p-2 z-50"
            >
              {/* Info do usuário */}
              <div className="px-3 py-2 border-b border-slate-100 dark:border-slate-800 mb-1">
                <p className="text-xs font-bold text-slate-800 dark:text-slate-100 truncate">
                  {user?.name}
                </p>
                <p className="text-[11px] text-slate-500 dark:text-slate-400 truncate">
                  {user?.email}
                </p>
              </div>

              {/* Sair */}
              <button
                id="btn-logout"
                onClick={async () => {
                  setShowProfileMenu(false);
                  await logout();
                }}
                className="w-full flex items-center gap-2 px-3 py-1.5
                           text-xs text-rose-600 hover:bg-rose-50 dark:hover:bg-rose-950/40
                           rounded-lg font-medium transition-colors cursor-pointer"
              >
                <LogOut className="w-3.5 h-3.5" />
                <span>Sair</span>
              </button>
            </div>
          )}
        </div>
      </div>
      <CommandPalette
        isOpen={isCommandPaletteOpen}
        onClose={() => setIsCommandPaletteOpen(false)}
      />
    </header>
  );
};
