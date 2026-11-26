import { useEffect, useState, type FormEvent } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import {
  Calendar,
  ChevronLeft,
  ChevronRight,
  FileText,
  Filter,
  Paperclip,
  RotateCcw,
  Search,
  X,
} from 'lucide-react';
import { digestoApi } from '../api';
import type { FiltrosDisponiblesDto, OrdenanzaResumenDto, PagedResultDto } from '../types';

export function BuscadorPage() {
  const [searchParams, setSearchParams] = useSearchParams();

  const [qInput, setQInput] = useState(searchParams.get('q') ?? '');
  const [ramaInput, setRamaInput] = useState(searchParams.get('rama') ?? '');
  const [numeroInput, setNumeroInput] = useState(searchParams.get('numero') ?? '');
  const [anioInput, setAnioInput] = useState(searchParams.get('anio') ?? '');
  const [incluirRefundidasInput, setIncluirRefundidasInput] = useState(
    searchParams.get('incluirRefundidas') === 'true'
  );
  const [tipoInput, setTipoInput] = useState(searchParams.get('tipo') ?? '');
  const [formatoInput, setFormatoInput] = useState(searchParams.get('formato') ?? '');
  const [conAnexosInput, setConAnexosInput] = useState(searchParams.get('conAnexos') === 'true');
  const [ordenInput, setOrdenInput] = useState(searchParams.get('orden') ?? '');

  const [filtros, setFiltros] = useState<FiltrosDisponiblesDto | null>(null);
  const [resultado, setResultado] = useState<PagedResultDto<OrdenanzaResumenDto> | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const currentPage = Math.max(1, Number(searchParams.get('page') ?? '1') || 1);
  const activeQ = searchParams.get('q') ?? '';
  const activeRama = searchParams.get('rama') ?? '';
  const activeNumero = searchParams.get('numero') ?? '';
  const activeAnio = searchParams.get('anio') ?? '';
  const activeIncluirRefundidas = searchParams.get('incluirRefundidas') === 'true';
  const activeTipo = searchParams.get('tipo') ?? '';
  const activeFormato = searchParams.get('formato') ?? '';
  const activeConAnexos = searchParams.get('conAnexos') === 'true';
  const activeOrden = searchParams.get('orden') ?? '';

  useEffect(() => {
    setQInput(activeQ);
    setRamaInput(activeRama);
    setNumeroInput(activeNumero);
    setAnioInput(activeAnio);
    setIncluirRefundidasInput(activeIncluirRefundidas);
    setTipoInput(activeTipo);
    setFormatoInput(activeFormato);
    setConAnexosInput(activeConAnexos);
    setOrdenInput(activeOrden);
  }, [
    activeQ,
    activeRama,
    activeNumero,
    activeAnio,
    activeIncluirRefundidas,
    activeTipo,
    activeFormato,
    activeConAnexos,
    activeOrden,
  ]);

  useEffect(() => {
    digestoApi
      .getFiltros()
      .then(setFiltros)
      .catch(() => null);
  }, []);

  useEffect(() => {
    let active = true;
    setLoading(true);
    setError(null);

    digestoApi
      .searchOrdenanzas({
        q: activeQ,
        rama: activeRama,
        numero: activeNumero,
        anio: activeAnio,
        incluirRefundidas: activeIncluirRefundidas,
        tipo: activeTipo,
        formato: activeFormato,
        conAnexos: activeConAnexos,
        orden: activeOrden,
        page: currentPage,
        pageSize: 12,
      })
      .then((res) => {
        if (active) setResultado(res);
      })
      .catch((err) => {
        if (active) setError(err instanceof Error ? err.message : 'Error al buscar ordenanzas');
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
    };
  }, [
    activeQ,
    activeRama,
    activeNumero,
    activeAnio,
    activeIncluirRefundidas,
    activeTipo,
    activeFormato,
    activeConAnexos,
    activeOrden,
    currentPage,
  ]);

  const applyParams = (overrides: Record<string, string | boolean | undefined>, resetPage = true) => {
    const next = new URLSearchParams();
    const state = {
      q: qInput,
      rama: ramaInput,
      numero: numeroInput,
      anio: anioInput,
      incluirRefundidas: incluirRefundidasInput,
      tipo: tipoInput,
      formato: formatoInput,
      conAnexos: conAnexosInput,
      orden: ordenInput,
      ...overrides,
    };

    if (state.q?.toString().trim()) next.set('q', state.q.toString().trim());
    if (state.rama?.toString().trim()) next.set('rama', state.rama.toString().trim());
    if (state.numero?.toString().trim()) next.set('numero', state.numero.toString().trim());
    if (state.anio?.toString().trim()) next.set('anio', state.anio.toString().trim());
    if (state.incluirRefundidas) next.set('incluirRefundidas', 'true');
    if (state.tipo?.toString().trim()) next.set('tipo', state.tipo.toString().trim());
    if (state.formato?.toString().trim()) next.set('formato', state.formato.toString().trim());
    if (state.conAnexos) next.set('conAnexos', 'true');
    if (state.orden?.toString().trim()) next.set('orden', state.orden.toString().trim());

    if (!resetPage && overrides.page) {
      next.set('page', String(overrides.page));
    }

    setSearchParams(next);
  };

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault();
    applyParams({}, true);
  };

  const clearAll = () => {
    setQInput('');
    setRamaInput('');
    setNumeroInput('');
    setAnioInput('');
    setIncluirRefundidasInput(false);
    setTipoInput('');
    setFormatoInput('');
    setConAnexosInput(false);
    setOrdenInput('');
    setSearchParams(new URLSearchParams());
  };

  const hasFilters = Boolean(
    activeQ ||
      activeRama ||
      activeNumero ||
      activeAnio ||
      activeIncluirRefundidas ||
      activeTipo ||
      activeFormato ||
      activeConAnexos
  );

  const yearOptions =
    incluirRefundidasInput && filtros?.aniosTodos?.length
      ? filtros.aniosTodos
      : filtros?.anios ?? [];

  return (
    <div>
      {/* Header de sección */}
      <div className="border-b border-[#e1e8ed] bg-[#f2f5f7] py-8">
        <div className="sv-container">
          <nav className="mb-2 flex items-center gap-1.5 text-xs font-semibold uppercase tracking-wide text-[#49596c]">
            <Link to="/" className="hover:text-[#18b1e0]">
              Inicio
            </Link>
            <ChevronRight className="h-3.5 w-3.5" />
            <span className="text-[#10247a]">Buscador de Ordenanzas</span>
          </nav>
          <h1 className="text-2xl font-bold text-[#10247a] sm:text-3xl">
            Buscador de Ordenanzas
          </h1>
          <p className="mt-1 text-sm text-[#49596c]">
            Buscá por palabra clave en el texto completo, número de ordenanza o número anterior,
            rama jurídica, tipo de norma o año de redacción.
          </p>
        </div>
      </div>

      <div className="sv-container py-8">
        {/* Panel de filtros */}
        <form
          onSubmit={handleSubmit}
          className="sv-card-shadow rounded-[10px] border border-[#e1e8ed] border-t-4 border-t-[#10247a] bg-white p-6"
        >
          <div className="mb-4 flex items-center justify-between gap-2">
            <div className="flex items-center gap-2 text-sm font-bold uppercase tracking-wide text-[#10247a]">
              <Filter className="h-4 w-4 text-[#18b1e0]" />
              Filtros de Búsqueda
            </div>
            {hasFilters && (
              <button
                type="button"
                onClick={clearAll}
                className="inline-flex items-center gap-1.5 text-xs font-semibold text-[#49596c] transition-colors hover:text-[#10247a]"
              >
                <RotateCcw className="h-3.5 w-3.5" />
                Limpiar filtros
              </button>
            )}
          </div>

          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            {/* Palabra clave */}
            <div className="sm:col-span-2">
              <label
                htmlFor="buscador-q"
                className="mb-1 block text-xs font-semibold uppercase tracking-wide text-[#49596c]"
              >
                Palabra clave (título o texto completo)
              </label>
              <div className="relative">
                <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#49596c]" />
                <input
                  id="buscador-q"
                  type="text"
                  value={qInput}
                  onChange={(e) => setQInput(e.target.value)}
                  placeholder="Ej: tránsito, código fiscal, agua potable, habilitación..."
                  className="h-11 w-full rounded-[6px] border border-[#e1e8ed] bg-[#FAFBFC] pl-10 pr-3 text-sm text-[#0f1e65] focus:border-[#10247a] focus:bg-white focus:outline-none"
                />
              </div>
            </div>

            {/* Rama */}
            <div>
              <label
                htmlFor="buscador-rama"
                className="mb-1 block text-xs font-semibold uppercase tracking-wide text-[#49596c]"
              >
                Rama Jurídica
              </label>
              <select
                id="buscador-rama"
                value={ramaInput}
                onChange={(e) => {
                  setRamaInput(e.target.value);
                  applyParams({ rama: e.target.value }, true);
                }}
                className="h-11 w-full rounded-[6px] border border-[#e1e8ed] bg-[#FAFBFC] px-3 text-sm text-[#0f1e65] focus:border-[#10247a] focus:bg-white focus:outline-none"
              >
                <option value="">Todas las ramas</option>
                {(filtros?.ramas ?? []).map((r) => (
                  <option key={r.id} value={r.numeroRomano}>
                    {r.nombre} ({r.cantidadOrdenanzas})
                  </option>
                ))}
              </select>
            </div>

            {/* Número */}
            <div>
              <label
                htmlFor="buscador-numero"
                className="mb-1 block text-xs font-semibold uppercase tracking-wide text-[#49596c]"
              >
                Número (Digesto o Anterior)
              </label>
              <input
                id="buscador-numero"
                type="text"
                value={numeroInput}
                onChange={(e) => setNumeroInput(e.target.value)}
                placeholder="Ej: 1, 95/11, 89/20"
                className="h-11 w-full rounded-[6px] border border-[#e1e8ed] bg-[#FAFBFC] px-3 text-sm text-[#0f1e65] focus:border-[#10247a] focus:bg-white focus:outline-none"
              />
            </div>

            {/* Tipo */}
            <div>
              <label
                htmlFor="buscador-tipo"
                className="mb-1 block text-xs font-semibold uppercase tracking-wide text-[#49596c]"
              >
                Tipo de Norma
              </label>
              <select
                id="buscador-tipo"
                value={tipoInput}
                onChange={(e) => {
                  setTipoInput(e.target.value);
                  applyParams({ tipo: e.target.value }, true);
                }}
                className="h-11 w-full rounded-[6px] border border-[#e1e8ed] bg-[#FAFBFC] px-3 text-sm text-[#0f1e65] focus:border-[#10247a] focus:bg-white focus:outline-none"
              >
                <option value="">Todos los tipos</option>
                {(filtros?.tiposNorma ?? []).map((t) => (
                  <option key={t} value={t}>
                    {t}
                  </option>
                ))}
              </select>
            </div>

            {/* Año de redacción */}
            <div>
              <label
                htmlFor="buscador-anio"
                className="mb-1 block text-xs font-semibold uppercase tracking-wide text-[#49596c]"
              >
                Año de redacción
              </label>
              <select
                id="buscador-anio"
                value={anioInput}
                onChange={(e) => {
                  setAnioInput(e.target.value);
                  applyParams({ anio: e.target.value }, true);
                }}
                className="h-11 w-full rounded-[6px] border border-[#e1e8ed] bg-[#FAFBFC] px-3 text-sm text-[#0f1e65] focus:border-[#10247a] focus:bg-white focus:outline-none"
              >
                <option value="">Todos los años</option>
                {yearOptions.map((a) => (
                  <option key={a} value={String(a)}>
                    {a}
                  </option>
                ))}
              </select>
            </div>

            {/* Formato */}
            <div>
              <label
                htmlFor="buscador-formato"
                className="mb-1 block text-xs font-semibold uppercase tracking-wide text-[#49596c]"
              >
                Formato de Archivo
              </label>
              <select
                id="buscador-formato"
                value={formatoInput}
                onChange={(e) => {
                  setFormatoInput(e.target.value);
                  applyParams({ formato: e.target.value }, true);
                }}
                className="h-11 w-full rounded-[6px] border border-[#e1e8ed] bg-[#FAFBFC] px-3 text-sm text-[#0f1e65] focus:border-[#10247a] focus:bg-white focus:outline-none"
              >
                <option value="">Todos los formatos</option>
                <option value="pdf">PDF</option>
                <option value="word">Word (DOCX / DOC)</option>
              </select>
            </div>

            {/* Orden */}
            <div>
              <label
                htmlFor="buscador-orden"
                className="mb-1 block text-xs font-semibold uppercase tracking-wide text-[#49596c]"
              >
                Ordenar por
              </label>
              <select
                id="buscador-orden"
                value={ordenInput}
                onChange={(e) => {
                  setOrdenInput(e.target.value);
                  applyParams({ orden: e.target.value }, true);
                }}
                className="h-11 w-full rounded-[6px] border border-[#e1e8ed] bg-[#FAFBFC] px-3 text-sm text-[#0f1e65] focus:border-[#10247a] focus:bg-white focus:outline-none"
              >
                <option value="">Rama y Número</option>
                <option value="relevancia">Relevancia</option>
                <option value="anio_desc">Año más reciente</option>
                <option value="anio_asc">Año más antiguo</option>
              </select>
            </div>
          </div>

          <div className="mt-4 flex flex-wrap items-center justify-between gap-4 border-t border-[#e1e8ed] pt-4">
            <div className="flex flex-wrap items-center gap-x-6 gap-y-2">
              <label className="inline-flex cursor-pointer items-center gap-2 text-sm text-[#0f1e65]">
                <input
                  type="checkbox"
                  checked={incluirRefundidasInput}
                  onChange={(e) => {
                    setIncluirRefundidasInput(e.target.checked);
                    applyParams({ incluirRefundidas: e.target.checked }, true);
                  }}
                  className="h-4 w-4 rounded border-[#e1e8ed] accent-[#10247a]"
                />
                Incluir años de normas refundidas
              </label>

              <label className="inline-flex cursor-pointer items-center gap-2 text-sm text-[#0f1e65]">
                <input
                  type="checkbox"
                  checked={conAnexosInput}
                  onChange={(e) => {
                    setConAnexosInput(e.target.checked);
                    applyParams({ conAnexos: e.target.checked }, true);
                  }}
                  className="h-4 w-4 rounded border-[#e1e8ed] accent-[#10247a]"
                />
                Solo ordenanzas que poseen anexos
              </label>
            </div>

            <button
              type="submit"
              className="inline-flex min-h-[42px] items-center gap-2 rounded-[5px] bg-[#10247a] px-7 py-2 text-sm font-bold uppercase tracking-wide text-white transition-colors hover:bg-[#49596c]"
            >
              <Search className="h-4 w-4 text-[#18b1e0]" />
              Buscar
            </button>
          </div>
        </form>

        {/* Chips de filtros activos + conteo */}
        <div className="mt-6 flex flex-wrap items-center justify-between gap-3">
          <div className="flex flex-wrap items-center gap-2">
            <span className="text-sm text-[#49596c]">
              {loading ? (
                'Buscando ordenanzas...'
              ) : (
                <>
                  Se encontraron{' '}
                  <strong className="text-[#10247a]">{resultado?.totalItems ?? 0}</strong>{' '}
                  {resultado?.totalItems === 1 ? 'ordenanza' : 'ordenanzas'}
                </>
              )}
            </span>

            {activeRama && (
              <FilterChip
                label={
                  filtros?.ramas.find((r) => r.numeroRomano === activeRama)?.nombre ??
                  `Rama ${activeRama}`
                }
                onRemove={() => {
                  setRamaInput('');
                  applyParams({ rama: '' }, true);
                }}
              />
            )}
            {activeQ && (
              <FilterChip
                label={`Palabra: "${activeQ}"`}
                onRemove={() => {
                  setQInput('');
                  applyParams({ q: '' }, true);
                }}
              />
            )}
            {activeNumero && (
              <FilterChip
                label={`N°: ${activeNumero}`}
                onRemove={() => {
                  setNumeroInput('');
                  applyParams({ numero: '' }, true);
                }}
              />
            )}
            {activeTipo && (
              <FilterChip
                label={`Tipo: ${activeTipo}`}
                onRemove={() => {
                  setTipoInput('');
                  applyParams({ tipo: '' }, true);
                }}
              />
            )}
            {activeAnio && (
              <FilterChip
                label={`Año: ${activeAnio}${activeIncluirRefundidas ? ' (+ refundidas)' : ''}`}
                onRemove={() => {
                  setAnioInput('');
                  applyParams({ anio: '' }, true);
                }}
              />
            )}
          </div>
        </div>

        {/* Error */}
        {error && (
          <div className="mt-6 rounded-[10px] border border-red-200 bg-red-50 p-5 text-sm text-red-800">
            {error}
          </div>
        )}

        {/* Resultados */}
        {loading ? (
          <div className="mt-6 grid gap-4 md:grid-cols-2">
            {Array.from({ length: 6 }).map((_, idx) => (
              <div
                key={idx}
                className="h-44 animate-pulse rounded-[10px] border border-[#e1e8ed] bg-white p-6"
              />
            ))}
          </div>
        ) : resultado && resultado.items.length === 0 ? (
          <div className="mt-6 rounded-[10px] border border-[#e1e8ed] bg-white p-12 text-center">
            <FileText className="mx-auto h-10 w-10 text-[#49596c]/50" />
            <h2 className="mt-3 text-lg font-bold text-[#10247a]">
              No se encontraron ordenanzas con esos criterios
            </h2>
            <p className="mt-1 text-sm text-[#49596c]">
              Probá ampliando la búsqueda o limpiando alguno de los filtros aplicados.
            </p>
            <button
              type="button"
              onClick={clearAll}
              className="mt-4 inline-flex items-center gap-2 rounded-[5px] bg-[#10247a] px-5 py-2 text-sm font-semibold text-white hover:bg-[#49596c]"
            >
              <RotateCcw className="h-4 w-4" />
              Ver todas las ordenanzas
            </button>
          </div>
        ) : (
          <>
            <div className="mt-6 grid gap-5 md:grid-cols-2">
              {(resultado?.items ?? []).map((ord) => {
                const detailUrl = activeQ
                  ? `/ordenanza/${ord.id}?highlight=${encodeURIComponent(activeQ)}`
                  : `/ordenanza/${ord.id}`;

                const extraYears = getExtraRefundedYears(ord.aniosAntecedentes, ord.anio);

                return (
                  <Link
                    key={ord.id}
                    to={detailUrl}
                    className="group sv-card-shadow flex flex-col justify-between rounded-[10px] border border-[#e1e8ed] bg-white p-6 transition-all hover:-translate-y-0.5 hover:border-[#18b1e0]"
                  >
                    <div>
                      <div className="flex flex-wrap items-center justify-between gap-2">
                        <span className="inline-flex max-w-full items-center truncate rounded bg-[#10247a] px-2.5 py-0.5 text-xs font-bold tracking-wide text-white">
                          {ord.ramaNombre}
                        </span>
                        <span className="rounded-full bg-[#18b1e0]/15 px-2.5 py-0.5 text-xs font-semibold text-[#0f1e65]">
                          {ord.tipoNorma}
                        </span>
                      </div>

                      <div className="mt-3 flex flex-wrap items-baseline gap-x-3 gap-y-1">
                        <h2 className="text-lg font-bold text-[#10247a] group-hover:text-[#18b1e0]">
                          {ord.codigoDigesto}
                        </h2>
                        {ord.numeroAnterior && (
                          <span className="text-xs font-semibold text-[#49596c]">
                            (Antes Ord. N° {ord.numeroAnterior})
                          </span>
                        )}
                        {ord.anio && (
                          <span className="inline-flex items-center gap-1 rounded bg-[#f2f5f7] px-2 py-0.5 text-xs font-bold text-[#10247a]">
                            <Calendar className="h-3 w-3 text-[#18b1e0]" />
                            Año {ord.anio}
                          </span>
                        )}
                      </div>

                      <p className="mt-2 line-clamp-2 text-sm font-medium text-[#0f1e65]">
                        {ord.titulo}
                      </p>

                      {ord.temaGeneral && ord.temaGeneral !== ord.titulo && (
                        <p className="mt-1 line-clamp-2 text-xs text-[#49596c]">
                          {ord.temaGeneral}
                        </p>
                      )}

                      {extraYears.length > 0 && (
                        <div className="mt-2.5 flex flex-wrap items-center gap-1.5 text-[11px] text-[#49596c]">
                          <span className="font-semibold text-[#10247a]">
                            Normas refundidas:
                          </span>
                          <span>{extraYears.join(', ')}</span>
                        </div>
                      )}

                      {ord.extractoCoincidencia && (
                        <div className="mt-3 rounded-[6px] border border-[#18b1e0]/30 bg-[#f2f5f7] px-3 py-2 text-xs text-[#0f1e65]">
                          <span className="font-bold text-[#10247a]">Coincidencia: </span>
                          {highlightMatch(ord.extractoCoincidencia, activeQ)}
                        </div>
                      )}
                    </div>

                    <div className="mt-4 flex flex-wrap items-center justify-between gap-2 border-t border-[#e1e8ed] pt-3 text-xs text-[#49596c]">
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="inline-flex items-center gap-1">
                          <FileText className="h-3.5 w-3.5 text-[#18b1e0]" />
                          {ord.cantidadDocumentos}{' '}
                          {ord.cantidadDocumentos === 1 ? 'documento' : 'documentos'}
                        </span>
                        {ord.cantidadAnexos > 0 && (
                          <span className="inline-flex items-center gap-1 rounded bg-[#f2f5f7] px-2 py-0.5 font-semibold text-[#10247a]">
                            <Paperclip className="h-3 w-3 text-[#18b1e0]" />
                            {ord.cantidadAnexos}{' '}
                            {ord.cantidadAnexos === 1 ? 'anexo' : 'anexos'}
                          </span>
                        )}
                        {ord.tienePdf && (
                          <span className="rounded bg-red-50 px-1.5 py-0.5 font-bold text-red-700">
                            PDF
                          </span>
                        )}
                        {ord.tieneWord && (
                          <span className="rounded bg-blue-50 px-1.5 py-0.5 font-bold text-[#10247a]">
                            WORD
                          </span>
                        )}
                      </div>

                      <span className="font-bold text-[#10247a] group-hover:text-[#18b1e0]">
                        Ver ficha →
                      </span>
                    </div>
                  </Link>
                );
              })}
            </div>

            {/* Paginación */}
            {resultado && resultado.totalPages > 1 && (
              <div className="mt-8 flex flex-wrap items-center justify-center gap-2">
                <button
                  type="button"
                  disabled={resultado.page <= 1}
                  onClick={() => applyParams({ page: String(resultado.page - 1) }, false)}
                  className="inline-flex h-10 items-center gap-1 rounded-[5px] border border-[#e1e8ed] bg-white px-3 text-sm font-semibold text-[#10247a] disabled:opacity-40"
                >
                  <ChevronLeft className="h-4 w-4" />
                  Anterior
                </button>

                {Array.from({ length: resultado.totalPages }, (_, i) => i + 1).map((p) => (
                  <button
                    key={p}
                    type="button"
                    onClick={() => applyParams({ page: String(p) }, false)}
                    className={`h-10 min-w-[40px] rounded-[5px] px-3 text-sm font-bold transition-colors ${
                      p === resultado.page
                        ? 'bg-[#10247a] text-white'
                        : 'border border-[#e1e8ed] bg-white text-[#0f1e65] hover:border-[#18b1e0]'
                    }`}
                  >
                    {p}
                  </button>
                ))}

                <button
                  type="button"
                  disabled={resultado.page >= resultado.totalPages}
                  onClick={() => applyParams({ page: String(resultado.page + 1) }, false)}
                  className="inline-flex h-10 items-center gap-1 rounded-[5px] border border-[#e1e8ed] bg-white px-3 text-sm font-semibold text-[#10247a] disabled:opacity-40"
                >
                  Siguiente
                  <ChevronRight className="h-4 w-4" />
                </button>
              </div>
            )}
          </>
        )}
      </div>
    </div>
  );
}

function getExtraRefundedYears(aniosAntecedentes: string | null, baseAnio: number | null): string[] {
  if (!aniosAntecedentes) return [];
  const baseStr = baseAnio ? String(baseAnio) : '';
  return aniosAntecedentes
    .split(',')
    .map((s) => s.trim())
    .filter((s) => s.length > 0 && s !== baseStr);
}

function FilterChip({ label, onRemove }: { label: string; onRemove: () => void }) {
  return (
    <span className="inline-flex items-center gap-1.5 rounded-full bg-[#10247a]/10 px-3 py-1 text-xs font-semibold text-[#10247a]">
      {label}
      <button
        type="button"
        onClick={onRemove}
        aria-label={`Quitar filtro ${label}`}
        className="rounded-full p-0.5 hover:bg-[#10247a]/20"
      >
        <X className="h-3 w-3" />
      </button>
    </span>
  );
}

function highlightMatch(text: string, query: string) {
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
      <mark key={idx} className="rounded bg-[#18b1e0]/30 px-0.5 font-semibold text-[#10247a]">
        {part}
      </mark>
    ) : (
      <span key={idx}>{part}</span>
    )
  );
}
