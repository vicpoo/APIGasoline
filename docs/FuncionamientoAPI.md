# Funcionamiento de la API — APIGasoline

API REST en **.NET 10** con **SQL Server 2022** para la app de control de combustible y vehículos (GasolineProject).

> Documento al día con las fases 1 a 9 del plan (SQL Server, aislamiento por empresa, Row-Level Security, lo propio y techo de privilegios, estructura organizacional, empresa inactiva, paginación y reportes acotados).

- **URL base en desarrollo:** `http://localhost:5234`
- **Formato:** JSON. Los envíos con archivos (fotos, comprobantes, licencia) son `multipart/form-data`.
- **Enums:** se envían y se reciben en camelCase (por ejemplo `enCurso`, `enMantenimiento`, `pendiente`).

---

## 1. Arquitectura

| Capa | Proyecto | Qué contiene |
|---|---|---|
| **API** | `APIGasoline` | Todo lo de HTTP. |
| **Application** | `APIGasoline.Application` | La lógica de negocio y la orquestación entre capas. |
| **Infrastructure** | `APIGasoline.Infrastructure` | Los servicios externos y librerías de terceros. |
| **Domain** | `APIGasoline.Domain` | La lógica pura de negocio, sin dependencias de ningún paquete. |

**Detalle de cada capa:**

- **API:**
  - Controladores (solo hacen `_sender.Send(...)`).
  - Contratos de entrada (requests).
  - Middleware de errores.
  - Atributo `[RequierePrivilegio]`.
  - Lectura del usuario del token (`UsuarioActual`).
- **Application:**
  - **CQRS con MediatR:** Commands y Queries por módulo (`Features/<Modulo>/Commands|Queries`).
  - DTOs y perfiles de **AutoMapper**.
  - Validadores y reglas de corrección.
  - Catálogo de privilegios (`Permisos`).
  - Pipeline `AccesoPropioBehavior`.
- **Infrastructure:**
  - **Entity Framework Core** con SQL Server.
  - **Unit of Work** y sus repositorios.
  - Migraciones.
  - **MinIO** (archivos).
  - **Firebase** (push), con el worker del Outbox.
  - JWT, hash de contraseñas e interceptor de auditoría.
- **Domain:**
  - Entidades con sus reglas (por ejemplo `Viaje.Pausar`, `Carro.AvanzarKilometraje`).
  - Enums y excepciones de dominio.
  - Interfaces de repositorios, `IUnidadDeTrabajo` e `IUnitOfWork`.
  - Modelos de lectura.

**Patrones:**

- **Unit of Work (H-12):** un handler recibe solo los repositorios que usa (`ICarroRepository`, `IViajeRepository`...) e `IUnidadDeTrabajo` para guardar; los dos salen de la misma unidad de trabajo del scope, así comparten el `DbContext` y la transacción. `IUnitOfWork` (los 27 repositorios) queda para los handlers que aún no se migran; `DependenciasUnitOfWorkTests` lleva esa lista, que solo puede bajar. Las transacciones se abren solo con `EjecutarEnTransaccionAsync(operacion)`: guarda y confirma si la operación termina bien, deshace si lanza y se suma a una transacción ya abierta. `Begin/Commit/Rollback` son privados de `UnitOfWork`, así un handler no puede olvidar el rollback.
- **CQRS:** los Commands cambian datos y las Queries solo leen.
- **Autorización basada en permisos:** se decide por las claves de privilegio del usuario, nunca por el nombre de su rol.
- **Outbox:** las notificaciones push se guardan en la misma transacción que el cambio de negocio, y un worker las envía después.
- **Multiempresa (multi-tenant):** casi todas las tablas llevan `empresa_id`, y las llaves foráneas compuestas `(empresa_id, id)` impiden mezclar datos de dos empresas. Lo de otra empresa se aísla en tres capas:
  1. **Filtro global de EF Core** (`Empresa`): cada consulta trae solo lo de la empresa del token; lo ajeno "no existe" (404).
  2. **Guardián de escrituras** (`AislamientoEmpresaInterceptor`): `SaveChanges` rechaza con 403 crear, modificar o borrar algo de otra empresa.
  3. **Row-Level Security de SQL Server** (`rls.aislamiento_empresa`): aunque una consulta se saltara el filtro, SQL Server no devuelve ni deja escribir filas de otra empresa. Ver `BD/README.md` (sección 3.4).
- **Estructura organizacional:** la empresa es la raíz. Cada empresa tiene sus corporativos y divisiones (ligados N:M) y sus centros de costo pueden colgar de un corporativo y una división ligados.

---

## 2. Flujo de una petición

```
App / Postman
   │  HTTP + Authorization: Bearer <token>  (+ X-Origen: movil | web)
   ▼
ExceptionHandlingMiddleware ── convierte excepciones en respuestas JSON (ProblemDetails)
   ▼
Autenticación JWT ── valida el token (emisor, audiencia, firma, expiración)
   ▼
Autorización ── [RequierePrivilegio("modulo.accion")]
   │            los privilegios se leen de la BD (caché de 30 s) → 401 sin sesión / 403 sin privilegio
   ▼
Controlador ── arma el Command/Query con los datos del request
   ▼
MediatR ── AccesoPropioBehavior: "lo tuyo, o lo de otros con privilegio"
   ▼
Handler (Application) ── orquesta: alcance (empresa / propios), validaciones y reglas de negocio
   ▼
Dominio ── la entidad aplica sus reglas (lanza DomainException si no se cumplen)
   ▼
Unit of Work ── repositorios → EF Core → SQL Server  (+ MinIO para archivos)
   │            SaveChanges: el interceptor escribe auditoria_evento en la MISMA transacción
   ▼
Notificaciones MediatR (por ejemplo, recalcular la ruta procesada) / Outbox (push)
   ▼
DTO (AutoMapper) → respuesta JSON
```

### Respuestas de error

Todas las respuestas de error usan el mismo formato (`application/problem+json`), con `detail` en español y **siempre** con `codigo`. La app decide con `codigo`, nunca leyendo el texto (que puede cambiar):

```json
{ "status": 403, "title": "Acceso denegado", "detail": "Necesitas el privilegio 'carro.crear'.", "codigo": "ACCESO_DENEGADO" }
```

