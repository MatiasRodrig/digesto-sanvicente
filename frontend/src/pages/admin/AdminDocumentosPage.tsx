import { useEffect, useState, type FormEvent } from 'react';
import { CheckCircle2, Edit3, FileCheck2, FileText, Plus, Save, Trash2, Upload, X } from 'lucide-react';
import { ApiError, adminApi, digestoApi, resolvePublicFileUrl } from '../../api';
import { useAuth } from '../../context/AuthContext';
import type { DocumentoInstitucionalDto } from '../../types';

export function AdminDocumentosPage() {
  const { hasRole } = useAuth();
  const isAdmin = hasRole('Admin');

  const [items, setItems] = useState<DocumentoInstitucionalDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [editingId, setEditingId] = useState<number | 'new' | null>(null);

  const [categoria, setCategoria] = useState('');
  const [titulo, setTitulo] = useState('');
  const [descripcion, setDescripcion] = useState('');
  const [rutaArchivo, setRutaArchivo] = useState('');
  const [pendiente, setPendiente] = useState(false);
  const [orden, setOrden] = useState(1);
  const [file, setFile] = useState<File | null>(null);

  const [saving, setSaving] = useState(false);
  const [feedback, setFeedback] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const load = async () => {
    setLoading(true);
    try {
      setItems(await digestoApi.getDocumentosInstitucionales());
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    load();
  }, []);

  const openNew = () => {
    setEditingId('new');
    setCategoria('');
    setTitulo('');
    setDescripcion('');
    setRutaArchivo('');
    setPendiente(false);
    setOrden(items.length + 1);
    setFile(null);
    setError(null);
    setFeedback(null);
  };

  const openEdit = (doc: DocumentoInstitucionalDto) => {
    setEditingId(doc.id);
    setCategoria(doc.categoria);
    setTitulo(doc.titulo);
    setDescripcion(doc.descripcion ?? '');
    setRutaArchivo(doc.rutaArchivo ?? '');
    setPendiente(doc.pendiente);
    setOrden(doc.orden);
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
        categoria: categoria.trim(),
        titulo: titulo.trim(),
        descripcion: descripcion.trim() || null,
        rutaArchivo: rutaArchivo.trim() || null,
        pendiente,
        orden,
      };

      let saved =
        editingId === 'new'
          ? await adminApi.createDocumentoInstitucional(payload)
          : await adminApi.updateDocumentoInstitucional(editingId as number, payload);

      if (file) {
        saved = await adminApi.uploadDocumentoInstitucionalArchivo(saved.id, file);
      }

      setFeedback(`Documento "${saved.titulo}" guardado correctamente.`);
      setEditingId(null);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No se pudo guardar el documento.');
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async (doc: DocumentoInstitucionalDto) => {
    if (!isAdmin) return;
    if (!window.confirm(`¿Eliminar "${doc.titulo}"?`)) return;
    try {
      await adminApi.deleteDocumentoInstitucional(doc.id);
      setFeedback(`Documento "${doc.titulo}" eliminado.`);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al eliminar.');
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold text-[#10247a]">Documentos Institucionales</h1>
          <p className="mt-1 text-sm text-[#49596c]">
            Carta Orgánica Municipal, Reglamento Interno, Glosario Jurídico y Ordenanza de
            Consolidación.
          </p>
        </div>
        <button
          type="button"
          onClick={openNew}
          className="inline-flex items-center gap-1.5 rounded-[6px] bg-[#10247a] px-4 py-2 text-xs font-bold uppercase text-white hover:bg-[#18b1e0]"
        >
          <Plus className="h-4 w-4" />
          Nuevo Documento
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
              {editingId === 'new' ? 'Nuevo Documento Institucional' : 'Editar Documento'}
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
                Categoría
              </label>
              <input
                type="text"
                required
                value={categoria}
                onChange={(e) => setCategoria(e.target.value)}
                placeholder="Ej: Carta Orgánica"
                className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
              />
            </div>
            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                Título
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
                Orden
              </label>
              <input
                type="number"
                value={orden}
                onChange={(e) => setOrden(Number(e.target.value) || 0)}
                className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
              />
            </div>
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

          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                Subir Archivo (PDF, DOCX, DOC - máx. 25 MB)
              </label>
              <label className="flex cursor-pointer items-center gap-2 rounded-[6px] border border-dashed border-[#18b1e0] bg-[#FAFBFC] px-3 py-2 text-xs font-semibold text-[#10247a] hover:bg-[#f2f5f7]">
                <Upload className="h-4 w-4 text-[#18b1e0]" />
                <span>{file ? file.name : 'Seleccionar archivo...'}</span>
                <input
                  type="file"
                  accept=".pdf,.docx,.doc"
                  className="hidden"
                  onChange={(e) => setFile(e.target.files?.[0] ?? null)}
                />
              </label>
            </div>
            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                O enlace/ruta manual
              </label>
              <input
                type="text"
                value={rutaArchivo}
                onChange={(e) => setRutaArchivo(e.target.value)}
                placeholder="/api/uploads/... o https://..."
                className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
              />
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
              {saving ? 'Guardando...' : 'Guardar Documento'}
            </button>
          </div>
        </form>
      )}

      {loading ? (
        <div className="h-40 animate-pulse rounded-[10px] bg-white" />
      ) : (
        <div className="grid gap-4 md:grid-cols-2">
          {items.map((doc) => {
            const url = resolvePublicFileUrl(doc.rutaArchivo);
            return (
              <div
                key={doc.id}
                className="sv-card-shadow flex flex-col justify-between rounded-[10px] border border-[#e1e8ed] bg-white p-5"
              >
                <div>
                  <div className="flex items-center justify-between gap-2">
                    <span className="inline-flex items-center gap-1.5 text-xs font-bold uppercase text-[#18b1e0]">
                      <FileCheck2 className="h-4 w-4" />
                      {doc.categoria}
                    </span>
                    <span
                      className={`rounded-full px-2 py-0.5 text-[10px] font-bold uppercase ${
                        doc.pendiente || !url
                          ? 'bg-amber-100 text-amber-800'
                          : 'bg-emerald-100 text-emerald-800'
                      }`}
                    >
                      {doc.pendiente || !url ? 'Pendiente' : 'Disponible'}
                    </span>
                  </div>
                  <h3 className="mt-2 text-base font-bold text-[#10247a]">{doc.titulo}</h3>
                  {doc.descripcion && <p className="mt-1 text-xs text-[#49596c]">{doc.descripcion}</p>}
                </div>

                <div className="mt-4 flex flex-wrap items-center justify-between gap-2 border-t border-[#e1e8ed] pt-3">
                  {url ? (
                    <a
                      href={url}
                      target="_blank"
                      rel="noreferrer"
                      className="inline-flex items-center gap-1 text-xs font-semibold text-[#18b1e0] hover:underline"
                    >
                      <FileText className="h-3.5 w-3.5" />
                      Ver archivo cargado
                    </a>
                  ) : (
                    <span className="text-xs italic text-[#49596c]">Sin archivo adjunto</span>
                  )}

                  <div className="flex items-center gap-2">
                    <button
                      type="button"
                      onClick={() => openEdit(doc)}
                      className="inline-flex items-center gap-1 rounded bg-[#f2f5f7] px-3 py-1.5 text-xs font-bold text-[#10247a] hover:bg-[#18b1e0] hover:text-white"
                    >
                      <Edit3 className="h-3.5 w-3.5" />
                      Editar / Subir
                    </button>
                    {isAdmin && (
                      <button
                        type="button"
                        onClick={() => handleDelete(doc)}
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
