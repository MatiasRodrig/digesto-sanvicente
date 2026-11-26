import type {
  AdminDashboardDto,
  AuditoriaDto,
  AutoridadDto,
  BoletinOficialDto,
  ChangePasswordResponse,
  ConsolidacionDto,
  CreateOrdenanzaRequest,
  CreateUserRequest,
  DocumentoInstitucionalDto,
  FiltrosDisponiblesDto,
  LoginResponse,
  OrdenanzaDetalleDto,
  OrdenanzaResumenDto,
  PagedResultDto,
  PaginaInstitucionalDto,
  RamaDto,
  ResumenDigestoDto,
  UpdateOrdenanzaRequest,
  UpdateUserRequest,
  UpsertAutoridadRequest,
  UpsertBoletinRequest,
  UpsertConsolidacionRequest,
  UpsertDocumentoInstitucionalRequest,
  UpsertPaginaRequest,
  UpsertRamaRequest,
  UserInfoDto,
} from './types';

const API_BASE = (import.meta.env.VITE_API_BASE_URL ?? '').replace(/\/$/, '');
const TOKEN_STORAGE_KEY = 'digesto_sv_auth_token';

export function getStoredToken(): string | null {
  try {
    return sessionStorage.getItem(TOKEN_STORAGE_KEY) ?? localStorage.getItem(TOKEN_STORAGE_KEY);
  } catch {
    return null;
  }
}

export function isPersistentSession(): boolean {
  try {
    return Boolean(localStorage.getItem(TOKEN_STORAGE_KEY));
  } catch {
    return false;
  }
}

export function setStoredToken(token: string | null, remember = false): void {
  try {
    if (token) {
      if (remember) {
        localStorage.setItem(TOKEN_STORAGE_KEY, token);
        sessionStorage.removeItem(TOKEN_STORAGE_KEY);
      } else {
        sessionStorage.setItem(TOKEN_STORAGE_KEY, token);
        localStorage.removeItem(TOKEN_STORAGE_KEY);
      }
    } else {
      sessionStorage.removeItem(TOKEN_STORAGE_KEY);
      localStorage.removeItem(TOKEN_STORAGE_KEY);
    }
  } catch {
    // Ignore storage errors in restricted contexts
  }
}

