import { useEffect, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import {
  ArrowLeft,
  Check,
  ChevronRight,
  Copy,
  Download,
  ExternalLink,
  FileText,
  Printer,
} from 'lucide-react';
import { digestoApi, formatBytes } from '../api';
import type { DocumentoDto, OrdenanzaDetalleDto } from '../types';

export function OrdenanzaDetailPage() {
  const { id } = useParams();
  const [searchParams] = useSearchParams();
  const highlight = searchParams.get('highlight') ?? '';

  const [ordenanza, setOrdenanza] = useState<OrdenanzaDetalleDto | null>(null);
  const [selectedDocId, setSelectedDocId] = useState<number | null>(null);
  const [viewMode, setViewMode] = useState<'archivo' | 'lectura'>('archivo');
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [copied, setCopied] = useState(false);

  useEffect(() => {
    const numId = Number(id);
    if (!numId) {
      setError('Identificador de ordenanza inválido.');
      setLoading(false);
      return;
    }

    let active = true;
    setLoading(true);
    setError(null);

    digestoApi
      .getOrdenanza(numId)
      .then((data) => {
        if (!active) return;
        setOrdenanza(data);
        const principal = data.documentos.find((d) => d.esPrincipal) ?? data.documentos[0];
        setSelectedDocId(principal?.id ?? null);
        // Si venimos de una búsqueda por palabra clave y el doc principal no es PDF, abrir lectura
        if (highlight && principal && principal.extension !== 'pdf') {
          setViewMode('lectura');
        } else {
          setViewMode('archivo');
        }
      })
      .catch((err) => {
        if (active) setError(err instanceof Error ? err.message : 'No se pudo cargar la ordenanza');
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
    };
  }, [id, highlight]);

  if (loading) {
    return (
      <div className="sv-container py-12">
        <div className="h-44 animate-pulse rounded-[10px] bg-white" />
        <div className="mt-6 h-96 animate-pulse rounded-[10px] bg-white" />
      </div>
    );
  }

  if (error || !ordenanza) {
    return (
      <div className="sv-container py-12">
        <div className="rounded-[10px] border border-red-200 bg-white p-8 text-center">
          <h1 className="text-xl font-bold text-[#10247a]">Ordenanza no encontrada</h1>
          <p className="mt-2 text-sm text-[#49596c]">{error ?? 'El registro solicitado no existe.'}</p>
          <Link
            to="/buscador"
            className="mt-4 inline-flex items-center gap-2 rounded-[5px] bg-[#10247a] px-5 py-2 text-sm font-semibold text-white"
          >
            <ArrowLeft className="h-4 w-4" />
            Volver al buscador
          </Link>
        </div>
      </div>
    );
  }

  const selectedDoc: DocumentoDto | undefined =
    ordenanza.documentos.find((d) => d.id === selectedDocId) ?? ordenanza.documentos[0];

  const principalDoc =
    ordenanza.documentos.find((d) => d.esPrincipal) ?? ordenanza.documentos[0];

  const handleCopyLink = async () => {
    try {
      await navigator.clipboard.writeText(window.location.href);
      setCopied(true);
      setTimeout(() => setCopied(false), 2000);
    } catch {
      // Ignore clipboard failure in restricted contexts
    }
  };

  return (
    <div>
      {/* Header / Breadcrumb */}
      <div className="border-b border-[#e1e8ed] bg-[#f2f5f7] py-7">
        <div className="sv-container">
          <nav className="mb-3 flex flex-wrap items-center gap-1.5 text-xs font-semibold uppercase tracking-wide text-[#49596c]">
            <Link to="/" className="hover:text-[#18b1e0]">
              Inicio
            </Link>
            <ChevronRight className="h-3.5 w-3.5" />
            <Link to="/buscador" className="hover:text-[#18b1e0]">
              Buscador
            </Link>
            <ChevronRight className="h-3.5 w-3.5" />
            <Link
              to={`/buscador?rama=${encodeURIComponent(ordenanza.ramaRomano)}`}
              className="hover:text-[#18b1e0]"
            >
              {ordenanza.ramaNombre}
            </Link>
            <ChevronRight className="h-3.5 w-3.5" />
            <span className="text-[#10247a]">{ordenanza.codigoDigesto}</span>
          </nav>

          <div className="flex flex-col justify-between gap-4 lg:flex-row lg:items-start">
            <div>
              <div className="flex flex-wrap items-center gap-2">
                <span className="rounded bg-[#10247a] px-3 py-1 text-xs font-bold tracking-wide text-white">
                  {ordenanza.ramaNombre}
                </span>
                <span className="rounded-full bg-[#18b1e0]/20 px-3 py-1 text-xs font-bold text-[#0f1e65]">
                  {ordenanza.tipoNorma}
                </span>
                <span className="rounded-full bg-emerald-100 px-3 py-1 text-xs font-bold text-emerald-800">
                  {ordenanza.estado}
                </span>
              </div>

              <h1 className="mt-3 text-2xl font-bold text-[#10247a] sm:text-3xl">
                {ordenanza.codigoDigesto}
                {ordenanza.numeroAnterior && (
                  <span className="ml-3 text-lg font-medium text-[#49596c]">
                    (Antes Ordenanza N° {ordenanza.numeroAnterior})
                  </span>
                )}
              </h1>
              <p className="mt-2 max-w-4xl text-base font-medium text-[#0f1e65]">
                {ordenanza.titulo}
              </p>
            </div>

            <div className="flex flex-wrap items-center gap-2 print:hidden">
              {principalDoc && (
                <a
                  href={digestoApi.getDocumentoArchivoUrl(principalDoc.id, false)}
                  className="inline-flex min-h-[40px] items-center gap-2 rounded-[5px] bg-[#10247a] px-4 py-2 text-xs font-bold uppercase tracking-wide text-white transition-colors hover:bg-[#49596c]"
                >
                  <Download className="h-4 w-4 text-[#18b1e0]" />
                  Descargar Principal
                </a>
              )}
              <button
                type="button"
                onClick={handleCopyLink}
                className="inline-flex min-h-[40px] items-center gap-1.5 rounded-[5px] border border-[#e1e8ed] bg-white px-3.5 py-2 text-xs font-semibold text-[#10247a] hover:border-[#18b1e0]"
              >
                {copied ? (
                  <>
                    <Check className="h-4 w-4 text-emerald-600" />
                    Enlace copiado
                  </>
                ) : (
                  <>
                    <Copy className="h-4 w-4 text-[#18b1e0]" />
                    Copiar enlace
                  </>
                )}
              </button>
              <button
                type="button"
                onClick={() => window.print()}
                className="inline-flex min-h-[40px] items-center gap-1.5 rounded-[5px] border border-[#e1e8ed] bg-white px-3.5 py-2 text-xs font-semibold text-[#10247a] hover:border-[#18b1e0]"
              >
                <Printer className="h-4 w-4 text-[#18b1e0]" />
                Imprimir ficha
              </button>
            </div>
          </div>
        </div>
      </div>

      <div className="sv-container py-8">
        {/* Ficha de la Ordenanza: 3 bloques de metadatos al estilo Digesto Posadas */}
        <div className="grid gap-5 lg:grid-cols-3">
          <MetadataCard title="Datos de la Ordenanza">
            <MetaRow label="Tipo de Norma" value={ordenanza.tipoNorma} />
            <MetaRow label="Rama Jurídica" value={ordenanza.ramaNombre} />
            <MetaRow label="Número Digesto" value={String(ordenanza.numero)} />
            <MetaRow label="Número Anterior" value={ordenanza.numeroAnterior} />
            <MetaRow label="Año de Redacción" value={ordenanza.anio ? String(ordenanza.anio) : null} />
            <MetaRow label="Fecha de Sanción" value={ordenanza.fechaSancion} />
            {ordenanza.aniosAntecedentes && (
              <div className="py-2.5 text-sm">
                <dt className="text-xs font-semibold uppercase tracking-wide text-[#49596c]">
                  Años de Normas Incorporadas (Refundición)
                </dt>
                <dd className="mt-1 flex flex-wrap gap-1.5">
                  {ordenanza.aniosAntecedentes.split(',').map((y) => (
                    <span
                      key={y.trim()}
                      className="rounded bg-[#f2f5f7] px-2 py-0.5 text-xs font-bold text-[#10247a]"
                    >
                      {y.trim()}
                    </span>
                  ))}
                </dd>
              </div>
            )}
          </MetadataCard>

          <MetadataCard title="Datos de la Publicación">
            <MetaRow label="Tipo de Boletín" value={ordenanza.tipoBoletin} />
            <MetaRow label="Número de Boletín" value={ordenanza.numeroBoletin} />
            <MetaRow label="Fecha de Publicación" value={ordenanza.fechaPublicacion} />
            <MetaRow label="Página" value={ordenanza.paginaBoletin} />
            <MetaRow label="Carpeta de Origen" value={ordenanza.carpetaRelativa} />
          </MetadataCard>

          <MetadataCard title="Datos de la Promulgación y Tema">
            <MetaRow label="Tipo de Promulgación" value={ordenanza.tipoPromulgacion} />
            <MetaRow label="Decreto Promulgatorio" value={ordenanza.decretoPromulgatorio} />
            <MetaRow label="Fecha de Promulgación" value={ordenanza.fechaPromulgacion} />
            <MetaRow label="Tema General" value={ordenanza.temaGeneral} />
            {ordenanza.normasAntecedentes && (
              <MetaRow label="Normas Antecedentes / Refundidas" value={ordenanza.normasAntecedentes} />
            )}
          </MetadataCard>
        </div>

        {ordenanza.observaciones && (
          <div className="mt-5 rounded-[10px] border border-[#e1e8ed] border-l-4 border-l-[#18b1e0] bg-white p-5">
            <h2 className="text-sm font-bold uppercase tracking-wider text-[#10247a]">
              Observaciones de Técnica Legislativa
            </h2>
            <p className="mt-1.5 text-sm leading-relaxed text-[#49596c]">
              {ordenanza.observaciones}
            </p>
          </div>
        )}

        {/* Documentos y Visor Integrado */}
        <div className="mt-8 grid gap-6 lg:grid-cols-12">
          {/* Lista de documentos de la carpeta */}
          <div className="lg:col-span-4">
            <div className="sv-card-shadow rounded-[10px] border border-[#e1e8ed] bg-white p-5">
              <h2 className="border-b border-[#e1e8ed] pb-3 text-base font-bold uppercase tracking-wide text-[#10247a]">
                Documentos ({ordenanza.documentos.length})
              </h2>

              <div className="mt-3 space-y-2">
                {ordenanza.documentos.map((doc) => {
                  const active = selectedDoc?.id === doc.id;
                  return (
                    <div
                      key={doc.id}
                      className={`rounded-[8px] border p-3 transition-colors ${
                        active
                          ? 'border-[#10247a] bg-[#10247a]/5'
                          : 'border-[#e1e8ed] bg-[#FAFBFC] hover:border-[#18b1e0]'
                      }`}
                    >
                      <button
                        type="button"
                        onClick={() => {
                          setSelectedDocId(doc.id);
                          setViewMode(doc.extension === 'pdf' ? 'archivo' : 'lectura');
                        }}
                        className="flex w-full items-start gap-2.5 text-left"
                      >
                        <FileText
                          className={`mt-0.5 h-4 w-4 shrink-0 ${
                            active ? 'text-[#10247a]' : 'text-[#18b1e0]'
                          }`}
                        />
                        <div className="min-w-0 flex-1">
                          <div className="text-sm font-bold text-[#10247a]">{doc.etiqueta}</div>
                          <div className="truncate text-xs text-[#49596c]" title={doc.nombreArchivo}>
                            {doc.nombreArchivo}
                          </div>
                          <div className="mt-1 flex items-center gap-2 text-[11px] font-semibold uppercase">
                            <span
                              className={`rounded px-1.5 py-0.5 ${
                                doc.extension === 'pdf'
                                  ? 'bg-red-50 text-red-700'
                                  : 'bg-blue-50 text-[#10247a]'
                              }`}
                            >
                              {doc.extension}
                            </span>
                            <span className="text-[#49596c]">{formatBytes(doc.tamanoBytes)}</span>
                          </div>
                        </div>
                      </button>

                      <div className="mt-2 flex items-center gap-3 border-t border-[#e1e8ed]/70 pt-2 text-xs font-semibold">
                        <a
                          href={digestoApi.getDocumentoArchivoUrl(doc.id, false)}
                          className="inline-flex items-center gap-1 text-[#10247a] hover:text-[#18b1e0]"
                        >
                          <Download className="h-3.5 w-3.5" />
                          Descargar
                        </a>
                        {doc.extension === 'pdf' && (
                          <a
                            href={digestoApi.getDocumentoArchivoUrl(doc.id, true)}
                            target="_blank"
                            rel="noreferrer"
                            className="inline-flex items-center gap-1 text-[#49596c] hover:text-[#18b1e0]"
                          >
                            <ExternalLink className="h-3.5 w-3.5" />
                            Abrir PDF
                          </a>
                        )}
                      </div>
                    </div>
                  );
                })}
              </div>
            </div>
          </div>

          {/* Visor de Documento / Texto Completo */}
          <div className="lg:col-span-8">
            <div className="sv-card-shadow overflow-hidden rounded-[10px] border border-[#e1e8ed] bg-white">
              <div className="flex flex-wrap items-center justify-between gap-3 border-b border-[#e1e8ed] bg-[#10247a] px-5 py-3 text-white">
                <div className="min-w-0">
                  <div className="text-xs font-semibold uppercase tracking-wider text-[#18b1e0]">
                    {selectedDoc?.etiqueta ?? 'Documento'}
                  </div>
                  <div className="truncate text-sm font-medium text-white/95">
                    {selectedDoc?.nombreArchivo}
                  </div>
                </div>

                <div className="flex items-center gap-2">
                  <button
                    type="button"
                    onClick={() => setViewMode('archivo')}
                    className={`rounded-[5px] px-3 py-1.5 text-xs font-bold uppercase transition-colors ${
                      viewMode === 'archivo'
                        ? 'bg-[#18b1e0] text-white'
                        : 'bg-white/10 text-white/85 hover:bg-white/20'
                    }`}
                  >
                    Vista de Archivo
                  </button>
                  <button
                    type="button"
                    onClick={() => setViewMode('lectura')}
                    className={`rounded-[5px] px-3 py-1.5 text-xs font-bold uppercase transition-colors ${
                      viewMode === 'lectura'
                        ? 'bg-[#18b1e0] text-white'
                        : 'bg-white/10 text-white/85 hover:bg-white/20'
                    }`}
                  >
                    Texto Extraído (Lectura)
                  </button>
                </div>
              </div>

              {selectedDoc && viewMode === 'archivo' && selectedDoc.extension === 'pdf' ? (
                <div className="bg-[#f2f5f7]">
                  <iframe
                    title={selectedDoc.etiqueta}
                    src={digestoApi.getDocumentoArchivoUrl(selectedDoc.id, true)}
                    className="h-[720px] w-full border-0"
                  />
                </div>
              ) : (
                <div className="p-6 sm:p-8">
                  {selectedDoc && selectedDoc.extension !== 'pdf' && viewMode === 'archivo' && (
                    <div className="mb-5 flex flex-wrap items-center justify-between gap-3 rounded-[8px] border border-[#18b1e0]/40 bg-[#f2f5f7] px-4 py-3 text-sm">
                      <span className="text-[#0f1e65]">
                        Documento en formato <strong>.{selectedDoc.extension.toUpperCase()}</strong>.
                        Mostrando lectura del texto extraído:
                      </span>
                      <a
                        href={digestoApi.getDocumentoArchivoUrl(selectedDoc.id, false)}
                        className="inline-flex items-center gap-1.5 rounded-[5px] bg-[#10247a] px-4 py-1.5 text-xs font-bold uppercase text-white hover:bg-[#49596c]"
                      >
                        <Download className="h-3.5 w-3.5 text-[#18b1e0]" />
                        Descargar {selectedDoc.extension.toUpperCase()}
                      </a>
                    </div>
                  )}

                  {selectedDoc?.textoExtraido ? (
                    <div className="max-h-[680px] overflow-y-auto whitespace-pre-wrap rounded-[8px] border border-[#e1e8ed] bg-[#FAFBFC] p-5 text-sm leading-relaxed text-[#0f1e65]">
                      {highlightText(selectedDoc.textoExtraido, highlight)}
                    </div>
                  ) : (
                    <div className="rounded-[8px] border border-dashed border-[#e1e8ed] bg-[#FAFBFC] p-8 text-center text-sm text-[#49596c]">
                      Este archivo no contiene texto extraíble (por ejemplo, puede tratarse de un
                      plano o imagen escaneada). Podés descargarlo o abrirlo directamente desde los
                      botones laterales.
                    </div>
                  )}
                </div>
              )}
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}

function MetadataCard({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <div className="sv-card-shadow overflow-hidden rounded-[10px] border border-[#e1e8ed] bg-white">
      <div className="bg-[#10247a] px-5 py-3 text-sm font-bold uppercase tracking-wide text-white">
        {title}
      </div>
      <dl className="divide-y divide-[#e1e8ed] px-5 py-2">{children}</dl>
    </div>
  );
}

function MetaRow({ label, value }: { label: string; value: string | null | undefined }) {
  return (
    <div className="py-2.5 text-sm">
      <dt className="text-xs font-semibold uppercase tracking-wide text-[#49596c]">{label}</dt>
      <dd className="mt-0.5 font-medium text-[#0f1e65]">
        {value && value.trim() ? (
          value
        ) : (
          <span className="text-xs italic text-[#49596c]/70">Pendiente de carga</span>
        )}
      </dd>
    </div>
  );
}

function highlightText(text: string, query: string) {
  const tokens = query
    .trim()
    .split(/\s+/)
    .filter((t) => t.length >= 2)
    .map((t) => t.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'));
  if (tokens.length === 0) return text;

  const regex = new RegExp(`(${tokens.join('|')})`, 'gi');
  const parts = text.split(regex);
  return parts.map((part, idx) =>
    regex.test(part) ? (
      <mark key={idx} className="rounded bg-[#18b1e0]/35 px-0.5 font-semibold text-[#10247a]">
        {part}
      </mark>
    ) : (
      <span key={idx}>{part}</span>
    )
  );
}
