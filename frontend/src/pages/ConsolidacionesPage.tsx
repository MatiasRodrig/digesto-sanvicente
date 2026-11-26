import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { ChevronRight, FileText, Layers } from 'lucide-react';
import { digestoApi, resolvePublicFileUrl } from '../api';
import { PendingNotice } from '../components/PendingNotice';
import type { ConsolidacionDto } from '../types';

export function ConsolidacionesPage() {
  const [items, setItems] = useState<ConsolidacionDto[]>([]);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    digestoApi
      .getConsolidaciones()
      .then(setItems)
      .finally(() => setLoading(false));
  }, []);

  return (
    <div>
      <div className="border-b border-[#e1e8ed] bg-[#f2f5f7] py-8">
        <div className="sv-container">
          <nav className="mb-2 flex items-center gap-1.5 text-xs font-semibold uppercase tracking-wide text-[#49596c]">
            <Link to="/" className="hover:text-[#18b1e0]">
              Inicio
            </Link>
            <ChevronRight className="h-3.5 w-3.5" />
            <span className="text-[#10247a]">Consolidaciones</span>
          </nav>
          <h1 className="text-2xl font-bold text-[#10247a] sm:text-3xl">
            Consolidaciones Normativas
          </h1>
          <p className="mt-1 text-sm text-[#49596c]">
            Historial de ediciones de consolidación del Digesto Jurídico de San Vicente.
          </p>
        </div>
      </div>

      <div className="sv-container py-10">
        {loading ? (
          <div className="h-40 animate-pulse rounded-[10px] bg-white" />
        ) : items.length === 0 ? (
          <PendingNotice
            title="Ediciones de Consolidación"
            description="El registro histórico de consolidaciones anuales y sus anexos se cargará en una próxima etapa desde la base de datos MariaDB."
          />
        ) : (
          <div className="grid gap-5 md:grid-cols-2">
            {items.map((c) => {
              const fileUrl = resolvePublicFileUrl(c.rutaProyecto);
              return (
                <div
                  key={c.id}
                  className="sv-card-shadow flex flex-col justify-between rounded-[10px] border border-[#e1e8ed] bg-white p-6"
                >
                  <div>
                    <div className="flex items-center justify-between gap-2">
                      <span className="inline-flex items-center gap-1.5 text-xs font-bold uppercase text-[#18b1e0]">
                        <Layers className="h-4 w-4" />
                        {c.numeroEdicion} · {c.anio}
                      </span>
                      <span className="rounded-full bg-[#f2f5f7] px-2.5 py-0.5 text-xs font-semibold text-[#10247a]">
                        {c.estado}
                      </span>
                    </div>
                    <h2 className="mt-2 text-lg font-bold text-[#10247a]">{c.titulo}</h2>
                    {c.descripcion && <p className="mt-1 text-sm text-[#49596c]">{c.descripcion}</p>}
                  </div>
                  {fileUrl && (
                    <a
                      href={fileUrl}
                      target="_blank"
                      rel="noreferrer"
                      className="mt-4 inline-flex items-center gap-1.5 self-start rounded-[5px] bg-[#10247a] px-3 py-1.5 text-xs font-bold uppercase text-white hover:bg-[#49596c]"
                    >
                      <FileText className="h-3.5 w-3.5 text-[#18b1e0]" />
                      Ver Documento / Proyecto
                    </a>
                  )}
                </div>
              );
            })}
          </div>
        )}
      </div>
    </div>
  );
}
