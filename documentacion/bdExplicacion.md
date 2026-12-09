# Documentación de Base de Datos — Aplicación de Combustible

**Versión del modelo:** 13 · **Actualizado:** 24 de noviembre de 2026
**Motor:** SQL Server 2022 · **ORM:** Entity Framework Core 10.0.12 (proveedor SQL Server) · **Modelado:** dbdiagram (DBML)
**Fuente de verdad:** las configuraciones de EF Core (`APIGasoline.Infrastructure/Persistence/Configurations`), sus migraciones (última: `20261123210000_CarroFechaEdicion`) y `APIGasoline/BD/README.md`. El diagrama completo está en la sección 21.

---

## 1. Propósito

Esta base de datos almacena la información operativa de una aplicación para controlar el uso de vehículos y el consumo de combustible de un grupo corporativo.

El núcleo de la aplicación son dos cosas:

1. **Los viajes**, registrados con una ruta GPS tipo Strava (con pausas).
2. **Las cargas de combustible**, con litros, monto y comprobante.

Alrededor de ese núcleo están las empresas, los centros de costo, los empleados, los vehículos, las solicitudes de reserva y las notificaciones.

La **auditoría y trazabilidad** (y los reportes de la flota) es un módulo secundario: permite revisar después si la información registrada es coherente, quién hizo cada cambio y qué evidencias lo respaldan.

La solución es **multi-tenant**: cada empresa funciona como un tenant independiente y toda la información de negocio se relaciona con `empresa_id`. El aislamiento entre empresas lo garantiza también la propia base de datos con **Row-Level Security** (sección 4.3).

---

## 2. Arquitectura general

```text
App móvil (Kotlin Multiplatform, offline-first)  ─┐
                                                   ├──>  API APIGasoline (.NET 10)  ──>  SQL Server 2022 (esta BD)
Web / Postman (administración y reportes)         ─┘            │
                                                                ├──>  MinIO (fotos y documentos)
                                                                └──>  Firebase Cloud Messaging (push)
```

- **Autenticación y autorización:** se resuelven en esta misma base de datos. El login se valida contra `usuario` (`email` + `password_hash`); los permisos salen de `usuario_rol` → `rol` → `rol_privilegio` → `privilegio`.
- **Archivos:** las fotos y documentos se guardan en MinIO. La base de datos guarda únicamente la **llave** del archivo, nunca la URL.
- **Notificaciones push:** se envían a Firebase mediante el patrón **Outbox** (`outbox_mensaje`).
- **Modo offline:** la app captura viajes, pausas, puntos GPS y cargas sin conexión y los sincroniza después.
- **Acceso a datos:** la API nunca usa la BD directo desde los controladores: todo pasa por `IUnitOfWork` y sus repositorios (EF Core).
- **Sesiones:** cada inicio de sesión queda en `sesion_usuario` (refresh token rotativo; solo se guarda su hash).
- **Logins de SQL Server (producción):** la API opera con `apigasoline_app` (solo lee y escribe datos; no puede editar ni borrar la bitácora) y aplica las migraciones con `apigasoline_migrador` (`db_owner` solo de su base). Ninguno es `sysadmin`. Los crea `BD/produccion/crear-logins.sql`.

---

## 3. Convenciones

### 3.1. Identificadores

- Todas las llaves primarias y foráneas son **UUID versión 7** guardados como `binary(16)`.
- El UUID lo genera la aplicación antes de insertar. Así se conoce el id desde el inicio (por ejemplo, para guardar un viaje offline o armar la llave de una foto en MinIO) y los índices no se fragmentan, porque UUID v7 está ordenado por tiempo. Los viajes y cargas creados sin red en el celular usan UUID v4 (`Uuid.random()` de Kotlin).
- Se guarda en orden RFC 4122 (el mismo orden del texto del UUID) con `GuidBinarioConverter`; no se usa `uniqueidentifier`.
- No hay valor por defecto en la base de datos: el id siempre lo pone la aplicación.

```sql
-- Antes de consultar a mano hay que ver todas las empresas (Row-Level Security, sección 4.3)
EXEC sys.sp_set_session_context N'apigasoline.ve_todas', 1;

-- Leer (el UUID se ve en hexadecimal sin guiones)
SELECT CONVERT(varchar(34), usuario_id, 1) AS usuario_id_hex, email FROM usuario;

-- Buscar por id
SELECT * FROM usuario WHERE usuario_id = 0x0192F3A4...;
```

### 3.2. Nombres

- Tablas en **singular** y `snake_case`: `usuario`, `empresa`, `carro`, `viaje`, `viaje_pausa`.
- Llaves con el formato `entidad_id` (`empresa_id`, `carro_id`).
- Índices: `ix_<tabla>_<columnas>`; únicos: `uq_<tabla>_<columnas>`.
- Los enums se guardan como `varchar` con una restricción `CHECK` (`ck_<tabla>_<columna>`) en `snake_case` (`en_mantenimiento`, `en_curso`). La API los expone en JSON como `camelCase` (`enMantenimiento`, `enCurso`).
- Tipos: texto en `nvarchar`, fechas en `datetime2(0)` (sin fracciones de segundo), banderas en `bit`, JSON en `nvarchar(max)` con `CHECK ISJSON(...) = 1`. Intercalación de la base: `Modern_Spanish_CI_AI` (ignora mayúsculas y acentos).
- Restricciones `CHECK`: `ck_<tabla>_<columna>`; Row-Level Security en el esquema `rls`.

### 3.3. Borrado lógico

`empresa` y `empleado` no se borran físicamente: usan `eliminado`. Los carros usan `dado_de_baja` (con fecha y motivo). El historial se conserva siempre.

### 3.4. Archivos en MinIO

La base de datos guarda solo la llave (ruta dentro del bucket). La llave la arma la API con datos de la BD, nunca la manda el cliente. Al responder, la API la convierte en una URL prefirmada (válida 60 minutos). Las fotos de evidencia (tablero, ticket) no se borran al corregir ni al eliminar el registro.

```text
empresa/{empresa_id}/{entidad}/{id}/{carpeta}/{tipo}-{uuid}.{ext}
```

Ejemplos:

```text
empresa/{empresa_id}/empleado/{empleado_id}/documento/licencia-{uuid}.jpg
empresa/{empresa_id}/viaje/{viaje_id}/tablero/inicial-{uuid}.jpg
empresa/{empresa_id}/viaje/{viaje_id}/carga/{carga_combustible_id}/comprobante-{uuid}.jpg
```

El `{uuid}` del nombre cambia en cada versión del archivo, lo que evita problemas de caché.

### 3.5. Fechas en registros capturados offline

| Campo | Quién lo pone | Significado |
|---|---|---|
| `fecha_inicio`, `fecha_carga`, `timestamp_captura`, `fecha_cambio` | El celular | Momento en que el usuario registró el dato (puede ser sin conexión). |
| `fecha_recepcion` | El servidor | Momento en que el dato llegó al servidor. |

La diferencia entre ambas indica cuánto tiempo estuvo el dato sin sincronizar.

Todas las fechas se guardan en **hora local del servidor** (`TZ=America/Mexico_City`). La app manda la hora del teléfono con su zona (`2026-11-18T13:15:00-06:00`) y la API la convierte; una fecha en UTC (`…Z`) también se convierte, y una sin zona se toma tal cual.

---

## 4. Modelo multi-tenant

### 4.1. Concepto

Cada `empresa` representa un **tenant**. Las tablas de negocio contienen `empresa_id` para identificar a qué empresa pertenece cada registro.

```text
Empresa A
 ├── Corporativos y divisiones (ligados entre sí)
 ├── Centros de costo y roles propios
 ├── Usuarios (usuario.empresa_id) y sus sesiones
 ├── Empleados y sus dispositivos
 ├── Vehículos y sus cambios de estatus
 ├── Solicitudes de reserva
 ├── Viajes, pausas, rutas y cargas de combustible
 ├── Notificaciones y outbox
 └── Auditoría y revisiones

Empresa B
 └── (mismas entidades, aisladas de la Empresa A)
```

### 4.2. Aislamiento en cuatro capas

El aislamiento entre empresas **no depende de que cada consulta se acuerde de filtrar**. Lo imponen cuatro capas independientes:

| Capa | Dónde | Qué hace |
|---|---|---|
| 1. Filtro de lecturas | API: `AppDbContext.AplicarFiltroPorEmpresa` (filtro global de EF) | En todas las tablas menos `privilegio`. Un registro de otra empresa "no existe" (404) y las listas no lo traen. |
| 2. Guardián de escrituras | API: `AislamientoEmpresaInterceptor` | Antes de guardar rechaza con 403 crear, modificar o borrar filas de otra empresa, o cambiar `empresa_id`. |
| 3. Row-Level Security | **SQL Server**: política `rls.aislamiento_empresa` | Filtra y bloquea dentro de la BD aunque una consulta se salte la API (sección 4.3). |
| 4. Llaves foráneas compuestas | **SQL Server**: FK `(empresa_id, entidad_id)` | Cada tabla referenciada tiene un índice único `(empresa_id, entidad_id)`, así la BD rechaza mezclar empresas. |

Ejemplos que la BD rechaza:

```text
Viaje de la Empresa A → Vehículo de la Empresa B                     (FK compuesta)
Carga de la Empresa A → Centro de costo de la Empresa B              (FK compuesta)
Empleado de la Empresa A → Usuario de la Empresa B                   (Row-Level Security)
Conexión con la Empresa A que intenta ver o escribir filas de B      (Row-Level Security)
```

En la API, el usuario solo ve la empresa de su token (`empresa_id` del JWT), salvo que tenga el privilegio `plataforma.multiempresa`.

### 4.3. Row-Level Security

Cada vez que la API abre una conexión manda dos valores de `SESSION_CONTEXT` (`ContextoSesionSqlInterceptor`):

| Clave | Tipo | Significado |
|---|---|---|
| `apigasoline.empresa_id` | binary(16) | Empresa a la que se limita la conexión. |
| `apigasoline.ve_todas` | bit | 1 = plataforma o procesos del sistema (login, workers, siembra): ve todas las empresas. |

La política `rls.aislamiento_empresa` (con `SCHEMABINDING = ON`) usa esos valores:

| Tablas | Leer (FILTER) | Escribir (BLOCK AFTER INSERT / UPDATE) |
|---|---|---|
| Las que tienen `empresa_id`: corporativo, division, corporativo_division, centro_costo, carro, cambio_estatus_carro, solicitud_reserva, viaje, viaje_pausa, punto_ruta, ruta_procesada, carga_combustible, notificacion, dispositivo_empleado, revision_auditoria, empresa, **auditoria_evento**, **outbox_mensaje** | `rls.fn_misma_empresa(empresa_id)` | La misma (no se puede dejar una fila en otra empresa) |
| empleado | `rls.fn_misma_empresa(empresa_id)` | `rls.fn_empleado_escribible`: misma empresa **y** su usuario es de esa empresa o de ninguna |
| usuario | `rls.fn_misma_empresa(empresa_id)` | `rls.fn_usuario_escribible`: misma empresa **y** no queda en una empresa distinta a la de su empleado |
| rol | `rls.fn_rol_visible`: propios y globales | `rls.fn_misma_empresa` (también BEFORE UPDATE / DELETE: los globales no se tocan) |
| usuario_rol | `rls.fn_usuario_de_la_empresa(usuario_id)` | `rls.fn_asignacion_de_la_empresa`: usuario y rol de la empresa |
| rol_privilegio | `rls.fn_rol_privilegio_visible(rol_id)` | `rls.fn_rol_de_la_empresa(rol_id)` |
| **sesion_usuario** | `rls.fn_usuario_de_la_empresa(usuario_id)` | La misma |
| privilegio | Sin RLS (catálogo de la plataforma) | — |

- **Sin `SESSION_CONTEXT` no se ve ninguna fila** (falla cerrado). Para consultar a mano en SSMS o Azure Data Studio: `EXEC sys.sp_set_session_context N'apigasoline.ve_todas', 1;`
- Un `INSERT` o `UPDATE` que viola un predicado de bloqueo falla con el error 33504.
- **Migraciones que tocan datos:** corren con el login migrador y sin contexto, así que un `UPDATE`, `DELETE` o `INSERT … SELECT` sobre estas tablas afectaría **cero filas sin error**. Por eso toda migración que modifique datos ejecuta primero `sp_set_session_context 'apigasoline.ve_todas' = 1` (la prueba `MigracionesTests` lo vigila).
- Para cambiar `empresa_id` (o `usuario_id` / `rol_id` en las tablas de seguridad) en una migración hay que quitar la política, cambiar la columna y volver a crearla.

---

## 5. Mapa de tablas (25)

| # | Tabla | Módulo | Para qué la usamos (en una línea) |
|---|---|---|---|
| 1 | `usuario` | Seguridad | Credenciales para iniciar sesión (correo y contraseña cifrada). |
| 2 | `rol` | Seguridad | Agrupar privilegios con un nombre (global o propio de una empresa). |
| 3 | `privilegio` | Seguridad | Catálogo de acciones del sistema (`carro.crear`, `auditoria.ver`...). |
| 4 | `usuario_rol` | Seguridad | Qué roles tiene cada usuario. |
| 5 | `rol_privilegio` | Seguridad | Qué privilegios tiene cada rol. |
| 6 | `sesion_usuario` | Seguridad | Cada inicio de sesión en un dispositivo (refresh token rotativo). |
| 7 | `empresa` | Estructura | El tenant y la raíz: todo lo de negocio cuelga de una empresa. |
| 8 | `corporativo` | Estructura | Grupo corporativo **de una empresa**. |
| 9 | `division` | Estructura | División **de una empresa**. |
| 10 | `corporativo_division` | Estructura | Liga N:M entre corporativos y divisiones de la misma empresa. |
| 11 | `centro_costo` | Estructura | A qué área se le carga el gasto de un viaje o de una carga. |
| 12 | `empleado` | Personas | La persona (nombre, fotos, licencia) ligada 1:1 a un usuario. |
| 13 | `dispositivo_empleado` | Personas | Los celulares (tokens de Firebase) de cada empleado para mandarle push. |
| 14 | `carro` | Vehículos | Los vehículos de la empresa, su estado y su kilometraje. |
| 15 | `cambio_estatus_carro` | Vehículos | Bitácora de cambios de estado del carro (mantenimiento, fallas, liberación). |
| 16 | `solicitud_reserva` | Reservas | Cuando un empleado pide un carro y alguien lo aprueba o rechaza. |
| 17 | `viaje` | Viajes | Cada uso del carro: km inicial/final, fotos del tablero, estado. |
| 18 | `viaje_pausa` | Viajes | Las pausas de un viaje (no cuentan como tiempo ni recorrido). |
| 19 | `punto_ruta` | Viajes | Los puntos GPS crudos que manda el celular. |
| 20 | `ruta_procesada` | Viajes | El resumen calculado de la ruta (km GPS, polyline del mapa, km/L, alertas). |
| 21 | `carga_combustible` | Combustible | Cada carga de gasolina con litros, monto y foto del ticket. |
| 22 | `notificacion` | Notificaciones | La bandeja de avisos de cada empleado. |
| 23 | `outbox_mensaje` | Notificaciones | Cola de mensajes push pendientes (patrón Outbox). |
| 24 | `auditoria_evento` | Auditoría | Historial de quién cambió qué, cuándo y por qué (solo inserción). |
| 25 | `revision_auditoria` | Auditoría | Revisiones que hace un responsable sobre un viaje o un periodo. |

