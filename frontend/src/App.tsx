import { BrowserRouter, Route, Routes } from 'react-router-dom';
import { Layout } from './components/Layout';
import { ProtectedRoute } from './components/ProtectedRoute';
import { AuthProvider } from './context/AuthContext';
import { BoletinesPage } from './pages/BoletinesPage';
import { BuscadorPage } from './pages/BuscadorPage';
import { ConsolidacionesPage } from './pages/ConsolidacionesPage';
import { DocumentosPage } from './pages/DocumentosPage';
import { HomePage } from './pages/HomePage';
import { LoginPage } from './pages/LoginPage';
import { OrdenanzaDetailPage } from './pages/OrdenanzaDetailPage';
import { PaginaInstitucionalPage } from './pages/PaginaInstitucionalPage';
import { RamasPage } from './pages/RamasPage';
import { AdminAuditoriaPage } from './pages/admin/AdminAuditoriaPage';
import { AdminAutoridadesPage } from './pages/admin/AdminAutoridadesPage';
import { AdminBoletinesPage } from './pages/admin/AdminBoletinesPage';
import { AdminConsolidacionesPage } from './pages/admin/AdminConsolidacionesPage';
import { AdminDashboardPage } from './pages/admin/AdminDashboardPage';
import { AdminDocumentosPage } from './pages/admin/AdminDocumentosPage';
import { AdminLayout } from './pages/admin/AdminLayout';
import { AdminOrdenanzasPage } from './pages/admin/AdminOrdenanzasPage';
import { AdminPaginasPage } from './pages/admin/AdminPaginasPage';
import { AdminPerfilPage } from './pages/admin/AdminPerfilPage';
import { AdminRamasPage } from './pages/admin/AdminRamasPage';
import { AdminUsuariosPage } from './pages/admin/AdminUsuariosPage';

export function App() {
  return (
    <AuthProvider>
      <BrowserRouter>
        <Routes>
          <Route path="/login" element={<LoginPage />} />

          <Route element={<ProtectedRoute />}>
            <Route path="/admin" element={<AdminLayout />}>
              <Route index element={<AdminDashboardPage />} />
              <Route path="auditoria" element={<AdminAuditoriaPage />} />
              <Route path="perfil" element={<AdminPerfilPage />} />

              <Route element={<ProtectedRoute roles={['Admin', 'Editor']} />}>
                <Route path="ordenanzas" element={<AdminOrdenanzasPage />} />
                <Route path="paginas" element={<AdminPaginasPage />} />
                <Route path="autoridades" element={<AdminAutoridadesPage />} />
                <Route path="documentos" element={<AdminDocumentosPage />} />
                <Route path="boletines" element={<AdminBoletinesPage />} />
                <Route path="consolidaciones" element={<AdminConsolidacionesPage />} />
              </Route>

              <Route element={<ProtectedRoute roles={['Admin']} />}>
                <Route path="ramas" element={<AdminRamasPage />} />
                <Route path="usuarios" element={<AdminUsuariosPage />} />
              </Route>
            </Route>
          </Route>

          <Route element={<Layout />}>
            <Route path="/" element={<HomePage />} />
            <Route path="/buscador" element={<BuscadorPage />} />
            <Route path="/ramas" element={<RamasPage />} />
            <Route path="/ordenanza/:id" element={<OrdenanzaDetailPage />} />
            <Route path="/pagina/:slug" element={<PaginaInstitucionalPage />} />
            <Route path="/documentos" element={<DocumentosPage />} />
            <Route path="/boletines" element={<BoletinesPage />} />
            <Route path="/consolidaciones" element={<ConsolidacionesPage />} />
            <Route path="*" element={<HomePage />} />
          </Route>
        </Routes>
      </BrowserRouter>
    </AuthProvider>
  );
}

export default App;