| Código | `codigo` general | Cuándo |
|---|---|---|
| 400 | `VALIDACION` | La validación automática rechazó el cuerpo, la ruta o la consulta: campo obligatorio, longitud, rango, JSON mal formado, tipo o enum desconocido. `detail` trae el primer error y `errors` todos, con el nombre del campo como en el JSON (`kilometrajeActual`). |
| 400 | `SOLICITUD_NO_VALIDA` | Datos que dependen de otras entidades (`BadRequestException`), o un cuerpo o formulario multipart mal formado o incompleto. |
| 400 | `REGLA_NEGOCIO` | Una regla del dominio no se cumple (`DomainException`). |
| 400 | `CONTRASENA_INCORRECTA` | Al cambiar la contraseña, la actual no coincide (antes era 401, que la app confundía con sesión vencida). |
| 401 | `NO_AUTENTICADO` | Sin sesión, token inválido o credenciales incorrectas. |
| 401 | `SESION_INVALIDA`, `SESION_YA_RENOVADA`, `SESION_REVOCADA` | Solo en `/api/auth/refresh` (ver sección 3.1). |
| 403 | `ACCESO_DENEGADO` | Sin el privilegio, o el registro es de otro empleado u otra empresa. El mensaje dice qué privilegio falta. |
| 404 | `NO_ENCONTRADO` | El registro no existe. |
| 409 | `CONFLICTO` | Registro en uso o estado que no permite la operación. Los que la app interpreta traen su propio código: `VIAJE_EN_CURSO` (con `viajeId`, `empleadoOperadorId`, `fechaInicio` del otro viaje), `ID_DUPLICADO` (con `id`), `CARGA_MISMA_FECHA`, `CAMBIO_MAS_RECIENTE`, `SOLICITUD_PENDIENTE` (con `solicitudReservaId`), `PLACAS_DUPLICADAS` (con `carroId`), `RESERVA_NO_VIGENTE` (con `solicitudReservaId` y `estado`), `CARRO_NO_DISPONIBLE` (con `estado`) y los de estado de la sección 5.4 (`VIAJE_YA_CERRADO`, `VIAJE_NO_EN_CURSO`, `YA_EN_PAUSA`, `NO_EN_PAUSA`, `RESERVA_NO_APROBADA`, con `estado`). |
| 409 | `DUPLICADO` | Un índice único rechazó el dato (placas, correo, etc.). |
| 409 | `MODIFICADO_POR_OTRO` | Dos personas modificaron lo mismo al mismo tiempo. |
| 413 | `ARCHIVO_DEMASIADO_GRANDE` | El cuerpo de la petición pasa de 6 MB (límite del servidor). Un archivo de más de 5 MB pero de menos de 6 MB responde **400** (lo rechaza la validación del archivo). |
| 429 | `DEMASIADAS_SOLICITUDES` | Demasiados intentos de login o refresh; trae `Retry-After`. |
| 503 | `REINTENTAR` | La operación chocó con otra simultánea (interbloqueo de SQL Server o un registro guardado al mismo tiempo) y hay que repetirla: trae `Retry-After`. La app lo trata como error temporal y reintenta sola. |
| 503 | `ALMACENAMIENTO_NO_DISPONIBLE` | El almacenamiento de archivos (MinIO) no responde. |
| 500 | `ERROR_INTERNO` | Error no controlado. |

Las constantes están en `Application/Common/Exceptions/CodigosError.cs` (generales) y `CodigosConflicto` (los 409 con significado propio). Una petición que el cliente cancela (cerró la conexión) no se registra como error ni recibe respuesta.

---

## 3. Autenticación y autorización

1. **Login:** `POST /api/auth/login` con email y contraseña (opcional: `plataforma` y `nombreDispositivo`). Devuelve:
   - el token JWT de acceso (`token`, dura `Jwt:ExpiracionMinutos` = 15 min);
   - el refresh token (`refreshToken`, sesión larga de `Sesiones:RefreshDias` = 30 días) y el `sesionId`;
   - el usuario y su empleado;
   - sus roles;
   - sus privilegios y la `versionPrivilegios`.
2. **En cada petición** se manda el header `Authorization: Bearer <token>`. El token lleva:
   - `sub`: el usuario;
   - `empleado_id`;
   - `empresa_id`;
   - `role`: solo informativo;
   - `sid`: la sesión (refresh token) que lo emitió.
3. **Sesiones largas (refresh tokens):** ver la sección 3.1.
4. **Privilegios efectivos:** son los privilegios activos de los roles activos del usuario, globales o de su empresa.
   - **No van en el token.** Se consultan en la BD con una caché de 30 segundos, así un cambio aplica sin volver a iniciar sesión.
5. **Endpoints sin atributo:** todo endpoint que no lleva `[RequierePrivilegio]` igual pide sesión. Solo login, refresh y logout son públicos.
6. **Alcance de los datos:**
   - Sin `plataforma.multiempresa`, cada quien ve solo la empresa de su token.
   - Sin el privilegio de "ver todos" (`viaje.ver_todos`, `solicitud.ver_todas`, `notificacion.enviar`), la API filtra para devolver solo lo propio.
   - **Autoservicio:** perfil, licencia, contraseña, celular y notificaciones propias no llevan privilegio. Para hacerlo por otro empleado se necesita `empleado.gestionar` o `usuario.gestionar`.
7. **Siembra al arrancar** (`SembrarSeguridadCommand`):
   - Crea los privilegios del catálogo que falten.
   - Crea el rol global **Administrador** con todos los privilegios.
   - Crea el usuario admin configurado en `Seguridad:AdminEmail` / `AdminPassword`.
8. **Sincronización de privilegios en la app:** `GET /api/auth/privilegios` con la versión que tiene la app. Si no cambió responde `304`, y si cambió manda la lista nueva.

El catálogo completo de privilegios está en `docs/CatalogoPrivilegios.md`.

### 3.1 Sesiones largas con refresh token

La sesión dura un mes sin bajar la seguridad porque se usan **dos tokens**:

| Token | Dura | Para qué | Dónde se guarda |
|---|---|---|---|
| Acceso (JWT) | 15 min (`Jwt:ExpiracionMinutos`) | Header `Authorization: Bearer` en cada petición. | En memoria / almacenamiento seguro. |
| Refresh | 30 días deslizantes, tope de 90 (`Sesiones`) | Solo para `POST /api/auth/refresh`. | Cifrado (Keystore en Android, Keychain en iOS). En la BD, su hash SHA-256 y el vigente cifrado con Data Protection (nunca en claro). |

**Flujo en la app:**
1. Login → guarda `token`, `refreshToken` y sus expiraciones.
2. Si una petición responde `401` (o el JWT está por vencer) → `POST /api/auth/refresh` con `{ "refreshToken": "..." }`.
   - `200`: guarda el `token` y el `refreshToken` que llegan (el anterior ya no sirve) y reintenta la petición.
   - `401` con `codigo`:
     - `SESION_INVALIDA` o `SESION_REVOCADA`: la sesión terminó → borrar los datos de sesión y mandar al login.
     - `SESION_YA_RENOVADA`: otra renovación ganó y su token no se pudo volver a entregar. Si la app ya guardó un `refreshToken` más reciente, reintenta con él; si no, manda al login.
   - Solo una renovación a la vez: si varias peticiones reciben `401`, esperan a la misma renovación.
3. Cerrar sesión → `POST /api/auth/logout` con el refresh token (funciona aunque el JWT ya expiró) y borrar los datos locales.

