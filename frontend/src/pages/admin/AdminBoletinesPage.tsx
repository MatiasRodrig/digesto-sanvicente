import { useEffect, useState, type FormEvent } from 'react';
import { CheckCircle2, Edit3, FileText, Newspaper, Plus, Save, Trash2, Upload, X } from 'lucide-react';
import { ApiError, adminApi, digestoApi, resolvePublicFileUrl } from '../../api';
import { useAuth } from '../../context/AuthContext';
import type { BoletinOficialDto } from '../../types';

export function AdminBoletinesPage() {
  const { hasRole } = useAuth();
  const isAdmin = hasRole('Admin');

  const [items, setItems] = useState<BoletinOficialDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [editingId, setEditingId] = useState<number | 'new' | null>(null);

  const [anio, setAnio] = useState(new Date().getFullYear());
  const [numero, setNumero] = useState('');
  const [fechaPublicacion, setFechaPublicacion] = useState('');
  const [titulo, setTitulo] = useState('');
  const [rutaArchivo, setRutaArchivo] = useState('');
  const [file, setFile] = useState<File | null>(null);

  const [saving, setSaving] = useState(false);
  const [feedback, setFeedback] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const load = async () => {
    setLoading(true);
    try {
      setItems(await digestoApi.getBoletines());
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    load();
  }, []);

  const openNew = () => {
    setEditingId('new');
    setAnio(new Date().getFullYear());
    setNumero('');
    setFechaPublicacion('');
    setTitulo('');
    setRutaArchivo('');
    setFile(null);
    setError(null);
    setFeedback(null);
  };

  const openEdit = (b: BoletinOficialDto) => {
    setEditingId(b.id);
    setAnio(b.anio);
    setNumero(b.numero);
    setFechaPublicacion(b.fechaPublicacion ?? '');
    setTitulo(b.titulo);
    setRutaArchivo(b.rutaArchivo ?? '');
    setFile(null);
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
        anio,
        numero: numero.trim(),
        fechaPublicacion: fechaPublicacion.trim() || null,
        titulo: titulo.trim(),
        rutaArchivo: rutaArchivo.trim() || null,
      };

      let saved =
        editingId === 'new'
          ? await adminApi.createBoletin(payload)
          : await adminApi.updateBoletin(editingId as number, payload);

      if (file) {
        saved = await adminApi.uploadBoletinArchivo(saved.id, file);
      }

      setFeedback(`Boletín N° ${saved.numero} (${saved.anio}) guardado correctamente.`);
      setEditingId(null);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No se pudo guardar el boletín.');
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async (b: BoletinOficialDto) => {
    if (!isAdmin) return;
    if (!window.confirm(`¿Eliminar el Boletín N° ${b.numero} (${b.anio})?`)) return;
    try {
      await adminApi.deleteBoletin(b.id);
      setFeedback(`Boletín N° ${b.numero} eliminado.`);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al eliminar.');
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold text-[#10247a]">Boletín Oficial Municipal (B.O.M.)</h1>
          <p className="mt-1 text-sm text-[#49596c]">
            Publicá nuevas ediciones del Boletín Oficial Municipal con su PDF adjunto.
          </p>
        </div>
        <button
          type="button"
          onClick={openNew}
          className="inline-flex items-center gap-1.5 rounded-[6px] bg-[#10247a] px-4 py-2 text-xs font-bold uppercase text-white hover:bg-[#18b1e0]"
        >
          <Plus className="h-4 w-4" />
          Nuevo Boletín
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
              {editingId === 'new' ? 'Publicar Boletín Oficial' : 'Editar Boletín Oficial'}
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
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">Año</label>
              <input
                type="number"
                required
                value={anio}
                onChange={(e) => setAnio(Number(e.target.value) || new Date().getFullYear())}
                className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
              />
            </div>
            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                Número de Boletín
              </label>
              <input
                type="text"
                required
                value={numero}
                onChange={(e) => setNumero(e.target.value)}
                placeholder="Ej: 128"
                className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
              />
            </div>
            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                Fecha de Publicación
              </label>
              <input
                type="text"
                value={fechaPublicacion}
                onChange={(e) => setFechaPublicacion(e.target.value)}
                placeholder="DD/MM/AAAA"
                className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
              />
            </div>
          </div>

          <div>
            <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
              Título / Sumario de la Edición
            </label>
            <input
              type="text"
              required
              value={titulo}
              onChange={(e) => setTitulo(e.target.value)}
              className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
            />
          </div>

          <div>
            <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
              Subir Archivo PDF / Documento (máx. 25 MB)
            </label>
            <label className="flex cursor-pointer items-center gap-2 rounded-[6px] border border-dashed border-[#18b1e0] bg-[#FAFBFC] px-3 py-2 text-xs font-semibold text-[#10247a] hover:bg-[#f2f5f7]">
              <Upload className="h-4 w-4 text-[#18b1e0]" />
              <span>{file ? file.name : 'Seleccionar PDF del Boletín...'}</span>
              <input
                type="file"
                accept=".pdf,.docx,.doc"
                className="hidden"
                onChange={(e) => setFile(e.target.files?.[0] ?? null)}
              />
            </label>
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
              {saving ? 'Guardando...' : 'Guardar Boletín'}
            </button>
          </div>
        </form>
      )}

      {loading ? (
        <div className="h-40 animate-pulse rounded-[10px] bg-white" />
      ) : items.length === 0 ? (
        <div className="rounded-[10px] border border-[#e1e8ed] bg-white p-10 text-center text-sm text-[#49596c]">
          <Newspaper className="mx-auto mb-2 h-8 w-8 text-[#18b1e0]" />
          No hay boletines cargados todavía. Usá el botón "Nuevo Boletín" para publicar el primero.
        </div>
      ) : (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {items.map((b) => {
            const url = resolvePublicFileUrl(b.rutaArchivo);
            return (
              <div
                key={b.id}
                className="sv-card-shadow flex flex-col justify-between rounded-[10px] border border-[#e1e8ed] bg-white p-5"
              >
                <div>
                  <div className="flex items-center gap-2 text-xs font-bold uppercase text-[#18b1e0]">
                    <Newspaper className="h-4 w-4" />
                    Año {b.anio} {b.fechaPublicacion ? `· ${b.fechaPublicacion}` : ''}
                  </div>
                  <h3 className="mt-1 text-lg font-bold text-[#10247a]">Boletín N° {b.numero}</h3>
                  <p className="mt-1 text-sm text-[#0f1e65]">{b.titulo}</p>
                </div>

                <div className="mt-4 flex items-center justify-between gap-2 border-t border-[#e1e8ed] pt-3">
                  {url ? (
                    <a
                      href={url}
                      target="_blank"
                      rel="noreferrer"
                      className="inline-flex items-center gap-1 text-xs font-semibold text-[#18b1e0] hover:underline"
                    >
                      <FileText className="h-3.5 w-3.5" />
                      Ver PDF
                    </a>
                  ) : (
                    <span className="text-xs italic text-[#49596c]">Sin PDF</span>
                  )}

                  <div className="flex items-center gap-2">
                    <button
                      type="button"
                      onClick={() => openEdit(b)}
                      className="inline-flex items-center gap-1 rounded bg-[#f2f5f7] px-3 py-1.5 text-xs font-bold text-[#10247a] hover:bg-[#18b1e0] hover:text-white"
                    >
                      <Edit3 className="h-3.5 w-3.5" />
                      Editar
                    </button>
                    {isAdmin && (
                      <button
                        type="button"
                        onClick={() => handleDelete(b)}
                        className="inline-flex items-center gap-1 rounded border border-red-200 px-2.5 py-1.5 text-xs font-bold text-red-700 hover:bg-red-50"
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                      </button>
                    )}
                  </div>
                </div>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
}
