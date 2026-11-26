import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { ChevronRight, Clock, FileCheck2, FileText } from 'lucide-react';
import { digestoApi, resolvePublicFileUrl } from '../api';
import type { DocumentoInstitucionalDto } from '../types';

export function DocumentosPage() {
  const [docs, setDocs] = useState<DocumentoInstitucionalDto[]>([]);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    digestoApi
      .getDocumentosInstitucionales()
      .then(setDocs)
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
            <span className="text-[#10247a]">Documentos Institucionales</span>
          </nav>
          <h1 className="text-2xl font-bold text-[#10247a] sm:text-3xl">
            Documentos Institucionales
          </h1>
          <p className="mt-1 text-sm text-[#49596c]">
            Carta Orgánica Municipal, Reglamento Interno del HCD, Glosario Jurídico y Ordenanza de
            Consolidación.
          </p>
        </div>
      </div>

      <div className="sv-container py-10">
        {loading ? (
          <div className="grid gap-4 md:grid-cols-2">
            {Array.from({ length: 4 }).map((_, i) => (
              <div key={i} className="h-36 animate-pulse rounded-[10px] bg-white" />
            ))}
          </div>
        ) : (
          <div className="grid gap-5 md:grid-cols-2">
            {docs.map((doc) => (
              <div
                key={doc.id}
                className="sv-card-shadow overflow-hidden rounded-[10px] border border-[#e1e8ed] bg-white"
              >
                <div className="flex items-center justify-between bg-[#10247a] px-5 py-3 text-white">
                  <span className="text-xs font-bold uppercase tracking-wider">{doc.categoria}</span>
                  <FileCheck2 className="h-4 w-4 text-[#18b1e0]" />
                </div>
                <div className="p-6">
                  <h2 className="text-lg font-bold text-[#10247a]">{doc.titulo}</h2>
                  {doc.descripcion && (
                    <p className="mt-1.5 text-sm text-[#49596c]">{doc.descripcion}</p>
                  )}

                  <div className="mt-4">
                    {doc.pendiente || !doc.rutaArchivo ? (
                      <span className="inline-flex items-center gap-1.5 rounded-full bg-[#f2f5f7] px-3 py-1 text-xs font-semibold text-[#49596c]">
                        <Clock className="h-3.5 w-3.5 text-[#18b1e0]" />
                        Archivo pendiente de carga
                      </span>
                    ) : (
                      <a
                        href={resolvePublicFileUrl(doc.rutaArchivo) ?? '#'}
                        target="_blank"
                        rel="noreferrer"
                        className="inline-flex items-center gap-2 rounded-[5px] bg-[#10247a] px-4 py-2 text-xs font-bold uppercase text-white hover:bg-[#49596c]"
                      >
                        <FileText className="h-4 w-4 text-[#18b1e0]" />
                        Ver documento
                      </a>
                    )}
                  </div>
                </div>
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  );
}
