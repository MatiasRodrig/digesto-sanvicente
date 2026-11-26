import { useState } from 'react';
import { Link, Navigate, NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom';
import {
  AlertTriangle,
  BookOpen,
  ExternalLink,
  FileCheck2,
  FileText,
  FolderKanban,
  History,
  KeyRound,
  Layers,
  LayoutDashboard,
  LogOut,
  Menu,
  Newspaper,
  Scale,
  Shield,
  Users,
  X,
} from 'lucide-react';
import { useAuth } from '../../context/AuthContext';

export function AdminLayout() {
  const { user, logout, hasRole } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [sidebarOpen, setSidebarOpen] = useState(false);

  if (user?.debeCambiarPassword && location.pathname !== '/admin/perfil') {
    return <Navigate to="/admin/perfil" replace />;
  }

  const handleLogout = () => {
    logout();
    navigate('/login');
  };

  const navItemClass = ({ isActive }: { isActive: boolean }) =>
    `flex items-center gap-3 rounded-[6px] px-3 py-2.5 text-sm font-semibold transition-colors ${
      isActive
        ? 'bg-[#18b1e0] text-white'
        : 'text-white/85 hover:bg-white/10 hover:text-white'
    }`;

  const canEdit = hasRole('Admin', 'Editor');
  const isAdmin = hasRole('Admin');

  const navContent = (
    <div className="flex h-full flex-col justify-between">
      <div>
        <div className="border-b border-white/15 px-4 py-5">
          <Link to="/" className="flex items-center gap-3">
            <img src="/logo.png" alt="Logo" className="h-10 w-auto object-contain" />
            <div className="leading-tight">
              <div className="text-sm font-bold uppercase tracking-wide text-white">
                Digesto HCD
              </div>
              <div className="text-[11px] text-[#18b1e0]">Panel de Gestión</div>
            </div>
          </Link>
        </div>

        <nav className="space-y-1 p-3">
          <NavLink to="/admin" end className={navItemClass} onClick={() => setSidebarOpen(false)}>
            <LayoutDashboard className="h-4 w-4" />
            Panel General
          </NavLink>

          {canEdit && (
            <>
              <div className="px-3 pb-1 pt-4 text-[10px] font-bold uppercase tracking-widest text-white/50">
                Contenido Normativo
              </div>
              <NavLink
                to="/admin/ordenanzas"
                className={navItemClass}
                onClick={() => setSidebarOpen(false)}
              >
                <Scale className="h-4 w-4" />
                Ordenanzas
              </NavLink>
              {isAdmin && (
                <NavLink
                  to="/admin/ramas"
                  className={navItemClass}
                  onClick={() => setSidebarOpen(false)}
                >
                  <FolderKanban className="h-4 w-4" />
                  Ramas Jurídicas
                </NavLink>
              )}

              <div className="px-3 pb-1 pt-4 text-[10px] font-bold uppercase tracking-widest text-white/50">
                Institucional
              </div>
              <NavLink
                to="/admin/paginas"
                className={navItemClass}
                onClick={() => setSidebarOpen(false)}
              >
                <BookOpen className="h-4 w-4" />
                Páginas y Prólogo
              </NavLink>
              <NavLink
                to="/admin/autoridades"
                className={navItemClass}
                onClick={() => setSidebarOpen(false)}
              >
                <Users className="h-4 w-4" />
                Autoridades HCD
              </NavLink>
              <NavLink
                to="/admin/documentos"
                className={navItemClass}
                onClick={() => setSidebarOpen(false)}
              >
                <FileCheck2 className="h-4 w-4" />
                Documentos
              </NavLink>
              <NavLink
                to="/admin/boletines"
                className={navItemClass}
                onClick={() => setSidebarOpen(false)}
              >
                <Newspaper className="h-4 w-4" />
                Boletines (B.O.M.)
              </NavLink>
              <NavLink
                to="/admin/consolidaciones"
                className={navItemClass}
                onClick={() => setSidebarOpen(false)}
              >
                <Layers className="h-4 w-4" />
                Consolidaciones
              </NavLink>
            </>
          )}

          <div className="px-3 pb-1 pt-4 text-[10px] font-bold uppercase tracking-widest text-white/50">
            Seguridad y Cuenta
          </div>
          {isAdmin && (
            <NavLink
              to="/admin/usuarios"
              className={navItemClass}
              onClick={() => setSidebarOpen(false)}
            >
              <Shield className="h-4 w-4" />
              Usuarios y Roles
            </NavLink>
          )}
          <NavLink
            to="/admin/auditoria"
            className={navItemClass}
            onClick={() => setSidebarOpen(false)}
          >
            <History className="h-4 w-4" />
            Historial de Cambios
          </NavLink>
          <NavLink
            to="/admin/perfil"
            className={navItemClass}
            onClick={() => setSidebarOpen(false)}
          >
            <KeyRound className="h-4 w-4" />
            Mi Cuenta y Clave
          </NavLink>
        </nav>
      </div>

      <div className="border-t border-white/15 p-4 text-xs">
        <div className="font-bold text-white">{user?.nombreCompleto}</div>
        <div className="mt-0.5 flex items-center justify-between text-white/70">
          <span>@{user?.username}</span>
          <span className="rounded bg-[#18b1e0]/25 px-2 py-0.5 text-[10px] font-bold uppercase text-[#18b1e0]">
            {user?.rol}
          </span>
        </div>
        <button
          type="button"
          onClick={handleLogout}
          className="mt-3 flex w-full items-center justify-center gap-2 rounded-[5px] border border-white/20 py-2 text-xs font-semibold text-white transition-colors hover:bg-white/10"
        >
          <LogOut className="h-3.5 w-3.5" />
          Cerrar sesión
        </button>
      </div>
    </div>
  );

  return (
    <div className="flex min-h-screen bg-[#f2f5f7] text-[#0f1e65]">
      {/* Sidebar Desktop */}
      <aside className="hidden w-64 shrink-0 bg-[#10247a] text-white lg:block">{navContent}</aside>

      {/* Sidebar Mobile Drawer */}
      {sidebarOpen && (
        <div className="fixed inset-0 z-50 flex lg:hidden">
          <div className="w-64 bg-[#10247a] text-white shadow-2xl">{navContent}</div>
          <button
            type="button"
            aria-label="Cerrar menú"
            onClick={() => setSidebarOpen(false)}
            className="flex-1 bg-black/50"
          />
        </div>
      )}

      {/* Contenido principal */}
      <div className="flex min-w-0 flex-1 flex-col">
        <header className="flex h-16 items-center justify-between border-b border-[#e1e8ed] bg-white px-4 sm:px-6">
          <div className="flex items-center gap-3">
            <button
              type="button"
              onClick={() => setSidebarOpen((p) => !p)}
              aria-label="Menú administrativo"
              className="rounded-[5px] border border-[#e1e8ed] p-2 text-[#10247a] lg:hidden"
            >
              {sidebarOpen ? <X className="h-5 w-5" /> : <Menu className="h-5 w-5" />}
            </button>
            <div className="flex items-center gap-2">
              <FileText className="h-5 w-5 text-[#18b1e0]" />
              <span className="text-sm font-bold uppercase tracking-wide text-[#10247a]">
                Administración — Digesto San Vicente
              </span>
            </div>
          </div>

          <div className="flex items-center gap-3">
            <Link
              to="/"
              className="inline-flex items-center gap-1.5 rounded-[5px] border border-[#e1e8ed] bg-[#FAFBFC] px-3 py-1.5 text-xs font-semibold text-[#10247a] transition-colors hover:border-[#18b1e0]"
            >
              Ver Portal Público
              <ExternalLink className="h-3.5 w-3.5 text-[#18b1e0]" />
            </Link>
          </div>
        </header>

        {user?.debeCambiarPassword && (
          <div className="border-b border-amber-300 bg-amber-50 px-4 py-3 text-sm text-amber-900 sm:px-6">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="flex items-center gap-2">
                <AlertTriangle className="h-4 w-4 shrink-0 text-amber-600" />
                <span>
                  Por seguridad, se recomienda cambiar la contraseña predeterminada o temporal de tu
                  cuenta.
                </span>
              </div>
              <Link
                to="/admin/perfil"
                className="rounded bg-amber-600 px-3 py-1 text-xs font-bold uppercase text-white hover:bg-amber-700"
              >
                Cambiar contraseña
              </Link>
            </div>
          </div>
        )}

        <main className="flex-1 p-4 sm:p-6 lg:p-8">
          <Outlet />
        </main>
      </div>
    </div>
  );
}