export function resolvePublicFileUrl(pathOrUrl: string | null | undefined): string | null {
  if (!pathOrUrl) return null;
  if (/^https?:\/\//i.test(pathOrUrl)) return pathOrUrl;
  if (pathOrUrl.startsWith('/')) return `${API_BASE}${pathOrUrl}`;
  return `${API_BASE}/${pathOrUrl}`;
}

export class ApiError extends Error {
  status: number;
  constructor(status: number, message: string) {
    super(message);
    this.status = status;
  }
}

async function requestJson<T>(path: string, init?: RequestInit, authenticated = false): Promise<T> {
  const headers = new Headers(init?.headers ?? {});
  if (authenticated) {
    const token = getStoredToken();
    if (token) {
      headers.set('Authorization', `Bearer ${token}`);
    }
  }
  if (init?.body && !(init.body instanceof FormData) && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }

  const res = await fetch(`${API_BASE}${path}`, {
    ...init,
    headers,
  });

  if (!res.ok) {
    let message = `Error ${res.status} en ${path}`;
    try {
      const data = (await res.json()) as { error?: string; message?: string };
      if (data?.error) message = data.error;
      else if (data?.message) message = data.message;
    } catch {
      // keep fallback message
    }
    throw new ApiError(res.status, message);
  }

  return res.json() as Promise<T>;
}

export interface SearchOrdenanzasParams {
  q?: string;
  rama?: string;
  numero?: string;
  numeroAnterior?: string;
  anio?: string;
  incluirRefundidas?: boolean;
  tipo?: string;
  conAnexos?: boolean;
  formato?: string;
  orden?: string;
  page?: number;
  pageSize?: number;
}

export const digestoApi = {
  getResumen: () => requestJson<ResumenDigestoDto>('/api/resumen'),
  getRamas: () => requestJson<RamaDto[]>('/api/ramas'),
  getFiltros: () => requestJson<FiltrosDisponiblesDto>('/api/filtros'),
  searchOrdenanzas: (params: SearchOrdenanzasParams) => {
    const sp = new URLSearchParams();
    if (params.q?.trim()) sp.set('q', params.q.trim());
    if (params.rama?.trim()) sp.set('rama', params.rama.trim());
    if (params.numero?.trim()) sp.set('numero', params.numero.trim());
    if (params.numeroAnterior?.trim()) sp.set('numeroAnterior', params.numeroAnterior.trim());
    if (params.anio?.trim()) sp.set('anio', params.anio.trim());
    if (params.incluirRefundidas) sp.set('incluirRefundidas', 'true');
    if (params.tipo?.trim()) sp.set('tipo', params.tipo.trim());
    if (params.conAnexos) sp.set('conAnexos', 'true');
    if (params.formato?.trim()) sp.set('formato', params.formato.trim());
    if (params.orden?.trim()) sp.set('orden', params.orden.trim());
    sp.set('page', String(params.page ?? 1));
    sp.set('pageSize', String(params.pageSize ?? 12));
    return requestJson<PagedResultDto<OrdenanzaResumenDto>>(`/api/ordenanzas?${sp.toString()}`);
  },
  getOrdenanza: (id: number) => requestJson<OrdenanzaDetalleDto>(`/api/ordenanzas/${id}`),
  getDocumentoArchivoUrl: (id: number, inline = false) =>
    `${API_BASE}/api/documentos/${id}/archivo${inline ? '?inline=true' : ''}`,

  getAutoridades: () => requestJson<AutoridadDto[]>('/api/institucional/autoridades'),
  getPaginas: () => requestJson<PaginaInstitucionalDto[]>('/api/institucional/paginas'),
  getPagina: (slug: string) => requestJson<PaginaInstitucionalDto>(`/api/institucional/paginas/${slug}`),
  getDocumentosInstitucionales: () => requestJson<DocumentoInstitucionalDto[]>('/api/institucional/documentos'),
  getBoletines: (anio?: string, numero?: string) => {
    const sp = new URLSearchParams();
    if (anio?.trim()) sp.set('anio', anio.trim());
    if (numero?.trim()) sp.set('numero', numero.trim());
    const qs = sp.toString();
    return requestJson<BoletinOficialDto[]>(`/api/institucional/boletines${qs ? `?${qs}` : ''}`);
  },
  getConsolidaciones: () => requestJson<ConsolidacionDto[]>('/api/institucional/consolidaciones'),
};

export const authApi = {
  login: (username: string, password: string) =>
    requestJson<LoginResponse>('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({ username, password }),
    }),
  logout: () => requestJson<{ message: string }>('/api/auth/logout', { method: 'POST' }, true),
  me: () => requestJson<UserInfoDto>('/api/auth/me', undefined, true),
  changePassword: (currentPassword: string, newPassword: string) =>
    requestJson<ChangePasswordResponse>(
      '/api/auth/change-password',
      {
        method: 'POST',
        body: JSON.stringify({ currentPassword, newPassword }),
      },
      true
    ),
};

export interface OrdenanzaArchivoDraft {
  file: File;
  tipoDocumento: string;
  etiqueta: string;
}

