export interface RamaDto {
  id: number;
  numeroRomano: string;
  orden: number;
  nombre: string;
  carpetaOrigen: string;
  descripcion: string | null;
  cantidadOrdenanzas: number;
}

export interface ResumenDigestoDto {
  totalRamas: number;
  totalOrdenanzas: number;
  totalDocumentos: number;
  totalConAnexos: number;
  modoAlmacenamiento: string;
  ramas: RamaDto[];
}

export interface FiltrosDisponiblesDto {
  ramas: RamaDto[];
  tiposNorma: string[];
  anios: number[];
  aniosTodos: number[];
  formatos: string[];
}

export interface OrdenanzaResumenDto {
  id: number;
  ramaId: number;
  ramaRomano: string;
  ramaNombre: string;
  numero: number;
  codigoDigesto: string;
  numeroAnterior: string | null;
  anio: number | null;
  fechaSancion: string | null;
  aniosAntecedentes: string | null;
  normasAntecedentes: string | null;
  tipoNorma: string;
  titulo: string;
  temaGeneral: string | null;
  estado: string;
  cantidadAnexos: number;
  cantidadDocumentos: number;
  tienePdf: boolean;
  tieneWord: boolean;
  extractoCoincidencia: string | null;
}

export interface DocumentoDto {
  id: number;
  ordenanzaId: number;
  tipoDocumento: string;
  etiqueta: string;
  ordenVisual: number;
  nombreArchivo: string;
  rutaRelativa: string;
  extension: string;
  tamanoBytes: number;
  textoExtraido: string | null;
  esPrincipal: boolean;
}

export interface OrdenanzaDetalleDto {
  id: number;
  ramaId: number;
  ramaRomano: string;
  ramaNombre: string;
  numero: number;
  codigoDigesto: string;
  numeroAnterior: string | null;
  anio: number | null;
  tipoNorma: string;
  titulo: string;
  temaGeneral: string | null;
  estado: string;
  fechaSancion: string | null;
  observaciones: string | null;
  tipoBoletin: string | null;
  numeroBoletin: string | null;
  fechaPublicacion: string | null;
  paginaBoletin: string | null;
  tipoPromulgacion: string | null;
  decretoPromulgatorio: string | null;
  fechaPromulgacion: string | null;
  carpetaRelativa: string;
  textoCompleto: string | null;
  antecedentesTexto: string | null;
  aniosAntecedentes: string | null;
  normasAntecedentes: string | null;
  cantidadAnexos: number;
  documentos: DocumentoDto[];
}

export interface PagedResultDto<T> {
  items: T[];
  totalItems: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface AutoridadDto {
  id: number;
  cargo: string;
  nombreCompleto: string | null;
  area: string | null;
  fotoUrl: string | null;
  orden: number;
  activo: boolean;
  pendiente: boolean;
}

export interface PaginaInstitucionalDto {
  id: number;
  slug: string;
  titulo: string;
  resumen: string | null;
  contenidoHtml: string | null;
  pendiente: boolean;
  orden: number;
}

export interface DocumentoInstitucionalDto {
  id: number;
  categoria: string;
  titulo: string;
  descripcion: string | null;
  rutaArchivo: string | null;
  pendiente: boolean;
  orden: number;
}

export interface BoletinOficialDto {
  id: number;
  anio: number;
  numero: string;
  fechaPublicacion: string | null;
  titulo: string;
  rutaArchivo: string | null;
}

export interface ConsolidacionDto {
  id: number;
  numeroEdicion: string;
  anio: number;
  titulo: string;
  estado: string;
  descripcion: string | null;
  rutaProyecto: string | null;
}

export type UserRole = 'Admin' | 'Editor' | 'Consulta';

export interface UserInfoDto {
  id: number;
  username: string;
  nombreCompleto: string;
  email: string | null;
  rol: UserRole;
  activo: boolean;
  debeCambiarPassword: boolean;
  intentosFallidos: number;
  bloqueadoHasta: string | null;
  ultimoAcceso: string | null;
  createdAt: string;
}

export interface LoginResponse {
  token: string;
  expiresAt: string;
  user: UserInfoDto;
}

export interface ChangePasswordResponse {
  message: string;
  token: string;
  expiresAt: string;
  user: UserInfoDto;
}

export interface AdminDashboardDto {
  totalRamas: number;
  totalOrdenanzas: number;
  totalDocumentos: number;
  autoridadesPendientes: number;
  paginasPendientes: number;
  documentosInstitucionalesPendientes: number;
  totalBoletines: number;
  totalConsolidaciones: number;
  totalUsuariosActivos: number;
  modoAlmacenamiento: string;
}

export interface AuditoriaDto {
  id: number;
  usuarioId: number | null;
  username: string;
  accion: string;
  entidad: string;
  entidadId: string | null;
  detalle: string | null;
  createdAt: string;
}

export interface UpsertAutoridadRequest {
  cargo: string;
  nombreCompleto: string | null;
  area: string | null;
  fotoUrl: string | null;
  orden: number;
  activo: boolean;
}

export interface UpsertPaginaRequest {
  slug: string;
  titulo: string;
  resumen: string | null;
  contenidoHtml: string | null;
  pendiente: boolean;
  orden: number;
}

export interface UpsertDocumentoInstitucionalRequest {
  categoria: string;
  titulo: string;
  descripcion: string | null;
  rutaArchivo: string | null;
  pendiente: boolean;
  orden: number;
}

export interface UpsertBoletinRequest {
  anio: number;
  numero: string;
  fechaPublicacion: string | null;
  titulo: string;
  rutaArchivo: string | null;
}

export interface UpsertConsolidacionRequest {
  numeroEdicion: string;
  anio: number;
  titulo: string;
  estado: string;
  descripcion: string | null;
  rutaProyecto: string | null;
}

export interface UpsertRamaRequest {
  numeroRomano: string;
  orden: number;
  nombre: string;
  carpetaOrigen: string;
  descripcion: string | null;
}

export interface CreateOrdenanzaRequest {
  ramaId: number;
  numero: number | null;
  numeroAnterior: string | null;
  anio: number | null;
  tipoNorma: string | null;
  titulo: string;
  temaGeneral: string | null;
  estado: string | null;
  fechaSancion: string | null;
  observaciones: string | null;
  tipoBoletin: string | null;
  numeroBoletin: string | null;
  fechaPublicacion: string | null;
  paginaBoletin: string | null;
  tipoPromulgacion: string | null;
  decretoPromulgatorio: string | null;
  fechaPromulgacion: string | null;
  aniosAntecedentes: string | null;
  normasAntecedentes: string | null;
}

export interface UpdateOrdenanzaRequest {
  ramaId: number;
  numero: number;
  numeroAnterior: string | null;
  anio: number | null;
  tipoNorma: string;
  titulo: string;
  temaGeneral: string | null;
  estado: string;
  fechaSancion: string | null;
  observaciones: string | null;
  tipoBoletin: string | null;
  numeroBoletin: string | null;
  fechaPublicacion: string | null;
  paginaBoletin: string | null;
  tipoPromulgacion: string | null;
  decretoPromulgatorio: string | null;
  fechaPromulgacion: string | null;
  aniosAntecedentes: string | null;
  normasAntecedentes: string | null;
}

export interface CreateUserRequest {
  username: string;
  nombreCompleto: string;
  email: string | null;
  password: string;
  rol: UserRole;
  activo: boolean;
  debeCambiarPassword: boolean;
}

export interface UpdateUserRequest {
  nombreCompleto: string;
  email: string | null;
  rol: UserRole;
  activo: boolean;
}