**Cómo leer las fichas de cada tabla (secciones 6 a 15):**

- **Para qué la usamos:** el problema de negocio que resuelve.
- **Quién la usa:** endpoints de la API y pantallas de la app que la leen o escriben.
- **Columnas:** tipo en SQL Server y significado. `NN` = obligatorio (NOT NULL).
- **Relaciones e índices** y **reglas** que aplica la API.

---

## 6. Seguridad (RBAC)

Modelo de **autorización basada en permisos**: la API y la app deciden solo con las claves de `privilegio`, nunca con el nombre del rol.

```text
usuario N ──< usuario_rol >── N rol N ──< rol_privilegio >── N privilegio
```

Privilegios efectivos de un usuario = unión de los privilegios **activos** de sus roles **activos** que sean globales o de la empresa de su token, siempre que el usuario esté activo. No van en el token: la API los consulta en la BD (caché de 30 s) y la app los descarga con `GET /api/auth/privilegios`.

**Techo de privilegios** (lo valida la API): nadie da, quita ni asigna más privilegios de los que tiene, ni administra (desactiva, cambia el correo o cierra sesiones) a un usuario con más privilegios que él. Los roles globales solo los toca la plataforma.

### 6.1. `usuario`

**Para qué la usamos:** guardar las credenciales con las que una persona inicia sesión. Es la identidad técnica (el login); los datos de la persona están en `empleado`.

**Quién la usa:**
- API: `POST /api/auth/login` (valida correo y contraseña), `GET /api/auth/perfil`, `/api/usuarios` (alta, edición, baja), `POST /api/usuarios/{id}/cambiar-password`.
- App: pantalla de **Iniciar sesión**.

| Columna | Tipo | Descripción |
|---|---|---|
| `usuario_id` | binary(16) PK | Identificador (UUID v7). |
| `email` | nvarchar(150) NN, único | Correo; es el usuario de acceso. |
| `password_hash` | nvarchar(255) NN | Contraseña cifrada con PBKDF2. Nunca se guarda en texto plano. |
| `estado` | varchar + CHECK (`activo`,`inactivo`) NN | Un usuario inactivo no puede iniciar sesión (403). |
| `fecha_registro` | datetime2(0) | Fecha de alta. |
| `empresa_id` | binary(16), FK → `empresa` | Empresa dueña de la cuenta. NULL = administrador de plataforma. Una cuenta nunca pasa a otra empresa. |

**Relaciones:** 1:1 con `empleado` (opcional: el administrador de la plataforma no tiene empleado) · N:M con `rol` vía `usuario_rol` · 1:N con `sesion_usuario`.
**Índices:** `uq_usuario_email`, `ix_usuario_empresa_id`.
**Reglas:** el correo es único en **todo** el sistema (el login es solo con correo). Si el usuario tiene empleado, su `empresa_id` debe ser la del empleado o NULL (lo exige la RLS). Desactivar a un usuario cierra sus sesiones y exige tener todos sus privilegios. Al arrancar, la API crea el usuario administrador configurado en `Seguridad:AdminEmail` / `AdminPassword` si no existe.

### 6.2. `rol`

**Para qué la usamos:** dar un nombre a un conjunto de privilegios ("Operador", "Supervisor", "Jefe de flota"...). Cada empresa nombra sus roles como quiera; lo que cuenta son sus privilegios.

**Quién la usa:** API `/api/roles` (privilegios `rol.ver`, `rol.gestionar`, `rol.asignar`). La app no los usa: solo lee las claves de privilegio.

| Columna | Tipo | Descripción |
|---|---|---|
| `rol_id` | binary(16) PK | Identificador. |
| `empresa_id` | binary(16) | NULL = **rol global** (de la plataforma, ej. "Administrador"); con valor = rol propio de esa empresa. |
| `nombre` | nvarchar(100) NN | Nombre visible del rol. |
| `descripcion` | nvarchar(255) | Descripción opcional. |
| `activo` | bit | Un rol inactivo no da privilegios. |

**Índices:** `uq_rol_empresa_id_nombre` (no se repite el nombre dentro de la misma empresa, ni entre roles globales: en SQL Server los NULL chocan en un índice único, así que ya no hace falta la columna `empresa_clave` de MySQL).
**Reglas:** al arrancar, la API crea el rol global **Administrador** con todos los privilegios del catálogo. Desde una empresa los roles globales se leen pero no se modifican ni se asignan. Solo edita o borra un rol quien tiene todos sus privilegios.

### 6.3. `privilegio`

**Para qué la usamos:** es el catálogo de acciones que se pueden permitir. Cada endpoint protegido pide una o varias claves (`[RequierePrivilegio("carro.crear")]`) y la app muestra u oculta pestañas y botones con esas mismas claves.

**Quién la usa:** API `/api/privilegios`, `[RequierePrivilegio]` en todos los controladores, `GET /api/auth/privilegios`. App: `core/rbac/Privileges.kt` y `AppAccess`.

| Columna | Tipo | Descripción |
|---|---|---|
| `privilegio_id` | binary(16) PK | Identificador. |
| `clave` | nvarchar(100) NN, único | Clave inmutable `modulo.accion` (ej. `viaje.registrar`). Es lo que se revisa en el código. |
| `nombre` | nvarchar(100) NN | Nombre legible. |
| `descripcion` | nvarchar(255) | Qué permite. |
| `modulo` | nvarchar(50) NN | Módulo para agruparlo (vehículos, viajes...). |
| `ambito` | varchar + CHECK (`plataforma`,`empresa`) NN | `plataforma` = solo para roles globales de la desarrolladora (ej. `empresa.gestionar`); `empresa` = se puede dar a roles de una empresa. |
| `activo` | bit | Un privilegio inactivo no cuenta. |

**Reglas:** la siembra (`SembrarSeguridadCommand`) crea al arrancar los privilegios del catálogo `Permisos.Catalogo` que falten; no modifica los existentes. El detalle de cada privilegio está en `Catalogo_privilegio.md`.

### 6.4. `usuario_rol`

**Para qué la usamos:** asignar roles a un usuario (un usuario puede tener varios).

**Quién la usa:** API `/api/usuario-roles` (privilegio `rol.asignar`).

| Columna | Tipo | Descripción |
|---|---|---|
| `usuario_rol_id` | binary(16) PK | Identificador. |
| `usuario_id` | binary(16) NN, FK → `usuario` | Usuario. |
| `rol_id` | binary(16) NN, FK → `rol` | Rol asignado. |

**Índices:** `uq_usuario_rol_usuario_id_rol_id` (no se asigna dos veces el mismo rol).
**Reglas:** a un usuario solo se le asignan roles globales o de su propia empresa; un rol de otra empresa nunca da permisos aunque esté asignado. Desde una empresa solo se asignan roles de la empresa (la RLS lo bloquea) y solo los asigna quien tiene todos sus privilegios. Al borrar el usuario o el rol se borran sus asignaciones (CASCADE).

### 6.5. `rol_privilegio`

**Para qué la usamos:** decidir qué privilegios tiene cada rol.

**Quién la usa:** API `/api/rol-privilegios` (privilegio `rol.gestionar`).

| Columna | Tipo | Descripción |
|---|---|---|
| `rol_privilegio_id` | binary(16) PK | Identificador. |
| `rol_id` | binary(16) NN, FK → `rol` | Rol. |
| `privilegio_id` | binary(16) NN, FK → `privilegio` | Privilegio que se le da. |

**Índices:** `uq_rol_privilegio_rol_id_privilegio_id`.
**Reglas:** un privilegio de ámbito `plataforma` solo se puede dar a roles globales. Solo pone o quita un privilegio quien lo tiene.

### 6.6. `sesion_usuario`

**Para qué la usamos:** guardar **cada inicio de sesión en un dispositivo**. El access token (JWT) dura 15 minutos; para renovarlo la app usa un **refresh token** que rota en cada renovación. Aquí se guarda solo su hash, la expiración y si se revocó.

**Quién la usa:**
- API: `POST /api/auth/login` (crea), `POST /api/auth/refresh` (rota), `POST /api/auth/logout` (revoca); `GET /api/auth/sesiones`, `DELETE /api/auth/sesiones/{id}`, `POST /api/auth/sesiones/cerrar-otras` (las propias); `/api/usuarios/{id}/sesiones` (las de otro, con `usuario.gestionar` y techo de privilegios).
- `LimpiezaSesionesWorker` (cada 6 h): borra las que expiraron o se cerraron hace tiempo.

| Columna | Tipo | Descripción |
|---|---|---|
| `sesion_usuario_id` | binary(16) PK | Identificador. |
| `usuario_id` | binary(16) NN, FK → `usuario` | Dueño de la sesión. Al borrar el usuario se borran sus sesiones (CASCADE). |
| `empresa_id` | binary(16) | Empresa del empleado al iniciar sesión. NULL si el usuario no tiene empleado. Sin FK. |
| `token_hash` | char(64) NN, único | SHA-256 (hex) del refresh token vigente. Token de concurrencia: si llegan dos renovaciones a la vez, solo una gana. |
| `token_hash_anterior` | char(64) | Hash del token reemplazado. Si alguien lo reutiliza se revoca toda la sesión (señal de robo). |
| `plataforma` | varchar + CHECK (`android`,`ios`,`web`) | Sistema del dispositivo. |
| `nombre_dispositivo` | nvarchar(100) | Nombre que manda la app. |
| `ip`, `user_agent` | nvarchar(45), nvarchar(255) | Datos del cliente. |
| `fecha_creacion`, `fecha_ultimo_uso`, `fecha_rotacion` | datetime2(0) | Inicio, última renovación y última rotación. |
| `expira_en` | datetime2(0) NN | Expiración deslizante (30 días). Se extiende en cada renovación. |
| `expira_absoluta_en` | datetime2(0) NN | Tope desde el inicio (90 días). Después hay que volver a escribir la contraseña. |
| `fecha_revocacion` | datetime2(0) | NULL = sesión activa. |
| `motivo_revocacion` | varchar + CHECK | `cierre_sesion`, `cerrada_por_usuario`, `cerrada_por_administrador`, `cambio_password`, `usuario_desactivado`, `empleado_dado_de_baja`, `empleado_reasignado`, `empresa_eliminada`, `reuso_detectado`, `acceso_revocado`, `limite_sesiones`, `empresa_desactivada`. |
| `revocada_por_usuario_id` | binary(16) | Quién la cerró (si fue un administrador). Sin FK. |

**Índices:** `uq_sesion_usuario_token_hash`, por token anterior, por expiración, por empresa + revocación y por usuario + revocación + expiración.
**Reglas:** se aísla por el **usuario dueño** (filtro de EF y RLS con `rls.fn_usuario_de_la_empresa`), porque `empresa_id` queda vacío cuando el usuario no tiene empleado. Desactivar un usuario o una empresa, cambiar la contraseña o dar de baja al empleado revoca sus sesiones.

---

## 7. Estructura organizacional

Desde la fase 8 (migración `EstructuraOrganizacional`) **la empresa es la raíz**: los corporativos, las divisiones y los centros de costo son de una empresa. Antes el corporativo agrupaba empresas; ahora cada empresa organiza su propia estructura.

```text
empresa 1 ──< corporativo ──< corporativo_division >── division >── 1 empresa
empresa 1 ──< centro_costo (opcionalmente con corporativo y división ya ligados)
```

### 7.1. `empresa`

**Para qué la usamos:** es el **tenant**. Casi todas las tablas de negocio tienen `empresa_id` y la API filtra por la empresa del token. También da el nombre que aparece en los reportes.

**Quién la usa:** API `/api/empresas` (`empresa.ver`, `empresa.editar`, `empresa.gestionar`); indirectamente todos los endpoints (filtro por empresa y RLS); reportes de la flota (nombre de la empresa).

| Columna | Tipo | Descripción |
|---|---|---|
| `empresa_id` | binary(16) PK | Identificador. |
| `nombre` | nvarchar(150) NN | Nombre de la empresa. |
| `activo` | bit NN | Empresa activa o inactiva. Inactiva: sus usuarios no inician sesión (403) ni renuevan el token (401). |
| `eliminado` | bit NN | Borrado lógico. Si la empresa se elimina, sus empleados ya no pueden iniciar sesión. |
| `fecha_registro` | datetime2(0) | Fecha de alta. |

**Reglas:** ya no tiene `corporativo_id` ni `division_id`. Solo la plataforma (`empresa.gestionar`) la crea, la elimina o cambia si está activa; al desactivarla se revocan las sesiones de sus usuarios.

### 7.2. `corporativo`

**Para qué la usamos:** agrupar la operación de una empresa en corporativos (ej. "Corporativo Norte").

**Quién la usa:** API `/api/corporativos` (`corporativo.ver`, `corporativo.gestionar`, ahora de ámbito empresa). Solo administración (panel web / Postman).

| Columna | Tipo | Descripción |
|---|---|---|
| `corporativo_id` | binary(16) PK | Identificador. |
| `empresa_id` | binary(16) NN, FK → `empresa` | Empresa dueña. |
| `nombre` | nvarchar(150) NN | Nombre. Único dentro de la empresa. |
| `activo` | bit NN | Activo / inactivo. |
| `fecha_registro` | datetime2(0) | Fecha de alta. |

**Índices:** `uq_corporativo_empresa_id_nombre`; llave alterna `(empresa_id, corporativo_id)`.

### 7.3. `division`

**Para qué la usamos:** subdividir la operación de una empresa (ej. "División Sur"). Una división se puede ligar a varios corporativos.

**Quién la usa:** API `/api/divisiones` (`corporativo.ver`, `corporativo.gestionar`).

| Columna | Tipo | Descripción |
|---|---|---|
| `division_id` | binary(16) PK | Identificador. |
| `empresa_id` | binary(16) NN, FK → `empresa` | Empresa dueña. |
| `nombre` | nvarchar(100) NN | Nombre. Único dentro de la empresa. |
| `activo` | bit NN | Activo / inactivo. |
| `fecha_registro` | datetime2(0) | Fecha de alta. |

**Índices:** `uq_division_empresa_id_nombre`; llave alterna `(empresa_id, division_id)`.

### 7.4. `corporativo_division`

**Para qué la usamos:** ligar corporativos y divisiones (N:M) **de la misma empresa**.

**Quién la usa:** API `POST/DELETE /api/corporativos/{id}/divisiones/{divisionId}` (`corporativo.gestionar`).

| Columna | Tipo | Descripción |
|---|---|---|
| `corporativo_division_id` | binary(16) PK | Identificador. |
| `empresa_id` | binary(16) NN | Empresa; parte de las dos FK compuestas. |
| `corporativo_id` | binary(16) NN, FK compuesta → `corporativo` | Corporativo de la misma empresa. |
| `division_id` | binary(16) NN, FK compuesta → `division` | División de la misma empresa. |
| `fecha_registro` | datetime2(0) | Cuándo se ligaron. |

**Índices:** `uq_corporativo_division_corporativo_id_division_id`, `uq_corporativo_division_empresa_id_corporativo_id_division_id`.

### 7.5. `centro_costo`

**Para qué la usamos:** saber **a qué área se le carga el gasto**. El operador elige el centro de costo al iniciar un viaje y en cada carga de gasolina; así los reportes pueden sumar el gasto por área.

