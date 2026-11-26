import { useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { ArrowRight, ChevronRight, FolderOpen, Search } from 'lucide-react';
import { digestoApi } from '../api';
import type { RamaDto } from '../types';

export function RamasPage() {
  const [ramas, setRamas] = useState<RamaDto[]>([]);
  const [filter, setFilter] = useState('');
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    digestoApi
      .getRamas()
      .then(setRamas)
      .finally(() => setLoading(false));
  }, []);

  const filtered = useMemo(() => {
    const q = filter.trim().toLowerCase();
    if (!q) return ramas;
    return ramas.filter(
      (r) =>
        r.numeroRomano.toLowerCase().includes(q) ||
        r.nombre.toLowerCase().includes(q) ||
        (r.descripcion ?? '').toLowerCase().includes(q)
    );
  }, [ramas, filter]);

  return (
    <div>
      {/* Page Header */}
      <div className="border-b border-[#e1e8ed] bg-[#f2f5f7] py-8">
        <div className="sv-container">
          <nav className="mb-2 flex items-center gap-1.5 text-xs font-semibold uppercase tracking-wide text-[#49596c]">
            <Link to="/" className="hover:text-[#18b1e0]">
              Inicio
            </Link>
            <ChevronRight className="h-3.5 w-3.5" />
            <span className="text-[#10247a]">Ramas Jurídicas</span>
          </nav>
          <h1 className="text-2xl font-bold text-[#10247a] sm:text-3xl">
            Directorio de Ramas Jurídicas
          </h1>
          <p className="mt-1 text-sm text-[#49596c]">
            Cada carpeta temática agrupa las ordenanzas municipales vigentes correspondientes a esa
            materia.
          </p>
        </div>
      </div>

      <div className="sv-container py-8">
        <div className="mb-6 flex flex-col items-stretch justify-between gap-3 sm:flex-row sm:items-center">
          <div className="relative max-w-md flex-1">
            <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#49596c]" />
            <input
              type="text"
              value={filter}
              onChange={(e) => setFilter(e.target.value)}
              placeholder="Filtrar rama por número romano o temática..."
              className="h-11 w-full rounded-[6px] border border-[#e1e8ed] bg-white pl-10 pr-4 text-sm text-[#0f1e65] focus:border-[#10247a] focus:outline-none"
            />
          </div>
          <div className="text-sm font-medium text-[#49596c]">
            Mostrando <strong className="text-[#10247a]">{filtered.length}</strong> de{' '}
            {ramas.length} ramas
          </div>
        </div>

        {loading ? (
          <div className="grid gap-4 md:grid-cols-2 lg:grid-cols-3">
            {Array.from({ length: 6 }).map((_, i) => (
              <div key={i} className="h-36 animate-pulse rounded-[10px] bg-white" />
            ))}
          </div>
        ) : (
          <div className="grid gap-5 md:grid-cols-2 lg:grid-cols-3">
            {filtered.map((rama) => (
              <div
                key={rama.id}
                className="sv-card-shadow flex flex-col justify-between rounded-[10px] border border-[#e1e8ed] bg-white p-6 transition-all hover:border-[#18b1e0]"
              >
                <div>
                  <div className="flex items-center justify-between gap-2">
                    <span className="inline-flex items-center gap-2 rounded-[6px] bg-[#10247a] px-3 py-1 text-sm font-bold text-white">
                      <FolderOpen className="h-4 w-4 text-[#18b1e0]" />
                      {rama.numeroRomano}
                    </span>
                    <span className="rounded-full bg-[#18b1e0]/15 px-3 py-0.5 text-xs font-bold text-[#0f1e65]">
                      {rama.cantidadOrdenanzas}{' '}
                      {rama.cantidadOrdenanzas === 1 ? 'ordenanza' : 'ordenanzas'}
                    </span>
                  </div>
                  <h2 className="mt-3 text-base font-bold text-[#10247a]">{rama.nombre}</h2>
                  <p className="mt-1.5 text-sm text-[#49596c]">
                    {rama.descripcion ?? `Normativa consolidada de ${rama.nombre}.`}
                  </p>
                </div>

                <div className="mt-5 border-t border-[#e1e8ed] pt-4">
                  <Link
                    to={`/buscador?rama=${encodeURIComponent(rama.numeroRomano)}`}
                    className="inline-flex items-center gap-1.5 text-sm font-bold text-[#10247a] transition-colors hover:text-[#18b1e0]"
                  >
                    Ver ordenanzas de esta rama
                    <ArrowRight className="h-4 w-4" />
                  </Link>
                </div>
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  );
}