**Reglas de seguridad:**
- **Rotación:** cada renovación entrega un refresh token nuevo e invalida el anterior.
- **Detección de robo:** si llega un refresh token que ya fue reemplazado, se cierra la sesión completa (motivo `reuso_detectado`, `401 SESION_REVOCADA`).
- **Reintento de la última renovación (H-02):** dentro de `Sesiones:GraciaReusoSegundos` (30 s) el token anterior se toma como el mismo celular repitiendo una renovación cuya respuesta se perdió (o dos renovaciones simultáneas): responde `200` con un JWT nuevo y el **mismo** refresh vigente, sin rotar otra vez. Para eso el vigente se guarda cifrado (`sesion_usuario.token_cifrado`); las llaves de Data Protection se guardan en `Sesiones:DirectorioLlaves`. Si no se pueden descifrar (por ejemplo, las llaves cambiaron al reiniciar sin ese directorio), responde `401 SESION_YA_RENOVADA` sin cerrar la sesión.
- **Expiración deslizante con tope:** cada renovación extiende la sesión 30 días, pero nunca más de 90 desde el login.
- **Se revalida al renovar:** usuario activo, empleado y empresa vigentes y **activa**; los roles del JWT se actualizan. Con la empresa inactiva el login responde `403` y el refresh `401` (la sesión se cierra).
- **Revocación automática** de las sesiones del usuario al: cambiar su contraseña (se conserva la sesión desde la que la cambió), desactivar el usuario, dar de baja o reasignar su empleado, o eliminar o **desactivar** la empresa (motivo `empresa_desactivada`; solo la plataforma, con `empresa.gestionar`, la activa o desactiva).
- **Máximo de sesiones** por usuario (`Sesiones:MaxSesionesPorUsuario` = 10): al pasarse se cierra la que lleva más tiempo sin usarse.
- **Límite de intentos por IP** (`LimiteAuth`): login 30/min y refresh/logout 60/min. Al pasarse responde `429` con `Retry-After`.
- **Pausa por cuenta (H-15, `LimiteAuth:Cuenta`):** tras 5 contraseñas incorrectas seguidas para el mismo correo, la cuenta se pausa 30 s; cada fallo extra duplica la pausa hasta 15 min. Mientras dura, el login responde `429` (`DEMASIADAS_SOLICITUDES`, con `Retry-After`) sin revisar la contraseña, exista o no el correo. Un login correcto la reinicia. Vive en memoria (una sola instancia de la API).
- **Rehash (H-15):** si cambian las iteraciones de PBKDF2, el hash de la contraseña se renueva en el siguiente login correcto.
- **Limpieza:** un worker borra cada 6 h las sesiones expiradas o cerradas hace más de 30 días.
- Al cerrar una sesión, su JWT de acceso sigue sirviendo hasta que expire (máximo 15 min); lo que ya no puede es renovarse.

---

## 4. Endpoints

**Columna "Privilegio":**
- **Separados por coma:** basta con tener uno de ellos.
- **"sesión":** solo pide iniciar sesión (autoservicio, solo sobre lo propio).
- **"público":** no pide nada.

**Listados paginados (F011):** `GET /api/carros`, `/api/viajes`, `/api/solicitudes-reserva`, `/api/cargas-combustible`, `/api/notificaciones` y `/api/viajes/{id}/puntos-ruta` aceptan `?pagina=` (desde 1) y `?tamanoPagina=` (por defecto 50, máximo 200; en puntos GPS 1000 y máximo 5000). El cuerpo sigue siendo una lista; el total viene en el header `X-Total-Count` (y la página en `X-Pagina` y `X-Tamano-Pagina`). Las URLs firmadas de fotos solo se generan para la página que se devuelve. Las solicitudes pendientes salen de la más antigua a la más nueva (cola); el resto de los listados, lo más reciente primero. El GPX (`/puntos-ruta/gpx`) sigue llevando la ruta completa.

**Más listados paginados (H-24):** con las mismas reglas y headers, `GET /api/cambios-estatus-carro`, `/api/auditoria/revisiones` y `/api/rutas-procesadas/alertas` (por defecto 50). Los catálogos `GET /api/usuarios`, `/api/empleados`, `/api/centros-costo`, `/api/usuario-roles` y `/api/rol-privilegios` también paginan, pero sin `?tamanoPagina=` devuelven 200 (el máximo) para no cortar a las apps que aún no paginan; si `X-Total-Count` es mayor que lo recibido, hay más páginas. `/api/usuarios` ya no lee el hash de la contraseña. Quedan sin paginar las sesiones activas de un usuario (máximo `Sesiones:MaxSesionesPorUsuario`) y el outbox (`?limite=`, máximo 500).

**Fechas (H-09):**
- La BD, el dominio y la lógica trabajan en **UTC** (columnas `datetime2`, defaults `SYSUTCDATETIME()`, `IDateTimeProvider.UtcNow`). La API no depende de la zona horaria del servidor.
- La hora del centro de México (`ZonaNegocio`, siempre UTC-6) solo se usa en los bordes: PDF y Excel, mensajes de error, el nombre del archivo del reporte, el año en curso de un carro y la salida para clientes que no piden UTC.
- **Entrada** (JSON, formulario o query): con offset (`2026-11-03T12:30:00-06:00`) o con `Z` se respeta la zona; **sin zona** se toma como hora de México (`desde=2026-11-01` es la medianoche en México, `06:00Z`).
- **Salida:** con el encabezado `X-Formato-Fecha: utc`, todas las fechas van en UTC con `Z` (`2026-11-03T18:30:00Z`). Sin el encabezado van en hora de México **sin zona** (`2026-11-03T12:30:00`), el formato anterior, para las versiones de la app que leen la hora tal cual del texto. Las respuestas llevan `Vary: X-Formato-Fecha`.
- Los campos que terminan en `Utc` (`expiraEnUtc`, `refreshExpiraEnUtc`) van siempre en UTC con `Z`.
- Clientes nuevos: mandar siempre `X-Formato-Fecha: utc`, enviar las fechas con offset o con `Z` y mostrar en la zona del dispositivo. La salida sin zona se retira cuando ya no queden versiones viejas de la app (CHANGELOG).

**Datos internos (H-23):** las respuestas ya no traen las llaves de los archivos en MinIO (`fotoVehiculo`, `fotoComprobante`, `fotoPerfil`, `fotoLicencia`, `fotoTableroInicial`, `fotoTableroFinal`, `fotoEvidencia`), solo sus URLs temporales (`...Url`). `DispositivoDto` ya no devuelve `tokenFcm`.

**OpenAPI (H-22):** en desarrollo, `/openapi/v1.json` declara en cada endpoint sus errores (400, 401, 403, 404, 409, 429 y 500 según el caso) con el esquema `ProblemaApi` (incluye `codigo`) e incluye los comentarios `///` de controladores y contratos.

**Reportes de flota (F012, H-08):** `/api/reportes/flota`, `/flota/pdf` y `/flota/excel` sin fechas son del último mes (no "todo el historial"; la respuesta trae `desde` y `hasta` efectivos y `periodoPorDefecto: true`, y el PDF dice "(último mes)"); el periodo máximo es de 366 días (si no, `400`). El PDF admite hasta 5,000 cargas en el detalle y el Excel 50,000.

**Duplicados por concurrencia (F010):** la BD tiene índices únicos para un viaje en curso por carro, una pausa abierta por viaje y un punto GPS por momento de captura. Si dos peticiones chocan, la segunda responde `409` (un lote GPS repetido responde `200` como reintento, sin duplicar puntos).

**Cambios simultáneos (H-31):** viajes, cargas y solicitudes tienen columna `version` (rowversion). Si otra petición modificó el registro entre que la API lo leyó y lo guardó, responde `409 MODIFICADO_POR_OTRO` en lugar de pisar el cambio; el cliente debe volver a leer y reintentar. Cubre peticiones que se cruzan en el servidor; una edición hecha sobre una copia vieja en el teléfono sigue resolviéndose con las reglas de cada endpoint (por ejemplo `fechaEdicion` en carros).

