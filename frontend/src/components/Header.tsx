import { useEffect, useState } from 'react';
import { Link, NavLink, useLocation, useNavigate } from 'react-router-dom';
import {
  ChevronDown,
  ExternalLink,
  LogIn,
  LogOut,
  Mail,
  MapPin,
  Menu,
  Phone,
  Search,
  ShieldCheck,
  X,
} from 'lucide-react';
import { digestoApi } from '../api';
import { useAuth } from '../context/AuthContext';
import type { PaginaInstitucionalDto } from '../types';

const DEFAULT_PAGES = [
  { slug: 'prologo', titulo: 'Prólogo' },
  { slug: 'renumeracion', titulo: 'Renumeración' },
  { slug: 'resenia', titulo: 'Reseña Histórica' },
  { slug: 'metodologia-trabajo', titulo: 'Metodología de Trabajo' },
  { slug: 'instructivo-informativo', titulo: 'Instructivo Informativo' },
];

export function Header() {
  const [mobileOpen, setMobileOpen] = useState(false);
  const [openMenu, setOpenMenu] = useState<'institucional' | 'documentos' | null>(null);
  const [paginas, setPaginas] = useState<Array<{ slug: string; titulo: string }>>(DEFAULT_PAGES);
  const location = useLocation();
  const navigate = useNavigate();
  const { user, isAuthenticated, logout } = useAuth();

  useEffect(() => {
    let active = true;
    digestoApi
      .getPaginas()
      .then((list: PaginaInstitucionalDto[]) => {
        if (!active || !list.length) return;
        setPaginas(list.map((p) => ({ slug: p.slug, titulo: p.titulo })));
      })
      .catch(() => {
        // Keep default fallback list
      });
    return () => {
      active = false;
    };
  }, [location.pathname]);

  const closeAll = () => {
    setMobileOpen(false);
    setOpenMenu(null);
  };

  const handleLogout = () => {
    logout();
    closeAll();
    if (location.pathname.startsWith('/admin')) {
      navigate('/');
    }
  };

  const navLinkClass = ({ isActive }: { isActive: boolean }) =>
    `px-3 py-2 text-[13px] font-bold uppercase tracking-wide transition-colors ${
      isActive ? 'text-[#18b1e0]' : 'text-[#0f1e65] hover:text-[#18b1e0]'
    }`;

  return (
    <header className="sticky top-0 z-40">
      {/* Barra superior institucional (estilo sanvicentemisiones.com) */}
      <div className="bg-[#10247a] text-[#FAFBFC]">
        <div className="sv-container flex min-h-[40px] flex-wrap items-center justify-between gap-2 py-1.5 text-xs">
          <div className="flex flex-wrap items-center gap-x-4 gap-y-1">
            <span className="font-semibold tracking-wide">
              HONORABLE CONCEJO DELIBERANTE — SAN VICENTE, MISIONES
            </span>
            <span className="hidden items-center gap-1 text-[#FAFBFC]/85 md:inline-flex">
              <MapPin className="h-3.5 w-3.5 text-[#18b1e0]" />
              Democracia 265 (N3364)
            </span>
            <span className="hidden items-center gap-1 text-[#FAFBFC]/85 lg:inline-flex">
              <Phone className="h-3.5 w-3.5 text-[#18b1e0]" />
              03755-460300
            </span>
            <span className="hidden items-center gap-1 text-[#FAFBFC]/85 xl:inline-flex">
              <Mail className="h-3.5 w-3.5 text-[#18b1e0]" />
              hcdsanvicente@gmail.com
            </span>
          </div>

          <div className="flex items-center gap-4">
            <a
              href="https://sanvicentemisiones.com/"
              target="_blank"
              rel="noreferrer"
              className="inline-flex items-center gap-1 text-xs font-medium text-[#18b1e0] transition-colors hover:text-white"
            >
              Portal Municipal
              <ExternalLink className="h-3 w-3" />
            </a>

            {isAuthenticated && user ? (
              <div className="flex items-center gap-2 border-l border-white/20 pl-3">
                <Link
                  to="/admin"
                  onClick={closeAll}
                  className="inline-flex items-center gap-1.5 rounded bg-[#18b1e0] px-2.5 py-0.5 text-[11px] font-bold uppercase tracking-wide text-white transition-colors hover:bg-[#1499c2]"
                >
                  <ShieldCheck className="h-3.5 w-3.5" />
                  Panel Admin ({user.rol})
                </Link>
                <button
                  type="button"
                  onClick={handleLogout}
                  title="Cerrar sesión"
                  className="inline-flex items-center gap-1 text-xs font-medium text-white/85 transition-colors hover:text-[#18b1e0]"
                >
                  <LogOut className="h-3.5 w-3.5" />
                  <span className="hidden sm:inline">Salir</span>
                </button>
              </div>
            ) : (
              <Link
                to="/login"
                onClick={closeAll}
                className="inline-flex items-center gap-1 border-l border-white/20 pl-3 text-xs font-medium text-white/90 transition-colors hover:text-[#18b1e0]"
              >
                <LogIn className="h-3.5 w-3.5 text-[#18b1e0]" />
                Acceso Administración
              </Link>
            )}
          </div>
        </div>
      </div>

      {/* Barra de navegación principal */}
      <nav className="sv-nav-shadow border-b border-[#e1e8ed] bg-[#FAFBFC]">
        <div className="sv-container flex h-[68px] items-center justify-between gap-4">
          <Link to="/" onClick={closeAll} className="flex items-center gap-3">
            <img
              src="/logo.png"
              alt="Logo Digesto Jurídico San Vicente"
              className="h-12 w-auto object-contain"
            />
            <div className="hidden leading-tight sm:block">
              <div className="text-sm font-bold tracking-wide text-[#10247a] uppercase">
                Digesto Jurídico
              </div>
              <div className="text-[11px] font-medium text-[#49596c]">
                HCD San Vicente · Misiones
              </div>
            </div>
          </Link>

          {/* Navegación Desktop */}
          <div className="hidden items-center gap-1 lg:flex">
            <NavLink to="/" end className={navLinkClass}>
              Inicio
            </NavLink>
            <NavLink to="/ramas" className={navLinkClass}>
              Ramas
            </NavLink>

            {/* Dropdown Institucional */}
            <div
              className="relative"
              onMouseEnter={() => setOpenMenu('institucional')}
              onMouseLeave={() => setOpenMenu(null)}
            >
              <button
                type="button"
                onClick={() =>
                  setOpenMenu((prev) => (prev === 'institucional' ? null : 'institucional'))
                }
                className={`inline-flex items-center gap-1 px-3 py-2 text-[13px] font-bold uppercase tracking-wide transition-colors ${
                  location.pathname.startsWith('/pagina')
                    ? 'text-[#18b1e0]'
                    : 'text-[#0f1e65] hover:text-[#18b1e0]'
                }`}
              >
                Institucional
                <ChevronDown className="h-3.5 w-3.5" />
              </button>
              {openMenu === 'institucional' && (
                <div className="sv-dropdown-shadow absolute left-0 top-full w-64 rounded-b-[5px] bg-[#10247a] py-2 text-[#FAFBFC]">
                  <Link
                    to="/#autoridades"
                    onClick={closeAll}
                    className="block px-4 py-2 text-xs font-semibold uppercase tracking-wide hover:bg-[#18b1e0]/20 hover:text-[#18b1e0]"
                  >
                    Autoridades
                  </Link>
                  {paginas.map((p) => (
                    <Link
                      key={p.slug}
                      to={`/pagina/${p.slug}`}
                      onClick={closeAll}
                      className="block px-4 py-2 text-xs font-semibold uppercase tracking-wide hover:bg-[#18b1e0]/20 hover:text-[#18b1e0]"
                    >
                      {p.titulo}
                    </Link>
                  ))}
                </div>
              )}
            </div>

            {/* Dropdown Documentos & Archivos */}
            <div
              className="relative"
              onMouseEnter={() => setOpenMenu('documentos')}
              onMouseLeave={() => setOpenMenu(null)}
            >
              <button
                type="button"
                onClick={() =>
                  setOpenMenu((prev) => (prev === 'documentos' ? null : 'documentos'))
                }
                className={`inline-flex items-center gap-1 px-3 py-2 text-[13px] font-bold uppercase tracking-wide transition-colors ${
                  ['/documentos', '/boletines', '/consolidaciones'].some((p) =>
                    location.pathname.startsWith(p)
                  )
                    ? 'text-[#18b1e0]'
                    : 'text-[#0f1e65] hover:text-[#18b1e0]'
                }`}
              >
                Archivo Legislativo
                <ChevronDown className="h-3.5 w-3.5" />
              </button>
              {openMenu === 'documentos' && (
                <div className="sv-dropdown-shadow absolute left-0 top-full w-64 rounded-b-[5px] bg-[#10247a] py-2 text-[#FAFBFC]">
                  <Link
                    to="/documentos"
                    onClick={closeAll}
                    className="block px-4 py-2 text-xs font-semibold uppercase tracking-wide hover:bg-[#18b1e0]/20 hover:text-[#18b1e0]"
                  >
                    Documentos Institucionales
                  </Link>
                  <Link
                    to="/boletines"
                    onClick={closeAll}
                    className="block px-4 py-2 text-xs font-semibold uppercase tracking-wide hover:bg-[#18b1e0]/20 hover:text-[#18b1e0]"
                  >
                    Boletín Oficial Municipal (B.O.M.)
                  </Link>
                  <Link
                    to="/consolidaciones"
                    onClick={closeAll}
                    className="block px-4 py-2 text-xs font-semibold uppercase tracking-wide hover:bg-[#18b1e0]/20 hover:text-[#18b1e0]"
                  >
                    Consolidaciones
                  </Link>
                </div>
              )}
            </div>

            <Link
              to="/buscador"
              onClick={closeAll}
              className="ml-3 inline-flex min-h-[40px] items-center gap-2 rounded-[5px] bg-[#10247a] px-5 py-2 text-[14px] font-semibold text-white transition-colors hover:bg-[#49596c]"
            >
              <Search className="h-4 w-4 text-[#18b1e0]" />
              Buscar Ordenanzas
            </Link>
          </div>

          {/* Botón menú móvil */}
          <div className="flex items-center gap-2 lg:hidden">
            <Link
              to="/buscador"
              onClick={closeAll}
              className="inline-flex items-center gap-1.5 rounded-[5px] bg-[#10247a] px-3 py-2 text-xs font-semibold text-white"
            >
              <Search className="h-3.5 w-3.5 text-[#18b1e0]" />
              Buscar
            </Link>
            <button
              type="button"
              aria-label="Abrir menú de navegación"
              onClick={() => setMobileOpen((prev) => !prev)}
              className="rounded-[5px] border border-[#e1e8ed] p-2 text-[#10247a]"
            >
              {mobileOpen ? <X className="h-5 w-5" /> : <Menu className="h-5 w-5" />}
            </button>
          </div>
        </div>

        {/* Drawer móvil */}
        {mobileOpen && (
          <div className="border-t border-[#e1e8ed] bg-[#10247a] px-4 py-4 text-white lg:hidden">
            <div className="flex flex-col gap-1 text-sm font-semibold uppercase">
              <Link to="/" onClick={closeAll} className="rounded px-3 py-2 hover:bg-white/10">
                Inicio
              </Link>
              <Link to="/ramas" onClick={closeAll} className="rounded px-3 py-2 hover:bg-white/10">
                Ramas Jurídicas
              </Link>
              <Link
                to="/buscador"
                onClick={closeAll}
                className="rounded px-3 py-2 text-[#18b1e0] hover:bg-white/10"
              >
                Buscador de Ordenanzas
              </Link>
              <div className="mt-2 border-t border-white/15 pt-2 text-[11px] text-white/60">
                Institucional
              </div>
              {paginas.map((p) => (
                <Link
                  key={p.slug}
                  to={`/pagina/${p.slug}`}
                  onClick={closeAll}
                  className="rounded px-3 py-1.5 text-xs hover:bg-white/10"
                >
                  {p.titulo}
                </Link>
              ))}
              <div className="mt-2 border-t border-white/15 pt-2 text-[11px] text-white/60">
                Archivo Legislativo
              </div>
              <Link
                to="/documentos"
                onClick={closeAll}
                className="rounded px-3 py-1.5 text-xs hover:bg-white/10"
              >
                Documentos Institucionales
              </Link>
              <Link
                to="/boletines"
                onClick={closeAll}
                className="rounded px-3 py-1.5 text-xs hover:bg-white/10"
              >
                Boletín Oficial Municipal
              </Link>
              <Link
                to="/consolidaciones"
                onClick={closeAll}
                className="rounded px-3 py-1.5 text-xs hover:bg-white/10"
              >
                Consolidaciones
              </Link>

              <div className="mt-2 border-t border-white/15 pt-2">
                {isAuthenticated && user ? (
                  <div className="flex flex-col gap-1">
                    <Link
                      to="/admin"
                      onClick={closeAll}
                      className="rounded bg-[#18b1e0] px-3 py-2 text-xs text-white"
                    >
                      Panel Admin ({user.username} · {user.rol})
                    </Link>
                    <button
                      type="button"
                      onClick={handleLogout}
                      className="rounded px-3 py-1.5 text-left text-xs text-white/80 hover:bg-white/10"
                    >
                      Cerrar sesión
                    </button>
                  </div>
                ) : (
                  <Link
                    to="/login"
                    onClick={closeAll}
                    className="block rounded px-3 py-2 text-xs text-[#18b1e0] hover:bg-white/10"
                  >
                    Acceso Administración
                  </Link>
                )}
              </div>
            </div>
          </div>
        )}
      </nav>
    </header>
  );
}