**Quién la usa:**
- API `/api/centros-costo` (`centro_costo.ver`, `centro_costo.gestionar`; también lo leen `viaje.registrar` y `carga.registrar`).
- App: selector de **centro de costo** en "Iniciar viaje" y en el formulario de carga (se guarda en caché para usarlo sin red).

| Columna | Tipo | Descripción |
|---|---|---|
| `centro_costo_id` | binary(16) PK | Identificador. |
| `empresa_id` | binary(16) NN, FK → `empresa` | Empresa propietaria. |
| `corporativo_id` | binary(16), FK compuesta → `corporativo` | Corporativo de la misma empresa (opcional). |
| `division_id` | binary(16), FK compuesta → `division` | División de la misma empresa (opcional). Con corporativo, la pareja debe estar ligada en `corporativo_division`. |
| `clave` | nvarchar(100) NN | Clave del centro (ej. `CC-104`). Única dentro de la empresa. |
| `nombre` | nvarchar(150) NN | Nombre (ej. "Operaciones central"). |
| `activo` | bit NN | Solo los activos se pueden elegir. |
| `fecha_registro` | datetime2(0) | Fecha de alta. |

**Índices:** `uq_centro_costo_empresa_id_clave`; llave alterna `(empresa_id, centro_costo_id)` que referencian `viaje` y `carga_combustible`; por corporativo y división.

---

## 8. Personas

### 8.1. `empleado`

**Para qué la usamos:** representar a la persona que trabaja en la empresa: su nombre, su foto de perfil y su **licencia de conducir**. Es quien solicita carros, maneja, registra cargas y aprueba solicitudes.

**Quién la usa:**
- API `/api/empleados` (`empleado.ver`, `empleado.gestionar`; autoservicio para sus propios datos y fotos), `GET /api/auth/perfil`.
- App: **Perfil** (nombre, foto), **subir licencia** (obligatoria para pedir carros), tarjetas de solicitudes (foto y nombre del solicitante), historial (operador del viaje).

| Columna | Tipo | Descripción |
|---|---|---|
| `empleado_id` | binary(16) PK | Identificador. |
| `empresa_id` | binary(16) NN, FK → `empresa` | Empresa a la que pertenece. |
| `usuario_id` | binary(16) NN, FK → `usuario`, único | Usuario con el que inicia sesión (1:1). |
| `nombre_completo` | nvarchar(150) NN | Nombre. |
| `foto_perfil` | nvarchar(255) | Llave en MinIO de la foto de perfil. |
| `foto_licencia` | nvarchar(255) | Llave en MinIO de la licencia de conducir. |
| `fecha_carga_licencia` | datetime2(0) | Cuándo subió la licencia. NULL = no la ha subido y **no puede solicitar carros**. |
| `eliminado` | bit | Borrado lógico (ya no puede iniciar sesión). |
| `fecha_alta` | datetime2(0) | Fecha de alta. |

**Índices:** `uq_empleado_usuario_id`, por empresa; llave alterna `(empresa_id, empleado_id)`.
**Reglas:** cada quien puede editar su nombre, foto y licencia (autoservicio); para otro empleado se necesita `empleado.gestionar`. El usuario ligado debe ser de la **misma empresa** o de ninguna (al ligarlo se le asigna la empresa); lo exige la RLS con `rls.fn_empleado_escribible`, porque de este vínculo sale la empresa del token. Dar de baja o reasignar al empleado revoca sus sesiones.

### 8.2. `dispositivo_empleado`

**Para qué la usamos:** guardar los **celulares** de cada empleado para mandarle notificaciones push. Firebase no envía a una persona sino a un **token** por instalación de la app; esta tabla relaciona a cada empleado con sus tokens.

**¿Por qué es una tabla y no una columna en `empleado`?** Un empleado puede usar varios celulares, el token cambia al reinstalar la app, y al cerrar sesión ese celular debe dejar de recibir avisos sin afectar a los otros.

**Quién la usa:**
- API `POST /api/dispositivos` (registrar o reactivar), `DELETE /api/dispositivos/{id}` (cerrar sesión), `GET /api/empleados/{id}/dispositivos`. No llevan privilegio: cada quien registra solo sus celulares.
- App: `DeviceRegistrar` (al iniciar sesión y cuando Firebase renueva el token).
- Worker del outbox: busca aquí los tokens activos del destinatario.

| Columna | Tipo | Descripción |
|---|---|---|
| `dispositivo_empleado_id` | binary(16) PK | Identificador. |
| `empresa_id` | binary(16) NN | Empresa. |
| `empleado_id` | binary(16) NN, FK → `empleado` | Dueño del celular. |
| `token_fcm` | nvarchar(512) NN, único | Token de Firebase Cloud Messaging. |
| `plataforma` | varchar + CHECK (`android`,`ios`,`web`) NN | Sistema del dispositivo. |
| `activo` | bit | Se desactiva al cerrar sesión o si Firebase rechaza el token. |
| `fecha_registro` | datetime2(0) NN | Cuándo se registró. |
| `fecha_ultimo_uso` | datetime2(0) | Última renovación o último push exitoso. |

**Reglas:** el token es único en todo el sistema. Si el celular sigue registrado a un empleado de otra empresa, la API responde 409 con un mensaje que no dice de qué empresa es.

---

## 9. Vehículos

### 9.1. `carro`

**Para qué la usamos:** el catálogo de **vehículos** de la empresa con su tipo (carro, moto, camioneta, camión), su estado (disponible, ocupado, en mantenimiento), su kilometraje actual y su capacidad de tanque. Es el centro de reservas, viajes y reportes.

**Quién la usa:**
- API `/api/carros` (`carro.ver`, `carro.ver_detalle`, `carro.crear`, `carro.editar`, `carro.eliminar`), `POST /api/carros/{id}/baja`.
- App: pestaña **Inicio** (carros para pedir; buscador con filtros por estado y tipo), pestaña **Gestión de carros** (alta, edición, tipo, foto, baja), **Registrar viaje** (vehículo asignado), **Reportes** (km, cargas y gasto por carro). El ícono de las tarjetas cambia según `tipo_vehiculo`.

| Columna | Tipo | Descripción |
|---|---|---|
| `carro_id` | binary(16) PK | Identificador. |
| `empresa_id` | binary(16) NN, FK → `empresa` | Empresa dueña. |
| `marca`, `modelo` | nvarchar(80) NN | Datos generales. |
| `anio` | int | Año del modelo. |
| `color` | nvarchar(50) | Color. |
| `placas` | nvarchar(20) NN | Placas. Únicas **dentro de la empresa**: dos empresas pueden registrar el mismo vehículo. |
| `foto_vehiculo` | nvarchar(255) | Llave en MinIO. |
| `capacidad_tanque` | decimal(6,2) | Litros. Sirve para alertar cargas imposibles. |
| `kilometraje_actual` | decimal(10,2) | Último kilometraje conocido. Avanza al finalizar cada viaje. |
| `estado` | varchar + CHECK (`disponible`,`ocupado`,`en_mantenimiento`) NN | Estado operativo. Pasa a `ocupado` al aprobar una solicitud y vuelve a `disponible` al liberarlo. |
| `tipo_vehiculo` | varchar + CHECK (`carro`,`moto`,`camioneta`,`camion`) NN, default `carro` | Tipo de vehículo (v9). Se elige al dar de alta o editar; la app muestra el ícono de ese tipo. En la API es el enum `TipoVehiculo` y en el JSON va en minúsculas (`"moto"`). |
| `dado_de_baja` | bit | Baja del vehículo (ya no se puede pedir). |
| `fecha_baja`, `motivo_baja` | datetime2(0), nvarchar(255) | Cuándo y por qué se dio de baja. |
| `fecha_alta` | datetime2(0) | Fecha de alta. |
| `fecha_edicion` | datetime2(0) NULL | Cuándo se hizo (en el celular) el último cambio guardado por `POST`/`PUT /api/carros` (v13, migración `CarroFechaEdicion`). NULL en los carros que no se han editado desde entonces. |

**Índices:** `uq_carro_empresa_id_placas` (antes `uq_carro_placas`, global; migración `PlacasUnicasPorEmpresa`); llave alterna `(empresa_id, carro_id)`.
**Reglas:** `estado` es token de concurrencia: si dos responsables aprueban el mismo carro a la vez, el segundo recibe 409. Si el carro ya tiene historial (solicitudes, viajes, revisiones o cambios de estatus), `DELETE` responde 409 y hay que darlo de **baja**; el historial se conserva. Al crear, si no se manda `tipoVehiculo` queda como `carro`; al editar es opcional y, si no se manda, se conserva el actual (así las versiones anteriores de la app no lo regresan a `carro`).
**Gana el cambio más reciente:** la app manda `fechaEdicion` (cuándo se hizo el cambio, aunque se envíe horas después por falta de red). Si es anterior a `fecha_edicion`, otro celular ya guardó un cambio posterior: el `PUT` responde **409 `CAMBIO_MAS_RECIENTE`** y no cambia nada. Sin `fechaEdicion` (apps viejas) o con una hora en el futuro se usa la hora del servidor. Con la misma hora se acepta.

### 9.2. `cambio_estatus_carro`

**Para qué la usamos:** es la **bitácora de cambios de estado** del carro: mandarlo a mantenimiento por una falla o un golpe, liberarlo, regresarlo a disponible. También registra **percances** (con foto de evidencia) y quién interrumpió un viaje.

**Quién la usa:**
- API `/api/cambios-estatus-carro` (`carro.cambiar_estatus`; el operador lo puede usar con `viaje.registrar` para reportar una falla), `PUT …/foto-evidencia`.
- App: aún no tiene pantalla (se usa desde el panel web / Postman).

| Columna | Tipo | Descripción |
|---|---|---|
| `cambio_estatus_carro_id` | binary(16) PK | Identificador. |
| `empresa_id` | binary(16) NN | Empresa. |
| `carro_id` | binary(16) NN, FK → `carro` | Vehículo afectado. |
| `empleado_id` | binary(16) NN, FK → `empleado` | Quién hizo el cambio (sale del token, nunca del cuerpo de la petición). |
| `viaje_afectado_id` | binary(16), FK → `viaje` | Viaje que se interrumpió por el cambio (si el carro estaba en uso). |
| `estatus_anterior`, `estatus_nuevo` | varchar + CHECK (`disponible`,`ocupado`,`en_mantenimiento`) NN | Transición. |
| `tipo_motivo` | varchar + CHECK (`liberacion`,`falla_mecanica`,`choque_o_golpe`,`servicio`,`emergencia`,`otro`) | Clasificación del motivo. |
| `motivo` | nvarchar(255) | Descripción libre. |
| `foto_evidencia` | nvarchar(255) | Llave en MinIO de la foto de la falla o daño. |
| `fecha_cambio` | datetime2(0) | Cuándo ocurrió (hora del celular). |
| `fecha_recepcion` | datetime2(0) | Cuándo llegó al servidor. |

**Reglas:** si el carro tenía un viaje en curso, el viaje se **interrumpe** solo (y se cierra la pausa abierta). Si el operador reporta la falla, se avisa a quien tenga `solicitud.aprobar` (`reporte_mantenimiento`); si lo hizo otra persona, se avisa al operador (`cambio_estatus_forzado`).

---

## 10. Solicitudes de reserva

### 10.1. `solicitud_reserva`

**Para qué la usamos:** controlar **quién puede usar qué carro**. Un empleado pide un carro con un motivo; un responsable la aprueba (el carro queda asignado) o la rechaza con un motivo. Sin una solicitud aprobada no se puede iniciar un viaje.

```text
pendiente ──► aprobada ──► finalizada (al liberar el carro)
          ──► rechazada
          ──► cancelada
```

**Quién la usa:**
- API `/api/solicitudes-reserva`: crear (`solicitud.crear`), listar y ver (`solicitud.ver_propias` / `solicitud.ver_todas` / `viaje.registrar`), aprobar (`solicitud.aprobar`), rechazar (`solicitud.rechazar`), cancelar, liberar.
- App: botón **Solicitar** en el detalle del carro (funciona sin red: se manda después), **campana de Mis solicitudes** (estado, motivo del rechazo, detalle), pestaña **Solicitudes** (aceptar / rechazar), **Registrar viaje** (carros con solicitud aprobada).

| Columna | Tipo | Descripción |
|---|---|---|
| `solicitud_reserva_id` | binary(16) PK | Identificador. |
| `empresa_id` | binary(16) NN | Empresa. |
| `carro_id` | binary(16) NN, FK → `carro` | Carro solicitado. |
| `empleado_solicitante_id` | binary(16) NN, FK → `empleado` | Quién lo pide. |
| `empleado_confirmador_id` | binary(16), FK → `empleado` | Quién la aprobó o rechazó (sale del token, nunca del cuerpo de la petición). |
| `estado` | varchar + CHECK (`pendiente`,`aprobada`,`rechazada`,`cancelada`,`finalizada`) NN | Estado. |
| `motivo_solicitud` | nvarchar(255) | **Para qué** necesita el carro (lo escribe el solicitante; obligatorio en solicitudes nuevas). |
| `fecha_solicitud` | datetime2(0) | Cuándo se pidió. |
| `fecha_resolucion` | datetime2(0) | Cuándo se aprobó o rechazó. |
| `motivo_resolucion` | nvarchar(255) | Comentario de quien resolvió (obligatorio al rechazar). Se muestra al solicitante. |
| `fecha_liberacion` | datetime2(0) | Cuándo se devolvió el carro. |
| `observaciones_liberacion` | nvarchar(500) | Comentarios al devolverlo. |

**Índices:** por empresa + carro + estado, por solicitante y por confirmador.
**Reglas:** el solicitante debe tener licencia; al aprobar, el carro pasa a `ocupado` y **las demás pendientes del mismo carro se rechazan solas**; se notifica a quien tenga `solicitud.aprobar` cuando llega una nueva y al solicitante cuando se resuelve. Una solicitud aprobada puede tener varios viajes.

---

## 11. Viajes

```text
solicitud_reserva 1 ──< viaje 1 ──< viaje_pausa
                         viaje 1 ──< punto_ruta
                         viaje 1 ─── 0..1 ruta_procesada
                         viaje 1 ──< carga_combustible
```

### 11.1. `viaje`

**Para qué la usamos:** registrar **cada uso del carro**: quién manejó, desde qué kilometraje hasta cuál, a qué centro de costo se carga, con foto del tablero al inicio y al final. Es la base del historial, de los reportes (km recorridos) y de la auditoría.

```text
en_curso ──► finalizado
         ──► interrumpido (falla, mantenimiento o corrección de un responsable)
(la pausa no es un estado: es una viaje_pausa abierta)
```

**Quién la usa:**
- API `/api/viajes`: iniciar, pausar, reanudar, finalizar, sincronizar (offline), foto del tablero (`viaje.registrar`); listar (`viaje.ver_propios` / `viaje.ver_todos`); detalle (`viaje.ver_detalle`); interrumpir y corregir kilometraje (`viaje.corregir_cerrado`); eliminar (`viaje.eliminar`).
- App: pestaña **Viajes/Registrar** (iniciar, pausar, terminar con foto del odómetro, todo offline), pestaña **Historial** (viajes cerrados con mapa), **Reportes** (km recorridos).