**Origen de la auditoría (H-16):** sale de la plataforma con la que se inició sesión (`plataforma` del login: android o ios = móvil, web = web), que viaja en el token (claim `origen`). El encabezado `X-Origen` solo se usa si el login no dijo la plataforma. La app debe mandar `plataforma` en el login.

**Borrados (H-32):** borrar un rol, un usuario o un privilegio quita primero, uno por uno, sus asignaciones (`usuario_rol`, `rol_privilegio`), así cada una queda en la auditoría; la BD ya no las borra en cascada. Borrar un viaje deja en su evento cuántos puntos GPS, pausas y si la ruta procesada se borraron con él, y programa el borrado de sus fotos del tablero.

**Privilegios de plataforma (H-34c):** un privilegio de ámbito plataforma nunca cuenta si viene de un rol de empresa, y el guardián de escrituras rechaza asignarlo a uno, venga del endpoint que venga.

### 4.1 Auth

| Método | Ruta | Privilegio | Qué hace |
|---|---|---|---|
| POST | `/api/auth/login` | público | Inicia sesión. Devuelve el token, el perfil y los privilegios. |
| POST | `/api/auth/refresh` | público | Con `{ refreshToken }` devuelve un JWT nuevo y un refresh token nuevo (rotación). `401` = la sesión terminó. |
| POST | `/api/auth/logout` | público | Con `{ refreshToken }` cierra esa sesión. Siempre `204`. |
| GET | `/api/auth/perfil` | sesión | Perfil del usuario del token. |
| GET | `/api/auth/privilegios` | sesión | Privilegios y versión. Responde `304` si no cambiaron. |
| GET | `/api/auth/sesiones` | sesión | Mis sesiones abiertas (`esActual` marca la de esta petición). |
| DELETE | `/api/auth/sesiones/{sesionId}` | sesión | Cierra una de mis sesiones (ej. celular perdido). |
| POST | `/api/auth/sesiones/cerrar-otras` | sesión | Cierra todas mis sesiones menos la actual. |
| GET | `/api/usuarios/{id}/sesiones` | sesión (el propio) o `usuario.gestionar` | Sesiones abiertas del usuario. |
| DELETE | `/api/usuarios/{id}/sesiones/{sesionId}` | sesión (el propio) o `usuario.gestionar` | Cierra una sesión del usuario. |
| POST | `/api/usuarios/{id}/sesiones/cerrar-todas` | sesión (el propio) o `usuario.gestionar` | Cierra todas las sesiones del usuario. |

### 4.2 Vehículos (carros)

| Método | Ruta | Privilegio | Qué hace |
|---|---|---|---|
| GET | `/api/carros` | `carro.ver` | Lista. Filtros: `?empresaId=`, `?estado=disponible`. |
| GET | `/api/carros/{id}` | `carro.ver_detalle`, `viaje.registrar` | Detalle de un vehículo. |
| POST | `/api/carros` | `carro.crear` | Agrega un vehículo. La foto se sube después con `PUT …/foto`. Acepta `carroId` (UUID del teléfono): reenviar con el mismo id regresa el carro ya creado. Placas repetidas: `409 PLACAS_DUPLICADAS` con el `carroId` que ya las tiene. |
| PUT | `/api/carros/{id}` | `carro.editar` | Edita los datos. Un `kilometrajeActual` menor al actual no se aplica (se conserva el actual y se guarda lo demás): el odómetro solo baja corrigiendo un viaje. |
| PUT | `/api/carros/{id}/foto` | `carro.editar` | Sube o reemplaza la foto (campo `archivo`: jpg, png o webp, máx. 5 MB). |
| DELETE | `/api/carros/{id}/foto` | `carro.editar` | Quita la foto. |
| POST | `/api/carros/{id}/baja` | `carro.eliminar` | Lo da de baja sin borrar su historial. No se puede si está en uso. |
| DELETE | `/api/carros/{id}` | `carro.eliminar` | Lo borra solo si no tiene historial; si tiene, responde `409` y hay que usar `/baja`. |

### 4.3 Cambios de estatus del carro

| Método | Ruta | Privilegio | Qué hace |
|---|---|---|---|
| GET | `/api/cambios-estatus-carro` | `carro.ver`, `carro.cambiar_estatus` | Bitácora. Filtros: `?empresaId=`, `?carroId=`, `?desde=`, `?hasta=`. |
| GET | `/api/cambios-estatus-carro/{id}` | `carro.ver`, `carro.cambiar_estatus` | Un cambio. |
| POST | `/api/cambios-estatus-carro` | `carro.cambiar_estatus`, `viaje.registrar` | Cambia el estatus a disponible o en mantenimiento, y lo registra en la bitácora a nombre del empleado del token (`empleadoId` del cuerpo se ignora). Un carro ocupado no se pasa a disponible aquí (409): se libera con "liberar" o "desvincular". |
| PUT | `/api/cambios-estatus-carro/{id}/foto-evidencia` | `carro.cambiar_estatus`, `viaje.registrar` | Foto de la falla o del daño. |

### 4.4 Solicitudes de reserva

| Método | Ruta | Privilegio | Qué hace |
|---|---|---|---|
| GET | `/api/solicitudes-reserva` | `solicitud.ver_propias`, `solicitud.ver_todas`, `viaje.registrar` | Lista. Sin `ver_todas`, solo las propias. Filtros: `?carroId=`, `?empleadoSolicitanteId=`, `?estado=`. Cada solicitud trae `solicitante` (nombre y foto) y `carro` (marca, modelo, placas y foto) para la tarjeta. |
| GET | `/api/solicitudes-reserva/{id}` | mismos | Detalle: `motivoSolicitud`, `solicitante` (nombre, foto y licencia), `carro` (datos, estado y foto) y `confirmador`. |
| POST | `/api/solicitudes-reserva` | `solicitud.crear` | Envía una solicitud con su `motivo` (obligatorio, máx. 255; requiere licencia registrada). Acepta `solicitudReservaId` (UUID del teléfono): reenviar con el mismo id regresa la solicitud ya creada. Si ya hay una pendiente del mismo empleado y carro: `409 SOLICITUD_PENDIENTE` con su `solicitudReservaId`. |
| POST | `/api/solicitudes-reserva/{id}/aprobar` | `solicitud.aprobar` | La aprueba a nombre del empleado del token (`empleadoConfirmadorId` del cuerpo se ignora): ocupa el carro y rechaza las demás pendientes de ese carro. |
| POST | `/api/solicitudes-reserva/{id}/rechazar` | `solicitud.rechazar` | La rechaza. |
| POST | `/api/solicitudes-reserva/{id}/cancelar` | `solicitud.crear`, `solicitud.aprobar` | La cancela. Si estaba aprobada, libera el carro. |
| POST | `/api/solicitudes-reserva/{id}/liberar` | `viaje.registrar`, `asignacion.gestionar` | El operador entrega SU carro ("Dejar carro"): la reserva queda finalizada y el carro, disponible. La de otro empleado requiere `asignacion.gestionar`. 409 con un viaje en curso o en pausa. |
| DELETE | `/api/solicitudes-reserva/{id}` | `solicitud.aprobar` | La borra. |

**Asignaciones (quién tiene cada carro)**

