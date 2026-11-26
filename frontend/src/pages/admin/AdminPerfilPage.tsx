import { useState, type FormEvent } from 'react';
import { CheckCircle2, Circle, KeyRound, ShieldCheck } from 'lucide-react';
import { ApiError, authApi } from '../../api';
import { useAuth } from '../../context/AuthContext';

export function AdminPerfilPage() {
  const { user, updateSession } = useAuth();
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [saving, setSaving] = useState(false);
  const [message, setMessage] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const rules = [
    { label: 'Mínimo 10 caracteres', ok: newPassword.length >= 10 },
    { label: 'Al menos una letra mayúscula (A-Z)', ok: /[A-Z]/.test(newPassword) },
    { label: 'Al menos una letra minúscula (a-z)', ok: /[a-z]/.test(newPassword) },
    { label: 'Al menos un número (0-9)', ok: /\d/.test(newPassword) },
    {
      label: 'Al menos un carácter especial (! @ # $ % _ - ...)',
      ok: /[^A-Za-z0-9]/.test(newPassword),
    },
    {
      label: 'No contiene tu nombre de usuario',
      ok:
        newPassword.length > 0 &&
        (!user?.username || !newPassword.toLowerCase().includes(user.username.toLowerCase())),
    },
  ];

  const allRulesValid = rules.every((r) => r.ok);

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setMessage(null);
    setError(null);

    if (!allRulesValid) {
      setError('La nueva contraseña no cumple con todos los requisitos institucionales.');
      return;
    }
    if (newPassword !== confirmPassword) {
      setError('Las contraseñas nuevas no coinciden.');
      return;
    }

    setSaving(true);
    try {
      const res = await authApi.changePassword(currentPassword, newPassword);
      updateSession(res.token, res.user);
      setMessage(res.message);
      setCurrentPassword('');
      setNewPassword('');
      setConfirmPassword('');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al actualizar contraseña.');
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="mx-auto max-w-2xl space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-[#10247a]">Mi Cuenta y Contraseña</h1>
        <p className="mt-1 text-sm text-[#49596c]">
          Datos de tu usuario institucional y actualización segura de clave de acceso (BCrypt).
        </p>
      </div>

      <div className="sv-card-shadow rounded-[10px] border border-[#e1e8ed] bg-white p-6">
        <div className="flex items-center gap-3 border-b border-[#e1e8ed] pb-4">
          <div className="flex h-12 w-12 items-center justify-center rounded-full bg-[#10247a] text-white">
            <ShieldCheck className="h-6 w-6 text-[#18b1e0]" />
          </div>
          <div>
            <h2 className="text-lg font-bold text-[#10247a]">{user?.nombreCompleto}</h2>
            <p className="text-xs text-[#49596c]">
              Usuario: <strong>@{user?.username}</strong> · Rol: <strong>{user?.rol}</strong>
              {user?.email ? ` · ${user.email}` : ''}
            </p>
          </div>
        </div>

        <form onSubmit={handleSubmit} className="mt-5 space-y-4">
          <h3 className="flex items-center gap-2 text-sm font-bold uppercase tracking-wide text-[#10247a]">
            <KeyRound className="h-4 w-4 text-[#18b1e0]" />
            Cambiar Contraseña
          </h3>

          {user?.debeCambiarPassword && (
            <div className="rounded-[6px] border border-amber-300 bg-amber-50 p-3 text-xs font-medium text-amber-900">
              Para habilitar las funciones de edición y administración, debés reemplazar tu
              contraseña inicial por una clave personal segura.
            </div>
          )}

          {message && (
            <div className="flex items-center gap-2 rounded-[6px] border border-emerald-200 bg-emerald-50 p-3 text-sm text-emerald-800">
              <CheckCircle2 className="h-4 w-4 shrink-0" />
              <span>{message}</span>
            </div>
          )}

          {error && (
            <div className="rounded-[6px] border border-red-200 bg-red-50 p-3 text-sm text-red-800">
              {error}
            </div>
          )}

          <div>
            <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
              Contraseña Actual
            </label>
            <input
              type="password"
              required
              value={currentPassword}
              onChange={(e) => setCurrentPassword(e.target.value)}
              className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
            />
          </div>

          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                Nueva Contraseña
              </label>
              <input
                type="password"
                required
                minLength={10}
                value={newPassword}
                onChange={(e) => setNewPassword(e.target.value)}
                className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
              />
            </div>
            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                Confirmar Nueva Contraseña
              </label>
              <input
                type="password"
                required
                minLength={10}
                value={confirmPassword}
                onChange={(e) => setConfirmPassword(e.target.value)}
                className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
              />
            </div>
          </div>

          <div className="rounded-[8px] border border-[#e1e8ed] bg-[#FAFBFC] p-3">
            <div className="mb-2 text-[11px] font-bold uppercase tracking-wide text-[#49596c]">
              Requisitos de Contraseña Institucional
            </div>
            <ul className="grid gap-1.5 text-xs sm:grid-cols-2">
              {rules.map((r) => (
                <li
                  key={r.label}
                  className={`flex items-center gap-1.5 ${
                    r.ok ? 'font-semibold text-emerald-700' : 'text-[#49596c]'
                  }`}
                >
                  {r.ok ? (
                    <CheckCircle2 className="h-3.5 w-3.5 shrink-0 text-emerald-600" />
                  ) : (
                    <Circle className="h-3.5 w-3.5 shrink-0 text-[#49596c]/50" />
                  )}
                  <span>{r.label}</span>
                </li>
              ))}
            </ul>
          </div>

          <button
            type="submit"
            disabled={saving}
            className="inline-flex items-center gap-2 rounded-[6px] bg-[#10247a] px-5 py-2.5 text-xs font-bold uppercase tracking-wide text-white hover:bg-[#18b1e0] disabled:opacity-60"
          >
            <KeyRound className="h-4 w-4" />
            {saving ? 'Guardando...' : 'Actualizar Contraseña'}
          </button>
        </form>
      </div>
    </div>
  );
}
