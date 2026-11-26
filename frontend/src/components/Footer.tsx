import { Link } from 'react-router-dom';
import { ExternalLink, Mail, MapPin, Phone } from 'lucide-react';

export function Footer() {
  return (
    <footer className="mt-16 border-t border-[#e1e8ed]">
      {/* Banda superior de navegación rápida (estilo sanvicentemisiones.com) */}
      <div className="bg-[#f2f5f7] py-4">
        <div className="sv-container flex flex-wrap items-center justify-center gap-x-6 gap-y-2 text-xs font-bold uppercase tracking-wider text-[#0f1e65]">
          <Link to="/" className="transition-colors hover:text-[#18b1e0]">
            Inicio
          </Link>
          <Link to="/buscador" className="transition-colors hover:text-[#18b1e0]">
            Buscador
          </Link>
          <Link to="/ramas" className="transition-colors hover:text-[#18b1e0]">
            Ramas Jurídicas
          </Link>
          <Link to="/documentos" className="transition-colors hover:text-[#18b1e0]">
            Documentos
          </Link>
          <Link to="/boletines" className="transition-colors hover:text-[#18b1e0]">
            Boletín Oficial
          </Link>
          <Link to="/consolidaciones" className="transition-colors hover:text-[#18b1e0]">
            Consolidaciones
          </Link>
          <Link to="/pagina/metodologia-trabajo" className="transition-colors hover:text-[#18b1e0]">
            Metodología
          </Link>
          <Link to="/admin" className="transition-colors hover:text-[#18b1e0]">
            Administración
          </Link>
        </div>
      </div>

      {/* Cuerpo principal del footer en 3 columnas (estructura Posadas + paleta San Vicente) */}
      <div className="bg-[#10247a] py-12 text-[#FAFBFC]">
        <div className="sv-container grid gap-10 md:grid-cols-3">
          {/* Columna 1: Identidad e Información Institucional */}
          <div>
            <img
              src="/logo.png"
              alt="Digesto Jurídico San Vicente - Misiones"
              className="h-16 w-auto object-contain drop-shadow-[0_2px_10px_rgba(24,177,224,0.2)]"
            />
            <p className="mt-4 text-sm leading-relaxed text-[#FAFBFC]/85">
              Digesto Jurídico del Honorable Concejo Deliberante de la ciudad de San Vicente,
              Provincia de Misiones — Capital Nacional de la Madera.
            </p>
            <p className="mt-2 text-xs text-[#FAFBFC]/70">
              Acceso público, libre y ordenado a la normativa municipal consolidada por ramas
              temáticas.
            </p>
          </div>

          {/* Columna 2: Otros Organismos */}
          <div>
            <h4 className="mb-3 border-b border-[#18b1e0]/40 pb-2 text-sm font-bold uppercase tracking-wider text-white">
              Otros Organismos
            </h4>
            <ul className="space-y-2.5 text-sm text-[#FAFBFC]/85">
              <li>
                <a
                  href="https://sanvicentemisiones.com/"
                  target="_blank"
                  rel="noreferrer"
                  className="inline-flex items-center gap-1.5 transition-colors hover:text-[#18b1e0]"
                >
                  Municipalidad de San Vicente
                  <ExternalLink className="h-3.5 w-3.5" />
                </a>
              </li>
              <li>
                <a
                  href="https://digestomisiones.gob.ar/"
                  target="_blank"
                  rel="noreferrer"
                  className="inline-flex items-center gap-1.5 transition-colors hover:text-[#18b1e0]"
                >
                  Digesto Jurídico Provincial (Misiones)
                  <ExternalLink className="h-3.5 w-3.5" />
                </a>
              </li>
              <li>
                <a
                  href="https://www.argentina.gob.ar/normativa"
                  target="_blank"
                  rel="noreferrer"
                  className="inline-flex items-center gap-1.5 transition-colors hover:text-[#18b1e0]"
                >
                  Información Legislativa (InfoLEG)
                  <ExternalLink className="h-3.5 w-3.5" />
                </a>
              </li>
            </ul>
          </div>

          {/* Columna 3: Contacto */}
          <div>
            <h4 className="mb-3 border-b border-[#18b1e0]/40 pb-2 text-sm font-bold uppercase tracking-wider text-white">
              Contacto HCD San Vicente
            </h4>
            <ul className="space-y-2.5 text-sm text-[#FAFBFC]/85">
              <li className="flex items-start gap-2.5">
                <MapPin className="mt-0.5 h-4 w-4 shrink-0 text-[#18b1e0]" />
                <span>Democracia 265 (N3364), San Vicente, Misiones</span>
              </li>
              <li className="flex items-center gap-2.5">
                <Phone className="h-4 w-4 shrink-0 text-[#18b1e0]" />
                <span>Tel. Fijo HCD: 03755-460300 · Muni: 3755-460133</span>
              </li>
              <li className="flex items-center gap-2.5">
                <Mail className="h-4 w-4 shrink-0 text-[#18b1e0]" />
                <a
                  href="mailto:hcdsanvicente@gmail.com"
                  className="transition-colors hover:text-[#18b1e0]"
                >
                  hcdsanvicente@gmail.com
                </a>
              </li>
              <li className="pt-1 text-xs text-[#FAFBFC]/70">
                Horario de atención: Lunes a viernes, 06:30 - 12:30 hs
              </li>
            </ul>
          </div>
        </div>
      </div>

      {/* Pie inferior de derechos */}
      <div className="bg-[#0b1a59] py-3 text-center text-xs text-[#FAFBFC]/80">
        <div className="sv-container">
          © {new Date().getFullYear()} Honorable Concejo Deliberante de San Vicente, Misiones —
          Digesto Jurídico Municipal.
        </div>
      </div>
    </footer>
  );
}
