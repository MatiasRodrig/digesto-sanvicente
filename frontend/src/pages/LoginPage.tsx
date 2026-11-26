import { useState, type FormEvent } from 'react';
import { Link, Navigate, useLocation, useNavigate, useSearchParams } from 'react-router-dom';
import { AlertCircle, ArrowLeft, Clock, Eye, EyeOff, Lock, LogIn, ShieldCheck } from 'lucide-react';
import { ApiError } from '../api';
import { useAuth } from '../context/AuthContext';

export function LoginPage() {
  const { isAuthenticated, login } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [searchParams] = useSearchParams();
  const from = (location.state as { from?: string } | null)?.from ?? '/admin';
  const expiredByInactivity = searchParams.get('reason') === 'inactivity';

  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [remember, setRemember] = useState(false);
  const [showPassword, setShowPassword] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (isAuthenticated) {
    return <Navigate to={from} replace />;
  }

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    if (!username.trim() || !password) {
      setError('Ingresá tu usuario y contraseña.');
      return;
    }

    setSubmitting(true);
    try {
      const user = await login(username.trim(), password, remember);
      if (user.debeCambiarPassword) {
        navigate('/admin/perfil', { replace: true });
      } else {
        navigate(from, { replace: true });
      }
    } catch (err) {
      if (err instanceof ApiError) {
        setError(err.message);
      } else {
        setError('No se pudo conectar con el servidor de autenticación.');
      }
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="flex min-h-screen flex-col justify-center bg-gradient-to-br from-[#10247a] via-[#13304E] to-[#192a3d] px-4 py-12">
      <div className="mx-auto w-full max-w-md">
        <div className="mb-6 text-center">
          <Link
            to="/"
            className="inline-flex items-center gap-1.5 text-xs font-semibold uppercase tracking-wider text-white/80 transition-colors hover:text-[#18b1e0]"
          >
            <ArrowLeft className="h-3.5 w-3.5" />
            Volver al portal público
          </Link>
        </div>

        <div className="overflow-hidden rounded-[12px] border border-white/15 bg-white shadow-2xl">
          <div className="bg-[#10247a] px-6 py-6 text-center text-white">
            <img
              src="/logo.png"
              alt="Digesto Jurídico San Vicente"
              className="mx-auto mb-3 h-14 w-auto object-contain"
            />
            <div className="inline-flex items-center gap-1.5 rounded-full bg-[#18b1e0]/20 px-3 py-0.5 text-[11px] font-bold uppercase tracking-wider text-[#18b1e0]">
              <ShieldCheck className="h-3.5 w-3.5" />
              Acceso Institucional Protegido
            </div>
            <h1 className="mt-2 text-xl font-bold text-white">Administración del Digesto</h1>
            <p className="mt-1 text-xs text-white/75">
              Honorable Concejo Deliberante de San Vicente, Misiones
            </p>
          </div>

          <form onSubmit={handleSubmit} className="space-y-4 p-6 sm:p-8">
            {expiredByInactivity && !error && (
              <div className="flex items-start gap-2.5 rounded-[8px] border border-amber-200 bg-amber-50 p-3 text-sm text-amber-900">
                <Clock className="mt-0.5 h-4 w-4 shrink-0 text-amber-600" />
                <span>
                  Tu sesión se cerró automáticamente por inactividad (30 minutos). Ingresá
                  nuevamente para continuar.
                </span>
              </div>
            )}

            {error && (
              <div className="flex items-start gap-2.5 rounded-[8px] border border-red-200 bg-red-50 p-3 text-sm text-red-800">
                <AlertCircle className="mt-0.5 h-4 w-4 shrink-0 text-red-600" />
                <span>{error}</span>
              </div>
            )}

            <div>
              <label
                htmlFor="login-username"
                className="mb-1.5 block text-xs font-bold uppercase tracking-wide text-[#49596c]"
              >
                Usuario
              </label>
              <input
                id="login-username"
                type="text"
                autoComplete="username"
                value={username}
                onChange={(e) => setUsername(e.target.value)}
                placeholder="Ej: admin"
                className="h-11 w-full rounded-[6px] border border-[#e1e8ed] px-3.5 text-sm text-[#0f1e65] focus:border-[#18b1e0] focus:outline-none"
              />
            </div>

            <div>
              <label
                htmlFor="login-password"
                className="mb-1.5 block text-xs font-bold uppercase tracking-wide text-[#49596c]"
              >
                Contraseña
              </label>
              <div className="relative">
                <Lock className="pointer-events-none absolute left-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-[#49596c]" />
                <input
                  id="login-password"
                  type={showPassword ? 'text' : 'password'}
                  autoComplete="current-password"
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  placeholder="••••••••"
                  className="h-11 w-full rounded-[6px] border border-[#e1e8ed] pl-10 pr-10 text-sm text-[#0f1e65] focus:border-[#18b1e0] focus:outline-none"
                />
                <button
                  type="button"
                  onClick={() => setShowPassword((prev) => !prev)}
                  aria-label="Mostrar u ocultar contraseña"
                  className="absolute right-3 top-1/2 -translate-y-1/2 text-[#49596c] hover:text-[#10247a]"
                >
                  {showPassword ? <EyeOff className="h-4 w-4" /> : <Eye className="h-4 w-4" />}
                </button>
              </div>
            </div>

            <label className="flex items-center gap-2 text-xs text-[#49596c]">
              <input
                type="checkbox"
                checked={remember}
                onChange={(e) => setRemember(e.target.checked)}
                className="h-4 w-4 accent-[#10247a]"
              />
              <span>Mantener sesión abierta en este equipo (no usar en PCs compartidas)</span>
            </label>

            <button
              type="submit"
              disabled={submitting}
              className="inline-flex h-11 w-full items-center justify-center gap-2 rounded-[6px] bg-[#10247a] px-5 text-sm font-bold uppercase tracking-wide text-white transition-colors hover:bg-[#18b1e0] disabled:opacity-60"
            >
              <LogIn className="h-4 w-4" />
              {submitting ? 'Verificando...' : 'Ingresar al Panel'}
            </button>

            <p className="pt-2 text-center text-xs text-[#49596c]">
              Acceso monitoreado con cifrado BCrypt, bloqueo ante intentos fallidos y auditoría de
              acciones.
            </p>
          </form>
        </div>
      </div>
    </div>
  );
}
