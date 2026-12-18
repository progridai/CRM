import { BrowserRouter, Routes, Route, Navigate } from 'react-router-dom';
import { AuthProvider } from './auth/AuthProvider';
import { ProtectedRoute } from './auth/ProtectedRoute';
import { AppLayout } from './layouts/AppLayout';
import { Login } from './pages/Login';
import { ContatosPage } from './pages/Contatos';
import { UsuariosPage } from './pages/Usuarios';
import { NegociosPage } from './pages/Negocios';
import { IndicadoresPage } from './pages/Indicadores';
import { ImportarDadosPage } from './pages/ImportarDados';
import { WhatsAppPage } from './pages/WhatsApp';
import { SmsRoute } from './pages/Sms';
import { PersonalizacoesPage } from './pages/Personalizacoes';
import { IntegracoesPage } from './pages/Integracoes';
import { HistoricoVersoesPage } from './pages/HistoricoVersoes';
import { AdminRoute } from './auth/AdminRoute';

function App() {
  return (
    <AuthProvider>
      <BrowserRouter>
        <Routes>
          {/* Rota pública */}
          <Route path="/login" element={<Login />} />

          {/* Rotas protegidas — dentro do layout com Sidebar + Header */}
          <Route element={<ProtectedRoute />}>
            <Route element={<AppLayout />}>
              <Route index element={<Navigate to="/negocios" replace />} />
              <Route path="/contatos" element={<ContatosPage />} />
              <Route path="/usuarios" element={<UsuariosPage />} />
              <Route path="/negocios" element={<NegociosPage />} />
              <Route path="/indicadores" element={<IndicadoresPage />} />
              <Route path="/importacoes" element={<ImportarDadosPage />} />
              <Route path="/whatsapp" element={<WhatsAppPage />} />
              <Route path="/sms" element={<SmsRoute />} />
              <Route path="/versoes" element={<HistoricoVersoesPage />} />
              <Route element={<AdminRoute />}>
                <Route path="/whatsapp/variaveis" element={<Navigate to="/integracoes?sisnetsul=modelos" replace />} />
                <Route path="/personalizacoes" element={<PersonalizacoesPage />} />
                <Route path="/integracoes" element={<IntegracoesPage />} />
              </Route>
            </Route>
          </Route>

          <Route path="*" element={<Navigate to="/negocios" replace />} />
        </Routes>
      </BrowserRouter>
    </AuthProvider>
  );
}

export default App;
