import { Navigate, Outlet, useLocation } from 'react-router-dom';
import { ShieldAlert } from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import type { UserRole } from '../types';

interface ProtectedRouteProps {
  roles?: UserRole[];
}

export function ProtectedRoute({ roles }: ProtectedRouteProps) {
  const { user, loading, isAuthenticated } = useAuth();
  const location = useLocation();

  if (loading) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-[#FAFBFC]">
        <div className="rounded-[10px] border border-[#e1e8ed] bg-white px-8 py-6 text-center shadow-sm">
          <div className="mx-auto h-8 w-8 animate-spin rounded-full border-4 border-[#18b1e0] border-t-transparent" />
          <p className="mt-3 text-sm font-semibold text-[#10247a]">Verificando sesión...</p>
        </div>
      </div>
    );
  }

  if (!isAuthenticated || !user) {
    return <Navigate to="/login" replace state={{ from: location.pathname }} />;
  }

  if (roles && !roles.includes(user.rol)) {
    return (
      <div className="sv-container py-16">
        <div className="mx-auto max-w-lg rounded-[10px] border border-red-200 bg-white p-8 text-center">
          <ShieldAlert className="mx-auto h-12 w-12 text-red-600" />
          <h1 className="mt-3 text-xl font-bold text-[#10247a]">Acceso restringido</h1>
          <p className="mt-2 text-sm text-[#49596c]">
            Tu rol actual (<strong>{user.rol}</strong>) no cuenta con permisos para acceder a esta
            sección administrativa.
          </p>
        </div>
      </div>
    );
  }

  return <Outlet />;
}
