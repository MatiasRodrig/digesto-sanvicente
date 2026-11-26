import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { ChevronRight } from 'lucide-react';
import { digestoApi } from '../api';
import { PendingNotice } from '../components/PendingNotice';
import type { PaginaInstitucionalDto } from '../types';

export function PaginaInstitucionalPage() {
  const { slug } = useParams();
  const [pagina, setPagina] = useState<PaginaInstitucionalDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!slug) return;
    let active = true;
    setLoading(true);
    setError(null);

    digestoApi
      .getPagina(slug)
      .then((res) => {
        if (active) setPagina(res);
      })
      .catch(() => {
        if (active) setError('No se encontró la sección institucional solicitada.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
    };
  }, [slug]);

  return (
    <div>
      <div className="border-b border-[#e1e8ed] bg-[#f2f5f7] py-8">
        <div className="sv-container">
          <nav className="mb-2 flex items-center gap-1.5 text-xs font-semibold uppercase tracking-wide text-[#49596c]">
            <Link to="/" className="hover:text-[#18b1e0]">
              Inicio
            </Link>
            <ChevronRight className="h-3.5 w-3.5" />
            <span className="text-[#10247a]">{pagina?.titulo ?? 'Institucional'}</span>
          </nav>
          <h1 className="text-2xl font-bold text-[#10247a] sm:text-3xl">
            {loading ? 'Cargando...' : pagina?.titulo ?? 'Sección Institucional'}
          </h1>
          {pagina?.resumen && <p className="mt-1 max-w-3xl text-sm text-[#49596c]">{pagina.resumen}</p>}
        </div>
      </div>

      <div className="sv-container py-10">
        {loading ? (
          <div className="h-48 animate-pulse rounded-[10px] bg-white" />
        ) : error || !pagina ? (
          <div className="rounded-[10px] border border-[#e1e8ed] bg-white p-8 text-center">
            <p className="text-sm text-[#49596c]">{error}</p>
            <Link
              to="/"
              className="mt-4 inline-block rounded-[5px] bg-[#10247a] px-5 py-2 text-sm font-semibold text-white"
            >
              Volver al inicio
            </Link>
          </div>
        ) : pagina.pendiente || !pagina.contenidoHtml ? (
          <PendingNotice
            title={pagina.titulo}
            description={
              pagina.resumen ??
              'El contenido oficial de esta sección se encuentra pendiente de carga desde la base de datos MariaDB.'
            }
          />
        ) : (
          <article className="sv-card-shadow rounded-[10px] border border-[#e1e8ed] bg-white p-8">
            <div
              className="sv-rich-content max-w-none text-[#0f1e65]"
              dangerouslySetInnerHTML={{ __html: pagina.contenidoHtml }}
            />
          </article>
        )}
      </div>
    </div>
  );
}