| Método | Ruta | Privilegio | Qué hace |
|---|---|---|---|
| GET | `/api/asignaciones` | `asignacion.gestionar` | Solo lo vinculado: los carros que tiene algún empleado (con quién) y los empleados con al menos un carro, con `tieneViajeEnCurso` en cada asignación. |
| POST | `/api/asignaciones/{solicitudReservaId}/desvincular` | `asignacion.gestionar` | Le quita el carro al empleado (`motivo` obligatorio): reserva finalizada, carro disponible, bitácora a nombre del administrador y push al empleado. 409 con un viaje en curso o en pausa. |

### 4.5 Viajes

| Método | Ruta | Privilegio | Qué hace |
|---|---|---|---|
| GET | `/api/viajes` | `viaje.ver_propios`, `viaje.ver_todos` | Historial. Sin `ver_todos`, solo los propios. Filtros: `?carroId=`, `?empleadoOperadorId=`, `?estado=`. Cada viaje trae `operador` (nombre y foto) para la tarjeta. |
| GET | `/api/viajes/{id}` | `viaje.ver_detalle`, `viaje.registrar` | Detalle con `estaPausado`, `segundosEnPausa` y `pausas`. |
| POST | `/api/viajes` | `viaje.registrar` | Inicia un viaje en línea (requiere reserva aprobada; el centro de costos es opcional). Acepta `viajeId` (UUID generado en el teléfono): reenviar con el mismo id regresa el viaje ya creado. |
| POST | `/api/viajes/{id}/pausar` | `viaje.registrar` | Pone el viaje en pausa. Cuerpo opcional: `fecha`, `motivo`, `ubicacionLat`, `ubicacionLng`. |
| POST | `/api/viajes/{id}/reanudar` | `viaje.registrar` | Reanuda. Cuerpo opcional: `fecha`. |
| POST | `/api/viajes/{id}/finalizar` | `viaje.registrar` | Finaliza con la fecha y el kilometraje final. Cierra la pausa si estaba en pausa. |
| POST | `/api/viajes/{id}/interrumpir` | `viaje.registrar`, `viaje.corregir_cerrado` | Lo corta antes de terminar, con motivo obligatorio. |
| POST | `/api/viajes/sincronizar` | `viaje.registrar` | Sube un viaje completo hecho sin conexión, con sus `pausas`. Acepta `viajeId`; si ya existe se regresa tal como está en el servidor (la app revisa `estado`). |
| PUT | `/api/viajes/{id}/foto-tablero/{momento}` | `viaje.registrar` | Foto del odómetro; `momento` = `inicial` o `final`. |
| POST | `/api/viajes/{id}/corregir-kilometraje` | `viaje.registrar`, `viaje.corregir_cerrado` | Corrige el kilometraje, con motivo, y queda auditado. |
| DELETE | `/api/viajes/{id}` | `viaje.eliminar` | Borra un viaje cerrado sin cargas ni revisiones. |

### 4.6 Puntos GPS y ruta procesada

| Método | Ruta | Privilegio | Qué hace |
|---|---|---|---|
| POST | `/api/viajes/{id}/puntos-ruta` | `viaje.registrar` | Lote de hasta 1000 puntos. Si el viaje ya está cerrado, la ruta procesada se recalcula en segundo plano unos segundos después (sección 5.7). Se puede reenviar sin duplicar; descarta los que caen en una pausa y los que caen fuera del periodo del viaje (con 5 min de tolerancia) en lugar de rechazar el lote. La respuesta cuenta `insertados`, `duplicados`, `enPausa` y `fueraDeVentana`. Coordenadas inválidas: `400`. |
| GET | `/api/viajes/{id}/puntos-ruta` | `viaje.ver_detalle`, `viaje.registrar` | Ruta cruda en orden de captura. |
| GET | `/api/viajes/{id}/puntos-ruta/gpx` | `viaje.ver_detalle`, `viaje.registrar` | La misma ruta como archivo GPX (hora en UTC), para compararla con Strava, GPX Studio o Google Earth. |
| GET | `/api/puntos-ruta/{id}` | `viaje.ver_detalle`, `viaje.registrar` | Un punto. |
| DELETE | `/api/puntos-ruta/{id}` | `viaje.eliminar` | Borra un punto. |
| GET | `/api/viajes/{id}/ruta-procesada` | `viaje.ver_detalle`, `viaje.registrar`, `auditoria.ver` (H-25) | Resumen calculado: kilómetros por GPS, comparación contra el odómetro y rendimiento en km/L. |
| GET | `/api/viajes/{id}/ruta-procesada/mapa` | `viaje.ver_detalle`, `viaje.registrar`, `auditoria.ver` (H-25) | Ruta limpia lista para dibujar en el mapa. |
| POST | `/api/viajes/{id}/ruta-procesada/recalcular` | `viaje.ver_todos` | Vuelve a calcular la ruta. |
| GET | `/api/rutas-procesadas/alertas` | `viaje.ver_todos`, `auditoria.ver` | Viajes cuyo odómetro no cuadra con el GPS (más del 10 % y más de 2 km de diferencia). |

### 4.7 Cargas de gasolina

| Método | Ruta | Privilegio | Qué hace |
|---|---|---|---|
| GET | `/api/cargas-combustible?viajeId=` | `viaje.ver_detalle`, `viaje.registrar`, `auditoria.ver` | Cargas de un viaje (H-25: el mismo acceso que su detalle; sin `viaje.ver_todos`, solo de viajes propios). Sin `viajeId`, necesita `viaje.ver_todos` o `auditoria.ver`. |
| GET | `/api/cargas-combustible/{id}` | `viaje.ver_detalle`, `viaje.registrar`, `carga.editar`, `carga.eliminar`, `auditoria.ver` | Una carga. |
| POST | `/api/cargas-combustible` | `carga.registrar` | Registra una carga (multipart con `fotoComprobante`). Solo en viajes propios (o con `viaje.corregir_cerrado`). Acepta `cargaCombustibleId`: reenviar con el mismo id regresa la carga ya creada sin duplicarla. |
| PUT | `/api/cargas-combustible/{id}` | `carga.editar` | La corrige, con `motivo` obligatorio, y queda auditada. |
| DELETE | `/api/cargas-combustible/{id}?motivo=` | `carga.eliminar` | La elimina, con motivo obligatorio, y queda auditada. |

### 4.8 Empleados, perfil y licencia

| Método | Ruta | Privilegio | Qué hace |
|---|---|---|---|
| GET | `/api/empleados` | `empleado.ver`, `empleado.gestionar`, `viaje.ver_todos`, `solicitud.aprobar` | Lista de su empresa. |
| GET | `/api/empleados/{id}` | sesión (el propio) o `empleado.ver` | Un empleado. |
| GET | `/api/empleados/por-usuario/{usuarioId}` | sesión (el propio) o `empleado.ver` | El empleado de un usuario. |
| POST | `/api/empleados` | `empleado.gestionar` | Lo da de alta. |
| PUT | `/api/empleados/{id}` | sesión (el propio) o `empleado.gestionar` | Cambia el nombre. El propio empleado no puede cambiarse de empresa ni de usuario. |
| PUT | `/api/empleados/{id}/foto-perfil` | sesión (el propio) o `empleado.gestionar` | Foto de perfil. |
| PUT | `/api/empleados/{id}/foto-licencia` | sesión (el propio) o `empleado.gestionar` | Licencia (jpg, png, webp o pdf). |
| DELETE | `/api/empleados/{id}/foto-perfil` · `/foto-licencia` | sesión (el propio) o `empleado.gestionar` | Quita la foto. |
| DELETE | `/api/empleados/{id}` | `empleado.gestionar` | Lo elimina (borrado lógico: queda marcado como eliminado). |

