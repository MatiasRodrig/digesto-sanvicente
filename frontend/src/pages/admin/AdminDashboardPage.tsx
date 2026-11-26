import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  ArrowRight,
  BookOpen,
  FileCheck2,
  FolderKanban,
  Layers,
  Newspaper,
  Scale,
  Users,
} from 'lucide-react';
import { adminApi } from '../../api';
import { useAuth } from '../../context/AuthContext';
import type { AdminDashboardDto, AuditoriaDto } from '../../types';

export function AdminDashboardPage() {
  const { user, hasRole } = useAuth();
  const [stats, setStats] = useState<AdminDashboardDto | null>(null);
  const [recentAudit, setRecentAudit] = useState<AuditoriaDto[]>([]);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    Promise.all([adminApi.getDashboard(), adminApi.getAuditoria(8)])
      .then(([dash, audit]) => {
        setStats(dash);
        setRecentAudit(audit);
      })
      .finally(() => setLoading(false));
  }, []);

  const canEdit = hasRole('Admin', 'Editor');

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-[#10247a]">Panel de Administración</h1>
          <p className="mt-1 text-sm text-[#49596c]">
            Bienvenido/a, <strong>{user?.nombreCompleto}</strong>. Rol activo:{' '}
            <span className="font-semibold text-[#10247a]">{user?.rol}</span>
            {stats ? ` · Almacenamiento: ${stats.modoAlmacenamiento}` : ''}
          </p>
        </div>

        {canEdit && (
          <Link
            to="/admin/ordenanzas"
            className="inline-flex items-center gap-2 rounded-[6px] bg-[#10247a] px-4 py-2.5 text-xs font-bold uppercase tracking-wide text-white hover:bg-[#18b1e0]"
          >
            <Scale className="h-4 w-4 text-[#18b1e0]" />
            Cargar Nueva Ordenanza
          </Link>
        )}
      </div>

      {/* Métricas */}
      {loading ? (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {Array.from({ length: 4 }).map((_, i) => (
            <div key={i} className="h-28 animate-pulse rounded-[10px] bg-white" />
          ))}
        </div>
      ) : (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <StatCard
            icon={<Scale className="h-5 w-5 text-[#18b1e0]" />}
            label="Ordenanzas"
            value={stats?.totalOrdenanzas ?? 0}
            sub={`${stats?.totalDocumentos ?? 0} documentos · ${stats?.totalRamas ?? 0} ramas`}
          />
          <StatCard
            icon={<BookOpen className="h-5 w-5 text-[#18b1e0]" />}
            label="Páginas Pendientes"
            value={stats?.paginasPendientes ?? 0}
            sub="Prólogo, Renumeración, Reseña, Metodología..."
          />
          <StatCard
            icon={<Users className="h-5 w-5 text-[#18b1e0]" />}
            label="Autoridades Pendientes"
            value={stats?.autoridadesPendientes ?? 0}
            sub="Cargos del HCD sin titular cargado"
          />
          <StatCard
            icon={<FileCheck2 className="h-5 w-5 text-[#18b1e0]" />}
            label="Archivo Legislativo"
            value={(stats?.totalBoletines ?? 0) + (stats?.totalConsolidaciones ?? 0)}
            sub={`${stats?.totalBoletines ?? 0} boletines · ${stats?.totalConsolidaciones ?? 0} consolidaciones · ${stats?.documentosInstitucionalesPendientes ?? 0} docs pendientes`}
          />
        </div>
      )}

      {/* Accesos directos */}
      {canEdit && (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          <QuickCard
            to="/admin/ordenanzas"
            icon={<Scale className="h-5 w-5" />}
            title="Subir y Editar Ordenanzas"
            desc="Cargar ordenanzas nuevas, adjuntar PDFs/Word y actualizar metadatos de publicación."
          />
          <QuickCard
            to="/admin/paginas"
            icon={<BookOpen className="h-5 w-5" />}
            title="Prólogo, Renumeración y Metodología"
            desc="Editar el Prólogo, Renumeración, Reseña Histórica, Metodología de Trabajo e Instructivo."
          />
          <QuickCard
            to="/admin/autoridades"
            icon={<Users className="h-5 w-5" />}
            title="Autoridades del Concejo"
            desc="Actualizar Presidencia, Vicepresidencias, Dirección de Digesto y sus fotografías."
          />
          <QuickCard
            to="/admin/documentos"
            icon={<FileCheck2 className="h-5 w-5" />}
            title="Documentos Institucionales"
            desc="Subir Carta Orgánica, Reglamento Interno, Glosario y Ordenanza de Consolidación."
          />
          <QuickCard
            to="/admin/boletines"
            icon={<Newspaper className="h-5 w-5" />}
            title="Boletín Oficial Municipal"
            desc="Publicar nuevas ediciones del B.O.M. con archivo PDF descargable."
          />
          <QuickCard
            to="/admin/consolidaciones"
            icon={<Layers className="h-5 w-5" />}
            title="Consolidaciones Normativas"
            desc="Registrar ediciones anuales de consolidación del Digesto Jurídico."
          />
          {hasRole('Admin') && (
            <QuickCard
              to="/admin/ramas"
              icon={<FolderKanban className="h-5 w-5" />}
              title="Ramas y Reindexación"
              desc="Administrar ramas romanas o sincronizar manualmente las carpetas del servidor."
            />
          )}
        </div>
      )}

      {/* Actividad reciente */}
      <div className="sv-card-shadow overflow-hidden rounded-[10px] border border-[#e1e8ed] bg-white">
        <div className="flex items-center justify-between border-b border-[#e1e8ed] px-5 py-3.5">
          <h2 className="text-sm font-bold uppercase tracking-wide text-[#10247a]">
            Actividad Administrativa Reciente
          </h2>
          <Link
            to="/admin/auditoria"
            className="inline-flex items-center gap-1 text-xs font-semibold text-[#18b1e0] hover:underline"
          >
            Ver historial completo
            <ArrowRight className="h-3.5 w-3.5" />
          </Link>
        </div>

        {recentAudit.length === 0 ? (
          <div className="p-6 text-center text-sm text-[#49596c]">
            Aún no hay movimientos registrados en la sesión actual.
          </div>
        ) : (
          <div className="divide-y divide-[#e1e8ed]">
            {recentAudit.map((item) => (
              <div
                key={item.id}
                className="flex flex-wrap items-center justify-between gap-2 px-5 py-3 text-sm"
              >
                <div>
                  <span className="mr-2 rounded bg-[#f2f5f7] px-2 py-0.5 text-[11px] font-bold uppercase text-[#10247a]">
                    {item.accion}
                  </span>
                  <span className="font-semibold text-[#0f1e65]">{item.username}</span>{' '}
                  <span className="text-[#49596c]">— {item.detalle ?? item.entidad}</span>
                </div>
                <span className="text-xs text-[#49596c]">
                  {new Date(item.createdAt).toLocaleString('es-AR')}
                </span>
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  );
}

function StatCard({
  icon,
  label,
  value,
  sub,
}: {
  icon: React.ReactNode;
  label: string;
  value: number;
  sub: string;
}) {
  return (
    <div className="sv-card-shadow rounded-[10px] border border-[#e1e8ed] bg-white p-5">
      <div className="flex items-center justify-between">
        <span className="text-xs font-bold uppercase tracking-wide text-[#49596c]">{label}</span>
        {icon}
      </div>
      <div className="mt-2 text-3xl font-bold text-[#10247a]">{value}</div>
      <div className="mt-1 text-xs text-[#49596c]">{sub}</div>
    </div>
  );
}

function QuickCard({
  to,
  icon,
  title,
  desc,
}: {
  to: string;
  icon: React.ReactNode;
  title: string;
  desc: string;
}) {
  return (
    <Link
      to={to}
      className="group sv-card-shadow flex flex-col justify-between rounded-[10px] border border-[#e1e8ed] bg-white p-5 transition-all hover:-translate-y-0.5 hover:border-[#18b1e0]"
    >
      <div>
        <div className="mb-3 flex h-10 w-10 items-center justify-center rounded-[8px] bg-[#10247a]/10 text-[#10247a] group-hover:bg-[#10247a] group-hover:text-white">
          {icon}
        </div>
        <h3 className="text-base font-bold text-[#10247a]">{title}</h3>
        <p className="mt-1 text-xs leading-relaxed text-[#49596c]">{desc}</p>
      </div>
      <span className="mt-4 inline-flex items-center gap-1 text-xs font-bold text-[#18b1e0]">
        Administrar <ArrowRight className="h-3.5 w-3.5" />
      </span>
    </Link>
  );
}
