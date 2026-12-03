import React, { useState, useEffect, useRef } from 'react';
import { Outlet } from 'react-router-dom';
import { Sidebar } from '../components/Sidebar';
import { Header } from '../components/Header';
import { useAuth } from '../auth/AuthProvider';
import { SuporteChat } from '../components/Suporte/SuporteChat';
import type { ExibicaoSuporte } from '../components/Suporte/SuporteChat';
import { useAvisosSuporte } from '../components/Suporte/useAvisosSuporte';
import { useSuporteChat } from '../components/Suporte/useSuporteChat';
import type { MensagemNaoLidaSuporte } from '../services/suporteService';
import { WhatsAppLinkProvider } from '../providers/WhatsAppLinkProvider';

/**
 * Layout padrão do CRM: Sidebar fixa + Header fixo + área de conteúdo.
 * Todas as rotas protegidas são renderizadas dentro do <Outlet />.
 */
export const AppLayout: React.FC = () => {
  const { user } = useAuth();
  return user?.id ? <LayoutAutenticado key={user.id} usuarioId={user.id} /> : null;
};

function LayoutAutenticado({ usuarioId }: { usuarioId: string }) {
  const [exibicaoSuporte, setExibicaoSuporte] = useState<ExibicaoSuporte>('fechado');
  const [mensagemEmFoco, setMensagemEmFoco] = useState<{ id: string; conversaId: string }>();
  const avisosAbertosAutomaticamente = useRef(new Set<string>());
  const chat = useSuporteChat(usuarioId, exibicaoSuporte !== 'fechado');

  function exibirSuporte(exibicao: ExibicaoSuporte) {
    if (exibicao !== 'aberto') setMensagemEmFoco(undefined);
    setExibicaoSuporte(exibicao);
  }

  function abrirAviso(aviso: MensagemNaoLidaSuporte) {
    chat.selecionarConversa({ id: aviso.conversaId, modo: aviso.modo });
    setMensagemEmFoco({ id: aviso.id, conversaId: aviso.conversaId });
    exibirSuporte('aberto');
  }

  const avisos = useAvisosSuporte((naoLidas) => {
    const primeira = naoLidas[0];
    if (exibicaoSuporte === 'fechado') {
      if (primeira && !chat.operacao && !avisosAbertosAutomaticamente.current.has(primeira.id)) {
        avisosAbertosAutomaticamente.current.add(primeira.id);
        abrirAviso(primeira);
      }
    } else if (naoLidas.some((aviso) => aviso.conversaId === chat.sessao?.id &&
      !chat.mensagens.some((mensagem) => mensagem.id === aviso.id))) {
      chat.atualizar();
    }
  });

  // Dark mode — persiste no localStorage
  const [isDarkMode, setIsDarkMode] = useState(() => {
    return localStorage.getItem('crm_dark_mode') === 'true';
  });

  // Aplica/remove a classe "dark" no <html>
  useEffect(() => {
    if (isDarkMode) {
      document.documentElement.classList.add('dark');
    } else {
      document.documentElement.classList.remove('dark');
    }
    localStorage.setItem('crm_dark_mode', String(isDarkMode));
  }, [isDarkMode]);

  return (
    <WhatsAppLinkProvider>
      <div className="min-h-screen flex transition-colors duration-200 bg-[var(--color-background)] text-[var(--color-text)]">
        {/* Sidebar fixa à esquerda */}
        <Sidebar />

        {/* Área principal com deslocamento à direita da sidebar */}
        <div className="pl-60 flex-1 flex flex-col min-w-0">
          {/* Header fixo no topo */}
          <Header
            isDarkMode={isDarkMode}
            suporteAberto={exibicaoSuporte === 'aberto'}
            onAbrirSuporte={() => exibirSuporte('aberto')}
            onToggleDarkMode={() => setIsDarkMode((prev) => !prev)}
          />

          {/* Conteúdo da rota ativa */}
          <main className="w-full pt-14 px-6 pb-12 min-h-screen transition-colors duration-200">
            <div className="pt-6">
              <Outlet />
            </div>
          </main>
        </div>
        <SuporteChat
          chat={chat}
          exibicao={exibicaoSuporte}
          exibir={exibirSuporte}
          avisos={avisos}
          mensagemEmFoco={mensagemEmFoco?.conversaId === chat.sessao?.id ? mensagemEmFoco : undefined}
          abrirAviso={abrirAviso}
        />
      </div>
    </WhatsAppLinkProvider>
  );
}
