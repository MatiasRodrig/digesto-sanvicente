import { useEffect, useState, type FormEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import {
  ArrowRight,
  BookOpen,
  ClipboardList,
  FileCheck2,
  FileText,
  FolderOpen,
  Layers,
  Newspaper,
  Scale,
  Search,
  UserCheck,
} from 'lucide-react';
import { digestoApi, resolvePublicFileUrl } from '../api';
import type { AutoridadDto, PaginaInstitucionalDto, ResumenDigestoDto } from '../types';

export function HomePage() {
  const navigate = useNavigate();
  const [quickQuery, setQuickQuery] = useState('');
  const [resumen, setResumen] = useState<ResumenDigestoDto | null>(null);
  const [autoridades, setAutoridades] = useState<AutoridadDto[]>([]);
  const [paginas, setPaginas] = useState<PaginaInstitucionalDto[]>([]);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    let active = true;
    Promise.all([
      digestoApi.getResumen(),
      digestoApi.getAutoridades(),
      digestoApi.getPaginas().catch(() => []),
    ])
      .then(([res, aut, pags]) => {
        if (!active) return;
        setResumen(res);
        setAutoridades(aut);
        setPaginas(pags);
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, []);

  const findPagina = (slug: string) => paginas.find((p) => p.slug === slug) ?? null;
  const prologo = findPagina('prologo');
  const renumeracion = findPagina('renumeracion');
  const resenia = findPagina('resenia');
  const metodologia = findPagina('metodologia-trabajo');
  const instructivo = findPagina('instructivo-informativo');

  const handleQuickSearch = (e: FormEvent) => {
    e.preventDefault();
    const trimmed = quickQuery.trim();
    navigate(trimmed ? `/buscador?q=${encodeURIComponent(trimmed)}` : '/buscador');
  };

  return (
    <div>
      {/* Hero Banner Principal */}
      <section className="relative overflow-hidden bg-gradient-to-br from-[#10247a] via-[#13304E] to-[#192a3d] py-14 text-white lg:py-20">
        <div
          aria-hidden="true"
          className="pointer-events-none absolute -right-24 -top-24 h-96 w-96 rounded-full bg-[#18b1e0]/15 blur-3xl"
        />
        <div
          aria-hidden="true"
          className="pointer-events-none absolute -bottom-24 left-10 h-72 w-72 rounded-full bg-[#18b1e0]/10 blur-3xl"
        />

        <div className="sv-container relative z-10 flex flex-col items-center text-center">
          <img
            src="/logo.png"
            alt="Digesto Jurídico San Vicente - Misiones"
            className="mb-6 h-24 w-auto object-contain drop-shadow-[0_2px_12px_rgba(24,177,224,0.25)] sm:h-28"
          />

          <span className="inline-block rounded-full border border-[#18b1e0]/40 bg-[#18b1e0]/15 px-4 py-1 text-xs font-semibold uppercase tracking-widest text-[#18b1e0]">
            Honorable Concejo Deliberante · Capital Nacional de la Madera
          </span>

          <h1 className="mt-4 text-3xl font-bold tracking-tight text-white sm:text-5xl">
            Digesto Jurídico Municipal
          </h1>
          <p className="mt-2 text-lg font-medium text-white/90 sm:text-xl">
            San Vicente — Misiones
          </p>
          <p className="mt-2 max-w-2xl text-sm text-white/75 sm:text-base">
            Consultá las ordenanzas municipales consolidadas, textos definitivos, tablas de
            antecedentes y anexos organizados por ramas jurídicas.
          </p>

          {/* Buscador rápido integrado en el Hero */}
          <form
            onSubmit={handleQuickSearch}
            className="mt-7 flex w-full max-w-2xl flex-col gap-2 rounded-[10px] bg-white p-2 shadow-xl sm:flex-row"
          >
            <div className="relative flex-1">
              <Search className="pointer-events-none absolute left-3.5 top-1/2 h-5 w-5 -translate-y-1/2 text-[#49596c]" />
              <input
                type="text"
                value={quickQuery}
                onChange={(e) => setQuickQuery(e.target.value)}
                placeholder="Buscar por palabra, tema, N° de ordenanza o N° anterior (ej. 95/11)..."
                aria-label="Buscar ordenanzas"
                className="h-12 w-full rounded-[6px] bg-transparent pl-11 pr-3 text-sm text-[#0f1e65] placeholder-[#49596c]/70 focus:outline-none sm:text-base"
              />
            </div>
            <button
              type="submit"
              className="inline-flex h-12 shrink-0 items-center justify-center gap-2 rounded-[6px] bg-[#18b1e0] px-6 text-sm font-bold uppercase tracking-wide text-white transition-colors hover:bg-[#1499c2]"
            >
              <Search className="h-4 w-4" />
              Buscar Ordenanzas
            </button>
          </form>

          {/* Botones de acción principales */}
          <div className="mt-6 flex flex-wrap items-center justify-center gap-3">
            <Link
              to="/buscador"
              className="inline-flex min-h-[42px] items-center gap-2 rounded-[5px] bg-[#18b1e0] px-6 py-2.5 text-sm font-bold uppercase tracking-wide text-white shadow transition-colors hover:bg-[#1499c2]"
            >
              Búsqueda Avanzada
              <ArrowRight className="h-4 w-4" />
            </Link>
            <Link
              to="/ramas"
              className="inline-flex min-h-[42px] items-center gap-2 rounded-[5px] border border-white/30 bg-white/10 px-6 py-2.5 text-sm font-semibold uppercase tracking-wide text-white transition-colors hover:bg-white/20"
            >
              <FolderOpen className="h-4 w-4 text-[#18b1e0]" />
              Explorar Todas las Ramas
            </Link>
          </div>

          {/* Contadores en vivo */}
          <div className="mt-10 grid w-full max-w-3xl grid-cols-3 gap-3 sm:gap-6">
            <div className="rounded-[10px] border border-white/15 bg-white/10 px-4 py-3 backdrop-blur-xs">
              <div className="text-2xl font-bold text-[#18b1e0] sm:text-3xl">
                {loading ? '—' : resumen?.totalRamas ?? 0}
              </div>
              <div className="text-xs font-medium uppercase tracking-wide text-white/80">
                Ramas Jurídicas
              </div>
            </div>
            <div className="rounded-[10px] border border-white/15 bg-white/10 px-4 py-3 backdrop-blur-xs">
              <div className="text-2xl font-bold text-[#18b1e0] sm:text-3xl">
                {loading ? '—' : resumen?.totalOrdenanzas ?? 0}
              </div>
              <div className="text-xs font-medium uppercase tracking-wide text-white/80">
                Ordenanzas
              </div>
            </div>
            <div className="rounded-[10px] border border-white/15 bg-white/10 px-4 py-3 backdrop-blur-xs">
              <div className="text-2xl font-bold text-[#18b1e0] sm:text-3xl">
                {loading ? '—' : resumen?.totalDocumentos ?? 0}
              </div>
              <div className="text-xs font-medium uppercase tracking-wide text-white/80">
                Documentos Digitalizados
              </div>
            </div>
          </div>
        </div>
      </section>

      {/* Grilla de Ramas Jurídicas (Carpetas raíz) */}
      <section className="py-14">
        <div className="sv-container">
          <div className="mb-8 flex flex-col justify-between gap-4 border-b border-[#e1e8ed] pb-4 sm:flex-row sm:items-end">
            <div>
              <span className="text-xs font-bold uppercase tracking-widest text-[#18b1e0]">
                Clasificación Temática
              </span>
              <h2 className="mt-1 text-2xl font-bold text-[#10247a] sm:text-3xl">
                Ramas del Digesto Jurídico
              </h2>
              <p className="mt-1 text-sm text-[#49596c]">
                Seleccioná una rama para consultar todas las ordenanzas ordenadas dentro de esa
                materia.
              </p>
            </div>
            <Link
              to="/ramas"
              className="inline-flex items-center gap-1.5 text-sm font-semibold text-[#10247a] transition-colors hover:text-[#18b1e0]"
            >
              Ver directorio completo
              <ArrowRight className="h-4 w-4" />
            </Link>
          </div>

          {loading ? (
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
              {Array.from({ length: 6 }).map((_, idx) => (
                <div
                  key={idx}
                  className="h-28 animate-pulse rounded-[10px] border border-[#e1e8ed] bg-white p-5"
                />
              ))}
            </div>
          ) : (
            <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
              {(resumen?.ramas ?? []).map((rama) => (
                <Link
                  key={rama.id}
                  to={`/buscador?rama=${encodeURIComponent(rama.numeroRomano)}`}
                  className="group sv-card-shadow flex items-start gap-4 rounded-[10px] border border-[#e1e8ed] bg-white p-5 transition-all hover:-translate-y-0.5 hover:border-[#18b1e0]"
                >
                  <div className="flex h-12 w-12 shrink-0 items-center justify-center rounded-[8px] bg-[#10247a] text-base font-bold text-white transition-colors group-hover:bg-[#18b1e0]">
                    {rama.numeroRomano}
                  </div>
                  <div className="min-w-0 flex-1">
                    <div className="flex items-center justify-between gap-2">
                      <span className="text-[11px] font-bold uppercase tracking-wider text-[#18b1e0]">
                        Carpeta {rama.numeroRomano}
                      </span>
                      <span className="rounded-full bg-[#f2f5f7] px-2.5 py-0.5 text-xs font-semibold text-[#10247a]">
                        {rama.cantidadOrdenanzas}{' '}
                        {rama.cantidadOrdenanzas === 1 ? 'ordenanza' : 'ordenanzas'}
                      </span>
                    </div>
                    <h3 className="mt-1 line-clamp-2 text-base font-semibold text-[#0f1e65] transition-colors group-hover:text-[#10247a]">
                      {rama.nombre}
                    </h3>
                  </div>
                </Link>
              ))}
            </div>
          )}
        </div>
      </section>

      {/* Autoridades del HCD (sección estructurada pendiente de carga) */}
      <section id="autoridades" className="bg-[#f2f5f7] py-14">
        <div className="sv-container">
          <div className="mb-8 text-center">
            <span className="text-xs font-bold uppercase tracking-widest text-[#18b1e0]">
              Conducción Institucional
            </span>
            <h2 className="mt-1 text-2xl font-bold text-[#10247a] sm:text-3xl">
              Autoridades del Honorable Concejo Deliberante
            </h2>
            <div className="mx-auto mt-3 h-1 w-16 rounded-full bg-[#18b1e0]" />
          </div>

          <div className="grid gap-5 sm:grid-cols-2 lg:grid-cols-4">
            {autoridades.map((aut) => {
              const fotoSrc = resolvePublicFileUrl(aut.fotoUrl);
              return (
                <div
                  key={aut.id}
                  className="sv-card-shadow flex flex-col items-center rounded-[10px] border border-[#e1e8ed] bg-white p-6 text-center"
                >
                  {fotoSrc ? (
                    <img
                      src={fotoSrc}
                      alt={aut.nombreCompleto ?? aut.cargo}
                      className="mb-4 h-20 w-20 rounded-full border-2 border-[#18b1e0]/40 object-cover"
                    />
                  ) : (
                    <div className="mb-4 flex h-16 w-16 items-center justify-center rounded-full bg-[#10247a]/10 text-[#10247a]">
                      <UserCheck className="h-7 w-7" />
                    </div>
                  )}
                  <div className="text-xs font-bold uppercase tracking-wider text-[#18b1e0]">
                    {aut.area ?? 'Honorable Concejo Deliberante'}
                  </div>
                  <h3 className="mt-1 text-lg font-bold text-[#10247a]">{aut.cargo}</h3>
                  {aut.pendiente || !aut.nombreCompleto ? (
                    <span className="mt-3 inline-block rounded-full border border-dashed border-[#e1e8ed] bg-[#FAFBFC] px-3 py-1 text-xs font-medium text-[#49596c]">
                      Pendiente de carga
                    </span>
                  ) : (
                    <p className="mt-2 text-base font-medium text-[#0f1e65]">{aut.nombreCompleto}</p>
                  )}
                </div>
              );
            })}
          </div>
        </div>
      </section>

      {/* Prólogo + Tarjetas Informativas (Renumeración, Reseña, Metodología de Trabajo) */}
      <section id="prologo" className="py-14">
        <div className="sv-container">
          <div className="sv-card-shadow rounded-[10px] border border-[#e1e8ed] border-l-4 border-l-[#18b1e0] bg-white p-7 sm:p-10">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div>
                <span className="text-xs font-bold uppercase tracking-widest text-[#18b1e0]">
                  Presentación
                </span>
                <h2 className="mt-1 text-2xl font-bold text-[#10247a] sm:text-3xl">
                  {prologo?.titulo ?? 'Prólogo'}
                </h2>
              </div>
              {(!prologo || prologo.pendiente) && (
                <span className="rounded-full bg-[#18b1e0]/15 px-3 py-1 text-xs font-semibold uppercase tracking-wider text-[#0f1e65]">
                  Contenido pendiente de carga
                </span>
              )}
            </div>

            {prologo?.contenidoHtml && !prologo.pendiente ? (
              <div
                className="sv-rich-content mt-4 max-w-none text-[#0f1e65]"
                dangerouslySetInnerHTML={{ __html: prologo.contenidoHtml }}
              />
            ) : (
              <div className="mt-4 space-y-2 text-[#49596c]">
                <p>
                  {prologo?.resumen ??
                    'Palabras introductorias de las autoridades del Honorable Concejo Deliberante de San Vicente sobre la consolidación normativa municipal.'}
                </p>
                <p className="text-sm italic">
                  El texto completo del prólogo institucional se incorporará directamente desde la
                  base de datos en una próxima actualización.
                </p>
              </div>
            )}
          </div>

          {/* 3 Tarjetas Informativas (equivalentes a Posadas) */}
          <div className="mt-10 grid gap-6 md:grid-cols-3">
            <Link
              to="/pagina/renumeracion"
              className="group sv-card-shadow flex flex-col justify-between rounded-[10px] border border-[#e1e8ed] bg-white p-6 transition-all hover:-translate-y-0.5 hover:border-[#18b1e0]"
            >
              <div>
                <div className="mb-4 flex h-12 w-12 items-center justify-center rounded-[8px] bg-[#10247a]/10 text-[#10247a] transition-colors group-hover:bg-[#10247a] group-hover:text-white">
                  <Scale className="h-6 w-6" />
                </div>
                <h3 className="text-xl font-bold text-[#10247a]">
                  {renumeracion?.titulo ?? 'Renumeración'}
                </h3>
                <p className="mt-2 text-sm text-[#49596c]">
                  {renumeracion?.resumen ??
                    'Criterios de ordenamiento por rama jurídica en números romanos y numeración arábiga correlativa con referencia al número anterior.'}
                </p>
              </div>
              <span className="mt-5 inline-flex items-center gap-1.5 text-sm font-semibold text-[#18b1e0]">
                Leer sección <ArrowRight className="h-4 w-4" />
              </span>
            </Link>

            <Link
              to="/pagina/resenia"
              className="group sv-card-shadow flex flex-col justify-between rounded-[10px] border border-[#e1e8ed] bg-white p-6 transition-all hover:-translate-y-0.5 hover:border-[#18b1e0]"
            >
              <div>
                <div className="mb-4 flex h-12 w-12 items-center justify-center rounded-[8px] bg-[#10247a]/10 text-[#10247a] transition-colors group-hover:bg-[#10247a] group-hover:text-white">
                  <BookOpen className="h-6 w-6" />
                </div>
                <h3 className="text-xl font-bold text-[#10247a]">
                  {resenia?.titulo ?? 'Reseña Histórica'}
                </h3>
                <p className="mt-2 text-sm text-[#49596c]">
                  {resenia?.resumen ??
                    'Antecedentes institucionales, origen y evolución de la recopilación normativa del Municipio de San Vicente, Misiones.'}
                </p>
              </div>
              <span className="mt-5 inline-flex items-center gap-1.5 text-sm font-semibold text-[#18b1e0]">
                Leer sección <ArrowRight className="h-4 w-4" />
              </span>
            </Link>

            <Link
              to="/pagina/metodologia-trabajo"
              className="group sv-card-shadow flex flex-col justify-between rounded-[10px] border border-[#e1e8ed] bg-white p-6 transition-all hover:-translate-y-0.5 hover:border-[#18b1e0]"
            >
              <div>
                <div className="mb-4 flex h-12 w-12 items-center justify-center rounded-[8px] bg-[#10247a]/10 text-[#10247a] transition-colors group-hover:bg-[#10247a] group-hover:text-white">
                  <ClipboardList className="h-6 w-6" />
                </div>
                <h3 className="text-xl font-bold text-[#10247a]">
                  {metodologia?.titulo ?? 'Metodología de Trabajo'}
                </h3>
                <p className="mt-2 text-sm text-[#49596c]">
                  {metodologia?.resumen ??
                    'Etapas de análisis normativo, documental, técnica legislativa y digitalización de textos definitivos y tablas de antecedentes.'}
                </p>
              </div>
              <span className="mt-5 inline-flex items-center gap-1.5 text-sm font-semibold text-[#18b1e0]">
                Leer sección <ArrowRight className="h-4 w-4" />
              </span>
            </Link>
          </div>
        </div>
      </section>

      {/* Accesos complementarios del Digesto */}
      <section className="bg-[#f2f5f7] py-12">
        <div className="sv-container">
          <h2 className="mb-6 text-center text-xl font-bold text-[#10247a] sm:text-2xl">
            Recursos y Archivo Legislativo
          </h2>
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <Link
              to="/pagina/instructivo-informativo"
              className="flex items-center gap-3 rounded-[10px] border border-[#e1e8ed] bg-white p-4 transition-colors hover:border-[#18b1e0]"
            >
              <FileText className="h-8 w-8 shrink-0 text-[#18b1e0]" />
              <div>
                <div className="text-sm font-bold text-[#10247a]">
                  {instructivo?.titulo ?? 'Instructivo Informativo'}
                </div>
                <div className="text-xs text-[#49596c]">Circuito de una ordenanza</div>
              </div>
            </Link>
            <Link
              to="/documentos"
              className="flex items-center gap-3 rounded-[10px] border border-[#e1e8ed] bg-white p-4 transition-colors hover:border-[#18b1e0]"
            >
              <FileCheck2 className="h-8 w-8 shrink-0 text-[#18b1e0]" />
              <div>
                <div className="text-sm font-bold text-[#10247a]">Documentos</div>
                <div className="text-xs text-[#49596c]">Carta Orgánica y Reglamentos</div>
              </div>
            </Link>
            <Link
              to="/boletines"
              className="flex items-center gap-3 rounded-[10px] border border-[#e1e8ed] bg-white p-4 transition-colors hover:border-[#18b1e0]"
            >
              <Newspaper className="h-8 w-8 shrink-0 text-[#18b1e0]" />
              <div>
                <div className="text-sm font-bold text-[#10247a]">Boletín Oficial (B.O.M.)</div>
                <div className="text-xs text-[#49596c]">Publicaciones oficiales</div>
              </div>
            </Link>
            <Link
              to="/consolidaciones"
              className="flex items-center gap-3 rounded-[10px] border border-[#e1e8ed] bg-white p-4 transition-colors hover:border-[#18b1e0]"
            >
              <Layers className="h-8 w-8 shrink-0 text-[#18b1e0]" />
              <div>
                <div className="text-sm font-bold text-[#10247a]">Consolidaciones</div>
                <div className="text-xs text-[#49596c]">Ediciones anuales del Digesto</div>
              </div>
            </Link>
          </div>
        </div>
      </section>
    </div>
  );
}
