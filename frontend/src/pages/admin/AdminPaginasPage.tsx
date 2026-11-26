import { useEffect, useState, type FormEvent } from 'react';
import { BookOpen, CheckCircle2, ExternalLink, Plus, Save, Trash2 } from 'lucide-react';
import { ApiError, adminApi, digestoApi } from '../../api';
import { useAuth } from '../../context/AuthContext';
import type { PaginaInstitucionalDto } from '../../types';
import { RichHtmlEditor } from './RichHtmlEditor';

export function AdminPaginasPage() {
  const { hasRole } = useAuth();
  const isAdmin = hasRole('Admin');

  const [paginas, setPaginas] = useState<PaginaInstitucionalDto[]>([]);
  const [selectedSlug, setSelectedSlug] = useState<string>('prologo');
  const [creatingNew, setCreatingNew] = useState(false);

  const [slug, setSlug] = useState('');
  const [titulo, setTitulo] = useState('');
  const [resumen, setResumen] = useState('');
  const [contenidoHtml, setContenidoHtml] = useState('');
  const [pendiente, setPendiente] = useState(false);
  const [orden, setOrden] = useState(1);

  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [feedback, setFeedback] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const applyPageToForm = (p: PaginaInstitucionalDto) => {
    setCreatingNew(false);
    setSelectedSlug(p.slug);
    setSlug(p.slug);
    setTitulo(p.titulo);
    setResumen(p.resumen ?? '');
    setContenidoHtml(p.contenidoHtml ?? '');
    setPendiente(p.pendiente);
    setOrden(p.orden);
  };

  const loadPaginas = async (preferSlug?: string) => {
    setLoading(true);
    try {
      const list = await digestoApi.getPaginas();
      setPaginas(list);
      const target =
        list.find((p) => p.slug === (preferSlug ?? selectedSlug)) ?? list[0] ?? null;
      if (target) {
        applyPageToForm(target);
      }
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    loadPaginas('prologo');
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const startNewPage = () => {
    setCreatingNew(true);
    setSelectedSlug('');
    setSlug('');
    setTitulo('');
    setResumen('');
    setContenidoHtml('<p></p>');
    setPendiente(false);
    setOrden(paginas.length + 1);
    setFeedback(null);
    setError(null);
  };

  const handleSave = async (e: FormEvent) => {
    e.preventDefault();
    setFeedback(null);
    setError(null);
    setSaving(true);

    try {
      if (creatingNew) {
        const created = await adminApi.createPagina({
          slug: slug.trim().toLowerCase(),
          titulo: titulo.trim(),
          resumen: resumen.trim() || null,
          contenidoHtml,
          pendiente,
          orden,
        });
        setFeedback(`Página "${created.titulo}" creada correctamente.`);
        await loadPaginas(created.slug);
      } else {
        const updated = await adminApi.updatePagina(selectedSlug, {
          slug: selectedSlug,
          titulo: titulo.trim(),
          resumen: resumen.trim() || null,
          contenidoHtml,
          pendiente,
          orden,
        });
        setFeedback(`Cambios guardados en "${updated.titulo}".`);
        await loadPaginas(updated.slug);
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No se pudo guardar la página.');
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async () => {
    if (!isAdmin || creatingNew || !selectedSlug) return;
    if (!window.confirm(`¿Eliminar la página "${titulo}" (${selectedSlug})?`)) return;

    setError(null);
    setFeedback(null);
    try {
      await adminApi.deletePagina(selectedSlug);
      setFeedback(`Página "${selectedSlug}" eliminada.`);
      await loadPaginas();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No se pudo eliminar la página.');
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold text-[#10247a]">Páginas Institucionales</h1>
          <p className="mt-1 text-sm text-[#49596c]">
            Editá el Prólogo, Renumeración, Reseña Histórica, Metodología de Trabajo e Instructivo
            Informativo sin modificar el código fuente.
          </p>
        </div>
        <button
          type="button"
          onClick={startNewPage}
          className="inline-flex items-center gap-1.5 rounded-[6px] bg-[#10247a] px-4 py-2 text-xs font-bold uppercase text-white hover:bg-[#18b1e0]"
        >
          <Plus className="h-4 w-4" />
          Nueva Sección
        </button>
      </div>

      <div className="grid gap-6 lg:grid-cols-12">
        {/* Lista de páginas */}
        <div className="lg:col-span-4">
          <div className="sv-card-shadow overflow-hidden rounded-[10px] border border-[#e1e8ed] bg-white">
            <div className="border-b border-[#e1e8ed] bg-[#f2f5f7] px-4 py-3 text-xs font-bold uppercase tracking-wide text-[#10247a]">
              Secciones Disponibles ({paginas.length})
            </div>
            {loading ? (
              <div className="p-4 text-sm text-[#49596c]">Cargando...</div>
            ) : (
              <div className="divide-y divide-[#e1e8ed]">
                {paginas.map((p) => {
                  const active = !creatingNew && selectedSlug === p.slug;
                  return (
                    <button
                      key={p.slug}
                      type="button"
                      onClick={() => {
                        setFeedback(null);
                        setError(null);
                        applyPageToForm(p);
                      }}
                      className={`flex w-full items-center justify-between gap-2 px-4 py-3 text-left transition-colors ${
                        active ? 'bg-[#10247a]/5' : 'hover:bg-[#FAFBFC]'
                      }`}
                    >
                      <div className="min-w-0">
                        <div className="flex items-center gap-2">
                          <BookOpen className="h-4 w-4 shrink-0 text-[#18b1e0]" />
                          <span className="truncate text-sm font-bold text-[#10247a]">
                            {p.titulo}
                          </span>
                        </div>
                        <div className="mt-0.5 text-xs text-[#49596c]">/pagina/{p.slug}</div>
                      </div>
                      <span
                        className={`shrink-0 rounded-full px-2 py-0.5 text-[10px] font-bold uppercase ${
                          p.pendiente
                            ? 'bg-amber-100 text-amber-800'
                            : 'bg-emerald-100 text-emerald-800'
                        }`}
                      >
                        {p.pendiente ? 'Pendiente' : 'Publicada'}
                      </span>
                    </button>
                  );
                })}
              </div>
            )}
          </div>
        </div>

        {/* Editor */}
        <div className="lg:col-span-8">
          <form
            onSubmit={handleSave}
            className="sv-card-shadow space-y-4 rounded-[10px] border border-[#e1e8ed] bg-white p-6"
          >
            <div className="flex flex-wrap items-center justify-between gap-2 border-b border-[#e1e8ed] pb-3">
              <h2 className="text-lg font-bold text-[#10247a]">
                {creatingNew ? 'Nueva Página Institucional' : `Editando: ${titulo}`}
              </h2>
              {!creatingNew && selectedSlug && (
                <a
                  href={`/pagina/${selectedSlug}`}
                  target="_blank"
                  rel="noreferrer"
                  className="inline-flex items-center gap-1 text-xs font-semibold text-[#18b1e0] hover:underline"
                >
                  Ver en el portal <ExternalLink className="h-3.5 w-3.5" />
                </a>
              )}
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

            <div className="grid gap-4 sm:grid-cols-3">
              <div className="sm:col-span-2">
                <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                  Título de la Sección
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
                  Orden en Menú
                </label>
                <input
                  type="number"
                  value={orden}
                  onChange={(e) => setOrden(Number(e.target.value) || 0)}
                  className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
                />
              </div>
            </div>

            {creatingNew && (
              <div>
                <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                  Identificador URL (slug, sin espacios ni tildes)
                </label>
                <input
                  type="text"
                  required
                  value={slug}
                  onChange={(e) => setSlug(e.target.value)}
                  placeholder="ej: historia-del-hcd"
                  className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
                />
              </div>
            )}

            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                Resumen / Copete
              </label>
              <textarea
                rows={2}
                value={resumen}
                onChange={(e) => setResumen(e.target.value)}
                className="w-full rounded-[6px] border border-[#e1e8ed] p-3 text-sm focus:border-[#18b1e0] focus:outline-none"
              />
            </div>

            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                Contenido Completo
              </label>
              <RichHtmlEditor
                editorKey={creatingNew ? 'new-page' : selectedSlug}
                value={contenidoHtml}
                onChange={setContenidoHtml}
              />
            </div>

            <label className="flex items-center gap-2 text-sm text-[#0f1e65]">
              <input
                type="checkbox"
                checked={!pendiente}
                onChange={(e) => setPendiente(!e.target.checked)}
                className="h-4 w-4 accent-[#10247a]"
              />
              <span>Publicar contenido en el portal público (desmarcar para dejar como pendiente)</span>
            </label>

            <div className="flex flex-wrap items-center justify-between gap-3 border-t border-[#e1e8ed] pt-4">
              {isAdmin && !creatingNew ? (
                <button
                  type="button"
                  onClick={handleDelete}
                  className="inline-flex items-center gap-1.5 rounded-[6px] border border-red-200 px-3 py-2 text-xs font-bold uppercase text-red-700 hover:bg-red-50"
                >
                  <Trash2 className="h-4 w-4" />
                  Eliminar
                </button>
              ) : (
                <span />
              )}

              <button
                type="submit"
                disabled={saving}
                className="inline-flex items-center gap-2 rounded-[6px] bg-[#10247a] px-5 py-2.5 text-xs font-bold uppercase tracking-wide text-white hover:bg-[#18b1e0] disabled:opacity-60"
              >
                <Save className="h-4 w-4" />
                {saving ? 'Guardando...' : 'Guardar Cambios'}
              </button>
            </div>
          </form>
        </div>
      </div>
    </div>
  );
}