### 4.9 Notificaciones y celulares

| Método | Ruta | Privilegio | Qué hace |
|---|---|---|---|
| GET | `/api/notificaciones` | sesión (las propias) o `notificacion.enviar` | Bandeja. Filtros: `?soloNoLeidas=true`, `?tipo=`. |
| GET | `/api/notificaciones/{id}` | sesión | Una notificación. |
| GET | `/api/notificaciones/no-leidas/{empleadoId}` | sesión (el propio) o `notificacion.enviar` | Cuántas no leídas tiene (número para la campana). |
| POST | `/api/notificaciones/{id}/marcar-leida` | sesión | Marca una como leída. |
| POST | `/api/notificaciones/marcar-todas-leidas/{empleadoId}` | sesión (el propio) o `notificacion.enviar` | Marca todas como leídas. |
| POST | `/api/notificaciones` | `notificacion.enviar` | Notificación manual. |
| DELETE | `/api/notificaciones/{id}` | sesión | La borra. |
| POST | `/api/dispositivos` | sesión (el propio) o `empleado.gestionar` | Registra el token de Firebase del celular. |
| DELETE | `/api/dispositivos/{id}` | sesión | Desactiva el celular al cerrar sesión. |
| GET | `/api/empleados/{id}/dispositivos` | sesión (el propio) o `empleado.ver` | Celulares del empleado. |

### 4.10 Administración (panel web)

| Módulo | Rutas | Ver | Gestionar |
|---|---|---|---|
| Usuarios | `/api/usuarios` (+ `/{id}/cambiar-password`) | `usuario.ver` | `usuario.gestionar` (la contraseña propia: sesión) |
| Roles | `/api/roles` | `rol.ver`, `rol.asignar` | `rol.gestionar` |
| Privilegios | `/api/privilegios` | `privilegio.ver`, `rol.gestionar` | `privilegio.gestionar` |
| Privilegios de un rol | `/api/rol-privilegios` | `rol.ver` | `rol.gestionar` |
| Roles de un usuario | `/api/usuario-roles` | `rol.ver` | `rol.asignar` |
| Corporativos y divisiones (de cada empresa) | `/api/corporativos`, `/api/divisiones`, ligas N:M en `/api/corporativos/{id}/divisiones/{divisionId}`, `GET /api/divisiones/{id}/corporativos` | `corporativo.ver` | `corporativo.gestionar` (ámbito empresa) |
| Empresas | `/api/empresas` | `empresa.ver` | `empresa.editar` / `empresa.gestionar` |
| Centros de costo | `/api/centros-costo` | `centro_costo.ver`, `viaje.registrar`, `carga.registrar` | `centro_costo.gestionar` |
| Outbox | `GET /api/outbox`, `POST /api/outbox/{id}/reintentar` | `outbox.gestionar` | `outbox.gestionar` |

Todos estos módulos siguen el CRUD estándar: `GET` (lista), `GET /{id}`, `POST`, `PUT /{id}` y `DELETE /{id}`.

### 4.11 Auditoría

| Método | Ruta | Privilegio | Qué hace |
|---|---|---|---|
| GET | `/api/auditoria/eventos` · `/eventos/{id}` | `auditoria.ver` | Historial de cambios: qué cambió, quién, cuándo y con qué motivo. |
| GET | `/api/auditoria/revision-combustible` | `auditoria.ver` | Resumen de un periodo (viajes, litros, monto y comprobantes) con las observaciones detectadas. |
| GET | `/api/auditoria/revisiones` · `/revisiones/{id}` | `auditoria.ver` | Revisiones de auditoría. |
| POST | `/api/auditoria/revisiones` | `auditoria.revisar` | Abre una revisión. |
| PUT | `/api/auditoria/revisiones/{id}/resultado` | `auditoria.revisar` | Registra el resultado y la cierra. |

### 4.12 Reportes de flota

| Método | Ruta | Privilegio | Qué hace |
|---|---|---|---|
| GET | `/api/reportes/flota` | `auditoria.ver` | Por carro: km recorridos, cargas, litros y dinero del periodo, con totales y detalle de cargas (JSON para la vista previa). |
| GET | `/api/reportes/flota/pdf` | `auditoria.ver` | El mismo reporte en PDF. |
| GET | `/api/reportes/flota/excel` | `auditoria.ver` | El mismo reporte en Excel (.xlsx). |

Filtros: `?empresaId=` (solo con `plataforma.multiempresa`), `?carroId=`, `?desde=`, `?hasta=`. Sin fechas es el último mes y la respuesta lo marca con `periodoPorDefecto` (H-08); el periodo máximo es de 366 días (`400` si se pasa). El PDF admite hasta 5,000 cargas en el detalle y el Excel 50,000.

---

## 5. Flujos de negocio

### 5.1 Puesta en marcha

1. Aplicar las migraciones: `dotnet ef database update --project APIGasoline.Infrastructure --startup-project APIGasoline`.
2. Arrancar la API. La siembra crea los privilegios, el rol Administrador y el usuario admin.
3. Con el admin, configurar en este orden:
   1. Empresa (la raíz).
   2. Corporativos y divisiones de la empresa, y ligarlos (N:M).
   3. Centros de costo (opcionalmente con su corporativo y división).
   4. Usuarios y empleados.
   5. Roles de la empresa y sus privilegios.
   6. Asignar roles a los usuarios.

### 5.2 Iniciar sesión (app)

1. `POST /auth/login`. La app guarda el token, el refresh token (cifrado), el perfil y los privilegios. Cuando el token vence, lo renueva con `POST /auth/refresh` (sección 3.1).
2. Si el empleado no tiene licencia, la app pide subirla con `PUT /empleados/{id}/foto-licencia`.
3. La app muestra solo las pestañas y botones de los privilegios que tiene el usuario.
4. Cada cierto tiempo, la app revisa `GET /auth/privilegios` con su versión. Si responde `304`, sus privilegios no cambiaron.

### 5.3 Solicitar y usar un vehículo (flujo principal)

```
Operador                         API                                  Supervisor
   │ POST /solicitudes-reserva  ─▶ valida motivo, licencia y carro disponible
   │                               estado = pendiente
   │                               notificación + push ─────────────▶ (quien tenga solicitud.aprobar)
   │                                                                   POST …/aprobar  (o …/rechazar)
   │ ◀─ notificación + push ─────── aprobada: carro = ocupado,
   │                               las demás pendientes de ese carro se rechazan
   │ POST /viajes (iniciar) ──────▶ viaje en curso (km inicial, centro de costos)
   │ PUT  …/foto-tablero/inicial
   │ POST …/puntos-ruta (lotes) ──▶ guarda el GPS sin duplicar
   │ POST …/pausar / …/reanudar ──▶ pausas (no cuenta el GPS en pausa)
   │ POST /cargas-combustible ────▶ litros, monto, ticket (MinIO)
   │ POST …/finalizar ────────────▶ km final, distancia, km del carro;
   │ PUT  …/foto-tablero/final       cierra la pausa abierta;
   │                               calcula la ruta procesada (GPS vs odómetro, km/L)
   │ POST /solicitudes-reserva/{id}/liberar ─▶ reserva finalizada, carro = disponible
```