| Columna | Tipo | Descripción |
|---|---|---|
| `viaje_id` | binary(16) PK | Identificador (lo genera el celular, así el viaje existe aunque no haya red). |
| `empresa_id` | binary(16) NN | Empresa. |
| `carro_id` | binary(16) NN, FK → `carro` | Vehículo. |
| `solicitud_reserva_id` | binary(16), FK → `solicitud_reserva` | Reserva aprobada que permite el viaje. |
| `empleado_operador_id` | binary(16) NN, FK → `empleado` | Quién maneja. |
| `centro_costo_id` | binary(16), FK compuesta → `centro_costo` | A qué área se carga el viaje (opcional si la empresa no usa centros). |
| `fecha_inicio` | datetime2(0) NN | Inicio (hora del celular). |
| `ubicacion_inicio_lat/lng` | decimal(9,6) | Dónde inició. |
| `kilometraje_inicial` | decimal(10,2) NN | Odómetro al iniciar. |
| `foto_tablero_inicial` | nvarchar(255) | Llave en MinIO de la foto del tablero al iniciar. |
| `fecha_fin` | datetime2(0) | Fin del viaje. |
| `ubicacion_fin_lat/lng` | decimal(9,6) | Dónde terminó. |
| `kilometraje_final` | decimal(10,2) | Odómetro al terminar (no puede ser menor al inicial). |
| `foto_tablero_final` | nvarchar(255) | Foto del odómetro al terminar. |
| `distancia_recorrida` | decimal(10,2) | `kilometraje_final − kilometraje_inicial`. |
| `estado` | varchar + CHECK (`en_curso`,`finalizado`,`interrumpido`) NN | Estado. |
| `motivo_interrupcion` | nvarchar(255) | Por qué se interrumpió. |
| `corregido` | bit | Se corrigió el kilometraje después de capturarlo (detalle en `auditoria_evento`). |
| `fecha_recepcion` | datetime2(0) | Cuándo llegó al servidor. |

**Índices:** `uq_viaje_carro_id_en_curso` (índice único **filtrado** `WHERE estado = 'en_curso'`: la BD impide dos viajes en curso del mismo carro aunque lleguen al mismo tiempo); por empresa + carro + fecha de inicio, por operador, por centro de costo y por solicitud.
**Reglas:** un carro no puede tener dos viajes en curso (409); el kilometraje final no puede ser menor al inicial; al finalizar se actualiza `carro.kilometraje_actual`, se cierra la pausa abierta y se recalcula la `ruta_procesada`.

### 11.2. `viaje_pausa`

**Para qué la usamos:** guardar las **pausas** de un viaje (comida, espera...). El tiempo en pausa no cuenta en la duración del viaje y los puntos GPS de ese lapso no se toman en cuenta.

**Quién la usa:**
- API `POST /api/viajes/{id}/pausar` y `/reanudar`; también llegan juntas en `POST /api/viajes/sincronizar` (viaje capturado sin red). Se ven en el detalle del viaje.
- App: botones **Pausar / Reanudar** en el viaje en curso; la duración del historial descuenta las pausas.

| Columna | Tipo | Descripción |
|---|---|---|
| `viaje_pausa_id` | binary(16) PK | Identificador. |
| `empresa_id` | binary(16) NN | Empresa. |
| `viaje_id` | binary(16) NN, FK → `viaje` | Viaje pausado. |
| `fecha_inicio` | datetime2(0) NN | Cuándo se pausó. |
| `fecha_fin` | datetime2(0) | Cuándo se reanudó. NULL = la pausa sigue abierta. |
| `motivo` | nvarchar(255) | Motivo opcional. |
| `ubicacion_lat/lng` | decimal(9,6) | Dónde se pausó. |

**Índices:** `uq_viaje_pausa_viaje_id_abierta` (índice único **filtrado** `WHERE fecha_fin IS NULL`: una sola pausa abierta por viaje).
**Reglas:** solo una pausa abierta a la vez; las pausas no se enciman y deben caer dentro del viaje; al finalizar el viaje se cierra la pausa abierta.

### 11.3. `punto_ruta`

**Para qué la usamos:** guardar los **puntos GPS crudos** que el celular captura durante el viaje. Es la fuente de verdad de la ruta: nunca se modifica.

**Quién la usa:**
- API `POST /api/viajes/{id}/puntos-ruta` (lotes de hasta 1000, `viaje.registrar`; reenviar un lote no duplica puntos), `GET …/puntos-ruta` (`viaje.ver_detalle`), `DELETE /api/puntos-ruta/{id}` (`viaje.eliminar`).
- App: el rastreo GPS en segundo plano los guarda en el celular y los sube por lotes.

| Columna | Tipo | Descripción |
|---|---|---|
| `punto_ruta_id` | binary(16) PK | Identificador (lo genera el celular: evita duplicados al reenviar). |
| `empresa_id` | binary(16) NN | Empresa. |
| `viaje_id` | binary(16) NN, FK → `viaje` | Viaje. |
| `latitud`, `longitud` | decimal(9,6) NN | Posición. |
| `altitud` | decimal(7,2) | Metros sobre el nivel del mar. |
| `velocidad` | decimal(6,2) | Velocidad instantánea (m/s). Solo se usa para descartar puntos erróneos. |
| `precision_metros` | decimal(6,2) | Radio de error del GPS (los de baja precisión se descartan al procesar). |
| `timestamp_captura` | datetime2(0) NN | Hora del celular. |
| `fecha_recepcion` | datetime2(0) | Hora del servidor. |

**Índices:** `uq_punto_ruta_viaje_id_timestamp_captura` (**único**: un punto por viaje y momento de captura; también sirve para leer la ruta en orden).
**Reglas:** un lote trae hasta 1000 puntos y es idempotente: los puntos ya guardados se ignoran. Si dos envíos del mismo lote chocan (índice único o interbloqueo de SQL Server, error 1205), la API vuelve a leer y reintenta hasta 4 veces; si aun así no puede, responde **503 con `Retry-After`** y la app lo reintenta sola. Los puntos que caen dentro de una pausa se descartan.

### 11.4. `ruta_procesada`

**Para qué la usamos:** guardar el **resumen calculado** de la ruta para no recalcularlo en cada consulta: la línea simplificada para pintar el mapa, los km por GPS contra los del odómetro (alerta si no cuadran), tiempos, velocidades, litros y rendimiento (km/L).

**Quién la usa:**
- API `GET /api/viajes/{id}/ruta-procesada` y `/mapa` (`viaje.ver_detalle`), `POST …/recalcular` (`viaje.ver_todos`), `GET /api/rutas-procesadas/alertas` (`viaje.ver_todos`, `auditoria.ver`); reportes de la flota (km GPS).
- App: **mapa del historial** y del detalle del viaje; **Reportes**.

| Columna | Tipo | Descripción |
|---|---|---|
| `ruta_procesada_id` | binary(16) PK | Identificador. |
| `empresa_id` | binary(16) NN | Empresa. |
| `viaje_id` | binary(16) NN, FK → `viaje`, único | Viaje (1:1). |
| `puntos_recibidos`, `puntos_descartados` | int | Limpieza de los puntos. |
| `distancia_gps_km` | decimal(10,3) | Km según el GPS. |
| `tiempo_movimiento_seg`, `tiempo_detenido_seg` | int | Tiempos. |
| `velocidad_promedio_kmh`, `velocidad_maxima_kmh` | decimal(6,2) | Velocidades. |
| `distancia_odometro_km` | decimal(10,2) | Km según el odómetro. |
| `diferencia_km`, `diferencia_porcentaje` | decimal | GPS contra odómetro. |
| `alerta_kilometraje` | bit | La diferencia es grande (más de 10 % y más de 2 km): conviene revisar. |
| `litros_cargados` | decimal(8,2) | Suma de litros del viaje. |
| `rendimiento_km_por_litro` | decimal(6,2) | km/L (uso interno y reportes). |
| `polyline` | nvarchar(max) | Ruta simplificada (Douglas-Peucker, formato Google Polyline) para el mapa. |
| `version_algoritmo` | nvarchar(20) NN | Versión del cálculo (para recalcular si cambia). |
| `fecha_proceso` | datetime2(0) NN | Cuándo se calculó. |

**Reglas:** se recalcula sola (notificación MediatR `RutaViajeModificadaNotification`) al finalizar, interrumpir o sincronizar un viaje, al llegar puntos o cargas a un viaje cerrado y al corregir kilometraje o litros.

---

## 12. Combustible

### 12.1. `carga_combustible`

**Para qué la usamos:** registrar **cada carga de gasolina** de un viaje con sus litros, el monto pagado y la **foto del ticket**. Es la base del gasto y del consumo: el consumo de un periodo es la suma de los litros cargados.

**Quién la usa:**
- API `/api/cargas-combustible`: registrar (`carga.registrar`), editar (`carga.editar`), eliminar (`carga.eliminar`), consultar por viaje (`viaje.ver_detalle`, `auditoria.ver`).
- App: formulario **Registrar carga** en el viaje en curso (funciona sin red, con foto del ticket), lista de cargas en el **detalle del viaje** (ver recibo), **Reportes** (litros y gasto).

| Columna | Tipo | Descripción |
|---|---|---|
| `carga_combustible_id` | binary(16) PK | Identificador (lo genera el celular). |
| `empresa_id` | binary(16) NN | Empresa. |
| `viaje_id` | binary(16) NN, FK → `viaje` | Viaje en el que se cargó. |
| `centro_costo_id` | binary(16), FK compuesta → `centro_costo` | A qué área se carga el gasto. |
| `litros` | decimal(8,2) | Litros (dato principal). |
| `monto` | decimal(10,2) | Importe pagado. |
| `foto_comprobante` | nvarchar(255) NN | Llave en MinIO del ticket (obligatorio). |
| `fecha_subida_comprobante` | datetime2(0) | Cuándo llegó la foto. NULL = los datos llegaron pero la foto todavía no. |
| `fecha_carga` | datetime2(0) NN | Cuándo se cargó (hora del celular). |
| `ubicacion_lat/lng` | decimal(9,6) | Dónde se cargó. |
| `corregido` | bit | Se corrigieron litros o monto (detalle en `auditoria_evento`). |
| `fecha_recepcion` | datetime2(0) | Cuándo llegó al servidor. |

**Reglas:** editar o eliminar una carga ya enviada es una **corrección**: pide motivo y queda en la auditoría; con el viaje cerrado además se necesita `viaje.corregir_cerrado`. Los litros no pueden superar la capacidad del tanque. Al corregir o **eliminar** una carga, la foto del ticket **se conserva** en MinIO (es evidencia); su llave queda en el evento de auditoría.

---

## 13. Notificaciones

### 13.1. `notificacion`

**Para qué la usamos:** la **bandeja de avisos** de cada empleado. Aunque el push no llegue, el aviso queda guardado y se puede consultar.

| Tipo | Cuándo se crea | Quién la recibe |
|---|---|---|
| `nueva_solicitud` | Alguien solicita un carro. | Quien tenga `solicitud.aprobar`. |
| `resultado_solicitud` | Una solicitud se aprueba, rechaza o cancela. | El solicitante. |
| `cambio_estatus_forzado` | Alguien cambia el estado de un carro en uso. | El operador que lo tenía. |
| `reporte_mantenimiento` | El operador reporta una falla del carro. | Quien tenga `solicitud.aprobar`. |

**Quién la usa:**
- API `/api/notificaciones` (consultar, marcar como leída, contar no leídas: autoservicio; enviar manual: `notificacion.enviar`).
- App: **campana** de Inicio (contador de respuestas nuevas) y apertura de la pantalla correcta al tocar un push.

| Columna | Tipo | Descripción |
|---|---|---|
| `notificacion_id` | binary(16) PK | Identificador. |
| `empresa_id` | binary(16) NN | Empresa. |
| `empleado_destinatario_id` | binary(16) NN, FK → `empleado` | A quién va. |
| `tipo` | varchar + CHECK (`nueva_solicitud`,`resultado_solicitud`,`cambio_estatus_forzado`,`reporte_mantenimiento`) NN | Tipo de aviso. |
| `referencia_id` | binary(16) | Registro relacionado (ej. la solicitud). Sin FK porque depende del tipo. |
| `mensaje` | nvarchar(255) | Texto. |
| `leida` | bit | Si ya la leyó. |
| `fecha_envio` | datetime2(0) | Cuándo se creó. |

### 13.2. `outbox_mensaje`

**Para qué la usamos:** implementar el **patrón Outbox**: el mensaje push se guarda en la **misma transacción** que el cambio de negocio (por ejemplo, aprobar una solicitud). Así nunca se pierde un push ni se manda uno de algo que no se guardó. Un worker lo envía después.

**Quién la usa:**
- `OutboxWorker` (cada 5 s): toma los pendientes con `WITH (UPDLOCK, READPAST, ROWLOCK)` (varias instancias de la API no envían el mismo mensaje), los envía por Firebase a los dispositivos activos y actualiza el estado.
- API `/api/outbox` (`outbox.gestionar`): ver y reintentar los fallidos.

```text
pendiente ──► procesando ──► enviado
                          ──► fallido (reintentos con espera creciente)
```

| Columna | Tipo | Descripción |
|---|---|---|
| `outbox_mensaje_id` | binary(16) PK | Identificador. |
| `empresa_id` | binary(16) NN | Empresa. |
| `tipo` | nvarchar(100) NN | Tipo de mensaje (ej. resultado de solicitud). |
| `agregado_id` | binary(16) NN | Registro de negocio que lo originó. |
| `payload` | nvarchar(max) (JSON) NN | Datos del push (título, cuerpo, destino). |
| `estado` | varchar + CHECK (`pendiente`,`procesando`,`enviado`,`fallido`) NN | Estado del envío. |
| `intentos` | int | Cuántas veces se intentó. |
| `proximo_intento` | datetime2(0) NN | Cuándo se vuelve a intentar. |
| `ultimo_error` | nvarchar(500) | Último error de Firebase. |
| `fecha_creacion` | datetime2(0) NN | Cuándo se creó. |
| `fecha_procesado` | datetime2(0) | Cuándo se envió. |

**Índices:** `ix_outbox_mensaje_estado_proximo_intento` (lo que consulta el worker).
**Reglas:** tiene filtro por empresa y Row-Level Security como las tablas de negocio (antes era una tabla exenta). El worker corre sin usuario, así que ve todas las empresas.

---

## 14. Auditoría y trazabilidad

La auditoría **no duplica** viajes ni cargas: la información operativa se queda en sus tablas y la auditoría guarda los **eventos** sobre esos registros y las **revisiones** que hace un responsable.

| Parte | Qué hace | Dónde |
|---|---|---|
| A. Historial de cambios | Quién creó, modificó, aprobó, rechazó o corrigió algo, cuándo y qué cambió. | `auditoria_evento` |
| B. Revisión de combustible y alertas | Reúne viajes, cargas, comprobantes, kilometrajes y rutas, y muestra alertas. | Se calcula al consultar (sin tabla) |
| C. Revisiones | Un responsable revisa un viaje o un periodo y deja el resultado. | `revision_auditoria` |
| D. Reportes de la flota | Km, viajes, cargas, litros y gasto por carro, en JSON, PDF o Excel. | Se calcula al consultar (sin tabla) |

### 14.1. `auditoria_evento`

