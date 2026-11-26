import { useEffect, useState } from 'react';
import { History, RefreshCw } from 'lucide-react';
import { adminApi } from '../../api';
import type { AuditoriaDto } from '../../types';

export function AdminAuditoriaPage() {
  const [logs, setLogs] = useState<AuditoriaDto[]>([]);
  const [loading, setLoading] = useState(true);

  const load = () => {
    setLoading(true);
    adminApi
      .getAuditoria(150)
      .then(setLogs)
      .finally(() => setLoading(false));
  };

  useEffect(() => {
    load();
  }, []);

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold text-[#10247a]">Historial de Cambios (Auditoría)</h1>
          <p className="mt-1 text-sm text-[#49596c]">
            Registro cronológico de altas, ediciones y eliminaciones en el Digesto Jurídico.
          </p>
        </div>
        <button
          type="button"
          onClick={load}
          className="inline-flex items-center gap-1.5 rounded-[6px] border border-[#e1e8ed] bg-white px-4 py-2 text-xs font-bold uppercase text-[#10247a] hover:border-[#18b1e0]"
        >
          <RefreshCw className="h-3.5 w-3.5 text-[#18b1e0]" />
          Actualizar
        </button>
      </div>

      <div className="sv-card-shadow overflow-hidden rounded-[10px] border border-[#e1e8ed] bg-white">
        {loading ? (
          <div className="p-8 text-center text-sm text-[#49596c]">Cargando registros...</div>
        ) : logs.length === 0 ? (
          <div className="p-10 text-center text-sm text-[#49596c]">
            <History className="mx-auto mb-2 h-8 w-8 text-[#18b1e0]" />
            Todavía no hay registros de auditoría.
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-[#e1e8ed] bg-[#f2f5f7] text-xs uppercase text-[#49596c]">
                <tr>
                  <th className="px-4 py-3">Fecha y Hora</th>
                  <th className="px-4 py-3">Usuario</th>
                  <th className="px-4 py-3">Acción</th>
                  <th className="px-4 py-3">Módulo</th>
                  <th className="px-4 py-3">Detalle</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[#e1e8ed]">
                {logs.map((row) => (
                  <tr key={row.id} className="hover:bg-[#FAFBFC]">
                    <td className="whitespace-nowrap px-4 py-3 text-xs text-[#49596c]">
                      {new Date(row.createdAt).toLocaleString('es-AR')}
                    </td>
                    <td className="px-4 py-3 font-semibold text-[#10247a]">{row.username}</td>
                    <td className="px-4 py-3">
                      <span className="rounded bg-[#10247a]/10 px-2 py-0.5 text-[11px] font-bold uppercase text-[#10247a]">
                        {row.accion}
                      </span>
                    </td>
                    <td className="px-4 py-3 text-xs font-medium text-[#49596c]">{row.entidad}</td>
                    <td className="px-4 py-3 text-[#0f1e65]">{row.detalle ?? '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
}