**Reglas de este flujo:**

- **Un carro, un viaje:** no puede tener dos viajes en curso a la vez.
- **Kilometraje:** el final no puede ser menor al inicial.
- **A nombre de quién:** cada operador inicia, pausa y finaliza sus propios viajes. Para el de otro se necesita `viaje.corregir_cerrado`.
- **Una pausa a la vez:** no se puede pausar dos veces seguidas, ni reanudar si el viaje no está en pausa.

### 5.4 Sin conexión (offline-first)

1. La app guarda en el celular el viaje, sus puntos GPS, sus pausas y sus cargas (con la foto del ticket).
2. Al recuperar la red, la app sincroniza en este orden:
   1. `POST /viajes/sincronizar`, con las pausas.
   2. Los puntos en lotes de 500.
   3. Las cargas.
   4. Finalizar, si el viaje ya terminó.
3. **Reintentos:** los lotes de puntos se pueden reenviar sin duplicarse. Las pausas se validan juntas: no se enciman y deben caer dentro del viaje.
   El viaje, las cargas, las solicitudes de reserva y los carros usan el UUID que genera el teléfono (`viajeId`, `cargaCombustibleId`, `solicitudReservaId`, `carroId`): si se pierde la respuesta y la app reenvía, la API regresa el registro existente en lugar de un 409. Si el UUID ya es de otro registro: `409 ID_DUPLICADO`.

   **Reserva liberada mientras se manejaba sin red (H-07).** Un viaje (iniciado o sincronizado) se acepta si su reserva está aprobada, o si se liberó o canceló (después de aprobarse) **después** de la `fechaInicio` del viaje. Si la reserva no permitía usar el carro a esa hora: `409 RESERVA_NO_VIGENTE` con `solicitudReservaId` y `estado`. Sin reserva y con el carro ocupado, iniciar en línea responde `409 CARRO_NO_DISPONIBLE`.

   **Puntos GPS fuera del viaje (H-03).** Si un supervisor cierra el viaje mientras el teléfono sigue grabando sin red, o el reloj del teléfono está adelantado, los puntos fuera del periodo se descartan (`fueraDeVentana`) y el resto del lote se guarda.

   **Reintentos de cambios de estado (H-01, H-05).** Si la app reenvía exactamente el mismo cambio, la API responde `200` con el estado actual y no lo vuelve a aplicar (las fechas se comparan al segundo). Si el registro ya está en otro estado, responde `409` con `codigo` y `estado`; el `400` queda solo para datos inválidos.

   | Endpoint | Se reconoce como reintento si… | 409 si… |
   |---|---|---|
   | `POST /api/viajes/{id}/finalizar` | ya está finalizado con la misma `fechaFin` y `kilometrajeFinal` | ya está cerrado de otra forma: `VIAJE_YA_CERRADO` |
   | `POST /api/viajes/{id}/interrumpir` | ya está interrumpido con el mismo `motivo`, `kilometrajeFinal` y `fechaFin` (sin `fechaFin`: basta motivo y kilometraje) | ya está cerrado de otra forma: `VIAJE_YA_CERRADO` |
   | `POST /api/viajes/{id}/pausar` | la última pausa empezó en esa `fecha` (aunque ya se haya reanudado o el viaje haya terminado) | hay otra pausa abierta: `YA_EN_PAUSA`; el viaje no está en curso: `VIAJE_NO_EN_CURSO` |
   | `POST /api/viajes/{id}/reanudar` | la última pausa se cerró en esa `fecha` | no hay pausa abierta: `NO_EN_PAUSA`; el viaje no está en curso: `VIAJE_NO_EN_CURSO` |
   | `POST /api/solicitudes-reserva/{id}/liberar` | ya está liberada con esa `fechaLiberacion` (o la petición no trae fecha) | la reserva no está aprobada: `RESERVA_NO_APROBADA` |
4. **Fecha de recepción:** la BD guarda en `fecha_recepcion` cuándo llegó cada registro. Así se sabe cuánto tiempo estuvo sin sincronizar.

### 5.5 Correcciones (kilometraje y cargas)

**Quién puede corregir:**
- Con el viaje **en curso:** el operador del viaje.
- Con el viaje **cerrado:** solo quien tenga `viaje.corregir_cerrado`.

**Reglas que aplican siempre:**
- Hace falta motivo.
- El interceptor guarda en `auditoria_evento` el valor anterior, el nuevo, quién lo cambió y el motivo.
- Al eliminar una carga se aplican las mismas reglas.
- Si el viaje ya estaba cerrado, la ruta procesada (km/L) se recalcula sola.

### 5.6 Mantenimiento y fallas

1. `POST /cambios-estatus-carro` con `enMantenimiento` y un motivo (falla mecánica, golpe, servicio, etc.).
   - Se puede agregar foto de evidencia.
2. Si el carro tenía un viaje en curso, el viaje se **interrumpe** solo. Si estaba en pausa, la pausa se cierra.
3. **Avisos:**
   - Si fue el propio operador quien reportó la falla, se avisa a quien tenga `solicitud.aprobar`.
   - Si el cambio lo hizo otra persona, se avisa al empleado que tenía el carro.
4. Al terminar el mantenimiento, otro cambio de estatus regresa el carro a `disponible`.

### 5.7 Notificaciones push (patrón Outbox)

1. Una acción de negocio (solicitud nueva, aprobación, rechazo, cambio de estatus) crea la `notificacion` y su mensaje en `outbox_mensaje`, en la **misma transacción**.
2. El `OutboxWorker` revisa cada 5 segundos los pendientes y los envía por Firebase a los celulares registrados del empleado.
   - Estados del mensaje: pendiente → procesando → enviado o fallido.
3. Los mensajes fallidos se reintentan con `POST /outbox/{id}/reintentar`.
4. La bandeja siempre está disponible con `GET /notificaciones`, aunque el push no llegue.

El mismo worker recalcula la ruta procesada cuando llegan puntos GPS a un viaje ya cerrado (H-04, tipo `ruta.procesar`). Cada lote programa un recálculo para `Outbox:RetrasoRutaSegundos` después, salvo que ya haya uno esperando, así que una sincronización completa se recalcula una sola vez y fuera de la petición HTTP. Mientras tanto, `GET …/ruta-procesada` devuelve el cálculo anterior. Si el worker está apagado (`Outbox:Habilitado = false`), la ruta se recalcula dentro de la petición, como antes.

---

## 6. Procesos en segundo plano