**Para qué la usamos:** la **bitácora** de cambios. Responde "¿quién cambió esto, cuándo, de qué valor a cuál y por qué?".

**Quién la usa:**
- El `AuditoriaInterceptor` de EF Core la escribe **solo** en cada `SaveChanges`, en la misma transacción que el cambio.
- API `GET /api/auditoria/eventos` (`auditoria.ver`).

| Columna | Tipo | Descripción |
|---|---|---|
| `auditoria_evento_id` | binary(16) PK | Identificador. |
| `empresa_id` | binary(16) | Empresa del registro. Si el registro no tiene empresa (asignaciones y privilegios de roles), la de quien hizo el cambio. NULL solo en acciones de la plataforma; esos eventos solo los ve la plataforma. |
| `usuario_id` | binary(16) | Quién hizo la acción (del token). NULL si fue un proceso automático. |
| `accion` | varchar + CHECK (`crear`,`actualizar`,`eliminar`,`aprobar`,`rechazar`,`cancelar`,`cambiar_estado`,`corregir`) NN | Qué se hizo. |
| `entidad` | nvarchar(60) NN | Tabla afectada (viaje, carga, carro...). |
| `entidad_id` | binary(16) | Registro afectado. |
| `valores_anteriores` | nvarchar(max) (JSON) | Valores antes del cambio (solo los campos que cambiaron). |
| `valores_nuevos` | nvarchar(max) (JSON) | Valores después del cambio. |
| `motivo` | nvarchar(500) | Justificación (obligatoria en correcciones, rechazos y bajas). |
| `origen` | varchar + CHECK (`movil`,`web`,`sistema`) NN | De dónde vino (header `X-Origen`). |
| `fecha_hora` | datetime2(0) | Hora del servidor. |

**Reglas:**
- **Solo inserción:** no hay endpoints para editarla ni borrarla y, en producción, el login de la API tiene `DENY UPDATE, DELETE` sobre la tabla (migración `BitacoraSoloInsercion` y `crear-logins.sql`). Aunque alguien tomara control de la API, no podría borrar su rastro.
- Nunca guarda contraseñas, hashes ni tokens (`password_hash`, `token_fcm`, `token_hash` se enmascaran).
- Tiene filtro por empresa y Row-Level Security: un auditor solo ve el historial de su empresa.
- Los borrados en cascada (puntos, pausas, ruta procesada, asignaciones de roles, sesiones, dispositivos) no generan un evento por fila; queda el evento del registro padre.

### 14.2. `revision_auditoria`

**Para qué la usamos:** que un responsable deje constancia de que **revisó** un viaje, o las cargas de un carro en un periodo, y con qué resultado. Revisar no es aprobar: es un control posterior.

**Quién la usa:** API `/api/auditoria/revisiones` (consultar: `auditoria.ver`; crear y registrar resultado: `auditoria.revisar`), `GET /api/auditoria/revision-combustible` (alertas calculadas).

| Columna | Tipo | Descripción |
|---|---|---|
| `revision_auditoria_id` | binary(16) PK | Identificador. |
| `empresa_id` | binary(16) NN | Empresa. |
| `viaje_id` | binary(16), FK → `viaje` | Alcance "un viaje". |
| `carro_id`, `periodo_desde`, `periodo_hasta` | binary(16), date, date | Alcance "un carro en un periodo". |
| `empleado_revisor_id` | binary(16) NN, FK → `empleado` | Quién revisó. |
| `estado_revision` | varchar + CHECK (`pendiente_informacion`,`revisado`,`con_observaciones`) NN | Resultado. |
| `observaciones` | nvarchar(1000) | Comentarios. |
| `fecha_revision` | datetime2(0) | Cuándo se revisó. |
| `fecha_cierre` | datetime2(0) | Cuándo se cerró. NULL = sigue abierta. |

### 14.3. Alertas calculadas (sin tabla)

| Validación | Qué detecta | Cómo se calcula |
|---|---|---|
| Comprobante pendiente | Cargas cuya foto no ha llegado. | `carga_combustible.fecha_subida_comprobante IS NULL` |
| Kilometraje inconsistente | Final menor que el inicial, o un viaje que no empieza donde terminó el anterior. | Comparación de `kilometraje_inicial/final` por carro. |
| Kilometraje contra GPS | El odómetro declara muchos más km que la ruta. | `ruta_procesada.alerta_kilometraje = true` |
| Cambios posteriores | Viajes o cargas corregidos. | `corregido = true` (+ `auditoria_evento`). |
| Viaje interrumpido | Un viaje se cerró antes de tiempo. | `viaje.estado = 'interrumpido'` |
| Carga inusual | Más litros de los que caben en el tanque. | `litros > carro.capacidad_tanque` |

Una alerta no significa fraude ni error: solo indica que alguien debería revisar el registro.

### 14.4. Reportes de la flota (sin tabla)

`GET /api/reportes/flota` (JSON), `/pdf` y `/excel` (privilegio `auditoria.ver`) leen `carro`, `viaje`, `carga_combustible` y `ruta_procesada` y calculan por carro: viajes, km recorridos (odómetro), km GPS, cargas, litros, gasto, km/L y costo por km. La app los muestra en la pestaña **Reportes** y comparte el PDF o Excel que genera la API.

---

## 15. Resumen de relaciones

```text
EMPRESA (raíz del tenant)
    ├──< CORPORATIVO ──< CORPORATIVO_DIVISION >── DIVISION >── EMPRESA
    ├──< CENTRO_COSTO (opcionalmente con corporativo y división ligados)
    ├──< ROL (propios; los globales tienen empresa_id NULL)
    ├──< USUARIO (empresa_id; NULL = plataforma)
    │       ├──< SESION_USUARIO
    │       └──< USUARIO_ROL >── ROL ──< ROL_PRIVILEGIO >── PRIVILEGIO
    ├──< EMPLEADO ─── 1:1 ─── USUARIO (misma empresa)
    │       ├──< DISPOSITIVO_EMPLEADO
    │       └──< NOTIFICACION (destinatario)
    ├──< CARRO
    │       ├──< CAMBIO_ESTATUS_CARRO (empleado, viaje afectado)
    │       └──< SOLICITUD_RESERVA (solicitante, confirmador)
    │                   └──< VIAJE (operador, centro de costo)
    │                          ├──< VIAJE_PAUSA
    │                          ├──< PUNTO_RUTA
    │                          ├─── RUTA_PROCESADA (1:1)
    │                          └──< CARGA_COMBUSTIBLE (centro de costo)
    ├──< OUTBOX_MENSAJE
    ├──< AUDITORIA_EVENTO
    └──< REVISION_AUDITORIA (viaje o carro + periodo, revisor)
```

Todas las llaves foráneas son `ON DELETE RESTRICT`, salvo las de `CASCADE`: `usuario_rol` y `sesion_usuario` (al borrar el usuario), `usuario_rol` y `rol_privilegio` (al borrar el rol o el privilegio), `dispositivo_empleado` (al borrar el empleado) y `punto_ruta`, `viaje_pausa` y `ruta_procesada` (al borrar el viaje).

---

## 16. Reglas de integridad multi-tenant

Las relaciones de negocio conservan siempre el mismo `empresa_id`: se validan con `(empresa_id, entidad_id)` y no solo con `entidad_id`. Aplica a:

- Corporativos y divisiones → sus ligas (`corporativo_division`) y los centros de costo.
- Solicitudes → vehículos y empleados (solicitante y confirmador).
- Viajes → vehículos, solicitudes, empleados y centro de costo.
- Pausas, puntos de ruta, ruta procesada y cargas → viajes.
- Cargas → centro de costo.
- Cambios de estado → vehículos, empleados y viajes.
- Dispositivos y notificaciones → empleados.
- Revisiones de auditoría → viajes, vehículos y empleados (revisor).

Donde una FK compuesta no alcanza (porque una columna admite NULL), lo cubre la Row-Level Security: **empleado ↔ usuario** (misma empresa o ninguna), **usuario_rol** y **rol_privilegio** (nunca roles globales desde una empresa) y **sesion_usuario** (por el usuario dueño).

**Unicidades:** las placas son únicas por empresa; el correo y el token de Firebase son únicos en todo el sistema. Si el valor repetido es de otra empresa, la API responde 409 sin decir el valor ni de quién es.

---

## 17. Cómo se escribe en la BD desde la API

1. El controlador recibe la petición y la manda por MediatR (`_sender.Send(command)`).
2. El handler usa `IUnitOfWork` (repositorios de EF Core, con el filtro por empresa) y las reglas de la entidad de dominio.
3. Al abrir la conexión, `ContextoSesionSqlInterceptor` manda la empresa de la petición (`SESSION_CONTEXT`) para la Row-Level Security.
4. `SaveChangesAsync` guarda todo en **una transacción**; antes de guardar, `AislamientoEmpresaInterceptor` revisa que nada toque otra empresa (403), y en esa misma transacción:
   - el `AuditoriaInterceptor` escribe `auditoria_evento`;
   - si hay push, se escribe `outbox_mensaje`.
5. Si SQL Server rechaza por un índice único responde 409; si elige la petición como víctima de un interbloqueo (1205), las operaciones que lo soportan reintentan y, si no, responde 503 con `Retry-After`.
6. Si se subió un archivo a MinIO y la transacción falla, el archivo se borra (`ArchivoTransaccion`).
7. Las migraciones se aplican al arrancar (`MigradorBaseDatos`, con el login `apigasoline_migrador`) o con `dotnet ef database update`. Para revisar que el modelo y las migraciones coinciden: `dotnet ef migrations has-pending-model-changes --project APIGasoline.Infrastructure --startup-project APIGasoline`.

---

## 18. Trazabilidad con historias de usuario

| Historia | Tablas y campos |
|---|---|
| HU-ADM-01 Alta de empresa | `empresa` (`activo`), `corporativo`, `division`, `corporativo_division` |
| HU-ADM-02 Alta de empleado | `usuario` (`empresa_id`), `empleado`, `usuario_rol` |
| HU-ADM-03 Edición de empleado (con log) | `auditoria_evento` |
| HU-LOG-01 Licencia en primer login | `empleado.foto_licencia`, `empleado.fecha_carga_licencia` |
| HU-AST-01 Alta de carro | `carro` |
| HU-AST-02 Edición de carro (trazada) | `carro`, `auditoria_evento` |
| HU-AST-03 Baja de carro | `carro.dado_de_baja`, `fecha_baja`, `motivo_baja` |
| HU-RES-01 / 02 Reserva y confirmación | `solicitud_reserva` (`motivo_solicitud`, `motivo_resolucion`) |
| HU-USO-01 Iniciar viaje (Strava) | `viaje` (`centro_costo_id`), `punto_ruta` |
| Pausar / reanudar viaje | `viaje_pausa` |
| HU-USO-02 Finalizar viaje | `viaje`, `ruta_procesada` |
| HU-USO-03 Carga de combustible | `carga_combustible` (`centro_costo_id`) |
| HU-USO-04 Liberar el carro | `solicitud_reserva` (`finalizada`, `fecha_liberacion`, `observaciones_liberacion`), `cambio_estatus_carro` |
| HU-REP-01 / 02 Consulta y reportes | `viaje`, `ruta_procesada`, `carga_combustible`, `revision_auditoria` (reportes de la flota en PDF / Excel) |
| HU-EST-01 Cambio de estatus por un responsable | `cambio_estatus_carro`, `viaje` (`interrumpido`) |
| HU-EST-02 Operador libera o reporta falla | `cambio_estatus_carro` (`tipo_motivo`, `foto_evidencia`) |
| HU-NOT-01 / 02 / 03 Notificaciones | `notificacion`, `outbox_mensaje`, `dispositivo_empleado` |
| HU-NFR-04 Base local offline | UUID generados por la app, `fecha_recepcion` |
| Sesiones y cierre remoto | `sesion_usuario` |

---

## 19. Historial de versiones

| Versión | Cambios principales |
|---|---|
| 1 | Modelo inicial: empresa, empleado, carro, reserva, viaje, ruta, combustible, notificaciones. |
| 2 | Corporativo, división y centro de costo; convención `entidad_id`; tablas en singular; ubicación en cargas; ruta procesada. |
| 3 | Llaves UUID v7 en `binary(16)`; login contra `usuario` con `password_hash`; roles globales o por empresa; dispositivos para push (FCM); patrón Outbox; llaves de archivo en MinIO. |
| 4 | Auditoría y trazabilidad (`auditoria_evento`, `revision_auditoria`); `fecha_subida_comprobante`; fotos del tablero; `corregido`; `tipo_motivo` y foto en cambios de estado; cierre de reserva; baja de carro; empresa activa; fecha de carga de licencia; `fecha_recepcion`. |
| 5 | RBAC listo para la app: `privilegio.clave` única (`modulo.accion`), `modulo`, `ambito` (plataforma / empresa); `rol.empresa_clave` para nombres únicos también en roles globales. |
| 6 | `centro_costo_id` en `viaje` y `carga_combustible` (FK compuesta, misma empresa). |
| 7 | `viaje_pausa`: pausar y reanudar un viaje en curso. |
| 8 | `solicitud_reserva.motivo_solicitud`: para qué necesita el carro el solicitante. |
| 9 | `carro.tipo_vehiculo`: carro, moto, camioneta o camión (default `carro`). Migración `20261030120000_TipoVehiculo`. |
| 10 | `sesion_usuario`: sesiones con refresh token rotativo (migración `SesionesUsuario`). |
| 11 | **Cambio de motor a SQL Server 2022** (migración `InicialSqlServer`; se elimina `rol.empresa_clave`). `usuario.empresa_id`. **Row-Level Security** (`SeguridadPorFilas`). **Estructura por empresa** (`EstructuraOrganizacional`): corporativo y división con `empresa_id`, liga `corporativo_division`, `centro_costo.corporativo_id` / `division_id`; `empresa` deja de tener corporativo y división. Motivo de sesión `empresa_desactivada` (`EmpresaDesactivada`). Índices únicos de concurrencia (`IndicesUnicosConcurrencia`): un viaje en curso por carro, una pausa abierta por viaje, un punto por viaje y momento. |
| 12 | Aislamiento completo (18-nov-2026): `auditoria_evento`, `outbox_mensaje` y `sesion_usuario` entran a la RLS (`AislamientoTablasTecnicas`); bitácora de solo inserción para la API (`BitacoraSoloInsercion`); empleado y usuario de la misma empresa (`EmpleadoUsuarioMismaEmpresa`); placas únicas por empresa (`PlacasUnicasPorEmpresa`). |
| 13 | Conflictos entre celulares (23-nov-2026): `carro.fecha_edicion` (migración `CarroFechaEdicion`); al editar un carro gana el cambio más reciente (409 `CAMBIO_MAS_RECIENTE`). |

---

## 20. Consideraciones

- El núcleo del modelo son `viaje`, `viaje_pausa`, `punto_ruta`, `ruta_procesada` y `carga_combustible`; la auditoría y los reportes se apoyan en ellos sin duplicar datos.
- `empresa_id` es el identificador del tenant. Las llaves foráneas compuestas garantizan que las relaciones no crucen empresas, y la Row-Level Security impide que una conexión lea o escriba datos de otra empresa aunque la consulta se salte la API.
- Los identificadores son UUID v7 generados por la aplicación, lo que permite crear registros sin conexión y reenviarlos sin duplicarlos.
- Los puntos GPS y el historial de `auditoria_evento` nunca se modifican; la bitácora tampoco se puede borrar con el login de la API.
- Los datos capturados por el operador sí pueden corregirse, pero siempre con motivo y quedando registrados en `auditoria_evento`.
- **Ampliaciones posibles:** checklist de entrega del carro (`inspeccion_vehiculo`), seguimiento de percances (`percance`), correcciones con aprobación formal, alertas marcables como atendidas, kilometraje al cargar (rendimiento real) y una restricción en BD para una sola reserva aprobada por carro.

