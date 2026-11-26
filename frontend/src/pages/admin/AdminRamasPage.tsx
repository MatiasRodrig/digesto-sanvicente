import { useEffect, useState, type FormEvent } from 'react';
import { CheckCircle2, Edit3, FolderKanban, Plus, RefreshCw, Save, X } from 'lucide-react';
import { ApiError, adminApi, digestoApi } from '../../api';
import type { RamaDto } from '../../types';

export function AdminRamasPage() {
  const [ramas, setRamas] = useState<RamaDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [editingId, setEditingId] = useState<number | 'new' | null>(null);

  const [numeroRomano, setNumeroRomano] = useState('');
  const [orden, setOrden] = useState(1);
  const [nombre, setNombre] = useState('');
  const [carpetaOrigen, setCarpetaOrigen] = useState('');
  const [descripcion, setDescripcion] = useState('');

  const [saving, setSaving] = useState(false);
  const [reindexing, setReindexing] = useState(false);
  const [feedback, setFeedback] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const load = async () => {
    setLoading(true);
    try {
      setRamas(await digestoApi.getRamas());
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    load();
  }, []);

  const openNew = () => {
    setEditingId('new');
    setNumeroRomano('');
    setOrden(ramas.length + 1);
    setNombre('');
    setCarpetaOrigen('');
    setDescripcion('');
    setError(null);
    setFeedback(null);
  };

  const openEdit = (r: RamaDto) => {
    setEditingId(r.id);
    setNumeroRomano(r.numeroRomano);
    setOrden(r.orden);
    setNombre(r.nombre);
    setCarpetaOrigen(r.carpetaOrigen);
    setDescripcion(r.descripcion ?? '');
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
        numeroRomano: numeroRomano.trim().toUpperCase(),
        orden,
        nombre: nombre.trim(),
        carpetaOrigen: carpetaOrigen.trim(),
        descripcion: descripcion.trim() || null,
      };
      const saved =
        editingId === 'new'
          ? await adminApi.createRama(payload)
          : await adminApi.updateRama(editingId as number, payload);
      setFeedback(`Rama "${saved.numeroRomano} - ${saved.nombre}" guardada.`);
      setEditingId(null);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No se pudo guardar la rama.');
    } finally {
      setSaving(false);
    }
  };

  const handleReindex = async () => {
    if (!window.confirm('¿Sincronizar el índice desde las carpetas del servidor?')) return;
    setReindexing(true);
    setError(null);
    setFeedback(null);
    try {
      const res = await adminApi.reindex();
      setFeedback(
        `Reindexación completada (${res.storageMode}): ${res.ramas} ramas, ${res.ordenanzas} ordenanzas, ${res.documentos} documentos.`
      );
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al reindexar.');
    } finally {
      setReindexing(false);
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold text-[#10247a]">Ramas Jurídicas y Reindexación</h1>
          <p className="mt-1 text-sm text-[#49596c]">
            Administrá las ramas temáticas del Digesto y sincronizá carpetas físicas del servidor.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            disabled={reindexing}
            onClick={handleReindex}
            className="inline-flex items-center gap-1.5 rounded-[6px] border border-[#10247a] bg-white px-4 py-2 text-xs font-bold uppercase text-[#10247a] hover:bg-[#f2f5f7] disabled:opacity-60"
          >
            <RefreshCw className={`h-4 w-4 text-[#18b1e0] ${reindexing ? 'animate-spin' : ''}`} />
            {reindexing ? 'Reindexando...' : 'Reindexar Carpetas'}
          </button>
          <button
            type="button"
            onClick={openNew}
            className="inline-flex items-center gap-1.5 rounded-[6px] bg-[#10247a] px-4 py-2 text-xs font-bold uppercase text-white hover:bg-[#18b1e0]"
          >
            <Plus className="h-4 w-4" />
            Nueva Rama
          </button>
        </div>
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
              {editingId === 'new' ? 'Nueva Rama Jurídica' : 'Editar Rama Jurídica'}
            </h2>
            <button
              type="button"
              onClick={() => setEditingId(null)}
              className="text-[#49596c] hover:text-[#10247a]"
            >
              <X className="h-5 w-5" />
            </button>
          </div>

          <div className="grid gap-4 sm:grid-cols-3">
            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                Número Romano
              </label>
              <input
                type="text"
                required
                value={numeroRomano}
                onChange={(e) => setNumeroRomano(e.target.value)}
                placeholder="Ej: XVII"
                className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
              />
            </div>
            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                Orden Numérico
              </label>
              <input
                type="number"
                required
                value={orden}
                onChange={(e) => setOrden(Number(e.target.value) || 1)}
                className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
              />
            </div>
            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                Nombre de Carpeta
              </label>
              <input
                type="text"
                required
                value={carpetaOrigen}
                onChange={(e) => setCarpetaOrigen(e.target.value)}
                placeholder="Ej: XVII. MEDIO AMBIENTE"
                className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
              />
            </div>
          </div>

          <div>
            <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
              Nombre Visible
            </label>
            <input
              type="text"
              required
              value={nombre}
              onChange={(e) => setNombre(e.target.value)}
              className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
            />
          </div>

          <div>
            <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
              Descripción
            </label>
            <textarea
              rows={2}
              value={descripcion}
              onChange={(e) => setDescripcion(e.target.value)}
              className="w-full rounded-[6px] border border-[#e1e8ed] p-3 text-sm focus:border-[#18b1e0] focus:outline-none"
            />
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
              {saving ? 'Guardando...' : 'Guardar Rama'}
            </button>
          </div>
        </form>
      )}

      <div className="sv-card-shadow overflow-hidden rounded-[10px] border border-[#e1e8ed] bg-white">
        {loading ? (
          <div className="p-8 text-center text-sm text-[#49596c]">Cargando ramas...</div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-[#e1e8ed] bg-[#f2f5f7] text-xs uppercase text-[#49596c]">
                <tr>
                  <th className="px-4 py-3">Romano</th>
                  <th className="px-4 py-3">Nombre</th>
                  <th className="px-4 py-3">Carpeta</th>
                  <th className="px-4 py-3">Ordenanzas</th>
                  <th className="px-4 py-3 text-right">Acciones</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[#e1e8ed]">
                {ramas.map((r) => (
                  <tr key={r.id} className="hover:bg-[#FAFBFC]">
                    <td className="px-4 py-3 font-bold text-[#10247a]">
                      <span className="inline-flex items-center gap-1.5">
                        <FolderKanban className="h-4 w-4 text-[#18b1e0]" />
                        {r.numeroRomano}
                      </span>
                    </td>
                    <td className="px-4 py-3 font-medium text-[#0f1e65]">{r.nombre}</td>
                    <td className="px-4 py-3 text-xs text-[#49596c]">{r.carpetaOrigen}</td>
                    <td className="px-4 py-3 font-semibold text-[#10247a]">
                      {r.cantidadOrdenanzas}
                    </td>
                    <td className="px-4 py-3 text-right">
                      <button
                        type="button"
                        onClick={() => openEdit(r)}
                        className="inline-flex items-center gap-1 rounded bg-[#f2f5f7] px-3 py-1.5 text-xs font-bold text-[#10247a] hover:bg-[#18b1e0] hover:text-white"
                      >
                        <Edit3 className="h-3.5 w-3.5" />
                        Editar
                      </button>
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
