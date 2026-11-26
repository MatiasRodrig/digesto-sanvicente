import { useEffect, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import {
  CheckCircle2,
  Edit3,
  ExternalLink,
  FileText,
  Plus,
  Save,
  Search,
  Trash2,
  Upload,
  X,
} from 'lucide-react';
import { ApiError, adminApi, digestoApi, formatBytes, type OrdenanzaArchivoDraft } from '../../api';
import { useAuth } from '../../context/AuthContext';
import type {
  OrdenanzaDetalleDto,
  OrdenanzaResumenDto,
  RamaDto,
} from '../../types';

export function AdminOrdenanzasPage() {
  const { hasRole } = useAuth();
  const isAdmin = hasRole('Admin');

  const [ramas, setRamas] = useState<RamaDto[]>([]);
  const [items, setItems] = useState<OrdenanzaResumenDto[]>([]);
  const [totalItems, setTotalItems] = useState(0);
  const [page, setPage] = useState(1);
  const [totalPages, setTotalPages] = useState(1);
  const [filterQ, setFilterQ] = useState('');
  const [filterRama, setFilterRama] = useState('');
  const [loading, setLoading] = useState(true);

  const [panelMode, setPanelMode] = useState<'none' | 'create' | 'edit'>('none');
  const [editingDetail, setEditingDetail] = useState<OrdenanzaDetalleDto | null>(null);

  // Form fields
  const [ramaId, setRamaId] = useState<number>(0);
  const [numero, setNumero] = useState<string>('');
  const [numeroAnterior, setNumeroAnterior] = useState('');
  const [anio, setAnio] = useState<string>(String(new Date().getFullYear()));
  const [tipoNorma, setTipoNorma] = useState('Ordenanza');
  const [titulo, setTitulo] = useState('');
  const [temaGeneral, setTemaGeneral] = useState('');
  const [estado, setEstado] = useState('Vigente');
  const [fechaSancion, setFechaSancion] = useState('');
  const [observaciones, setObservaciones] = useState('');
  const [tipoBoletin, setTipoBoletin] = useState('');
  const [numeroBoletin, setNumeroBoletin] = useState('');
  const [fechaPublicacion, setFechaPublicacion] = useState('');
  const [paginaBoletin, setPaginaBoletin] = useState('');
  const [tipoPromulgacion, setTipoPromulgacion] = useState('');
  const [decretoPromulgatorio, setDecretoPromulgatorio] = useState('');
  const [fechaPromulgacion, setFechaPromulgacion] = useState('');
  const [aniosAntecedentes, setAniosAntecedentes] = useState('');
  const [normasAntecedentes, setNormasAntecedentes] = useState('');

  // Files for create mode
  const [draftFiles, setDraftFiles] = useState<OrdenanzaArchivoDraft[]>([]);
  // Single file attach for edit mode
  const [attachFile, setAttachFile] = useState<File | null>(null);
  const [attachTipo, setAttachTipo] = useState('TEXTO_DEFINITIVO');
  const [attachEtiqueta, setAttachEtiqueta] = useState('Texto Definitivo');
  const [uploadingDoc, setUploadingDoc] = useState(false);

  const [saving, setSaving] = useState(false);
  const [feedback, setFeedback] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const loadList = async (targetPage = page) => {
    setLoading(true);
    try {
      const res = await digestoApi.searchOrdenanzas({
        q: filterQ || undefined,
        rama: filterRama || undefined,
        page: targetPage,
        pageSize: 15,
      });
      setItems(res.items);
      setTotalItems(res.totalItems);
      setPage(res.page);
      setTotalPages(res.totalPages);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    digestoApi.getRamas().then((list) => {
      setRamas(list);
      if (list.length > 0) setRamaId(list[0].id);
    });
    loadList(1);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const suggestNextNumero = async (selectedRamaId: number) => {
    if (!selectedRamaId) return;
    try {
      const res = await adminApi.getSiguienteNumero(selectedRamaId);
      setNumero(String(res.siguienteNumero));
    } catch {
      // ignore suggestion failure
    }
  };

  const openCreate = async () => {
    setPanelMode('create');
    setEditingDetail(null);
    const defaultRamaId = ramas[0]?.id ?? 0;
    setRamaId(defaultRamaId);
    setNumero('');
    setNumeroAnterior('');
    setAnio(String(new Date().getFullYear()));
    setTipoNorma('Ordenanza');
    setTitulo('');
    setTemaGeneral('');
    setEstado('Vigente');
    setFechaSancion('');
    setObservaciones('');
    setTipoBoletin('');
    setNumeroBoletin('');
    setFechaPublicacion('');
    setPaginaBoletin('');
    setTipoPromulgacion('');
    setDecretoPromulgatorio('');
    setFechaPromulgacion('');
    setAniosAntecedentes('');
    setNormasAntecedentes('');
    setDraftFiles([]);
    setError(null);
    setFeedback(null);
    if (defaultRamaId) {
      await suggestNextNumero(defaultRamaId);
    }
  };

  const openEdit = async (id: number) => {
    setError(null);
    setFeedback(null);
    try {
      const detail = await digestoApi.getOrdenanza(id);
      setEditingDetail(detail);
      setPanelMode('edit');
      setRamaId(detail.ramaId);
      setNumero(String(detail.numero));
      setNumeroAnterior(detail.numeroAnterior ?? '');
      setAnio(detail.anio ? String(detail.anio) : '');
      setTipoNorma(detail.tipoNorma);
      setTitulo(detail.titulo);
      setTemaGeneral(detail.temaGeneral ?? '');
      setEstado(detail.estado);
      setFechaSancion(detail.fechaSancion ?? '');
      setObservaciones(detail.observaciones ?? '');
      setTipoBoletin(detail.tipoBoletin ?? '');
      setNumeroBoletin(detail.numeroBoletin ?? '');
      setFechaPublicacion(detail.fechaPublicacion ?? '');
      setPaginaBoletin(detail.paginaBoletin ?? '');
      setTipoPromulgacion(detail.tipoPromulgacion ?? '');
      setDecretoPromulgatorio(detail.decretoPromulgatorio ?? '');
      setFechaPromulgacion(detail.fechaPromulgacion ?? '');
      setAniosAntecedentes(detail.aniosAntecedentes ?? '');
      setNormasAntecedentes(detail.normasAntecedentes ?? '');
      setAttachFile(null);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No se pudo cargar la ordenanza.');
    }
  };

  const handleAddDraftFiles = (files: FileList | null) => {
    if (!files) return;
    const additions: OrdenanzaArchivoDraft[] = Array.from(files).map((file) => {
      const upper = file.name.toUpperCase();
      let tipo = 'TEXTO_DEFINITIVO';
      let etiqueta = 'Texto Definitivo';
      if (upper.includes('TABLA') && upper.includes('ANEXO')) {
        tipo = 'TABLA_ANEXOS';
        etiqueta = 'Tabla de Anexos';
      } else if (upper.includes('TABLA')) {
        tipo = 'TABLA_ANTECEDENTES';
        etiqueta = 'Tabla de Antecedentes';
      } else if (upper.includes('ANEXO')) {
        tipo = 'ANEXO';
        etiqueta = 'Anexo';
      }
      return { file, tipoDocumento: tipo, etiqueta };
    });
    setDraftFiles((prev) => [...prev, ...additions]);
  };

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setSaving(true);
    setError(null);
    setFeedback(null);

    try {
      const parsedNumero = numero.trim() ? Number(numero) : null;
      const parsedAnio = anio.trim() ? Number(anio) : null;

      if (panelMode === 'create') {
        const created = await adminApi.createOrdenanza(
          {
            ramaId,
            numero: parsedNumero,
            numeroAnterior: numeroAnterior.trim() || null,
            anio: parsedAnio,
            tipoNorma: tipoNorma.trim() || 'Ordenanza',
            titulo: titulo.trim(),
            temaGeneral: temaGeneral.trim() || null,
            estado: estado.trim() || 'Vigente',
            fechaSancion: fechaSancion.trim() || null,
            observaciones: observaciones.trim() || null,
            tipoBoletin: tipoBoletin.trim() || null,
            numeroBoletin: numeroBoletin.trim() || null,
            fechaPublicacion: fechaPublicacion.trim() || null,
            paginaBoletin: paginaBoletin.trim() || null,
            tipoPromulgacion: tipoPromulgacion.trim() || null,
            decretoPromulgatorio: decretoPromulgatorio.trim() || null,
            fechaPromulgacion: fechaPromulgacion.trim() || null,
            aniosAntecedentes: aniosAntecedentes.trim() || null,
            normasAntecedentes: normasAntecedentes.trim() || null,
          },
          draftFiles
        );
        setFeedback(`Se creó ${created.codigoDigesto} con ${created.documentos.length} archivo(s).`);
        setPanelMode('none');
      } else if (panelMode === 'edit' && editingDetail) {
        const updated = await adminApi.updateOrdenanza(editingDetail.id, {
          ramaId,
          numero: parsedNumero ?? editingDetail.numero,
          numeroAnterior: numeroAnterior.trim() || null,
          anio: parsedAnio,
          tipoNorma: tipoNorma.trim() || 'Ordenanza',
          titulo: titulo.trim(),
          temaGeneral: temaGeneral.trim() || null,
          estado: estado.trim() || 'Vigente',
          fechaSancion: fechaSancion.trim() || null,
          observaciones: observaciones.trim() || null,
          tipoBoletin: tipoBoletin.trim() || null,
          numeroBoletin: numeroBoletin.trim() || null,
          fechaPublicacion: fechaPublicacion.trim() || null,
          paginaBoletin: paginaBoletin.trim() || null,
          tipoPromulgacion: tipoPromulgacion.trim() || null,
          decretoPromulgatorio: decretoPromulgatorio.trim() || null,
          fechaPromulgacion: fechaPromulgacion.trim() || null,
          aniosAntecedentes: aniosAntecedentes.trim() || null,
          normasAntecedentes: normasAntecedentes.trim() || null,
        });
        setEditingDetail(updated);
        setFeedback(`Metadatos actualizados para ${updated.codigoDigesto}.`);
      }

      await loadList(page);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al guardar la ordenanza.');
    } finally {
      setSaving(false);
    }
  };

  const handleAttachDocumento = async () => {
    if (!editingDetail || !attachFile) return;
    setUploadingDoc(true);
    setError(null);
    setFeedback(null);
    try {
      const updated = await adminApi.addOrdenanzaDocumento(
        editingDetail.id,
        attachFile,
        attachTipo,
        attachEtiqueta
      );
      setEditingDetail(updated);
      setAttachFile(null);
      setFeedback(`Archivo "${attachFile.name}" adjuntado e indexado correctamente.`);
      await loadList(page);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No se pudo adjuntar el archivo.');
    } finally {
      setUploadingDoc(false);
    }
  };

  const handleDeleteDocumento = async (docId: number, nombre: string) => {
    if (!isAdmin || !editingDetail) return;
    if (!window.confirm(`¿Quitar el documento "${nombre}" de esta ordenanza?`)) return;
    try {
      const updated = await adminApi.deleteOrdenanzaDocumento(editingDetail.id, docId);
      setEditingDetail(updated);
      setFeedback(`Documento "${nombre}" eliminado.`);
      await loadList(page);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al quitar documento.');
    }
  };

  const handleDeleteOrdenanza = async (item: OrdenanzaResumenDto) => {
    if (!isAdmin) return;
    if (!window.confirm(`¿Eliminar ${item.codigoDigesto} ("${item.titulo}")?`)) return;
    try {
      await adminApi.deleteOrdenanza(item.id);
      setFeedback(`Se eliminó ${item.codigoDigesto}.`);
      if (editingDetail?.id === item.id) {
        setPanelMode('none');
        setEditingDetail(null);
      }
      await loadList(page);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No se pudo eliminar la ordenanza.');
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold text-[#10247a]">Gestión de Ordenanzas</h1>
          <p className="mt-1 text-sm text-[#49596c]">
            Subí ordenanzas nuevas con sus PDFs/Word (se extrae el texto para el buscador) o
            actualizá datos de sanción, boletín y promulgación.
          </p>
        </div>
        <button
          type="button"
          onClick={openCreate}
          className="inline-flex items-center gap-1.5 rounded-[6px] bg-[#10247a] px-4 py-2.5 text-xs font-bold uppercase text-white hover:bg-[#18b1e0]"
        >
          <Plus className="h-4 w-4" />
          Subir Nueva Ordenanza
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

      {panelMode !== 'none' && (
        <div className="sv-card-shadow space-y-6 rounded-[10px] border border-[#18b1e0] bg-white p-6">
          <div className="flex items-center justify-between border-b border-[#e1e8ed] pb-3">
            <h2 className="text-lg font-bold text-[#10247a]">
              {panelMode === 'create'
                ? 'Cargar Nueva Ordenanza al Digesto'
                : `Editando ${editingDetail?.codigoDigesto}`}
            </h2>
            <button
              type="button"
              onClick={() => {
                setPanelMode('none');
                setEditingDetail(null);
              }}
              className="text-[#49596c] hover:text-[#10247a]"
            >
              <X className="h-5 w-5" />
            </button>
          </div>

          <form onSubmit={handleSubmit} className="space-y-5">
            {/* Datos principales */}
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
              <div className="sm:col-span-2">
                <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                  Rama Jurídica
                </label>
                <select
                  value={ramaId}
                  onChange={(e) => {
                    const id = Number(e.target.value);
                    setRamaId(id);
                    if (panelMode === 'create') suggestNextNumero(id);
                  }}
                  className="h-10 w-full rounded-[6px] border border-[#e1e8ed] bg-white px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
                >
                  {ramas.map((r) => (
                    <option key={r.id} value={r.id}>
                      {r.nombre}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                  Número en Rama
                </label>
                <input
                  type="number"
                  required
                  min={1}
                  value={numero}
                  onChange={(e) => setNumero(e.target.value)}
                  className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
                />
              </div>
              <div>
                <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                  Año de Redacción
                </label>
                <input
                  type="number"
                  value={anio}
                  onChange={(e) => setAnio(e.target.value)}
                  placeholder="Ej: 2026"
                  className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
                />
              </div>
            </div>

            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
              <div>
                <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                  N° Anterior (ej. 45/26)
                </label>
                <input
                  type="text"
                  value={numeroAnterior}
                  onChange={(e) => setNumeroAnterior(e.target.value)}
                  className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
                />
              </div>
              <div>
                <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                  Tipo de Norma
                </label>
                <input
                  type="text"
                  value={tipoNorma}
                  onChange={(e) => setTipoNorma(e.target.value)}
                  className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
                />
              </div>
              <div>
                <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                  Estado
                </label>
                <select
                  value={estado}
                  onChange={(e) => setEstado(e.target.value)}
                  className="h-10 w-full rounded-[6px] border border-[#e1e8ed] bg-white px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
                >
                  <option value="Vigente">Vigente</option>
                  <option value="Modificada">Modificada</option>
                  <option value="Derogada">Derogada</option>
                  <option value="Refundida">Refundida</option>
                </select>
              </div>
              <div>
                <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                  Fecha de Sanción
                </label>
                <input
                  type="text"
                  value={fechaSancion}
                  onChange={(e) => setFechaSancion(e.target.value)}
                  placeholder="DD/MM/AAAA"
                  className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
                />
              </div>
            </div>

            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                Título de la Ordenanza
              </label>
              <input
                type="text"
                required
                value={titulo}
                onChange={(e) => setTitulo(e.target.value)}
                className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
              />
            </div>

            <div className="grid gap-4 sm:grid-cols-2">
              <div>
                <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                  Tema General / Síntesis
                </label>
                <textarea
                  rows={2}
                  value={temaGeneral}
                  onChange={(e) => setTemaGeneral(e.target.value)}
                  className="w-full rounded-[6px] border border-[#e1e8ed] p-3 text-sm focus:border-[#18b1e0] focus:outline-none"
                />
              </div>
              <div>
                <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
                  Observaciones de Técnica Legislativa
                </label>
                <textarea
                  rows={2}
                  value={observaciones}
                  onChange={(e) => setObservaciones(e.target.value)}
                  className="w-full rounded-[6px] border border-[#e1e8ed] p-3 text-sm focus:border-[#18b1e0] focus:outline-none"
                />
              </div>
            </div>

            {/* Publicación y Promulgación */}
            <div className="grid gap-4 rounded-[8px] border border-[#e1e8ed] bg-[#FAFBFC] p-4 sm:grid-cols-2 lg:grid-cols-4">
              <div>
                <label className="mb-1 block text-[11px] font-bold uppercase text-[#49596c]">
                  Tipo Boletín
                </label>
                <input
                  type="text"
                  value={tipoBoletin}
                  onChange={(e) => setTipoBoletin(e.target.value)}
                  placeholder="B.O.M."
                  className="h-9 w-full rounded-[6px] border border-[#e1e8ed] bg-white px-2.5 text-xs"
                />
              </div>
              <div>
                <label className="mb-1 block text-[11px] font-bold uppercase text-[#49596c]">
                  N° Boletín
                </label>
                <input
                  type="text"
                  value={numeroBoletin}
                  onChange={(e) => setNumeroBoletin(e.target.value)}
                  className="h-9 w-full rounded-[6px] border border-[#e1e8ed] bg-white px-2.5 text-xs"
                />
              </div>
              <div>
                <label className="mb-1 block text-[11px] font-bold uppercase text-[#49596c]">
                  Fecha Publicación
                </label>
                <input
                  type="text"
                  value={fechaPublicacion}
                  onChange={(e) => setFechaPublicacion(e.target.value)}
                  className="h-9 w-full rounded-[6px] border border-[#e1e8ed] bg-white px-2.5 text-xs"
                />
              </div>
              <div>
                <label className="mb-1 block text-[11px] font-bold uppercase text-[#49596c]">
                  Página Boletín
                </label>
                <input
                  type="text"
                  value={paginaBoletin}
                  onChange={(e) => setPaginaBoletin(e.target.value)}
                  className="h-9 w-full rounded-[6px] border border-[#e1e8ed] bg-white px-2.5 text-xs"
                />
              </div>
              <div>
                <label className="mb-1 block text-[11px] font-bold uppercase text-[#49596c]">
                  Tipo Promulgación
                </label>
                <input
                  type="text"
                  value={tipoPromulgacion}
                  onChange={(e) => setTipoPromulgacion(e.target.value)}
                  placeholder="Expresa / Tácita"
                  className="h-9 w-full rounded-[6px] border border-[#e1e8ed] bg-white px-2.5 text-xs"
                />
              </div>
              <div>
                <label className="mb-1 block text-[11px] font-bold uppercase text-[#49596c]">
                  Decreto Promulgatorio
                </label>
                <input
                  type="text"
                  value={decretoPromulgatorio}
                  onChange={(e) => setDecretoPromulgatorio(e.target.value)}
                  className="h-9 w-full rounded-[6px] border border-[#e1e8ed] bg-white px-2.5 text-xs"
                />
              </div>
              <div>
                <label className="mb-1 block text-[11px] font-bold uppercase text-[#49596c]">
                  Fecha Promulgación
                </label>
                <input
                  type="text"
                  value={fechaPromulgacion}
                  onChange={(e) => setFechaPromulgacion(e.target.value)}
                  className="h-9 w-full rounded-[6px] border border-[#e1e8ed] bg-white px-2.5 text-xs"
                />
              </div>
              <div>
                <label className="mb-1 block text-[11px] font-bold uppercase text-[#49596c]">
                  Años Refundidos
                </label>
                <input
                  type="text"
                  value={aniosAntecedentes}
                  onChange={(e) => setAniosAntecedentes(e.target.value)}
                  placeholder="Ej: 2018, 2022"
                  className="h-9 w-full rounded-[6px] border border-[#e1e8ed] bg-white px-2.5 text-xs"
                />
              </div>
            </div>

            {panelMode === 'create' && (
              <div className="space-y-3 rounded-[8px] border border-dashed border-[#18b1e0] bg-[#FAFBFC] p-4">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div>
                    <div className="text-xs font-bold uppercase text-[#10247a]">
                      Archivos de la Ordenanza (PDF, DOCX, DOC)
                    </div>
                    <p className="text-xs text-[#49596c]">
                      Podés adjuntar Texto Definitivo, Tabla de Antecedentes y Anexos.
                    </p>
                  </div>
                  <label className="inline-flex cursor-pointer items-center gap-1.5 rounded-[5px] bg-[#10247a] px-3 py-1.5 text-xs font-bold uppercase text-white hover:bg-[#18b1e0]">
                    <Upload className="h-3.5 w-3.5" />
                    Agregar Archivos
                    <input
                      type="file"
                      multiple
                      accept=".pdf,.docx,.doc"
                      className="hidden"
                      onChange={(e) => handleAddDraftFiles(e.target.files)}
                    />
                  </label>
                </div>

                {draftFiles.length > 0 && (
                  <div className="space-y-2">
                    {draftFiles.map((df, idx) => (
                      <div
                        key={`${df.file.name}-${idx}`}
                        className="flex flex-wrap items-center gap-2 rounded border border-[#e1e8ed] bg-white p-2.5 text-xs"
                      >
                        <FileText className="h-4 w-4 shrink-0 text-[#18b1e0]" />
                        <span className="min-w-[140px] flex-1 truncate font-semibold text-[#10247a]">
                          {df.file.name} ({formatBytes(df.file.size)})
                        </span>
                        <select
                          value={df.tipoDocumento}
                          onChange={(e) => {
                            const val = e.target.value;
                            setDraftFiles((prev) =>
                              prev.map((item, i) =>
                                i === idx ? { ...item, tipoDocumento: val } : item
                              )
                            );
                          }}
                          className="rounded border border-[#e1e8ed] px-2 py-1 text-xs"
                        >
                          <option value="TEXTO_DEFINITIVO">Texto Definitivo</option>
                          <option value="TABLA_ANTECEDENTES">Tabla de Antecedentes</option>
                          <option value="TABLA_ANEXOS">Tabla de Anexos</option>
                          <option value="ANEXO">Anexo</option>
                        </select>
                        <input
                          type="text"
                          value={df.etiqueta}
                          onChange={(e) => {
                            const val = e.target.value;
                            setDraftFiles((prev) =>
                              prev.map((item, i) => (i === idx ? { ...item, etiqueta: val } : item))
                            );
                          }}
                          placeholder="Etiqueta visible"
                          className="w-36 rounded border border-[#e1e8ed] px-2 py-1 text-xs"
                        />
                        <button
                          type="button"
                          onClick={() =>
                            setDraftFiles((prev) => prev.filter((_, i) => i !== idx))
                          }
                          className="text-red-600 hover:text-red-800"
                        >
                          <X className="h-4 w-4" />
                        </button>
                      </div>
                    ))}
                  </div>
                )}
              </div>
            )}

            <div className="flex justify-end gap-2 border-t border-[#e1e8ed] pt-3">
              <button
                type="button"
                onClick={() => {
                  setPanelMode('none');
                  setEditingDetail(null);
                }}
                className="rounded-[6px] border border-[#e1e8ed] px-4 py-2 text-xs font-bold uppercase text-[#49596c]"
              >
                Cerrar
              </button>
              <button
                type="submit"
                disabled={saving}
                className="inline-flex items-center gap-1.5 rounded-[6px] bg-[#10247a] px-5 py-2 text-xs font-bold uppercase text-white hover:bg-[#18b1e0] disabled:opacity-60"
              >
                <Save className="h-4 w-4" />
                {saving
                  ? 'Guardando...'
                  : panelMode === 'create'
                    ? 'Publicar Ordenanza'
                    : 'Guardar Metadatos'}
              </button>
            </div>
          </form>

          {/* Documentos existentes cuando editamos */}
          {panelMode === 'edit' && editingDetail && (
            <div className="border-t border-[#e1e8ed] pt-5">
              <h3 className="text-sm font-bold uppercase tracking-wide text-[#10247a]">
                Documentos Adjuntos ({editingDetail.documentos.length})
              </h3>
              <div className="mt-3 space-y-2">
                {editingDetail.documentos.map((doc) => (
                  <div
                    key={doc.id}
                    className="flex flex-wrap items-center justify-between gap-2 rounded-[6px] border border-[#e1e8ed] bg-[#FAFBFC] px-3 py-2 text-xs"
                  >
                    <div>
                      <span className="font-bold text-[#10247a]">{doc.etiqueta}</span> ·{' '}
                      <span className="text-[#49596c]">{doc.nombreArchivo}</span> (
                      {doc.extension.toUpperCase()} · {formatBytes(doc.tamanoBytes)})
                    </div>
                    <div className="flex items-center gap-2">
                      <a
                        href={digestoApi.getDocumentoArchivoUrl(doc.id, false)}
                        className="font-semibold text-[#18b1e0] hover:underline"
                      >
                        Descargar
                      </a>
                      {isAdmin && (
                        <button
                          type="button"
                          onClick={() => handleDeleteDocumento(doc.id, doc.nombreArchivo)}
                          className="rounded border border-red-200 px-2 py-1 text-red-700 hover:bg-red-50"
                        >
                          Quitar
                        </button>
                      )}
                    </div>
                  </div>
                ))}
              </div>

              <div className="mt-4 flex flex-wrap items-end gap-2 rounded-[8px] border border-dashed border-[#18b1e0] bg-[#FAFBFC] p-3">
                <div className="min-w-[180px] flex-1">
                  <label className="mb-1 block text-[11px] font-bold uppercase text-[#49596c]">
                    Adjuntar Nuevo Archivo
                  </label>
                  <input
                    type="file"
                    accept=".pdf,.docx,.doc"
                    onChange={(e) => setAttachFile(e.target.files?.[0] ?? null)}
                    className="w-full text-xs"
                  />
                </div>
                <div>
                  <label className="mb-1 block text-[11px] font-bold uppercase text-[#49596c]">
                    Tipo
                  </label>
                  <select
                    value={attachTipo}
                    onChange={(e) => {
                      const val = e.target.value;
                      setAttachTipo(val);
                      if (val === 'TEXTO_DEFINITIVO') setAttachEtiqueta('Texto Definitivo');
                      if (val === 'TABLA_ANTECEDENTES') setAttachEtiqueta('Tabla de Antecedentes');
                      if (val === 'TABLA_ANEXOS') setAttachEtiqueta('Tabla de Anexos');
                      if (val === 'ANEXO') setAttachEtiqueta('Anexo');
                    }}
                    className="h-9 rounded border border-[#e1e8ed] bg-white px-2 text-xs"
                  >
                    <option value="TEXTO_DEFINITIVO">Texto Definitivo</option>
                    <option value="TABLA_ANTECEDENTES">Tabla de Antecedentes</option>
                    <option value="TABLA_ANEXOS">Tabla de Anexos</option>
                    <option value="ANEXO">Anexo</option>
                  </select>
                </div>
                <div>
                  <label className="mb-1 block text-[11px] font-bold uppercase text-[#49596c]">
                    Etiqueta
                  </label>
                  <input
                    type="text"
                    value={attachEtiqueta}
                    onChange={(e) => setAttachEtiqueta(e.target.value)}
                    className="h-9 rounded border border-[#e1e8ed] bg-white px-2 text-xs"
                  />
                </div>
                <button
                  type="button"
                  disabled={!attachFile || uploadingDoc}
                  onClick={handleAttachDocumento}
                  className="inline-flex h-9 items-center gap-1.5 rounded bg-[#10247a] px-4 text-xs font-bold uppercase text-white hover:bg-[#18b1e0] disabled:opacity-50"
                >
                  <Upload className="h-3.5 w-3.5" />
                  {uploadingDoc ? 'Subiendo...' : 'Subir Archivo'}
                </button>
              </div>
            </div>
          )}
        </div>
      )}

      {/* Filtros del listado */}
      <form
        onSubmit={(e) => {
          e.preventDefault();
          loadList(1);
        }}
        className="flex flex-wrap items-end gap-3 rounded-[10px] border border-[#e1e8ed] bg-white p-4"
      >
        <div className="min-w-[220px] flex-1">
          <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">
            Buscar Ordenanza
          </label>
          <input
            type="text"
            value={filterQ}
            onChange={(e) => setFilterQ(e.target.value)}
            placeholder="Palabra clave, título o N°..."
            className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
          />
        </div>
        <div className="w-60">
          <label className="mb-1 block text-xs font-bold uppercase text-[#49596c]">Rama</label>
          <select
            value={filterRama}
            onChange={(e) => setFilterRama(e.target.value)}
            className="h-10 w-full rounded-[6px] border border-[#e1e8ed] bg-white px-3 text-sm focus:border-[#18b1e0] focus:outline-none"
          >
            <option value="">Todas las ramas</option>
            {ramas.map((r) => (
              <option key={r.id} value={r.numeroRomano}>
                {r.nombre}
              </option>
            ))}
          </select>
        </div>
        <button
          type="submit"
          className="inline-flex h-10 items-center gap-1.5 rounded-[6px] bg-[#10247a] px-4 text-xs font-bold uppercase text-white hover:bg-[#18b1e0]"
        >
          <Search className="h-4 w-4" />
          Filtrar
        </button>
      </form>

      {/* Tabla de ordenanzas */}
      <div className="sv-card-shadow overflow-hidden rounded-[10px] border border-[#e1e8ed] bg-white">
        <div className="border-b border-[#e1e8ed] bg-[#f2f5f7] px-4 py-2.5 text-xs font-bold uppercase text-[#49596c]">
          {totalItems} ordenanzas encontradas · Página {page} de {totalPages}
        </div>
        {loading ? (
          <div className="p-8 text-center text-sm text-[#49596c]">Cargando ordenanzas...</div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-[#e1e8ed] bg-[#FAFBFC] text-xs uppercase text-[#49596c]">
                <tr>
                  <th className="px-4 py-3">Código Digesto</th>
                  <th className="px-4 py-3">Título</th>
                  <th className="px-4 py-3">Año</th>
                  <th className="px-4 py-3">Docs</th>
                  <th className="px-4 py-3 text-right">Acciones</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[#e1e8ed]">
                {items.map((item) => (
                  <tr key={item.id} className="hover:bg-[#FAFBFC]">
                    <td className="whitespace-nowrap px-4 py-3">
                      <div className="font-bold text-[#10247a]">{item.codigoDigesto}</div>
                      {item.numeroAnterior && (
                        <div className="text-xs text-[#49596c]">Antes {item.numeroAnterior}</div>
                      )}
                    </td>
                    <td className="max-w-md px-4 py-3">
                      <div className="line-clamp-2 font-medium text-[#0f1e65]">{item.titulo}</div>
                    </td>
                    <td className="px-4 py-3 text-xs font-semibold text-[#49596c]">
                      {item.anio ?? '—'}
                    </td>
                    <td className="px-4 py-3 text-xs font-semibold text-[#10247a]">
                      {item.cantidadDocumentos}
                    </td>
                    <td className="px-4 py-3">
                      <div className="flex justify-end gap-1.5">
                        <Link
                          to={`/ordenanza/${item.id}`}
                          target="_blank"
                          title="Ver ficha pública"
                          className="inline-flex items-center rounded border border-[#e1e8ed] px-2.5 py-1.5 text-xs font-bold text-[#49596c] hover:border-[#18b1e0]"
                        >
                          <ExternalLink className="h-3.5 w-3.5" />
                        </Link>
                        <button
                          type="button"
                          onClick={() => openEdit(item.id)}
                          className="inline-flex items-center gap-1 rounded bg-[#f2f5f7] px-3 py-1.5 text-xs font-bold text-[#10247a] hover:bg-[#18b1e0] hover:text-white"
                        >
                          <Edit3 className="h-3.5 w-3.5" />
                          Editar
                        </button>
                        {isAdmin && (
                          <button
                            type="button"
                            onClick={() => handleDeleteOrdenanza(item)}
                            className="inline-flex items-center rounded border border-red-200 px-2.5 py-1.5 text-xs font-bold text-red-700 hover:bg-red-50"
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

        {totalPages > 1 && (
          <div className="flex items-center justify-between border-t border-[#e1e8ed] px-4 py-3 text-xs">
            <button
              type="button"
              disabled={page <= 1}
              onClick={() => loadList(page - 1)}
              className="rounded border border-[#e1e8ed] px-3 py-1.5 font-bold text-[#10247a] disabled:opacity-40"
            >
              Anterior
            </button>
            <span className="font-semibold text-[#49596c]">
              Página {page} de {totalPages}
            </span>
            <button
              type="button"
              disabled={page >= totalPages}
              onClick={() => loadList(page + 1)}
              className="rounded border border-[#e1e8ed] px-3 py-1.5 font-bold text-[#10247a] disabled:opacity-40"
            >
              Siguiente
            </button>
          </div>
        )}
      </div>
    </div>
  );
}