export const adminApi = {
  getDashboard: () => requestJson<AdminDashboardDto>('/api/admin/dashboard', undefined, true),
  getAuditoria: (limit = 100) => requestJson<AuditoriaDto[]>(`/api/admin/auditoria?limit=${limit}`, undefined, true),

  // Usuarios
  getUsuarios: () => requestJson<UserInfoDto[]>('/api/admin/usuarios', undefined, true),
  createUsuario: (payload: CreateUserRequest) =>
    requestJson<UserInfoDto>('/api/admin/usuarios', { method: 'POST', body: JSON.stringify(payload) }, true),
  updateUsuario: (id: number, payload: UpdateUserRequest) =>
    requestJson<UserInfoDto>(`/api/admin/usuarios/${id}`, { method: 'PUT', body: JSON.stringify(payload) }, true),
  resetPasswordUsuario: (id: number, newPassword: string, debeCambiarPassword = true) =>
    requestJson<{ message: string }>(
      `/api/admin/usuarios/${id}/reset-password`,
      { method: 'POST', body: JSON.stringify({ newPassword, debeCambiarPassword }) },
      true
    ),
  desbloquearUsuario: (id: number) =>
    requestJson<{ message: string }>(`/api/admin/usuarios/${id}/desbloquear`, { method: 'POST' }, true),
  revocarSesionesUsuario: (id: number) =>
    requestJson<{ message: string }>(`/api/admin/usuarios/${id}/revocar-sesiones`, { method: 'POST' }, true),
  deleteUsuario: (id: number) =>
    requestJson<{ deleted: boolean }>(`/api/admin/usuarios/${id}`, { method: 'DELETE' }, true),

  // Autoridades
  getAutoridades: () => requestJson<AutoridadDto[]>('/api/admin/autoridades', undefined, true),
  createAutoridad: (payload: UpsertAutoridadRequest) =>
    requestJson<AutoridadDto>('/api/admin/autoridades', { method: 'POST', body: JSON.stringify(payload) }, true),
  updateAutoridad: (id: number, payload: UpsertAutoridadRequest) =>
    requestJson<AutoridadDto>(`/api/admin/autoridades/${id}`, { method: 'PUT', body: JSON.stringify(payload) }, true),
  uploadAutoridadFoto: (id: number, file: File) => {
    const fd = new FormData();
    fd.append('foto', file);
    return requestJson<AutoridadDto>(`/api/admin/autoridades/${id}/foto`, { method: 'POST', body: fd }, true);
  },
  deleteAutoridad: (id: number) =>
    requestJson<{ deleted: boolean }>(`/api/admin/autoridades/${id}`, { method: 'DELETE' }, true),

  // Páginas Institucionales
  createPagina: (payload: UpsertPaginaRequest) =>
    requestJson<PaginaInstitucionalDto>('/api/admin/paginas', { method: 'POST', body: JSON.stringify(payload) }, true),
  updatePagina: (slug: string, payload: UpsertPaginaRequest) =>
    requestJson<PaginaInstitucionalDto>(`/api/admin/paginas/${slug}`, { method: 'PUT', body: JSON.stringify(payload) }, true),
  deletePagina: (slug: string) =>
    requestJson<{ deleted: boolean }>(`/api/admin/paginas/${slug}`, { method: 'DELETE' }, true),

  // Documentos Institucionales
  createDocumentoInstitucional: (payload: UpsertDocumentoInstitucionalRequest) =>
    requestJson<DocumentoInstitucionalDto>(
      '/api/admin/documentos-institucionales',
      { method: 'POST', body: JSON.stringify(payload) },
      true
    ),
  updateDocumentoInstitucional: (id: number, payload: UpsertDocumentoInstitucionalRequest) =>
    requestJson<DocumentoInstitucionalDto>(
      `/api/admin/documentos-institucionales/${id}`,
      { method: 'PUT', body: JSON.stringify(payload) },
      true
    ),
  uploadDocumentoInstitucionalArchivo: (id: number, file: File) => {
    const fd = new FormData();
    fd.append('archivo', file);
    return requestJson<DocumentoInstitucionalDto>(
      `/api/admin/documentos-institucionales/${id}/archivo`,
      { method: 'POST', body: fd },
      true
    );
  },
  deleteDocumentoInstitucional: (id: number) =>
    requestJson<{ deleted: boolean }>(`/api/admin/documentos-institucionales/${id}`, { method: 'DELETE' }, true),

  // Boletines
  createBoletin: (payload: UpsertBoletinRequest) =>
    requestJson<BoletinOficialDto>('/api/admin/boletines', { method: 'POST', body: JSON.stringify(payload) }, true),
  updateBoletin: (id: number, payload: UpsertBoletinRequest) =>
    requestJson<BoletinOficialDto>(`/api/admin/boletines/${id}`, { method: 'PUT', body: JSON.stringify(payload) }, true),
  uploadBoletinArchivo: (id: number, file: File) => {
    const fd = new FormData();
    fd.append('archivo', file);
    return requestJson<BoletinOficialDto>(`/api/admin/boletines/${id}/archivo`, { method: 'POST', body: fd }, true);
  },
  deleteBoletin: (id: number) =>
    requestJson<{ deleted: boolean }>(`/api/admin/boletines/${id}`, { method: 'DELETE' }, true),

  // Consolidaciones
  createConsolidacion: (payload: UpsertConsolidacionRequest) =>
    requestJson<ConsolidacionDto>('/api/admin/consolidaciones', { method: 'POST', body: JSON.stringify(payload) }, true),
  updateConsolidacion: (id: number, payload: UpsertConsolidacionRequest) =>
    requestJson<ConsolidacionDto>(
      `/api/admin/consolidaciones/${id}`,
      { method: 'PUT', body: JSON.stringify(payload) },
      true
    ),
  uploadConsolidacionArchivo: (id: number, file: File) => {
    const fd = new FormData();
    fd.append('archivo', file);
    return requestJson<ConsolidacionDto>(
      `/api/admin/consolidaciones/${id}/archivo`,
      { method: 'POST', body: fd },
      true
    );
  },
  deleteConsolidacion: (id: number) =>
    requestJson<{ deleted: boolean }>(`/api/admin/consolidaciones/${id}`, { method: 'DELETE' }, true),

  // Ramas
  createRama: (payload: UpsertRamaRequest) =>
    requestJson<RamaDto>('/api/admin/ramas', { method: 'POST', body: JSON.stringify(payload) }, true),
  updateRama: (id: number, payload: UpsertRamaRequest) =>
    requestJson<RamaDto>(`/api/admin/ramas/${id}`, { method: 'PUT', body: JSON.stringify(payload) }, true),

  // Ordenanzas
  getSiguienteNumero: (ramaId: number) =>
    requestJson<{ ramaId: number; ramaRomano: string; siguienteNumero: number; codigoSugerido: string }>(
      `/api/admin/ordenanzas/siguiente-numero/${ramaId}`,
      undefined,
      true
    ),
  createOrdenanza: (metadata: CreateOrdenanzaRequest, archivos: OrdenanzaArchivoDraft[]) => {
    const fd = new FormData();
    fd.append('metadata', JSON.stringify(metadata));
    fd.append(
      'archivosMeta',
      JSON.stringify(archivos.map((a) => ({ tipoDocumento: a.tipoDocumento, etiqueta: a.etiqueta })))
    );
    for (const item of archivos) {
      fd.append('archivos', item.file);
    }
    return requestJson<OrdenanzaDetalleDto>('/api/admin/ordenanzas', { method: 'POST', body: fd }, true);
  },
  updateOrdenanza: (id: number, payload: UpdateOrdenanzaRequest) =>
    requestJson<OrdenanzaDetalleDto>(`/api/admin/ordenanzas/${id}`, { method: 'PUT', body: JSON.stringify(payload) }, true),
  addOrdenanzaDocumento: (id: number, file: File, tipoDocumento: string, etiqueta: string) => {
    const fd = new FormData();
    fd.append('archivo', file);
    fd.append('tipoDocumento', tipoDocumento);
    fd.append('etiqueta', etiqueta);
    return requestJson<OrdenanzaDetalleDto>(`/api/admin/ordenanzas/${id}/documentos`, { method: 'POST', body: fd }, true);
  },
  deleteOrdenanzaDocumento: (id: number, docId: number) =>
    requestJson<OrdenanzaDetalleDto>(`/api/admin/ordenanzas/${id}/documentos/${docId}`, { method: 'DELETE' }, true),
  deleteOrdenanza: (id: number) =>
    requestJson<{ deleted: boolean }>(`/api/admin/ordenanzas/${id}`, { method: 'DELETE' }, true),
  reindex: () =>
    requestJson<{ status: string; storageMode: string; ramas: number; ordenanzas: number; documentos: number }>(
      '/api/admin/reindex',
      { method: 'POST' },
      true
    ),
};

export function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  const kb = bytes / 1024;
  if (kb < 1024) return `${kb.toFixed(0)} KB`;
  return `${(kb / 1024).toFixed(1)} MB`;
}