---

## 21. DBML

Modelo actual (versión 12, SQL Server 2022). Se puede pegar en [dbdiagram.io](https://dbdiagram.io) para ver el diagrama. Los tipos son los reales de SQL Server; los enums son `varchar` con `CHECK`.

```dbml
// ============================================================
// BASE DE DATOS — APP DE COMBUSTIBLE (APIGasoline)
// Motor: SQL Server 2022. Tipos reales del esquema (snapshot de EF Core, migración CarroFechaEdicion).
// Todas las llaves son binary(16) con UUID v7 en orden RFC 4122 (GuidBinarioConverter).
// Marcas: 🏢 fase 8 (estructura por empresa) · 🔑 sesiones · 🛡️ aislamiento multiempresa (A005–A009, N001–N006)
// ============================================================


// ============================
// USUARIO
// ============================

Table usuario {
  usuario_id binary(16) [primary key, note: 'UUID v7 generado por la app.']
  empresa_id binary(16) [note: '🏢 Empresa dueña de la cuenta. NULL = Administrador de plataforma. Nunca pasa a otra empresa.']
  email nvarchar(150) [not null, unique, note: 'Único en TODO el sistema: el login es solo con correo.']
  password_hash nvarchar(255) [not null, note: 'PBKDF2. Nunca en texto plano.']
  estado varchar(8) [not null, default: 'activo', note: "CHECK: 'activo' | 'inactivo'. Un usuario inactivo no inicia sesión."]
  fecha_registro datetime2(0) [default: `SYSDATETIME()`]

  indexes {
    email [unique, name: 'uq_usuario_email']
    empresa_id [name: 'ix_usuario_empresa_id']
  }

  Note: 'Credenciales de acceso. 🛡️ A007: si el usuario tiene empleado, su empresa debe ser la del empleado (o NULL). Lo exige la RLS (rls.fn_usuario_escribible).'
}


// ============================
// ROL
// ============================

Table rol {
  rol_id binary(16) [primary key]
  empresa_id binary(16) [note: 'NULL = rol global (plataforma). Con valor = rol exclusivo de esa empresa.']
  nombre nvarchar(100) [not null]
  descripcion nvarchar(255)
  activo bit [not null, default: 1]

  indexes {
    empresa_id [name: 'ix_rol_empresa_id']
    (empresa_id, nombre) [unique, name: 'uq_rol_empresa_id_nombre', note: 'En SQL Server los NULL chocan entre sí: no hay dos roles globales con el mismo nombre. Ya no existe empresa_clave.']
  }

  Note: 'Rol de autorización. Los roles globales se LEEN desde cualquier empresa, pero solo la plataforma los modifica o asigna.'
}


// ============================
// PRIVILEGIO
// ============================

Table privilegio {
  privilegio_id binary(16) [primary key]
  clave nvarchar(100) [not null, unique, note: 'Código INMUTABLE modulo.accion (ej. carro.crear, viaje.ver_todos).']
  modulo nvarchar(50) [not null]
  nombre nvarchar(100) [not null, note: 'Solo texto visible.']
  descripcion nvarchar(255)
  ambito varchar(10) [not null, default: 'empresa', note: "CHECK: 'plataforma' | 'empresa'."]
  activo bit [not null, default: 1]

  indexes {
    clave [unique, name: 'uq_privilegio_clave']
    modulo [name: 'ix_privilegio_modulo']
  }

  Note: 'Catálogo de la plataforma (lo siembra la API). Única tabla sin aislamiento por empresa; un usuario de empresa nunca la modifica.'
}


// ============================
// USUARIO - ROL
// ============================

Table usuario_rol {
  usuario_rol_id binary(16) [primary key]
  usuario_id binary(16) [not null]
  rol_id binary(16) [not null]

  indexes {
    usuario_id [name: 'ix_usuario_rol_usuario_id']
    rol_id [name: 'ix_usuario_rol_rol_id']
    (usuario_id, rol_id) [unique, name: 'uq_usuario_rol_usuario_id_rol_id']
  }

  Note: 'N:M usuarios ↔ roles. RLS: se ven las de usuarios de la empresa; solo se escriben si usuario Y rol son de la empresa. Techo: solo asigna un rol quien tiene todos sus privilegios.'
}


// ============================
// ROL - PRIVILEGIO
// ============================

Table rol_privilegio {
  rol_privilegio_id binary(16) [primary key]
  rol_id binary(16) [not null]
  privilegio_id binary(16) [not null]

  indexes {
    rol_id [name: 'ix_rol_privilegio_rol_id']
    privilegio_id [name: 'ix_rol_privilegio_privilegio_id']
    (rol_id, privilegio_id) [unique, name: 'uq_rol_privilegio_rol_id_privilegio_id']
  }

  Note: 'N:M roles ↔ privilegios. Techo: solo pone o quita un privilegio quien lo tiene.'
}


// ============================
// 🔑 SESIÓN DE USUARIO
// ============================

Table sesion_usuario {
  sesion_usuario_id binary(16) [primary key]
  usuario_id binary(16) [not null, note: 'Al borrar el usuario se borran sus sesiones (CASCADE).']
  empresa_id binary(16) [note: 'Empresa del empleado al iniciar sesión. NULL si el usuario no tiene empleado. Sin FK.']
  token_hash char(64) [not null, unique, note: 'SHA-256 (hex) del refresh token vigente. Token de concurrencia.']
  token_hash_anterior char(64) [note: 'Hash del token rotado; si se reutiliza se revoca la sesión (robo).']
  plataforma varchar(7) [note: "CHECK: 'android' | 'ios' | 'web'."]
  nombre_dispositivo nvarchar(100)
  ip nvarchar(45)
  user_agent nvarchar(255)
  fecha_creacion datetime2(0) [not null]
  fecha_ultimo_uso datetime2(0) [not null]
  fecha_rotacion datetime2(0)
  expira_en datetime2(0) [not null, note: 'Expiración deslizante (30 días por defecto).']
  expira_absoluta_en datetime2(0) [not null, note: 'Tope desde el inicio de sesión (90 días por defecto).']
  fecha_revocacion datetime2(0) [note: 'NULL = activa.']
  motivo_revocacion varchar(25) [note: "CHECK: cierre_sesion, cerrada_por_usuario, cerrada_por_administrador, cambio_password, usuario_desactivado, empleado_dado_de_baja, empleado_reasignado, empresa_eliminada, reuso_detectado, acceso_revocado, limite_sesiones, empresa_desactivada."]
  revocada_por_usuario_id binary(16) [note: 'Quién la cerró. Sin FK.']

  indexes {
    token_hash [unique, name: 'uq_sesion_usuario_token_hash']
    token_hash_anterior [name: 'ix_sesion_usuario_token_hash_anterior']
    expira_en [name: 'ix_sesion_usuario_expira_en']
    (empresa_id, fecha_revocacion) [name: 'ix_sesion_usuario_empresa_id_fecha_revocacion']
    (usuario_id, fecha_revocacion, expira_en) [name: 'ix_sesion_usuario_usuario_id_fecha_revocacion_expira_en']
  }

  Note: 'Una fila por inicio de sesión (refresh token rotativo). 🛡️ A005: filtro de EF + RLS por el usuario dueño (rls.fn_usuario_de_la_empresa). 🛡️ A008: cerrar sesiones de otro exige tener todos sus privilegios.'
}


// ============================================================
// 🏢 EMPRESA — TENANT (raíz de la organización)
// ============================================================

Table empresa {
  empresa_id binary(16) [primary key]
  nombre nvarchar(150) [not null]
  activo bit [not null, default: 1, note: 'Inactiva: no inicia sesión ni renueva token; al desactivarla se revocan sus sesiones. Solo la plataforma la cambia.']
  eliminado bit [not null, default: 0, note: 'Borrado lógico (filtro global de EF).']
  fecha_registro datetime2(0) [default: `SYSDATETIME()`]

  Note: '🏢 Fase 8: la empresa es la raíz. Ya no tiene corporativo_id ni division_id; corporativos, divisiones y centros de costo cuelgan de ella.'
}


// ============================================================
// 🏢 CORPORATIVO
// ============================================================

Table corporativo {
  corporativo_id binary(16) [primary key]
  empresa_id binary(16) [not null]
  nombre nvarchar(150) [not null]
  activo bit [not null, default: 1]
  fecha_registro datetime2(0) [default: `SYSDATETIME()`]

  indexes {
    (empresa_id, corporativo_id) [unique, name: 'uq_corporativo_empresa_id_corporativo_id']
    (empresa_id, nombre) [unique, name: 'uq_corporativo_empresa_id_nombre']
  }

  Note: '🏢 Corporativo de UNA empresa (1:N desde empresa).'
}


// ============================================================
// 🏢 DIVISIÓN
// ============================================================

Table division {
  division_id binary(16) [primary key]
  empresa_id binary(16) [not null]
  nombre nvarchar(100) [not null]
  activo bit [not null, default: 1]
  fecha_registro datetime2(0) [default: `SYSDATETIME()`]

  indexes {
    (empresa_id, division_id) [unique, name: 'uq_division_empresa_id_division_id']
    (empresa_id, nombre) [unique, name: 'uq_division_empresa_id_nombre']
  }

  Note: '🏢 División de UNA empresa; se liga N:M con corporativos en corporativo_division.'
}


// ============================================================
// 🏢 CORPORATIVO - DIVISIÓN
// ============================================================

Table corporativo_division {
  corporativo_division_id binary(16) [primary key]
  empresa_id binary(16) [not null]
  corporativo_id binary(16) [not null]
  division_id binary(16) [not null]
  fecha_registro datetime2(0) [default: `SYSDATETIME()`]

  indexes {
    (corporativo_id, division_id) [unique, name: 'uq_corporativo_division_corporativo_id_division_id']
    (empresa_id, corporativo_id, division_id) [unique, name: 'uq_corporativo_division_empresa_id_corporativo_id_division_id']
    (empresa_id, division_id) [name: 'ix_corporativo_division_empresa_id_division_id']
  }

  Note: '🏢 Liga N:M corporativo ↔ división de la misma empresa (FK compuestas).'
}


// ============================================================
// CENTRO DE COSTO
// ============================================================

Table centro_costo {
  centro_costo_id binary(16) [primary key]
  empresa_id binary(16) [not null]
  corporativo_id binary(16) [note: '🏢 Opcional, de la misma empresa.']
  division_id binary(16) [note: '🏢 Opcional, de la misma empresa. Con corporativo, la pareja debe estar ligada.']
  nombre nvarchar(150) [not null]
  clave nvarchar(100) [not null]
  activo bit [not null, default: 1]
  fecha_registro datetime2(0) [default: `SYSDATETIME()`]

  indexes {
    empresa_id [name: 'ix_centro_costo_empresa_id']
    (empresa_id, centro_costo_id) [unique, name: 'uq_centro_costo_empresa_id_centro_costo_id', note: 'Llave alterna: la referencian viaje y carga_combustible.']
    (empresa_id, clave) [unique, name: 'uq_centro_costo_empresa_id_clave']
    (empresa_id, division_id) [name: 'ix_centro_costo_empresa_id_division_id']
    (empresa_id, corporativo_id, division_id) [name: 'ix_centro_costo_empresa_id_corporativo_id_division_id']
  }

  Note: 'Área a la que se carga el gasto de viajes y cargas.'
}


// ============================================================
// EMPLEADO
// ============================================================

Table empleado {
  empleado_id binary(16) [primary key]
  empresa_id binary(16) [not null]
  usuario_id binary(16) [not null, unique, note: '1:1 con usuario. 🛡️ A007: el usuario debe ser de la misma empresa o de ninguna (RLS rls.fn_empleado_escribible).']
  nombre_completo nvarchar(150) [not null]
  foto_perfil nvarchar(255) [note: 'Llave en MinIO: empresa/{empresa_id}/empleado/{empleado_id}/perfil/...']
  foto_licencia nvarchar(255) [note: 'Llave en MinIO: empresa/{empresa_id}/empleado/{empleado_id}/documento/...']
  fecha_carga_licencia datetime2(0) [note: 'NULL = licencia pendiente; no puede solicitar reservas.']
  eliminado bit [not null, default: 0, note: 'Borrado lógico (filtro global de EF).']
  fecha_alta datetime2(0) [default: `SYSDATETIME()`]

  indexes {
    empresa_id [name: 'ix_empleado_empresa_id']
    (empresa_id, empleado_id) [unique, name: 'uq_empleado_empresa_id_empleado_id']
    usuario_id [unique, name: 'uq_empleado_usuario_id']
  }

  Note: 'Datos de la persona ligada a un usuario. De este vínculo sale la empresa del token (empleado?.EmpresaId ?? usuario.EmpresaId).'
}


// ============================================================
// DISPOSITIVO DEL EMPLEADO (notificaciones push)
// ============================================================

Table dispositivo_empleado {
  dispositivo_empleado_id binary(16) [primary key]
  empresa_id binary(16) [not null]
  empleado_id binary(16) [not null]
  token_fcm nvarchar(512) [not null, unique, note: 'Token de Firebase. Único en todo el sistema. 🛡️ A006: el 409 ya no dice "de otra empresa".']
  plataforma varchar(7) [not null, note: "CHECK: 'android' | 'ios' | 'web'."]
  activo bit [not null, default: 1]
  fecha_registro datetime2(0) [not null, default: `SYSDATETIME()`]
  fecha_ultimo_uso datetime2(0)

  indexes {
    empresa_id [name: 'ix_dispositivo_empleado_empresa_id']
    (empresa_id, dispositivo_empleado_id) [unique, name: 'uq_dispositivo_empleado_empresa_id_dispositivo_empleado_id']
    (empresa_id, empleado_id) [name: 'ix_dispositivo_empleado_empresa_id_empleado_id']
    (empleado_id, activo) [name: 'ix_dispositivo_empleado_empleado_id_activo']
    token_fcm [unique, name: 'uq_dispositivo_empleado_token_fcm']
  }

  Note: 'Celulares de un empleado que reciben push.'
}


// ============================================================
// CARRO
// ============================================================

Table carro {
  carro_id binary(16) [primary key]
  empresa_id binary(16) [not null]
  marca nvarchar(80) [not null]
  modelo nvarchar(80) [not null]
  anio int
  color nvarchar(50)
  placas nvarchar(20) [not null, note: '🛡️ A006: únicas DENTRO de la empresa (antes en toda la BD). Dos empresas pueden registrar el mismo vehículo.']
  tipo_vehiculo varchar(9) [not null, default: 'carro', note: "CHECK: 'carro' | 'moto' | 'camioneta' | 'camion'. La app cambia el ícono."]
  foto_vehiculo nvarchar(255) [note: 'Llave en MinIO: empresa/{empresa_id}/carro/{carro_id}/foto/...']
  capacidad_tanque decimal(6,2)
  kilometraje_actual decimal(10,2) [not null, default: 0]
  estado varchar(16) [not null, default: 'disponible', note: "CHECK: 'disponible' | 'ocupado' | 'en_mantenimiento'. Token de concurrencia: dos aprobaciones simultáneas → la segunda recibe 409."]
  dado_de_baja bit [not null, default: 0, note: 'El historial de viajes se conserva.']
  fecha_baja datetime2(0)
  motivo_baja nvarchar(255)
  fecha_alta datetime2(0) [default: `SYSDATETIME()`]
  fecha_edicion datetime2(0) [note: 'v13 CarroFechaEdicion: hora (del celular) del último cambio guardado. Gana el cambio más reciente: uno anterior → 409 CAMBIO_MAS_RECIENTE.']

  indexes {
    empresa_id [name: 'ix_carro_empresa_id']
    (empresa_id, carro_id) [unique, name: 'uq_carro_empresa_id_carro_id']
    (empresa_id, placas) [unique, name: 'uq_carro_empresa_id_placas', note: '🛡️ Migración PlacasUnicasPorEmpresa (reemplaza uq_carro_placas).']
  }

  Note: 'Vehículo de una empresa.'
}


// ============================================================
// SOLICITUD DE RESERVA
// ============================================================

Table solicitud_reserva {
  solicitud_reserva_id binary(16) [primary key]
  empresa_id binary(16) [not null]
  carro_id binary(16) [not null]
  empleado_solicitante_id binary(16) [not null]
  motivo_solicitud nvarchar(255) [note: 'Para qué necesita el carro. La API lo exige en solicitudes nuevas.']
  fecha_solicitud datetime2(0) [default: `SYSDATETIME()`]
  estado varchar(10) [not null, default: 'pendiente', note: "CHECK: 'pendiente' | 'aprobada' | 'rechazada' | 'cancelada' | 'finalizada'."]
  empleado_confirmador_id binary(16) [note: 'Sale del token (EmpleadoActor), nunca del cuerpo de la petición.']
  fecha_resolucion datetime2(0)
  motivo_resolucion nvarchar(255) [note: 'Opcional al aprobar, obligatorio al rechazar.']
  fecha_liberacion datetime2(0)
  observaciones_liberacion nvarchar(500)

  indexes {
    empresa_id [name: 'ix_solicitud_reserva_empresa_id']
    (empresa_id, solicitud_reserva_id) [unique, name: 'uq_solicitud_reserva_empresa_id_solicitud_reserva_id']
    (empresa_id, carro_id) [name: 'ix_solicitud_reserva_empresa_id_carro_id']
    (empresa_id, carro_id, estado) [name: 'ix_solicitud_reserva_empresa_id_carro_id_estado']
    (empresa_id, empleado_solicitante_id) [name: 'ix_solicitud_reserva_empresa_id_empleado_solicitante_id']
    (empresa_id, empleado_confirmador_id) [name: 'ix_solicitud_reserva_empresa_id_empleado_confirmador_id']
  }

  Note: 'Solicitud de un empleado para usar un carro de su empresa. Una reserva aprobada puede tener varios viajes.'
}


// ============================================================
// VIAJE
// ============================================================

Table viaje {
  viaje_id binary(16) [primary key, note: 'UUID que puede generar el celular (Uuid.random, v4) para funcionar sin red.']
  empresa_id binary(16) [not null]
  carro_id binary(16) [not null]
  solicitud_reserva_id binary(16)
  empleado_operador_id binary(16) [not null]
  centro_costo_id binary(16) [note: 'Opcional, de la misma empresa y activo.']

  fecha_inicio datetime2(0) [not null, note: '🛡️ A001: fechas JSON con Z se pasan a hora local del servidor.']
  ubicacion_inicio_lat decimal(9,6)
  ubicacion_inicio_lng decimal(9,6)
  kilometraje_inicial decimal(10,2) [not null]
  foto_tablero_inicial nvarchar(255)

  fecha_fin datetime2(0)
  ubicacion_fin_lat decimal(9,6)
  ubicacion_fin_lng decimal(9,6)
  kilometraje_final decimal(10,2)
  foto_tablero_final nvarchar(255)
  distancia_recorrida decimal(10,2) [note: 'Según odómetro. La del GPS está en ruta_procesada.']

  estado varchar(12) [not null, default: 'en_curso', note: "CHECK: 'en_curso' | 'finalizado' | 'interrumpido'."]
  motivo_interrupcion nvarchar(255)
  corregido bit [not null, default: 0, note: 'Detalle en auditoria_evento.']
  fecha_recepcion datetime2(0) [default: `SYSDATETIME()`, note: 'Hora del servidor.']

  indexes {
    empresa_id [name: 'ix_viaje_empresa_id']
    (empresa_id, viaje_id) [unique, name: 'uq_viaje_empresa_id_viaje_id']
    carro_id [unique, name: 'uq_viaje_carro_id_en_curso', note: "Filtrado WHERE estado = 'en_curso': un solo viaje en curso por carro (F010)."]
    (empresa_id, carro_id) [name: 'ix_viaje_empresa_id_carro_id']
    (empresa_id, carro_id, fecha_inicio) [name: 'ix_viaje_empresa_id_carro_id_fecha_inicio']
    (empresa_id, centro_costo_id) [name: 'ix_viaje_empresa_id_centro_costo_id']
    (empresa_id, empleado_operador_id) [name: 'ix_viaje_empresa_id_empleado_operador_id']
    (empresa_id, solicitud_reserva_id) [name: 'ix_viaje_empresa_id_solicitud_reserva_id']
  }

  Note: 'Uso de un carro: km inicial/final, fotos del tablero y estado.'
}


// ============================================================
// PUNTO DE RUTA
// ============================================================

Table punto_ruta {
  punto_ruta_id binary(16) [primary key]
  empresa_id binary(16) [not null]
  viaje_id binary(16) [not null]
  latitud decimal(9,6) [not null]
  longitud decimal(9,6) [not null]
  precision_metros decimal(6,2) [note: 'Los de más de 50 m se descartan al procesar.']
  altitud decimal(7,2)
  velocidad decimal(6,2) [note: 'm/s.']
  timestamp_captura datetime2(0) [not null, note: 'Hora del celular (con offset, se guarda en hora local).']
  fecha_recepcion datetime2(0) [default: `SYSDATETIME()`]

  indexes {
    empresa_id [name: 'ix_punto_ruta_empresa_id']
    (empresa_id, punto_ruta_id) [unique, name: 'uq_punto_ruta_empresa_id_punto_ruta_id']
    (empresa_id, viaje_id) [name: 'ix_punto_ruta_empresa_id_viaje_id']
    (viaje_id, timestamp_captura) [unique, name: 'uq_punto_ruta_viaje_id_timestamp_captura', note: 'Un punto por momento (F010). Reenviar un lote no duplica.']
  }

  Note: 'Punto GPS crudo; nunca se modifica. 🛡️ N001: si dos lotes chocan (duplicado o interbloqueo 1205) la API reintenta hasta 4 veces y si no puede responde 503 + Retry-After.'
}


// ============================================================
// PAUSA DE VIAJE
// ============================================================

Table viaje_pausa {
  viaje_pausa_id binary(16) [primary key]
  empresa_id binary(16) [not null]
  viaje_id binary(16) [not null]
  fecha_inicio datetime2(0) [not null]
  fecha_fin datetime2(0) [note: 'NULL = el viaje está en pausa.']
  motivo nvarchar(255)
  ubicacion_lat decimal(9,6)
  ubicacion_lng decimal(9,6)

  indexes {
    empresa_id [name: 'ix_viaje_pausa_empresa_id']
    (empresa_id, viaje_id) [name: 'ix_viaje_pausa_empresa_id_viaje_id']
    (viaje_id, fecha_inicio) [name: 'ix_viaje_pausa_viaje_id_fecha_inicio']
    viaje_id [unique, name: 'uq_viaje_pausa_viaje_id_abierta', note: 'Filtrado WHERE fecha_fin IS NULL: una sola pausa abierta por viaje (F010).']
  }

  Note: 'Pausas de un viaje en curso. Los puntos GPS dentro de una pausa se descartan.'
}


// ============================================================
// RUTA PROCESADA
// ============================================================

Table ruta_procesada {
  ruta_procesada_id binary(16) [primary key]
  empresa_id binary(16) [not null]
  viaje_id binary(16) [not null, unique, note: '1:1 con viaje; al recalcular se actualiza la misma fila.']

  puntos_recibidos int [not null, default: 0]
  puntos_descartados int [not null, default: 0]

  distancia_gps_km decimal(10,3) [not null, default: 0]
  tiempo_movimiento_seg int [not null, default: 0]
  tiempo_detenido_seg int [not null, default: 0]
  velocidad_promedio_kmh decimal(6,2) [note: 'Uso interno.']
  velocidad_maxima_kmh decimal(6,2)

  distancia_odometro_km decimal(10,2)
  diferencia_km decimal(10,2)
  diferencia_porcentaje decimal(7,2)
  alerta_kilometraje bit [not null, default: 0, note: 'Diferencia > 10 % y > 2 km.']

  litros_cargados decimal(8,2) [not null, default: 0]
  rendimiento_km_por_litro decimal(6,2)

  polyline nvarchar(max) [note: 'Douglas-Peucker + Google Polyline.']

  version_algoritmo nvarchar(20) [not null]
  fecha_proceso datetime2(0) [not null, default: `SYSDATETIME()`]

  indexes {
    empresa_id [name: 'ix_ruta_procesada_empresa_id']
    (empresa_id, ruta_procesada_id) [unique, name: 'uq_ruta_procesada_empresa_id_ruta_procesada_id']
    (empresa_id, viaje_id) [name: 'ix_ruta_procesada_empresa_id_viaje_id']
    (empresa_id, alerta_kilometraje) [name: 'ix_ruta_procesada_empresa_id_alerta_kilometraje']
    viaje_id [unique, name: 'uq_ruta_procesada_viaje_id']
  }

  Note: 'Resumen calculado en el servidor a partir de punto_ruta y las cargas del viaje.'
}


// ============================================================
// CARGA DE COMBUSTIBLE
// ============================================================

Table carga_combustible {
  carga_combustible_id binary(16) [primary key, note: 'Lo puede generar el celular (UUID v4).']
  empresa_id binary(16) [not null]
  viaje_id binary(16) [not null]
  centro_costo_id binary(16) [note: 'Opcional, de la misma empresa.']
  litros decimal(8,2) [not null, note: 'No puede superar carro.capacidad_tanque.']
  monto decimal(10,2)
  foto_comprobante nvarchar(255) [not null, note: '🛡️ A002: al eliminar la carga la foto NO se borra (es evidencia).']
  fecha_carga datetime2(0) [not null]
  ubicacion_lat decimal(9,6)
  ubicacion_lng decimal(9,6)
  fecha_subida_comprobante datetime2(0) [note: 'NULL = el registro llegó pero la foto todavía no.']
  corregido bit [not null, default: 0]
  fecha_recepcion datetime2(0) [default: `SYSDATETIME()`]

  indexes {
    empresa_id [name: 'ix_carga_combustible_empresa_id']
    (empresa_id, carga_combustible_id) [unique, name: 'uq_carga_combustible_empresa_id_carga_combustible_id']
    (empresa_id, viaje_id) [name: 'ix_carga_combustible_empresa_id_viaje_id']
    (empresa_id, centro_costo_id) [name: 'ix_carga_combustible_empresa_id_centro_costo_id']
  }

  Note: 'Carga de combustible: litros, monto, ticket y ubicación.'
}


// ============================================================
// CAMBIO DE ESTATUS DEL CARRO
// ============================================================

Table cambio_estatus_carro {
  cambio_estatus_carro_id binary(16) [primary key]
  empresa_id binary(16) [not null]
  carro_id binary(16) [not null]
  empleado_id binary(16) [not null, note: 'Sale del token, no del cuerpo.']
  viaje_afectado_id binary(16)
  estatus_anterior varchar(16) [not null, note: "CHECK: 'disponible' | 'ocupado' | 'en_mantenimiento'."]
  estatus_nuevo varchar(16) [not null, note: "CHECK: 'disponible' | 'ocupado' | 'en_mantenimiento'."]
  tipo_motivo varchar(14) [note: "CHECK: liberacion, falla_mecanica, choque_o_golpe, servicio, emergencia, otro."]
  motivo nvarchar(255)
  foto_evidencia nvarchar(255)
  fecha_cambio datetime2(0) [default: `SYSDATETIME()`]
  fecha_recepcion datetime2(0) [default: `SYSDATETIME()`]

  indexes {
    empresa_id [name: 'ix_cambio_estatus_carro_empresa_id']
    (empresa_id, cambio_estatus_carro_id) [unique, name: 'uq_cambio_estatus_carro_empresa_id_cambio_estatus_carro_id']
    (empresa_id, carro_id) [name: 'ix_cambio_estatus_carro_empresa_id_carro_id']
    (empresa_id, empleado_id) [name: 'ix_cambio_estatus_carro_empresa_id_empleado_id']
    (empresa_id, tipo_motivo) [name: 'ix_cambio_estatus_carro_empresa_id_tipo_motivo']
    (empresa_id, viaje_afectado_id) [name: 'ix_cambio_estatus_carro_empresa_id_viaje_afectado_id']
  }

  Note: 'Bitácora de cambios de estado del carro; también registro de percances.'
}


// ============================================================
// NOTIFICACIÓN
// ============================================================

Table notificacion {
  notificacion_id binary(16) [primary key]
  empresa_id binary(16) [not null]
  empleado_destinatario_id binary(16) [not null]
  tipo varchar(22) [not null, note: "CHECK: nueva_solicitud, resultado_solicitud, cambio_estatus_forzado, reporte_mantenimiento."]
  referencia_id binary(16) [note: 'Sin FK (apunta a tablas distintas).']
  mensaje nvarchar(255)
  leida bit [not null, default: 0]
  fecha_envio datetime2(0) [default: `SYSDATETIME()`]

  indexes {
    empresa_id [name: 'ix_notificacion_empresa_id']
    (empresa_id, notificacion_id) [unique, name: 'uq_notificacion_empresa_id_notificacion_id']
    (empresa_id, empleado_destinatario_id) [name: 'ix_notificacion_empresa_id_empleado_destinatario_id']
    (empleado_destinatario_id, leida) [name: 'ix_notificacion_empleado_destinatario_id_leida']
  }

  Note: 'Bandeja de avisos. Al crearse, en la MISMA transacción se registra el push en outbox_mensaje.'
}


// ============================================================
// OUTBOX
// ============================================================

Table outbox_mensaje {
  outbox_mensaje_id binary(16) [primary key]
  empresa_id binary(16) [not null]
  tipo nvarchar(100) [not null, note: 'Ej.: notificacion.push']
  agregado_id binary(16) [not null, note: 'Sin FK.']
  payload nvarchar(max) [not null, note: 'CHECK ISJSON(payload) = 1.']
  estado varchar(10) [not null, default: 'pendiente', note: "CHECK: pendiente, procesando, enviado, fallido."]
  intentos int [not null, default: 0]
  proximo_intento datetime2(0) [not null, default: `SYSDATETIME()`]
  ultimo_error nvarchar(500)
  fecha_creacion datetime2(0) [not null, default: `SYSDATETIME()`]
  fecha_procesado datetime2(0)

  indexes {
    empresa_id [name: 'ix_outbox_mensaje_empresa_id']
    (empresa_id, outbox_mensaje_id) [unique, name: 'uq_outbox_mensaje_empresa_id_outbox_mensaje_id']
    (estado, proximo_intento) [name: 'ix_outbox_mensaje_estado_proximo_intento', note: 'El worker toma con WITH (UPDLOCK, READPAST, ROWLOCK).']
    agregado_id [name: 'ix_outbox_mensaje_agregado_id']
  }

  Note: 'Patrón Outbox. 🛡️ A005: filtro de EF + RLS por empresa_id (antes era tabla exenta).'
}


// ============================================================
// AUDITORÍA — HISTORIAL DE CAMBIOS
// ============================================================

Table auditoria_evento {
  auditoria_evento_id binary(16) [primary key]
  empresa_id binary(16) [note: '🛡️ A005: si el registro no tiene empresa (usuario_rol, rol_privilegio) se pone la del actor. NULL solo en acciones de plataforma, y esos eventos solo los ve la plataforma.']
  usuario_id binary(16) [note: 'Del token. NULL si fue un proceso automático.']
  accion varchar(14) [not null, note: "CHECK: crear, actualizar, eliminar, aprobar, rechazar, cancelar, cambiar_estado, corregir."]
  entidad nvarchar(60) [not null]
  entidad_id binary(16) [not null, note: 'Sin FK.']
  valores_anteriores nvarchar(max) [note: 'CHECK ISJSON. Solo lo que cambió.']
  valores_nuevos nvarchar(max) [note: 'CHECK ISJSON. Solo lo que cambió.']
  motivo nvarchar(500)
  origen varchar(7) [not null, note: "CHECK: 'movil' | 'web' | 'sistema'."]
  fecha_hora datetime2(0) [default: `SYSDATETIME()`]

  indexes {
    (empresa_id, entidad, entidad_id) [name: 'ix_auditoria_evento_empresa_id_entidad_entidad_id']
    (empresa_id, fecha_hora) [name: 'ix_auditoria_evento_empresa_id_fecha_hora']
    (usuario_id, fecha_hora) [name: 'ix_auditoria_evento_usuario_id_fecha_hora']
  }

  Note: 'Se inserta en la MISMA transacción que el cambio (AuditoriaInterceptor). Enmascara password_hash, token_fcm y token_hash. 🛡️ N004: SOLO INSERT para apigasoline_app (DENY UPDATE, DELETE; migración BitacoraSoloInsercion + crear-logins.sql). 🛡️ A005: filtro de EF + RLS.'
}


// ============================================================
// AUDITORÍA — REVISIONES Y OBSERVACIONES
// ============================================================

Table revision_auditoria {
  revision_auditoria_id binary(16) [primary key]
  empresa_id binary(16) [not null]

  viaje_id binary(16)
  carro_id binary(16)
  periodo_desde date
  periodo_hasta date

  empleado_revisor_id binary(16) [not null]
  fecha_revision datetime2(0) [default: `SYSDATETIME()`]
  estado_revision varchar(21) [not null, default: 'pendiente_informacion', note: "CHECK: pendiente_informacion, revisado, con_observaciones."]
  observaciones nvarchar(1000)
  fecha_cierre datetime2(0)

  indexes {
    empresa_id [name: 'ix_revision_auditoria_empresa_id']
    (empresa_id, revision_auditoria_id) [unique, name: 'uq_revision_auditoria_empresa_id_revision_auditoria_id']
    (empresa_id, viaje_id) [name: 'ix_revision_auditoria_empresa_id_viaje_id']
    (empresa_id, carro_id, periodo_desde) [name: 'ix_revision_auditoria_empresa_id_carro_id_periodo_desde']
    (empresa_id, estado_revision) [name: 'ix_revision_auditoria_empresa_id_estado_revision']
    (empresa_id, empleado_revisor_id) [name: 'ix_revision_auditoria_empresa_id_empleado_revisor_id']
  }

  Note: 'Revisión posterior. CHECK ck_revision_auditoria_alcance: viaje_id, o bien carro_id + periodo_desde + periodo_hasta.'
}


// ============================================================
// RELACIONES — SEGURIDAD
// ============================================================

Ref: usuario.empresa_id > empresa.empresa_id
Ref: usuario_rol.usuario_id > usuario.usuario_id [delete: cascade]
Ref: usuario_rol.rol_id > rol.rol_id [delete: cascade]
Ref: rol_privilegio.rol_id > rol.rol_id [delete: cascade]
Ref: rol_privilegio.privilegio_id > privilegio.privilegio_id [delete: cascade]
Ref: rol.empresa_id > empresa.empresa_id
Ref: sesion_usuario.usuario_id > usuario.usuario_id [delete: cascade]


// ============================================================
// RELACIONES — 🏢 ESTRUCTURA ORGANIZACIONAL
// ============================================================

Ref: corporativo.empresa_id > empresa.empresa_id
Ref: division.empresa_id > empresa.empresa_id
Ref: corporativo_division.(empresa_id, corporativo_id) > corporativo.(empresa_id, corporativo_id)
Ref: corporativo_division.(empresa_id, division_id) > division.(empresa_id, division_id)
Ref: centro_costo.empresa_id > empresa.empresa_id
Ref: centro_costo.(empresa_id, corporativo_id) > corporativo.(empresa_id, corporativo_id)
Ref: centro_costo.(empresa_id, division_id) > division.(empresa_id, division_id)
Ref: centro_costo.(empresa_id, corporativo_id, division_id) > corporativo_division.(empresa_id, corporativo_id, division_id)


// ============================================================
// RELACIONES — EMPRESA / TENANT
// ============================================================

Ref: empleado.empresa_id > empresa.empresa_id
Ref: carro.empresa_id > empresa.empresa_id
Ref: solicitud_reserva.empresa_id > empresa.empresa_id
Ref: viaje.empresa_id > empresa.empresa_id
Ref: punto_ruta.empresa_id > empresa.empresa_id
Ref: viaje_pausa.empresa_id > empresa.empresa_id
Ref: ruta_procesada.empresa_id > empresa.empresa_id
Ref: carga_combustible.empresa_id > empresa.empresa_id
Ref: cambio_estatus_carro.empresa_id > empresa.empresa_id
Ref: notificacion.empresa_id > empresa.empresa_id
Ref: dispositivo_empleado.empresa_id > empresa.empresa_id
Ref: outbox_mensaje.empresa_id > empresa.empresa_id
Ref: auditoria_evento.empresa_id > empresa.empresa_id
Ref: revision_auditoria.empresa_id > empresa.empresa_id


// ============================================================
// RELACIONES — EMPLEADO / USUARIO / DISPOSITIVOS
// ============================================================

// 1:1 — un usuario tiene un solo empleado (🛡️ A007: misma empresa, lo exige la RLS)
Ref: empleado.usuario_id - usuario.usuario_id

Ref: dispositivo_empleado.(empresa_id, empleado_id) > empleado.(empresa_id, empleado_id) [delete: cascade]


// ============================================================
// RELACIONES — SOLICITUD DE RESERVA
// ============================================================

Ref: solicitud_reserva.(empresa_id, carro_id) > carro.(empresa_id, carro_id)
Ref: solicitud_reserva.(empresa_id, empleado_solicitante_id) > empleado.(empresa_id, empleado_id)
Ref: solicitud_reserva.(empresa_id, empleado_confirmador_id) > empleado.(empresa_id, empleado_id)


// ============================================================
// RELACIONES — VIAJE / RUTA / COMBUSTIBLE
// ============================================================

Ref: viaje.(empresa_id, carro_id) > carro.(empresa_id, carro_id)
Ref: viaje.(empresa_id, solicitud_reserva_id) > solicitud_reserva.(empresa_id, solicitud_reserva_id)
Ref: viaje.(empresa_id, empleado_operador_id) > empleado.(empresa_id, empleado_id)
Ref: viaje.(empresa_id, centro_costo_id) > centro_costo.(empresa_id, centro_costo_id)

Ref: punto_ruta.(empresa_id, viaje_id) > viaje.(empresa_id, viaje_id) [delete: cascade]
Ref: viaje_pausa.(empresa_id, viaje_id) > viaje.(empresa_id, viaje_id) [delete: cascade]
Ref: ruta_procesada.(empresa_id, viaje_id) - viaje.(empresa_id, viaje_id) [delete: cascade]

Ref: carga_combustible.(empresa_id, viaje_id) > viaje.(empresa_id, viaje_id)
Ref: carga_combustible.(empresa_id, centro_costo_id) > centro_costo.(empresa_id, centro_costo_id)


// ============================================================
// RELACIONES — CAMBIOS DE ESTATUS
// ============================================================

Ref: cambio_estatus_carro.(empresa_id, carro_id) > carro.(empresa_id, carro_id)
Ref: cambio_estatus_carro.(empresa_id, empleado_id) > empleado.(empresa_id, empleado_id)
Ref: cambio_estatus_carro.(empresa_id, viaje_afectado_id) > viaje.(empresa_id, viaje_id)


// ============================================================
// RELACIONES — NOTIFICACIONES, AUDITORÍA Y TRAZABILIDAD
// ============================================================

Ref: notificacion.(empresa_id, empleado_destinatario_id) > empleado.(empresa_id, empleado_id)
Ref: auditoria_evento.usuario_id > usuario.usuario_id

Ref: revision_auditoria.(empresa_id, viaje_id) > viaje.(empresa_id, viaje_id)
Ref: revision_auditoria.(empresa_id, carro_id) > carro.(empresa_id, carro_id)
Ref: revision_auditoria.(empresa_id, empleado_revisor_id) > empleado.(empresa_id, empleado_id)

// Sin FK (referencias lógicas): outbox_mensaje.agregado_id, auditoria_evento.entidad_id,
// notificacion.referencia_id, sesion_usuario.empresa_id, sesion_usuario.revocada_por_usuario_id.
// Todas las FK son ON DELETE RESTRICT salvo las marcadas [delete: cascade].


// ============================================================
// 🛡️ AISLAMIENTO ENTRE EMPRESAS
// ============================================================

Note aislamiento_multiempresa {
'''
## Cuatro capas
1. Filtro global de EF (AppDbContext.AplicarFiltroPorEmpresa): un registro de otra empresa "no existe" (404).
   Todas las tablas lo tienen menos privilegio (catálogo).
2. Guardián de escrituras (AislamientoEmpresaInterceptor): 403 al crear, modificar o borrar filas de otra
   empresa o al cambiar empresa_id. Falla cerrado si una tabla no tiene regla. Lista Exentas: vacía.
3. Row-Level Security (política rls.aislamiento_empresa, SCHEMABINDING = ON): filtra y bloquea dentro de
   SQL Server aunque una consulta se salte EF. La API manda SESSION_CONTEXT en cada conexión:
   apigasoline.empresa_id (binary 16) y apigasoline.ve_todas (bit). Sin contexto no se ve ninguna fila.
4. FK compuestas (empresa_id, id): la BD rechaza un viaje de A que apunte a un carro de B.

## Funciones de la política
- rls.fn_misma_empresa(empresa_id): tablas con empresa_id, incluidas auditoria_evento y outbox_mensaje (🛡️ A005).
- rls.fn_rol_visible / fn_rol_privilegio_visible: roles propios + globales (globales solo lectura).
- rls.fn_usuario_de_la_empresa(usuario_id): usuario_rol (lectura) y sesion_usuario (🛡️ A005).
- rls.fn_asignacion_de_la_empresa / fn_rol_de_la_empresa: escritura de usuario_rol y rol_privilegio.
- rls.fn_empleado_escribible / fn_usuario_escribible (🛡️ A007): empleado y usuario de la misma empresa.

## Para consultar a mano (SSMS)
EXEC sys.sp_set_session_context N'apigasoline.ve_todas', 1;

## Migraciones (🛡️ A009)
Corren sin SESSION_CONTEXT: un UPDATE/DELETE/INSERT…SELECT sobre tablas con RLS afecta 0 filas sin error.
Toda migración que toque datos ejecuta primero sp_set_session_context 've_todas' = 1.
MigracionesTests (pruebas de arquitectura) lo vigila.

## Logins (F013, N004)
- apigasoline_app: db_datareader + db_datawriter, con DENY UPDATE, DELETE en auditoria_evento.
- apigasoline_migrador: db_owner solo de su base; aplica las migraciones al arrancar.
'''
}


// ============================================================
// PRIVILEGIOS EFECTIVOS
// ============================================================

Note rbac_privilegios_efectivos {
'''
## Privilegios efectivos
Unión de los privilegios ACTIVOS de los roles ACTIVOS del usuario que sean globales o de la empresa del
token. Exige usuario activo. Caché de 30 s con usuario + empresa en la llave.

## Techo de privilegios (lo valida la API)
1. Un privilegio solo lo pone o quita de un rol quien lo tiene.
2. Un rol solo lo asigna, quita, edita o borra quien tiene TODOS sus privilegios.
3. 🛡️ A008: desactivar, cambiar el correo o cerrar sesiones de otro usuario exige tener todos sus privilegios.
4. Los roles globales solo los asigna o modifica la plataforma.
5. rol_privilegio: si rol.empresa_id no es NULL, privilegio.ambito debe ser 'empresa'.
6. privilegio.clave nunca cambia; si una acción deja de existir se pone activo = 0.
'''
}


// ============================================================
// REGLAS DE RESERVA Y VIAJE QUE GARANTIZA LA API
// ============================================================

Note reglas_reserva_viaje {
'''
## Un carro, un usuario activo
1. Aprobar exige carro "disponible", no dado de baja y sin otra solicitud aprobada (409).
2. carro.estado es token de concurrencia: dos aprobaciones simultáneas → la segunda recibe 409.
3. Al aprobar, las demás pendientes DEL MISMO CARRO se rechazan y se notifica.

## Solicitudes
4. Sin dos pendientes del mismo carro por empleado (409).
5. No se solicita un carro ocupado, en mantenimiento o dado de baja (409), ni sin licencia (400).
6. motivo_solicitud obligatorio en solicitudes nuevas; motivo_resolucion obligatorio al rechazar.
7. Aprobador y quien cambia el estatus salen del token, nunca del cuerpo.

## Viajes
8. Un carro solo tiene un viaje en_curso (índice filtrado uq_viaje_carro_id_en_curso + 409).
9. El viaje usa la reserva aprobada del mismo carro, empresa y operador.
10. centro_costo_id de viaje y carga: misma empresa y activo.
11. Una sola pausa abierta por viaje (índice filtrado); los puntos dentro de una pausa se descartan.
12. Agregar, editar o eliminar cargas no cambia el estado del viaje; editar o borrar pide motivo
    (y con viaje cerrado, viaje.corregir_cerrado).

## Fechas (🛡️ A001)
13. La API trabaja en hora local (TZ=America/Mexico_City). La app manda offset (-06:00); una fecha con Z
    se convierte a hora local; una sin zona se toma tal cual.

## Archivos
14. Llaves de MinIO: empresa/{empresa_id}/... (salen de la BD, nunca del cliente). URLs prefirmadas de 60 min.
    🛡️ A003: con PublicEndpoint = auto hay un tope de 16 hosts para firmar.
15. Archivo de más de 5 MB → 400; cuerpo de más de 6 MB → 413.
'''
}
```