| Proceso | Cuándo corre | Qué hace |
|---|---|---|
| Siembra de seguridad | Al arrancar la API | Crea el catálogo de privilegios, el rol Administrador y el usuario admin (sin duplicar). |
| `MinioBucketInitializer` | Al arrancar la API | Crea el bucket de archivos si no existe. Si MinIO no responde, reintenta en segundo plano con espera creciente (H-30d). |
| Migraciones | Al arrancar, con `BaseDatos:MigrarAlIniciar` | Aplica las migraciones pendientes. Con `ConnectionStrings:Migraciones` usa ese login (producción) y no el de la API. |
| Datos demo | Al arrancar, solo en Development con `Seguridad:SembrarDemo` | Crea las empresas demo A y B con sus usuarios, organización, centro de costo y carros. |
| `OutboxWorker` | Cada 5 s (configurable) | Envía los push pendientes, recalcula rutas (`ruta.procesar`) y borra de MinIO los archivos que la BD dejó de usar (`archivo.eliminar`, H-30a: solo si ninguna fila lo usa; si MinIO falla, reintenta). |
| `LimpiezaSesionesWorker` | Cada 6 h (configurable) | Borra, en lotes de 1000, las sesiones expiradas o cerradas hace más de 30 días. |
| `RetencionDatosWorker` | Cada 24 h (`Retencion`) | H-32: borra en lotes los mensajes del outbox enviados o descartados hace más de 30 días y las notificaciones leídas hace más de 90. La bitácora de auditoría no se purga. |
| `ConciliacionArchivosWorker` | Cada 24 h (`Minio:Conciliacion…`) | H-30a: busca archivos de MinIO con más de 24 h que ninguna fila usa (quedan si la API se cae entre subir y confirmar). Por defecto solo los informa en el log; con `ConciliacionBorrarHuerfanos: true` los borra. |
| `RutaViajeModificadaNotification` | Al finalizar, interrumpir o sincronizar un viaje; al llegar puntos o cargas a un viaje cerrado; al corregir | Recalcula la ruta procesada (km por GPS, diferencia contra el odómetro, km/L). |
| Interceptor de auditoría | En cada `SaveChanges` | Escribe `auditoria_evento` por cada cambio, en la misma transacción. Oculta (`***`) cualquier columna cuyo nombre parezca un secreto (`password`, `token`, `hash`…) y no registra la columna técnica `version` (H-32). |

---

## 7. Estados

| Entidad | Estados |
|---|---|
| Carro | `disponible`, `ocupado`, `enMantenimiento` (o dado de baja) |
| Solicitud de reserva | `pendiente`, `aprobada`, `rechazada`, `cancelada`, `finalizada` |
| Viaje | `enCurso` (puede estar en pausa), `finalizado`, `interrumpido` |
| Pausa de viaje | abierta (`fechaFin` = null) o cerrada |
| Mensaje del outbox | `pendiente`, `procesando`, `enviado`, `fallido` |
| Revisión de auditoría | `pendienteInformacion`, `revisado`, `conObservaciones` |
| Motivo de cambio de estatus | `liberacion`, `fallaMecanica`, `choqueOGolpe`, `servicio`, `emergencia`, `otro` |

---

## 8. Configuración (appsettings)

| Sección | Para qué |
|---|---|
| `ConnectionStrings:DefaultConnection` | SQL Server (ej. `Server=localhost,1433;Database=apigasoline;User Id=sa;Password=...;TrustServerCertificate=True;`). En producción es el login `apigasoline_app`, que solo lee y escribe datos. |
| `ConnectionStrings:Migraciones` | Opcional: login con el que se aplican las migraciones (en producción `apigasoline_migrador`, dueño solo de su base). Sin él se usa `DefaultConnection`. |
| `BaseDatos` | `MigrarAlIniciar`: aplica las migraciones pendientes al arrancar. |
| `Jwt` | Emisor, audiencia, clave (mínimo 32 caracteres) y expiración del token de acceso (15 min). |
| `Sesiones` | Refresh token: `RefreshDias` (30), `RefreshMaxDias` (90), `GraciaReusoSegundos` (30), `MaxSesionesPorUsuario` (10), `DirectorioLlaves` (carpeta persistente para las llaves de Data Protection que cifran el refresh vigente; vacío = la de ASP.NET) y limpieza (`LimpiezaHabilitada`, `LimpiezaIntervaloHoras`, `LimpiezaRetencionDias`). |
| `LimiteAuth` | Límite por IP: `LoginPorMinuto` (30), `RefreshPorMinuto` (60). `Habilitado: false` para pruebas de carga. `Cuenta`: pausa por cuenta (`FallosAntesDePausa` 5, `PausaInicialSegundos` 30, `PausaMaximaMinutos` 15, `OlvidarFallosTrasMinutos` 60). |
| `Minio` | Endpoint, credenciales y bucket de archivos. `UseSsl` (API ↔ MinIO) y `PublicUseSsl` (URLs que recibe la app, H-30c; vacío = igual que `UseSsl`). Conciliación: `ConciliacionHabilitada`, `ConciliacionIntervaloHoras` (24), `ConciliacionAntiguedadHoras` (24), `ConciliacionBorrarHuerfanos` (false). |
| `Retencion` | H-32: `OutboxDias` (30), `NotificacionesLeidasDias` (90), `TamanoLote` (1000), `IntervaloHoras` (24), `Habilitada`. |
| `Outbox` | Intervalo, tamaño de lote y bloqueo del worker; `RetrasoRutaSegundos` (15): cuánto espera el recálculo de la ruta de un viaje cerrado para juntar los lotes GPS de una sincronización. |
| `Push` | Proveedor `NoOp` (simulado) o `Firebase`, con su archivo de credenciales. |
| `Seguridad` | `SembrarAlIniciar`, `AdminEmail` y `AdminPassword` del administrador inicial; `SembrarDemo` (solo Development) crea las empresas demo. |

---

## 9. Pruebas

| Proyecto | Qué prueba | Cómo correrlo |
|---|---|---|
| `tests/APIGasoline.Domain.Tests` | Reglas de las entidades. | `dotnet test tests/APIGasoline.Domain.Tests` |
| `tests/APIGasoline.Application.Tests` | Reglas de Application (cálculos, sesiones, alcance, paginación, periodos, perfiles de AutoMapper) y handlers con `UnidadDeTrabajoEnMemoria` (carpeta `EnMemoria`: repositorios en memoria tipados, sin base de datos). | `dotnet test tests/APIGasoline.Application.Tests` |
| `tests/APIGasoline.Architecture.Tests` | Capas, Commands/Queries sealed y que ninguna tabla quede fuera del aislamiento por empresa. | `dotnet test tests/APIGasoline.Architecture.Tests` |
| `tests/APIGasoline.Api.IntegrationTests` | La API completa contra un SQL Server real en Docker (Testcontainers): matriz de fugas entre empresas, lo propio y techo de privilegios, Row-Level Security, empresa inactiva, concurrencia y paginación. Requiere Docker Desktop. Las carpetas `Errores` y `SinDocker` (formato de los errores, validación automática, cifrado de tokens) corren sin Docker. | `dotnet test tests/APIGasoline.Api.IntegrationTests` (sin Docker: `--filter "FullyQualifiedName~Errores\|FullyQualifiedName~SinDocker"`) |

- **Postman:**
  - `postman/APIGasoline.postman_collection.json`: pruebas por módulo.
  - `postman/GasolineApp-DatosDePrueba.postman_collection.json`: crea los datos y usuarios para probar la app.
- **Pruebas de carga (k6):** `pruebas-carga/` (ver su `LEEME.md`; las credenciales se pasan por variables de entorno).

**Documentos relacionados:**

- `docs/CatalogoPrivilegios.md`: los 42 privilegios de la app y sus reglas.
- `BD/README.md`: la base de datos (tablas, aislamiento, Row-Level Security, historial de migraciones).
- `BD/BaseDatos.dbml`: el diagrama de la base de datos (se pega en dbdiagram.io).
