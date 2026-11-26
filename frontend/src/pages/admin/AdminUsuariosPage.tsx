import { useEffect, useState, type FormEvent } from 'react';
import { CheckCircle2, Edit3, KeyRound, LockOpen, LogOut, Plus, Save, Shield, Trash2, X } from 'lucide-react';
import { ApiError, adminApi } from '../../api';
import { useAuth } from '../../context/AuthContext';
import type { UserInfoDto, UserRole } from '../../types';

export function AdminUsuariosPage() {
  const { user: currentUser } = useAuth();
  const [users, setUsers] = useState<UserInfoDto[]>([]);
  const [loading, setLoading] = useState(true);

  const [mode, setMode] = useState<'none' | 'create' | 'edit' | 'reset'>('none');
  const [targetUser, setTargetUser] = useState<UserInfoDto | null>(null);

  const [username, setUsername] = useState('');
  const [nombreCompleto, setNombreCompleto] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [rol, setRol] = useState<UserRole>('Editor');
  const [activo, setActivo] = useState(true);
  const [debeCambiarPassword, setDebeCambiarPassword] = useState(true);

  const [saving, setSaving] = useState(false);
  const [feedback, setFeedback] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const load = async () => {
    setLoading(true);
    try {
      setUsers(await adminApi.getUsuarios());
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    load();
  }, []);

  const openCreate = () => {
    setMode('create');
    setTargetUser(null);
    setUsername('');
    setNombreCompleto('');
    setEmail('');
    setPassword('');
    setRol('Editor');
    setActivo(true);
    setDebeCambiarPassword(true);
    setError(null);
    setFeedback(null);
  };

  const openEdit = (u: UserInfoDto) => {
    setMode('edit');
    setTargetUser(u);
    setNombreCompleto(u.nombreCompleto);
    setEmail(u.email ?? '');
    setRol(u.rol);
    setActivo(u.activo);
    setError(null);
    setFeedback(null);
  };

  const openReset = (u: UserInfoDto) => {
    setMode('reset');
    setTargetUser(u);
    setPassword('');
    setDebeCambiarPassword(true);
    setError(null);
    setFeedback(null);
  };

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setSaving(true);
    setError(null);
    setFeedback(null);

    try {
      if (mode === 'create') {
        const created = await adminApi.createUsuario({
          username: username.trim(),
          nombreCompleto: nombreCompleto.trim(),
          email: email.trim() || null,
          password,
          rol,
          activo,
          debeCambiarPassword,
        });
        setFeedback(`Usuario "${created.username}" (${created.rol}) creado correctamente.`);
      } else if (mode === 'edit' && targetUser) {
        const updated = await adminApi.updateUsuario(targetUser.id, {
          nombreCompleto: nombreCompleto.trim(),
          email: email.trim() || null,
          rol,
          activo,
        });
        setFeedback(`Usuario "${updated.username}" actualizado.`);
      } else if (mode === 'reset' && targetUser) {
        await adminApi.resetPasswordUsuario(targetUser.id, password, debeCambiarPassword);
        setFeedback(`Contraseña restablecida para "${targetUser.username}".`);
      }

      setMode('none');
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al procesar la operación.');
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async (u: UserInfoDto) => {
    if (!window.confirm(`¿Eliminar permanentemente al usuario "${u.username}"?`)) return;
    setError(null);
    setFeedback(null);
    try {
      await adminApi.deleteUsuario(u.id);
      setFeedback(`Usuario "${u.username}" eliminado.`);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No se pudo eliminar el usuario.');
    }
  };

  const handleUnlock = async (u: UserInfoDto) => {
    setError(null);
    setFeedback(null);
    try {
      const res = await adminApi.desbloquearUsuario(u.id);
      setFeedback(res.message);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No se pudo desbloquear la cuenta.');
    }
  };

  const handleRevoke = async (u: UserInfoDto) => {
    if (!window.confirm(`¿Cerrar todas las sesiones activas de "${u.username}"?`)) return;
    setError(null);
    setFeedback(null);
    try {
      const res = await adminApi.revocarSesionesUsuario(u.id);
      setFeedback(res.message);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No se pudieron revocar las sesiones.');
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold text-[#10247a]">Usuarios y Roles</h1>
          <p className="mt-1 text-sm text-[#49596c]">
            Control de acceso del personal del HCD: <strong>Admin</strong> (total),{' '}
            <strong>Editor</strong> (carga de ordenanzas e institucional) y{' '}
            <strong>Consulta</strong> (solo lectura interna).
          </p>
        </div>
        <button
          type="button"
          onClick={openCreate}
          className="inline-flex items-center gap-1.5 rounded-[6px] bg-[#10247a] px-4 py-2 text-xs font-bold uppercase text-white hover:bg-[#18b1e0]"
        >
          <Plus className="h-4 w-4" />
          Nuevo Usuario
        </button>
      </div>

      {feedback && (
        <div className="flex items-center gap-2 rounded-[6px] border border-emerald-200 bg-emerald-50 p-3 text-sm text-emerald-800">
          <CheckCircle2 className="h-4 w-4 shrink-0" />
          <span>{feedback}</span>
        </div>
      )}
      {error && (
        <div className="rounded-[6px] border border-red-200 bg-red-50 p-3 text-sm text-red-800">
          {error}
        </div>
      )}

      {mode !== 'none' && (
        <form
          onSubmit={handleSubmit}
          className="sv-card-shadow space-y-4 rounded-[10px] border border-[#18b1e0] bg-white p-6"
        >
          <div className="flex items-center justify-between border-b border-[#e1e8ed] pb-3">
            <h2 className="text-lg font-bold text-[#10247a]">
              {mode === 'create'
                ? 'Crear Nuevo Usuario'
                : mode === 'edit'
                  ? `Editar Usuario: @${targetUser?.username}`
                  : `Restablecer Contraseña: @${targetUser?.username}`}
            </h2>
            <button
              type="button"
              onClick={() => setMode('none')}
              className="text-[#49596c] hover:text-[#10247a]"
            >
              <X className="h-5 w-5" />
            </button>
          </div>

          {(mode === 'create' || mode === 'edit') && (
            <div className="grid gap-4 sm:grid-cols-2">
              {mode === 'create' && (
                <div>
                  <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                    Nombre de Usuario
                  </label>
                  <input
                    type="text"
                    required
                    minLength={3}
                    value={username}
                    onChange={(e) => setUsername(e.target.value)}
                    placeholder="ej: jperez"
                    className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
                  />
                </div>
              )}

              <div>
                <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                  Nombre Completo
                </label>
                <input
                  type="text"
                  required
                  value={nombreCompleto}
                  onChange={(e) => setNombreCompleto(e.target.value)}
                  className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
                />
              </div>

              <div>
                <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                  Correo Electrónico (opcional)
                </label>
                <input
                  type="email"
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
                />
              </div>

              <div>
                <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                  Rol Asignado
                </label>
                <select
                  value={rol}
                  onChange={(e) => setRol(e.target.value as UserRole)}
                  className="h-10 w-full rounded-[6px] border border-[#e1e8ed] bg-white px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
                >
                  <option value="Admin">Admin — Control total (usuarios, eliminar, reindexar)</option>
                  <option value="Editor">Editor — Cargar y editar ordenanzas y páginas</option>
                  <option value="Consulta">Consulta — Solo lectura interna y auditoría</option>
                </select>
              </div>
            </div>
          )}

          {(mode === 'create' || mode === 'reset') && (
            <div className="grid gap-4 sm:grid-cols-2">
              <div>
                <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                  {mode === 'create' ? 'Contraseña Inicial' : 'Nueva Contraseña'} (mín. 10
                  caracteres, mayúscula, minúscula, número y símbolo)
                </label>
                <input
                  type="password"
                  required
                  minLength={10}
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
                />
              </div>
              <div className="flex items-end">
                <label className="flex items-center gap-2 text-sm text-[#0f1e65]">
                  <input
                    type="checkbox"
                    checked={debeCambiarPassword}
                    onChange={(e) => setDebeCambiarPassword(e.target.checked)}
                    className="h-4 w-4 accent-[#10247a]"
                  />
                  <span>Sugerir cambio de contraseña al ingresar</span>
                </label>
              </div>
            </div>
          )}

          {(mode === 'create' || mode === 'edit') && (
            <label className="flex items-center gap-2 text-sm text-[#0f1e65]">
              <input
                type="checkbox"
                checked={activo}
                onChange={(e) => setActivo(e.target.checked)}
                className="h-4 w-4 accent-[#10247a]"
              />
              <span>Cuenta activa</span>
            </label>
          )}

          <div className="flex justify-end gap-2 border-t border-[#e1e8ed] pt-3">
            <button
              type="button"
              onClick={() => setMode('none')}
              className="rounded-[6px] border border-[#e1e8ed] px-4 py-2 text-xs font-bold uppercase text-[#49596c]"
            >
              Cancelar
            </button>
            <button
              type="submit"
              disabled={saving}
              className="inline-flex items-center gap-1.5 rounded-[6px] bg-[#10247a] px-5 py-2 text-xs font-bold uppercase text-white hover:bg-[#18b1e0] disabled:opacity-60"
            >
              <Save className="h-4 w-4" />
              {saving ? 'Guardando...' : 'Confirmar'}
            </button>
          </div>
        </form>
      )}

      <div className="sv-card-shadow overflow-hidden rounded-[10px] border border-[#e1e8ed] bg-white">
        {loading ? (
          <div className="p-8 text-center text-sm text-[#49596c]">Cargando usuarios...</div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-[#e1e8ed] bg-[#f2f5f7] text-xs uppercase text-[#49596c]">
                <tr>
                  <th className="px-4 py-3">Usuario</th>
                  <th className="px-4 py-3">Nombre Completo</th>
                  <th className="px-4 py-3">Rol</th>
                  <th className="px-4 py-3">Estado</th>
                  <th className="px-4 py-3">Último Acceso</th>
                  <th className="px-4 py-3 text-right">Acciones</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[#e1e8ed]">
                {users.map((u) => (
                  <tr key={u.id} className="hover:bg-[#FAFBFC]">
                    <td className="px-4 py-3 font-bold text-[#10247a]">@{u.username}</td>
                    <td className="px-4 py-3">
                      <div className="font-medium text-[#0f1e65]">{u.nombreCompleto}</div>
                      {u.email && <div className="text-xs text-[#49596c]">{u.email}</div>}
                    </td>
                    <td className="px-4 py-3">
                      <span className="inline-flex items-center gap-1 rounded bg-[#10247a]/10 px-2.5 py-0.5 text-xs font-bold text-[#10247a]">
                        <Shield className="h-3 w-3 text-[#18b1e0]" />
                        {u.rol}
                      </span>
                    </td>
                    <td className="px-4 py-3">
                      <div className="flex flex-wrap items-center gap-1.5">
                        <span
                          className={`rounded-full px-2.5 py-0.5 text-xs font-bold ${
                            u.activo
                              ? 'bg-emerald-100 text-emerald-800'
                              : 'bg-gray-200 text-gray-700'
                          }`}
                        >
                          {u.activo ? 'Activo' : 'Inactivo'}
                        </span>
                        {u.bloqueadoHasta && (
                          <span className="rounded-full bg-red-100 px-2.5 py-0.5 text-xs font-bold text-red-700">
                            Bloqueado
                          </span>
                        )}
                      </div>
                    </td>
                    <td className="px-4 py-3 text-xs text-[#49596c]">
                      {u.ultimoAcceso ? new Date(u.ultimoAcceso).toLocaleString('es-AR') : 'Nunca'}
                    </td>
                    <td className="px-4 py-3">
                      <div className="flex flex-wrap justify-end gap-1.5">
                        <button
                          type="button"
                          onClick={() => openEdit(u)}
                          className="inline-flex items-center gap-1 rounded bg-[#f2f5f7] px-2.5 py-1.5 text-xs font-bold text-[#10247a] hover:bg-[#18b1e0] hover:text-white"
                        >
                          <Edit3 className="h-3.5 w-3.5" />
                          Editar
                        </button>
                        <button
                          type="button"
                          onClick={() => openReset(u)}
                          title="Restablecer contraseña"
                          className="inline-flex items-center gap-1 rounded bg-[#f2f5f7] px-2.5 py-1.5 text-xs font-bold text-[#10247a] hover:bg-[#18b1e0] hover:text-white"
                        >
                          <KeyRound className="h-3.5 w-3.5" />
                          Clave
                        </button>
                        {u.bloqueadoHasta && (
                          <button
                            type="button"
                            onClick={() => handleUnlock(u)}
                            title="Desbloquear cuenta"
                            className="inline-flex items-center gap-1 rounded bg-amber-100 px-2.5 py-1.5 text-xs font-bold text-amber-900 hover:bg-amber-200"
                          >
                            <LockOpen className="h-3.5 w-3.5" />
                            Desbloquear
                          </button>
                        )}
                        <button
                          type="button"
                          onClick={() => handleRevoke(u)}
                          title="Cerrar todas las sesiones activas de este usuario"
                          className="inline-flex items-center gap-1 rounded border border-[#e1e8ed] px-2.5 py-1.5 text-xs font-bold text-[#49596c] hover:border-[#18b1e0] hover:text-[#10247a]"
                        >
                          <LogOut className="h-3.5 w-3.5" />
                        </button>
                        {currentUser?.id !== u.id && (
                          <button
                            type="button"
                            onClick={() => handleDelete(u)}
                            title="Eliminar usuario"
                            className="inline-flex items-center gap-1 rounded border border-red-200 px-2.5 py-1.5 text-xs font-bold text-red-700 hover:bg-red-50"
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                          </button>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
}
