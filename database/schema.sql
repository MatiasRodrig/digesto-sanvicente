-- Digesto Jurídico del Honorable Concejo Deliberante de San Vicente, Misiones
-- Esquema compatible con MariaDB 10.6+ / 11.x (y MySQL 8.0+)

CREATE DATABASE IF NOT EXISTS digesto_san_vicente
  CHARACTER SET utf8mb4
  COLLATE utf8mb4_unicode_ci;

USE digesto_san_vicente;

CREATE TABLE IF NOT EXISTS ramas (
    id INT AUTO_INCREMENT PRIMARY KEY,
    numero_romano VARCHAR(10) NOT NULL,
    orden INT NOT NULL,
    nombre VARCHAR(180) NOT NULL,
    carpeta_origen VARCHAR(255) NOT NULL,
    descripcion TEXT NULL,
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE KEY uk_ramas_romano (numero_romano),
    KEY idx_ramas_orden (orden)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS ordenanzas (
    id INT AUTO_INCREMENT PRIMARY KEY,
    rama_id INT NOT NULL,
    numero INT NOT NULL,
    codigo_digesto VARCHAR(80) NOT NULL,
    numero_anterior VARCHAR(120) NULL,
    anio INT NULL,
    tipo_norma VARCHAR(80) NOT NULL DEFAULT 'Ordenanza',
    titulo VARCHAR(500) NOT NULL,
    tema_general TEXT NULL,
    estado VARCHAR(40) NOT NULL DEFAULT 'Vigente',
    fecha_sancion VARCHAR(40) NULL,
    observaciones TEXT NULL,
    tipo_boletin VARCHAR(120) NULL,
    numero_boletin VARCHAR(60) NULL,
    fecha_publicacion VARCHAR(40) NULL,
    pagina_boletin VARCHAR(40) NULL,
    tipo_promulgacion VARCHAR(120) NULL,
    decreto_promulgatorio VARCHAR(120) NULL,
    fecha_promulgacion VARCHAR(40) NULL,
    carpeta_relativa VARCHAR(500) NOT NULL,
    texto_completo LONGTEXT NULL,
    antecedentes_texto LONGTEXT NULL,
    anios_antecedentes VARCHAR(255) NULL,
    normas_antecedentes TEXT NULL,
    cantidad_anexos INT NOT NULL DEFAULT 0,
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    UNIQUE KEY uk_ordenanzas_rama_numero (rama_id, numero),
    KEY idx_ordenanzas_anio (anio),
    KEY idx_ordenanzas_tipo (tipo_norma),
    KEY idx_ordenanzas_numero_anterior (numero_anterior),
    KEY idx_ordenanzas_codigo (codigo_digesto),
    FULLTEXT KEY ft_ordenanzas_busqueda (
        codigo_digesto,
        numero_anterior,
        titulo,
        tema_general,
        observaciones,
        normas_antecedentes,
        texto_completo,
        antecedentes_texto
    ),
    CONSTRAINT fk_ordenanzas_rama
        FOREIGN KEY (rama_id) REFERENCES ramas(id)
        ON DELETE RESTRICT ON UPDATE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS ordenanza_documentos (
    id INT AUTO_INCREMENT PRIMARY KEY,
    ordenanza_id INT NOT NULL,
    tipo_documento VARCHAR(40) NOT NULL,
    etiqueta VARCHAR(180) NOT NULL,
    orden_visual INT NOT NULL DEFAULT 0,
    nombre_archivo VARCHAR(255) NOT NULL,
    ruta_relativa VARCHAR(600) NOT NULL,
    extension VARCHAR(20) NOT NULL,
    tamano_bytes BIGINT NOT NULL DEFAULT 0,
    texto_extraido MEDIUMTEXT NULL,
    es_principal TINYINT(1) NOT NULL DEFAULT 0,
    KEY idx_docs_ordenanza (ordenanza_id, orden_visual),
    CONSTRAINT fk_docs_ordenanza
        FOREIGN KEY (ordenanza_id) REFERENCES ordenanzas(id)
        ON DELETE CASCADE ON UPDATE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS autoridades (
    id INT AUTO_INCREMENT PRIMARY KEY,
    cargo VARCHAR(150) NOT NULL,
    nombre_completo VARCHAR(180) NULL,
    area VARCHAR(150) NULL,
    foto_url VARCHAR(500) NULL,
    orden INT NOT NULL DEFAULT 0,
    activo TINYINT(1) NOT NULL DEFAULT 1,
    UNIQUE KEY uk_autoridades_cargo (cargo)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS paginas_institucionales (
    id INT AUTO_INCREMENT PRIMARY KEY,
    slug VARCHAR(100) NOT NULL,
    titulo VARCHAR(200) NOT NULL,
    resumen TEXT NULL,
    contenido_html MEDIUMTEXT NULL,
    pendiente TINYINT(1) NOT NULL DEFAULT 1,
    orden INT NOT NULL DEFAULT 0,
    updated_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    UNIQUE KEY uk_paginas_slug (slug)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS documentos_institucionales (
    id INT AUTO_INCREMENT PRIMARY KEY,
    categoria VARCHAR(120) NOT NULL,
    titulo VARCHAR(200) NOT NULL,
    descripcion TEXT NULL,
    ruta_archivo VARCHAR(500) NULL,
    pendiente TINYINT(1) NOT NULL DEFAULT 1,
    orden INT NOT NULL DEFAULT 0,
    UNIQUE KEY uk_doc_inst_titulo (titulo)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS boletines_oficiales (
    id INT AUTO_INCREMENT PRIMARY KEY,
    anio INT NOT NULL,
    numero VARCHAR(60) NOT NULL,
    fecha_publicacion VARCHAR(40) NULL,
    titulo VARCHAR(255) NOT NULL,
    ruta_archivo VARCHAR(500) NULL,
    KEY idx_boletines_anio_num (anio, numero)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS consolidaciones (
    id INT AUTO_INCREMENT PRIMARY KEY,
    numero_edicion VARCHAR(80) NOT NULL,
    anio INT NOT NULL,
    titulo VARCHAR(200) NOT NULL,
    estado VARCHAR(80) NOT NULL DEFAULT 'Pendiente de carga',
    descripcion TEXT NULL,
    ruta_proyecto VARCHAR(500) NULL,
    UNIQUE KEY uk_consolidaciones_edicion (numero_edicion, anio)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS usuarios (
    id INT AUTO_INCREMENT PRIMARY KEY,
    username VARCHAR(60) NOT NULL,
    nombre_completo VARCHAR(180) NOT NULL,
    email VARCHAR(180) NULL,
    password_hash VARCHAR(255) NOT NULL,
    rol VARCHAR(30) NOT NULL DEFAULT 'Editor',
    activo TINYINT(1) NOT NULL DEFAULT 1,
    debe_cambiar_password TINYINT(1) NOT NULL DEFAULT 0,
    intentos_fallidos INT NOT NULL DEFAULT 0,
    bloqueado_hasta TIMESTAMP NULL,
    token_version INT NOT NULL DEFAULT 1,
    ultimo_acceso TIMESTAMP NULL,
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    UNIQUE KEY uk_usuarios_username (username),
    KEY idx_usuarios_rol (rol)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS auditoria_admin (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    usuario_id INT NULL,
    username VARCHAR(60) NOT NULL,
    accion VARCHAR(60) NOT NULL,
    entidad VARCHAR(60) NOT NULL,
    entidad_id VARCHAR(80) NULL,
    detalle TEXT NULL,
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    KEY idx_auditoria_fecha (created_at),
    KEY idx_auditoria_entidad (entidad, entidad_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- Datos iniciales pendientes de carga institucional (editables en MariaDB sin modificar el código)

INSERT IGNORE INTO autoridades (cargo, nombre_completo, area, foto_url, orden, activo) VALUES
('Presidencia HCD', NULL, 'Honorable Concejo Deliberante', NULL, 1, 1),
('Vicepresidencia 1° HCD', NULL, 'Honorable Concejo Deliberante', NULL, 2, 1),
('Vicepresidencia 2° HCD', NULL, 'Honorable Concejo Deliberante', NULL, 3, 1),
('Dirección de Digesto Jurídico', NULL, 'Digesto Jurídico Municipal', NULL, 4, 1);

INSERT IGNORE INTO paginas_institucionales (slug, titulo, resumen, contenido_html, pendiente, orden) VALUES
('prologo', 'Prólogo', 'Palabras introductorias de las autoridades del Honorable Concejo Deliberante de San Vicente sobre la consolidación normativa municipal.', NULL, 1, 1),
('renumeracion', 'Renumeración', 'Criterios de ordenamiento y renumeración en ramas romanas y numeración arábiga histórica de las ordenanzas municipales.', NULL, 1, 2),
('resenia', 'Reseña Histórica', 'Historia del proceso de recopilación, ordenamiento y consolidación del Digesto Jurídico de San Vicente, Misiones.', NULL, 1, 3),
('metodologia-trabajo', 'Metodología de Trabajo', 'Etapas técnicas de análisis normativo, análisis documental y carga digital aplicadas en la elaboración del Digesto.', NULL, 1, 4),
('instructivo-informativo', 'Instructivo Informativo', 'Guía ciudadana sobre el circuito legislativo municipal: presentación, tratamiento en comisiones, sanción y promulgación.', NULL, 1, 5);

INSERT IGNORE INTO documentos_institucionales (categoria, titulo, descripcion, ruta_archivo, pendiente, orden) VALUES
('Carta Orgánica', 'Carta Orgánica Municipal de San Vicente', 'Texto vigente de la Carta Orgánica del Municipio de San Vicente, Misiones.', NULL, 1, 1),
('Reglamento Interno HCD', 'Reglamento Interno del Honorable Concejo Deliberante', 'Normativa de funcionamiento interno del cuerpo legislativo municipal.', NULL, 1, 2),
('Glosario Jurídico', 'Glosario Jurídico del Digesto', 'Definiciones de términos legislativos y técnicos utilizados en el Digesto Jurídico Municipal.', NULL, 1, 3),
('Ordenanza de Consolidación', 'Ordenanza de Consolidación del Digesto Jurídico', 'Norma marco que aprueba y ordena la consolidación normativa municipal.', NULL, 1, 4);
