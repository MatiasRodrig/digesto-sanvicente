import { useEffect, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { ChevronRight, FileText, Newspaper, Search } from 'lucide-react';
import { digestoApi, resolvePublicFileUrl } from '../api';
import { PendingNotice } from '../components/PendingNotice';
import type { BoletinOficialDto } from '../types';

export function BoletinesPage() {
  const [anio, setAnio] = useState('');
  const [numero, setNumero] = useState('');
  const [boletines, setBoletines] = useState<BoletinOficialDto[]>([]);
  const [loading, setLoading] = useState(true);

  const loadBoletines = (a?: string, n?: string) => {
    setLoading(true);
    digestoApi
      .getBoletines(a, n)
      .then(setBoletines)
      .finally(() => setLoading(false));
  };

  useEffect(() => {
    loadBoletines();
  }, []);

  const handleSubmit = (e: FormEvent) => {
    e.preventDefault();
    loadBoletines(anio, numero);
  };

  return (
    <div>
      <div className="border-b border-[#e1e8ed] bg-[#f2f5f7] py-8">
        <div className="sv-container">
          <nav className="mb-2 flex items-center gap-1.5 text-xs font-semibold uppercase tracking-wide text-[#49596c]">
            <Link to="/" className="hover:text-[#18b1e0]">
              Inicio
            </Link>
            <ChevronRight className="h-3.5 w-3.5" />
            <span className="text-[#10247a]">Boletín Oficial Municipal</span>
          </nav>
          <h1 className="text-2xl font-bold text-[#10247a] sm:text-3xl">
            Boletín Oficial Municipal (B.O.M.)
          </h1>
          <p className="mt-1 text-sm text-[#49596c]">
            Archivo de publicaciones oficiales municipales de San Vicente por año y número.
          </p>
        </div>
      </div>

      <div className="sv-container py-8">
        <form
          onSubmit={handleSubmit}
          className="mb-8 flex flex-wrap items-end gap-4 rounded-[10px] border border-[#e1e8ed] bg-white p-5"
        >
          <div className="w-40">
            <label className="mb-1 block text-xs font-semibold uppercase text-[#49596c]">
              Año
            </label>
            <input
              type="number"
              value={anio}
              onChange={(e) => setAnio(e.target.value)}
              placeholder="Ej: 2026"
              className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm text-[#0f1e65] focus:border-[#10247a] focus:outline-none"
            />
          </div>
          <div className="min-w-[200px] flex-1">
            <label className="mb-1 block text-xs font-semibold uppercase text-[#49596c]">
              Número de Boletín
            </label>
            <input
              type="text"
              value={numero}
              onChange={(e) => setNumero(e.target.value)}
              placeholder="Ej: 125"
              className="h-10 w-full rounded-[6px] border border-[#e1e8ed] px-3 text-sm text-[#0f1e65] focus:border-[#10247a] focus:outline-none"
            />
          </div>
          <button
            type="submit"
            className="inline-flex h-10 items-center gap-2 rounded-[5px] bg-[#10247a] px-5 text-xs font-bold uppercase text-white hover:bg-[#49596c]"
          >
            <Search className="h-4 w-4 text-[#18b1e0]" />
            Buscar
          </button>
        </form>

        {loading ? (
          <div className="h-40 animate-pulse rounded-[10px] bg-white" />
        ) : boletines.length === 0 ? (
          <PendingNotice
            title="Boletines Oficiales Municipales"
            description="Aún no se cargaron ediciones del Boletín Oficial Municipal en la base de datos. Cuando se incorporen en la tabla boletines_oficiales, aparecerán listadas aquí automáticamente."
          />
        ) : (
          <div className="grid gap-4 sm:grid-cols-2 md:grid-cols-3 lg:grid-cols-4">
            {boletines.map((b) => {
              const fileUrl = resolvePublicFileUrl(b.rutaArchivo);
              return (
                <div
                  key={b.id}
                  className="sv-card-shadow flex flex-col justify-between rounded-[10px] border border-[#e1e8ed] bg-white p-5"
                >
                  <div>
                    <Newspaper className="h-7 w-7 text-[#18b1e0]" />
                    <h2 className="mt-2 text-lg font-bold text-[#10247a]">Boletín N° {b.numero}</h2>
                    <div className="text-xs font-semibold text-[#49596c]">
                      Año {b.anio} {b.fechaPublicacion ? `· ${b.fechaPublicacion}` : ''}
                    </div>
                    <p className="mt-2 text-sm text-[#0f1e65]">{b.titulo}</p>
                  </div>
                  {fileUrl && (
                    <a
                      href={fileUrl}
                      target="_blank"
                      rel="noreferrer"
                      className="mt-4 inline-flex items-center gap-1.5 self-start rounded-[5px] bg-[#10247a] px-3 py-1.5 text-xs font-bold uppercase text-white hover:bg-[#49596c]"
                    >
                      <FileText className="h-3.5 w-3.5 text-[#18b1e0]" />
                      Ver Boletín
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
