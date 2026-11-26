import { useEffect, useState, type FormEvent } from 'react';
import { CheckCircle2, Edit3, Plus, Save, Trash2, Upload, UserCheck, X } from 'lucide-react';
import { ApiError, adminApi, resolvePublicFileUrl } from '../../api';
import { useAuth } from '../../context/AuthContext';
import type { AutoridadDto } from '../../types';

export function AdminAutoridadesPage() {
  const { hasRole } = useAuth();
  const isAdmin = hasRole('Admin');

  const [items, setItems] = useState<AutoridadDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [editingId, setEditingId] = useState<number | 'new' | null>(null);

  const [cargo, setCargo] = useState('');
  const [nombreCompleto, setNombreCompleto] = useState('');
  const [area, setArea] = useState('Honorable Concejo Deliberante');
  const [fotoUrl, setFotoUrl] = useState('');
  const [orden, setOrden] = useState(1);
  const [activo, setActivo] = useState(true);
  const [fotoFile, setFotoFile] = useState<File | null>(null);

  const [saving, setSaving] = useState(false);
  const [feedback, setFeedback] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const load = async () => {
    setLoading(true);
    try {
      setItems(await adminApi.getAutoridades());
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    load();
  }, []);

  const openNew = () => {
    setEditingId('new');
    setCargo('');
    setNombreCompleto('');
    setArea('Honorable Concejo Deliberante');
    setFotoUrl('');
    setOrden(items.length + 1);
    setActivo(true);
    setFotoFile(null);
    setError(null);
    setFeedback(null);
  };

  const openEdit = (a: AutoridadDto) => {
    setEditingId(a.id);
    setCargo(a.cargo);
    setNombreCompleto(a.nombreCompleto ?? '');
    setArea(a.area ?? '');
    setFotoUrl(a.fotoUrl ?? '');
    setOrden(a.orden);
    setActivo(a.activo);
    setFotoFile(null);
    setError(null);
    setFeedback(null);
  };

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setSaving(true);
    setError(null);
    setFeedback(null);

    try {
      const payload = {
        cargo: cargo.trim(),
        nombreCompleto: nombreCompleto.trim() || null,
        area: area.trim() || null,
        fotoUrl: fotoUrl.trim() || null,
        orden,
        activo,
      };

      let saved =
        editingId === 'new'
          ? await adminApi.createAutoridad(payload)
          : await adminApi.updateAutoridad(editingId as number, payload);

      if (fotoFile) {
        saved = await adminApi.uploadAutoridadFoto(saved.id, fotoFile);
      }

      setFeedback(`Autoridad "${saved.cargo}" guardada correctamente.`);
      setEditingId(null);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al guardar la autoridad.');
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async (item: AutoridadDto) => {
    if (!isAdmin) return;
    if (!window.confirm(`¿Eliminar la autoridad "${item.cargo}"?`)) return;
    setError(null);
    setFeedback(null);
    try {
      await adminApi.deleteAutoridad(item.id);
      setFeedback(`Autoridad "${item.cargo}" eliminada.`);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No se pudo eliminar.');
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold text-[#10247a]">Autoridades del Concejo</h1>
          <p className="mt-1 text-sm text-[#49596c]">
            Actualizá las autoridades vigentes del HCD y de la Dirección de Digesto Jurídico.
          </p>
        </div>
        <button
          type="button"
          onClick={openNew}
          className="inline-flex items-center gap-1.5 rounded-[6px] bg-[#10247a] px-4 py-2 text-xs font-bold uppercase text-white hover:bg-[#18b1e0]"
        >
          <Plus className="h-4 w-4" />
          Nueva Autoridad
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

      {editingId !== null && (
        <form
          onSubmit={handleSubmit}
          className="sv-card-shadow space-y-4 rounded-[10px] border border-[#18b1e0] bg-white p-6"
        >
          <div className="flex items-center justify-between border-b border-[#e1e8ed] pb-3">
            <h2 className="text-lg font-bold text-[#10247a]">
              {editingId === 'new' ? 'Agregar Autoridad' : 'Editar Autoridad'}
            </h2>
            <button
              type="button"
              onClick={() => setEditingId(null)}
              className="text-[#49596c] hover:text-[#10247a]"
            >
              <X className="h-5 w-5" />
            </button>
          </div>

          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                Cargo
              </label>
              <input
                type="text"
                required
                value={cargo}
                onChange={(e) => setCargo(e.target.value)}
                placeholder="Ej: Presidencia HCD"
                className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
              />
            </div>
            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                Nombre y Apellido del Titular
              </label>
              <input
                type="text"
                value={nombreCompleto}
                onChange={(e) => setNombreCompleto(e.target.value)}
                placeholder="Dejar vacío si está pendiente"
                className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
              />
            </div>
            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                Área / Organismo
              </label>
              <input
                type="text"
                value={area}
                onChange={(e) => setArea(e.target.value)}
                className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
              />
            </div>
            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                Orden de Visualización
              </label>
              <input
                type="number"
                value={orden}
                onChange={(e) => setOrden(Number(e.target.value) || 0)}
                className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
              />
            </div>
          </div>

          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                Subir Fotografía (JPG, PNG, WebP - máx. 5 MB)
              </label>
              <label className="flex cursor-pointer items-center gap-2 rounded-[6px] border border-dashed border-[#18b1e0] bg-[#FAFBFC] px-3 py-2 text-xs font-semibold text-[#10247a] hover:bg-[#f2f5f7]">
                <Upload className="h-4 w-4 text-[#18b1e0]" />
                <span>{fotoFile ? fotoFile.name : 'Seleccionar archivo de imagen...'}</span>
                <input
                  type="file"
                  accept=".jpg,.jpeg,.png,.webp"
                  className="hidden"
                  onChange={(e) => setFotoFile(e.target.files?.[0] ?? null)}
                />
              </label>
            </div>

            <div className="flex items-end">
              <label className="flex items-center gap-2 text-sm text-[#0f1e65]">
                <input
                  type="checkbox"
                  checked={activo}
                  onChange={(e) => setActivo(e.target.checked)}
                  className="h-4 w-4 accent-[#10247a]"
                />
                <span>Visible en el portal público</span>
              </label>
            </div>
          </div>

          <div className="flex justify-end gap-2 border-t border-[#e1e8ed] pt-3">
            <button
              type="button"
              onClick={() => setEditingId(null)}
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
              {saving ? 'Guardando...' : 'Guardar Autoridad'}
            </button>
          </div>
        </form>
      )}

      {loading ? (
        <div className="h-40 animate-pulse rounded-[10px] bg-white" />
      ) : (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {items.map((aut) => {
            const fotoSrc = resolvePublicFileUrl(aut.fotoUrl);
            return (
              <div
                key={aut.id}
                className="sv-card-shadow flex flex-col justify-between rounded-[10px] border border-[#e1e8ed] bg-white p-5"
              >
                <div className="text-center">
                  {fotoSrc ? (
                    <img
                      src={fotoSrc}
                      alt={aut.nombreCompleto ?? aut.cargo}
                      className="mx-auto mb-3 h-16 w-16 rounded-full border border-[#18b1e0]/40 object-cover"
                    />
                  ) : (
                    <div className="mx-auto mb-3 flex h-14 w-14 items-center justify-center rounded-full bg-[#10247a]/10 text-[#10247a]">
                      <UserCheck className="h-6 w-6" />
                    </div>
                  )}
                  <div className="text-[11px] font-bold uppercase tracking-wider text-[#18b1e0]">
                    {aut.area ?? 'HCD'}
                  </div>
                  <h3 className="mt-1 text-base font-bold text-[#10247a]">{aut.cargo}</h3>
                  <p className="mt-1 text-sm text-[#0f1e65]">
                    {aut.nombreCompleto || (
                      <span className="italic text-[#49596c]">Pendiente de carga</span>
                    )}
                  </p>
                  {!aut.activo && (
                    <span className="mt-2 inline-block rounded bg-gray-200 px-2 py-0.5 text-[10px] font-bold uppercase text-gray-700">
                      Oculto
                    </span>
                  )}
                </div>

                <div className="mt-4 flex items-center justify-center gap-2 border-t border-[#e1e8ed] pt-3">
                  <button
                    type="button"
                    onClick={() => openEdit(aut)}
                    className="inline-flex items-center gap-1 rounded bg-[#f2f5f7] px-3 py-1.5 text-xs font-bold text-[#10247a] hover:bg-[#18b1e0] hover:text-white"
                  >
                    <Edit3 className="h-3.5 w-3.5" />
                    Editar
                  </button>
                  {isAdmin && (
                    <button
                      type="button"
                      onClick={() => handleDelete(aut)}
                      className="inline-flex items-center gap-1 rounded border border-red-200 px-2.5 py-1.5 text-xs font-bold text-red-700 hover:bg-red-50"
                    >
                      <Trash2 className="h-3.5 w-3.5" />
                    </button>
                  )}
                </div>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
}
