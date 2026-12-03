# Cambios de APIGasoline

El formato sigue [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/) y las versiones siguen [SemVer](https://semver.org/lang/es/).

## [Sin publicar]

### Revisión de arquitectura y contrato HTTP (2026-11-28)

#### Fase 1: formato único de errores y pruebas sin base de datos

- **Todos los errores llevan `codigo` (H-20).** Además de los códigos que ya existían (`VIAJE_EN_CURSO`, `ID_DUPLICADO`, `CARGA_MISMA_FECHA`, `CAMBIO_MAS_RECIENTE`), cada error trae un código general de su tipo: `VALIDACION`, `SOLICITUD_NO_VALIDA`, `REGLA_NEGOCIO`, `NO_AUTENTICADO`, `ACCESO_DENEGADO`, `NO_ENCONTRADO`, `CONFLICTO`, `DUPLICADO`, `MODIFICADO_POR_OTRO`, `ARCHIVO_DEMASIADO_GRANDE`, `DEMASIADAS_SOLICITUDES`, `REINTENTAR`, `ALMACENAMIENTO_NO_DISPONIBLE` y `ERROR_INTERNO` (`CodigosError`). Los 401, 403 y 429 ya responden con `application/problem+json`.
- **400 de validación automática en el mismo formato (H-19).** `[Required]`, `[StringLength]`, `[Range]`, JSON mal formado o un enum desconocido responden con `detail` en español (el primer error), `codigo: "VALIDACION"` y `errors` con los nombres de campo del JSON (`kilometrajeActual`, no `KilometrajeActual`). Ya no salen los textos en inglés de ASP.NET.
- **Dos viajes al mismo tiempo en el mismo carro (H-20).** Si dos `POST /api/viajes` (o `/sincronizar`) chocan en el índice único, la segunda petición responde como reintento (mismo `viajeId`), como `409 VIAJE_EN_CURSO` con el id del otro viaje, o como `503 REINTENTAR`. Antes salía el 409 genérico del índice, sin código ni id.
- **Cuerpo o formulario mal formado (H-20).** Un multipart roto o un cuerpo cortado responde 400 `SOLICITUD_NO_VALIDA` (o 413 si excede el límite) en lugar de 500.
- **Peticiones canceladas por el cliente (H-18).** Ya no se registran como "Error no controlado" ni intentan escribir un 500 a una conexión cerrada.
- **`DomainException` acepta un código** y se agrega `ConflictoDominioException` (409) para las reglas que chocan con el estado actual de la entidad. La usan las fases siguientes.

#### Fase 2: cambios de estado idempotentes (H-01, H-05)

- **Finalizar e interrumpir un viaje son idempotentes (H-01).** Si la app reenvía el mismo cierre (misma fecha de fin y kilometraje; en interrumpir también el motivo), la API responde **200** con el viaje y no lo vuelve a aplicar (ni avanza otra vez el kilometraje del carro ni reprocesa la ruta). Si el viaje ya está cerrado de otra forma responde **409 `VIAJE_YA_CERRADO`** con `estado`, en lugar del 400 que dejaba el viaje atascado en el teléfono.
- **Pausar, reanudar y liberar son idempotentes (H-05).** La misma `fecha` (o, en liberar, la misma `fechaLiberacion` o ninguna) responde **200**. Un estado distinto responde **409** con `YA_EN_PAUSA`, `NO_EN_PAUSA`, `VIAJE_NO_EN_CURSO` o `RESERVA_NO_APROBADA`. El **400** queda solo para datos inválidos (fecha antes del inicio, etc.).
- **Desvincular una reserva que ya no está aprobada** también responde 409 `RESERVA_NO_APROBADA` (antes 400), porque comparte la regla con liberar.
- Los datos de un 409 que son enums (por ejemplo `estado`) van como texto en camelCase (`"finalizado"`), igual que en el resto de la API.

#### Fase 3: sesión y refresh token (H-02, H-14)

- **Refresh idempotente dentro de la gracia (H-02).** Si la respuesta de `POST /api/auth/refresh` se pierde y la app repite la petición con el token anterior dentro de `Sesiones:GraciaReusoSegundos` (30 s), la API responde **200** con un JWT nuevo y el **mismo** refresh vigente, en lugar de 401. Antes, el operador tenía que volver a escribir su contraseña y el reintento quedaba registrado igual que un robo. Fuera de la gracia la regla no cambia: se cierra la sesión.
  - El refresh vigente se guarda **cifrado** con ASP.NET Core Data Protection en `sesion_usuario.token_cifrado` (migración `SesionTokenCifrado`), nunca en claro. Se borra al cerrar la sesión.
  - Nueva opción `Sesiones:DirectorioLlaves`: carpeta persistente para las llaves de Data Protection. Sin ella, un reintento justo después de reiniciar la API responde `401 SESION_YA_RENOVADA` (sin cerrar la sesión).
  - Si dos renovaciones con el mismo token chocan en la base de datos, la segunda responde con el token de la primera en lugar de 401.
- **Los 401 de refresh traen `codigo`:** `SESION_INVALIDA` (token desconocido o sesión expirada), `SESION_REVOCADA` (sesión cerrada) y `SESION_YA_RENOVADA` (no borrar la sesión si la app tiene un refresh más reciente).
- **"Contraseña actual incorrecta" responde 400 `CONTRASENA_INCORRECTA`** en lugar de 401 (H-20), que un cliente con renovación automática tomaba como sesión vencida.
- **Conflictos de concurrencia sin depender del nombre de la excepción de EF (H-14).** `IUnitOfWork.SaveChangesAsync` lanza `ConflictoDeConcurrenciaException` (Domain) y descarta los cambios pendientes; el refresh ya no compara `GetType().Name`. Sin atrapar, sigue respondiendo `409 MODIFICADO_POR_OTRO`.

#### Fase 4: sincronización offline (H-03, H-06, H-07, H-10)

- **Lote GPS parcial (H-03).** Un punto con fecha fuera del periodo del viaje (más de 5 min antes del inicio o después del fin) ya no rechaza todo el lote con 400: se descarta, se cuenta en el nuevo campo `fueraDeVentana` de la respuesta y los demás puntos se guardan. Pasaba cuando un supervisor cerraba el viaje mientras el teléfono seguía grabando sin red, o con el reloj del teléfono adelantado. Las coordenadas inválidas siguen respondiendo 400.
- **UUID del teléfono en solicitudes de reserva y carros (H-06).** `POST /api/solicitudes-reserva` acepta `solicitudReservaId` y `POST /api/carros` acepta `carroId` (opcionales, con la misma semántica que `viajeId`): reenviar con el mismo id regresa el registro ya creado; un id de otro registro responde `409 ID_DUPLICADO`.
  - Sin id, los 409 traen con qué reconciliar: `SOLICITUD_PENDIENTE` con el `solicitudReservaId` de la pendiente y `PLACAS_DUPLICADAS` con el `carroId` que tiene esas placas.
- **Viaje sin red con la reserva liberada (H-07).** Un viaje se acepta si la reserva se liberó o canceló (después de aprobarse) después de que el viaje empezó. Antes, si un administrador desvinculaba el carro mientras el operador manejaba sin red, el viaje (con sus cargas y su ruta) quedaba bloqueado en el teléfono. Si la reserva no permitía usar el carro a la hora de inicio: `409 RESERVA_NO_VIGENTE`. Una reserva cancelada ANTES del inicio del viaje ahora se rechaza también al sincronizar (antes se aceptaba cualquier cancelada). Sin reserva y con el carro ocupado: `409 CARRO_NO_DISPONIBLE`.
- **Editar un carro con el odómetro viejo (H-10).** `PUT /api/carros/{id}` con un `kilometrajeActual` menor al actual conserva el actual y aplica lo demás, en lugar de rechazar toda la edición con 400.
- `ViajeValidator` se divide en `ValidarInicioEnLineaAsync` y `ValidarSincronizacionAsync` (sin el booleano `esSincronizacion`, parte de H-13).
- `ICarroRepository.PlacasExistsAsync` y `ISolicitudReservaRepository.ExistePendienteAsync` pasan a `GetIdPorPlacasAsync` y `GetIdPendienteAsync` (devuelven el id para el 409).
- Postman: 15.4 revisa `PLACAS_DUPLICADAS` y 15.5 espera 200 con el kilometraje conservado.

#### Fase 5: configuración de producción, Docker y CI (H-11, H-17, H-34, H-35)

- **⚠️ La API no arranca en Production con valores inseguros (H-11).** Revisa el `.env` antes de desplegar (ver `docs/Despliegue-AWS.md`). Se rechazan: la `JWT_KEY` de ejemplo, corta o predecible; `MINIO_PUBLIC_ENDPOINT=auto` o vacío; `ALLOWED_HOSTS=*` o vacío; y una `ADMIN_PASSWORD` de ejemplo o que no cumpla la política. Se listan todos los problemas juntos. No aplica en Development ni en Pruebas.
- **El administrador inicial pasa por la política de contraseñas** al crearse (antes se hasheaba sin revisar).
- **Si la siembra de seguridad falla en producción, la API no arranca (H-17)**, igual que con las migraciones. En Development solo se registra el error.
- **`docker-compose.prod.yml` (H-11, H-35):**
  - Variables obligatorias con `${VAR:?mensaje}`: si falta una, el compose se detiene y dice cuál.
  - Healthcheck de la API y límites de memoria y CPU para la API y SQL Server (`MSSQL_MEMORY_LIMIT_MB`).
  - Imagen de la API etiquetada con `API_VERSION` (para volver atrás), e imágenes de SQL Server y MinIO configurables (`MSSQL_IMAGE`, `MINIO_IMAGE`) para fijarlas por etiqueta o digest.
  - Volumen `api-llaves` para las llaves de Data Protection (H-02).
- **Dockerfile (H-35):** la API corre como usuario sin privilegios (`USER $APP_UID`), con `HEALTHCHECK` y la versión en una etiqueta de la imagen.
- **`/salud` revisa la base de datos:** responde `503` con `"baseDatos": "sin conexión"` si no la alcanza en 3 s (lo usa el healthcheck).
- **`SESSION_CONTEXT` de solo lectura (H-34 a):** la empresa y `ve_todas` se fijan con `@read_only = 1`; una inyección SQL futura no podría cambiarlos en esa conexión. Las migraciones usan siempre un contexto propio sin interceptores (las de datos fijan su propio contexto).
- **CI (H-35):**
  - Las acciones van fijadas por SHA, con la versión en un comentario.
  - Paquetes con vulnerabilidad alta o crítica: el paso falla (antes solo avisaba). `Directory.Build.props` activa NuGetAudit con NU1903 y NU1904 como error al restaurar.
  - Cobertura de las pruebas unitarias (Cobertura XML en los artefactos).
  - Job nuevo `imagen`: construye la imagen, revisa que no corra como root y la escanea con Trivy (falla con vulnerabilidades críticas que ya tienen parche).
  - `.github/dependabot.yml` para NuGet, acciones y la imagen base (sin subir de mayor a AutoMapper ni a MediatR, H-36).

#### Fase 6: costo de la ruta GPS (H-04, H-33, H-28)

- **Deduplicar un lote GPS lee solo su rango (H-04).** Antes cada lote cargaba TODOS los momentos de captura del viaje (unas 28 800 filas en 8 h a 1 punto por segundo), en cada reintento. Ahora lee solo los puntos guardados entre el primer y el último momento del lote, con el índice único (viaje, momento).
- **La ruta de un viaje cerrado se recalcula en segundo plano, una vez por sincronización (H-04).** Antes, cada lote que llegaba después de cerrar el viaje recalculaba la ruta completa (distancia, Douglas-Peucker, polilínea) dentro de la petición, y el costo de una sincronización crecía de forma cuadrática. Ahora cada lote programa en el outbox un mensaje `ruta.procesar` para `Outbox:RetrasoRutaSegundos` después (15 por defecto), salvo que ya haya uno esperando. Se guarda en la misma transacción que los puntos, y el worker lo procesa en su propio scope. Con el worker apagado se recalcula como antes.
- **`punto_ruta` sin índices redundantes (H-33).** La migración `PuntoRutaSinIndicesRedundantes` quita `ix_punto_ruta_empresa_id` (lo cubre `ix_punto_ruta_empresa_id_viaje_id`) y `uq_punto_ruta_empresa_id_punto_ruta_id` (ninguna tabla apunta a un punto GPS).
- **Espera entre reintentos inyectable (H-28).** El lote GPS ya no usa `Task.Delay` ni `Random.Shared` directamente: `IEsperaReintentos` (Infrastructure: 50, 100, 200 ms con azar). Las pruebas la reemplazan por una que no espera.
- `OutboxMensaje.Crear` acepta `procesarDesde`; `IOutboxMensajeRepository.ExistePendienteAsync`; `IPuntoRutaRepository.GetTimestampsByViajeAsync` recibe el rango.

#### Fase 14: cada handler recibe solo los repositorios que usa (H-12)

- **`IUnidadDeTrabajo`** (Domain): solo `SaveChangesAsync`, `SaveChangesSalvoConcurrenciaAsync` y `EjecutarEnTransaccionAsync`. `IUnitOfWork` la extiende y sigue con los 27 repositorios para los handlers sin migrar.
- **Repositorios en DI**: `IUnidadDeTrabajo` y cada repositorio se resuelven desde el mismo `IUnitOfWork` del scope (mismo `DbContext`, mismos cambios pendientes y misma transacción).
- **Handlers migrados (11):** `CambiarEstatusCarro`, `CreateSolicitudReserva`, `CreateCargaCombustible`, `UpdateCargaCombustible`, `SincronizarViaje`, `FinalizarViaje`, `InterrumpirViaje`, `Login`, `RefrescarSesion`, `GetPerfil` y `GetPrivilegiosUsuario`.
- **Helpers con dependencias precisas:**
  - `PausasViaje`, `DatosSolicitud`, `CentroCostoValidator` y `CargaCombustibleValidator` reciben los repositorios que usan.
  - `ArchivoTransaccion` recibe `IUnidadDeTrabajo`.
  - `ViajeValidator` y `PerfilUsuarioBuilder` pasan a ser servicios inyectables (scoped) con sus repositorios.
- **Reglas:**
  - `DependenciasUnitOfWorkTests`: un handler nuevo con `IUnitOfWork` falla, y la lista de los 127 que aún lo reciben solo puede bajar.
  - `ReglasHandlersTests`: hasta 7 servicios sin contar el acceso a datos, y hasta 6 repositorios.
  - `QueriesSoloLeenTests` también revisa `IUnidadDeTrabajo`.
- Pruebas: `ServiciosConRepositorios` arma `ViajeValidator` y `PerfilUsuarioBuilder` con los repositorios en memoria.
- Sin cambios de comportamiento ni de contrato HTTP.

#### Fase 13: Application más cerrada (H-26)

- **Handlers, perfiles de AutoMapper y helpers pasan a `internal sealed`**: 141 handlers, 21 perfiles y 36 helpers y tipos de soporte (validadores de viaje y carga, cálculo de rutas y reportes, almacenamiento, sesiones, outbox, notificaciones internas). MediatR y AutoMapper los siguen registrando: recorren todos los tipos del ensamblado.
- Siguen públicos los contratos: Commands, Queries, DTOs, interfaces, excepciones y settings, más 17 tipos que usan la API o Infrastructure (lista en `SuperficieApplicationTests`).
- `InternalsVisibleTo` hacia `APIGasoline.Architecture.Tests` y `APIGasoline.Api.IntegrationTests` (ya estaba hacia `APIGasoline.Application.Tests`).
- Nueva prueba `SuperficieApplicationTests`: falla si aparece un tipo público fuera de las reglas o un handler público.
- Sin cambios de comportamiento ni de contrato HTTP.

#### Fase 12: fechas en UTC (H-09, mediano plazo)

- **La BD guarda UTC.** La migración `FechasEnUtc` suma 6 horas a las 42 columnas `datetime2` de las 21 tablas (México no tiene horario de verano desde 2022, así que es exacto). Los defaults pasan de `SYSDATETIME()` a `SYSUTCDATETIME()` (migración `DefaultsFechaUtc`). Las columnas `date` (periodo de una revisión) no cambian.
- **`IDateTimeProvider.Now` pasa a `UtcNow`** y `ZonaNegocio` (hora del centro de México) se usa solo en los bordes: PDF y Excel, el nombre del archivo del reporte, el mensaje de "viaje en curso", el año en curso de un carro y la salida para clientes viejos.
- **EF Core:** todas las fechas se leen con `Kind = Utc` (`FechaUtcConverter`).
- **Contrato:**
  - La entrada no cambia: con zona se respeta; sin zona es hora de México. Ahora todo queda en UTC.
  - **Nuevo encabezado `X-Formato-Fecha: utc`**: las fechas de la respuesta van en UTC con `Z`. Sin el encabezado salen como antes (hora de México sin zona), así la app y la web actuales siguen funcionando sin cambios.
  - `expiraEnUtc` y `refreshExpiraEnUtc` siguen siempre en UTC con `Z`.
- **La API ya no exige `TZ=America/Mexico_City`**: se quitó la validación de zona al arrancar. `TZ` queda solo para que los logs salgan en hora de México.
- GPX: la hora se escribe tal cual (ya es UTC).
- Sin cambiar: los JSON ya guardados en `auditoria_evento` (valores antes y después) y en `outbox_mensaje` conservan la hora local de cuando se escribieron; los nuevos llevan UTC con `Z`.
- **Clientes:** la app (GasolineProject) y la web (webGasoline) ya mandan `X-Formato-Fecha: utc` y muestran las fechas en la zona del dispositivo. La salida sin zona se queda para las versiones de la app que ya están instaladas; **se retira** cuando todos los teléfonos tengan la versión nueva (quitar la rama `else` de `FechaJsonConverter` y de `RespuestaProblema`).

#### Fase 11: imágenes fijas y SESSION_CONTEXT en serie (H-35)

- **SQL Server fijado a `2022-CU28-ubuntu-22.04`** (16.0.4325.4) en lugar de `2022-latest`, en `docker-compose.prod.yml`, `docker-compose.yml`, el CI, las pruebas de integración (`Escenario.cs`, que ahora lee `MSSQL_IMAGE`) y el AppHost. Una sola versión en todos lados; subir de CU es un cambio explícito.
- **Banderas de traza 11042 y 9432** al arrancar SQL Server (producción, desarrollo y pruebas de integración). `SESSION_CONTEXT`, que usa la seguridad por filas en cada consulta, puede devolver resultados incorrectos o generar volcados en planes paralelos cuando la conexión se reutiliza del pool; es un problema conocido que sigue abierto en la CU28, y esta es la mitigación de Microsoft. El filtro por empresa de EF Core no depende de `SESSION_CONTEXT`, así que seguía protegiendo los datos.
- **MinIO fijado por digest** en lugar de solo por fecha.
- `docs/Despliegue-AWS.md`: pasos para subir de CU, comprobar las banderas (`DBCC TRACESTATUS(-1)`) y volver atrás.

#### Fase 10: riesgos aceptados y licencias (A004, H-35f, H-36)

- **A004 (sin HTTPS):** nueva condición para reabrirlo: antes de que el refresh token o las fotos de identidad pasen por una red que no controlemos, aunque siga siendo una sola empresa. Las mitigaciones se actualizaron con lo que cambió en H-15: el límite por IP es de 30 intentos por minuto (antes 10) y hay pausa progresiva por cuenta.
- **H-35f aceptado:** `TrustServerCertificate=True` y MinIO sin TLS en la red interna de Docker. Se cierra junto con A004.
- **H-36 aceptado:** AutoMapper se queda en 15.1.4 (la 14.x libre tiene una vulnerabilidad alta sin parche) y MediatR en 12.5.0, la última con licencia abierta. Falta confirmar si el cliente califica para la licencia Community de AutoMapper.
- **MediatR fijado exacto (`[12.5.0]`)** en `APIGasoline.Application.csproj`, y Dependabot ignora MediatR 13 en adelante. AutoMapper sigue recibiendo parches de la 15.x.
- `.env.production.example` explica cuándo aplica la licencia Community de AutoMapper.

#### Fase 9: datos y seguridad en profundidad (H-15, H-16, H-26, H-30 a H-33, H-34c)

**⚠️ Para desplegar:**

- Migración `VersionFilaIndicesYBorradoAuditado`: columna `version` (rowversion) en `viaje`, `carga_combustible` y `solicitud_reserva`; 5 índices nuevos; `usuario_rol` y `rol_privilegio` pasan de `CASCADE` a `RESTRICT`.
- Variable nueva `MINIO_PUBLIC_USE_SSL` (`.env`): `true` si las URLs de fotos se sirven por HTTPS.
- Secciones nuevas: `LimiteAuth:Cuenta`, `Retencion` y `Minio:Conciliacion…` (todas con valores por defecto).

**⚠️ Cambios que la app debe revisar:**

- **Login (H-15):** tras 5 contraseñas incorrectas seguidas para un correo, el login responde `429 DEMASIADAS_SOLICITUDES` con `Retry-After` (30 s, y se duplica hasta 15 min), aunque la contraseña sea correcta. El límite por IP subió de 10 a 30 por minuto (varios operadores detrás de la misma red).
- **Concurrencia (H-31):** editar, corregir o cerrar un viaje, una carga o una solicitud al mismo tiempo que otra petición responde `409 MODIFICADO_POR_OTRO`.
- **Origen (H-16):** mandar `plataforma` (`android`, `ios`, `web`) en `POST /api/auth/login`; con eso la auditoría registra el origen desde la sesión y no desde `X-Origen`.

**Cambios:**

- **H-15:** pausa progresiva por cuenta (`IntentosLoginEnMemoria`, en memoria) y `ValidadorCredenciales`, que también calcula el hash cuando el correo no existe y pausa igual (no revela qué correos existen). Rehash automático si cambian las iteraciones de PBKDF2 (`IPasswordHasher.NecesitaRehash`).
- **H-16:** claim `origen` en el JWT según la plataforma de la sesión; `UsuarioActual.Origen` lo prefiere sobre el encabezado.
- **H-26:** los tipos de Infrastructure son `internal sealed` salvo los 10 que la API necesita; las pruebas los ven con `InternalsVisibleTo`. `SuperficieInfrastructureTests` falla si aparece uno público nuevo. `ExceptionHandlingMiddleware` y `ProcesadorOutbox` son `sealed`.
- **H-30 (archivos):**
  - (a) El archivo anterior o eliminado se borra por el outbox (`archivo.eliminar`), en la misma transacción que el cambio y con reintentos, y solo si ninguna fila lo usa (`IReferenciasArchivo`). Antes era un intento único después del commit. `ConciliacionArchivosWorker` encuentra los huérfanos (solo informa por defecto). Borrar un viaje programa el borrado de sus fotos del tablero.
  - (c) `Minio:PublicUseSsl` separado de `UseSsl`.
  - (d) `MinioBucketInitializer` reintenta con espera creciente.
  - (e) Un archivo que no se puede validar se rechaza (antes fallaba abierto).
- **H-31:** rowversion en `Viaje`, `CargaCombustible` y `SolicitudReserva` (propiedad sombra `Version`).
- **H-32:**
  - Borrar un rol, un usuario o un privilegio quita sus asignaciones una por una (auditadas); FK `RESTRICT`.
  - Borrar un viaje deja en el evento cuántos puntos GPS y pausas se fueron con él.
  - La auditoría oculta cualquier columna cuyo nombre parezca un secreto (falla cerrado) y no registra `version`.
  - `RetencionDatosWorker` purga en lotes el outbox procesado (30 días) y las notificaciones leídas (90). Las sesiones viejas se borran en lotes. La auditoría no se purga.
- **H-33:** índices `viaje (empresa, estado, fecha_inicio)`, `viaje (empresa, operador, fecha_inicio)` (reemplaza a `(empresa, operador)`), `solicitud_reserva (empresa, estado, fecha_solicitud)`, `carga_combustible (empresa, fecha_carga)` y `auditoria_evento (fecha_hora)`. El último kilometraje por carro es una consulta por lote (antes una por carro). Los `Contains` de la revisión de combustible van en lotes de 1000 ids (límite de 2100 parámetros). El tope de cargas del reporte se aplica en la consulta (`Take(max + 1)`), también en la vista previa (50,000).
- **H-34c:** un privilegio de plataforma solo cuenta si viene de un rol global (`GetClavesEfectivasAsync`) y el guardián de escrituras rechaza asignarlo a un rol de empresa o pasar a plataforma uno que ya está en roles de empresa.

#### Pruebas de la fase 9

- Sin Docker: `SeguridadYDatosFase9Tests` (pausa por cuenta, rehash, origen, rowversion, `RESTRICT`, índices, columnas sensibles, lotes, HTTPS público) y el 429 en `ExceptionHandlingMiddlewareTests`.
- `EliminacionArchivosTests` (outbox `archivo.eliminar`) y `OrigenSesionTests`.
- Arquitectura: `SuperficieInfrastructureTests`.

#### Fase 8: resto del contrato HTTP (H-08, H-09 corto plazo, H-21 a H-25)

**⚠️ Cambios que la app debe revisar:**

- **Llaves de archivos fuera de las respuestas (H-23).** `fotoVehiculo`, `fotoComprobante`, `fotoPerfil`, `fotoLicencia`, `fotoTableroInicial`, `fotoTableroFinal` y `fotoEvidencia` ya no salen en el JSON (revelaban la estructura del bucket); solo sus `...Url`. Para saber si hay foto, usar la URL (null = sin foto). `DispositivoDto` ya no devuelve `tokenFcm`.
- **Fechas sin zona en todas las respuestas (H-09).** Las fechas creadas en la misma petición salían con `-06:00` y las leídas de la BD sin zona; ahora todas salen sin zona, en hora local del servidor. Solo `expiraEnUtc` y `refreshExpiraEnUtc` siguen en UTC con `Z`.
- **Numéricos obligatorios (H-21).** `latitud` y `longitud` de los puntos GPS, `kilometrajeInicial` (iniciar y sincronizar viaje) y `kilometrajeActual` (crear y editar carro) responden 400 `VALIDACION` si faltan; antes llegaban como 0 y pasaban.
- **Listados paginados (H-24).** Cambios de estatus, revisiones de auditoría y rutas con alerta devuelven 50 por defecto (antes, todo). Usuarios, empleados, centros de costo, usuario-roles y rol-privilegios devuelven hasta 200 sin `?tamanoPagina=`. El total viene en `X-Total-Count`.
- **Reporte de flota sin fechas (H-08).** Sigue siendo el último mes (no "todo el historial"); la respuesta trae `periodoPorDefecto: true` y el PDF lo indica. La app debe mostrar `desde` y `hasta` de la respuesta.

**Cambios:**

- **Fechas (H-09, corto plazo).** Un binder global (`FechaHoraLocalModelBinder`) convierte a hora local las fechas con zona que llegan por formulario, query o ruta; ya no hace falta `AHoraLocal()` en cada `[FromForm]`. El JSON escribe siempre sin zona. `ValidacionProduccion` rechaza arrancar en producción si el servidor no está en `America/Mexico_City`, y una prueba falla si las pruebas corren en otra zona. Guardar en UTC (mediano plazo) sigue pendiente de decisión.
- **Contratos (H-21).** Los `[StringLength]` usan las constantes del dominio (`Carro.MarcaMaxLength`…) en lugar de 55 literales. `ContratoEnumsTests` guarda los valores de los enums que ven los clientes: renombrar uno rompe la prueba hasta actualizarla a propósito.
- **OpenAPI (H-22).** `ConvencionRespuestasError` declara en cada endpoint sus errores (500 siempre; 400, 401, 403, 404, 409 y 429 según el caso) con el esquema `ProblemaApi` (incluye `codigo` y `errors`). `GenerateDocumentationFile` lleva los comentarios `///` al documento.
- **Paginación (H-24).** `Paginacion.Catalogo` (200 por defecto). `GET /api/usuarios` proyecta en SQL (`UsuarioListado`) sin leer el hash de la contraseña. Las URLs firmadas solo se generan para la página devuelta.
- **Privilegios del detalle (H-25).** Las cargas de un viaje, su ruta procesada y su mapa piden lo mismo que el detalle del viaje: `viaje.ver_detalle` o `viaje.registrar` (y `auditoria.ver`). Sin `viaje.ver_todos`, solo de los viajes propios (ya lo validaban los handlers). `viaje.ver_propios` solo da la lista; está documentado en `CatalogoPrivilegios.md`.

**Deprecado (H-21):** `empleadoId` en `CambiarEstatusCarroRequest` y `empleadoConfirmadorId` en `AprobarSolicitudReservaRequest` y `RechazarSolicitudReservaRequest` se ignoran desde la versión 2 y **se retiran en la 3.0.0, no antes del 2027-03-01**.

#### Pruebas de la fase 8

- Sin Docker: `ContratoFechasTests` (salida sin zona, `Z` solo en UTC, entrada por JSON, formulario y query, zona del servidor) y `OpenApiErroresTests` (errores declarados en los ~140 endpoints y documento OpenAPI con `ProblemaApi`).
- Arquitectura: `ContratoEnumsTests` y `DtosSinDatosInternosTests` (ningún DTO expone llaves `Foto…`, `TokenFcm` ni `PasswordHash`).
- `ListadosPaginadosTests` y `PaginacionYPeriodoTests` (periodo por defecto).
- Postman: las pruebas de foto y comprobante revisan que la llave no salga y que la URL esté firmada.

#### Fase 7: diseño de handlers y pruebas (H-12, H-13, H-27, H-28, H-29)

- **Una sola forma de usar transacciones (H-28).** `IUnitOfWork.EjecutarEnTransaccionAsync(operacion)` reemplaza los siete bloques `Begin / try / Commit / catch Rollback` escritos a mano (cambio de estatus, reservas, desvincular, siembras, outbox y subida de archivos). Deshace aunque el cliente cancele y se suma a una transacción ya abierta. `BeginTransactionAsync`, `CommitTransactionAsync` y `RollbackTransactionAsync` salieron de la interfaz.
- **Handlers largos divididos (H-13).** `CambiarEstatusCarro` queda en tres pasos con nombre: `ValidarPrecondicionesAsync`, `InterrumpirViajeAfectadoAsync` y `NotificarCambioAsync`. `DetectorAlertasRevision.Detectar` orquesta tres detectores (viajes, cargas y posibles duplicados). El comportamiento no cambia.
- **Reglas del dominio en un solo lugar (H-27).**
  - `Carro.Actualizar(...)` aplica la edición completa del catálogo en un paso (antes eran siete llamadas desde el handler).
  - `Kilometraje.Maximo` y `Kilometraje.Validar`: carro y viaje comparten el límite y el mensaje. `AvanzarKilometraje` ahora también rechaza negativos. Se quitó `Carro.ActualizarKilometraje`, que no se usaba y tenía otra regla.
  - `Redondeo.DosDecimales` (los medios hacia arriba) para km/L, precio por litro y reportes. Antes la app usaba el redondeo bancario y el reporte no: 2.345 km/L salía 2.34 en la app y 2.35 en el reporte.
- **Controladores `sealed` (H-29).**

#### Pruebas de la fase 7

- Handlers sin base de datos (H-12): `CambiarEstatusCarroTests` (reglas, viaje interrumpido, avisos al que tiene el carro y a los confirmadores, rollback), `CargasCombustibleHandlersTests` (alta, reintento, comprobante borrado si el guardado falla, corrección con motivo y privilegio, borrado) y `SincronizarViajeTests`.
- `RegistroViajeEscenariosTests` corre los handlers reales en lugar de rearmar sus pasos (H-29).
- Reglas de arquitectura nuevas (`ReglasHandlersTests`, H-29): Application no usa `DateTime.Now`/`UtcNow`, `Task.Delay`, `Thread.Sleep`, `Random` ni `Type.Name`; ningún handler recibe más de 7 dependencias; los controladores son `sealed`. Las queries tampoco pueden llamar a `EjecutarEnTransaccionAsync`.
- `UnidadDeTrabajoEnMemoria`: `EjecutarEnTransaccionAsync` (cuenta confirmadas y deshechas) y repositorios en memoria de notificaciones y cargas.

#### Pruebas

- `CostoLoteGpsTests` (rango leído, un solo recálculo por sincronización, reintentos sin esperar) y `ProcesadorOutboxRutaTests`.
- `ValidacionProduccionTests` y `SaludSinBaseDatosTests` (sin Docker); `SaludTests` revisa `baseDatos`.
- `LotePuntosRutaParcialTests`, `CarrosOfflineTests`, `CrearSolicitudOfflineTests`, `ReservaVigenteAlRegistrarViajeTests` y pruebas de dominio de `PermitiaIniciarViajeEn` y de los UUID del teléfono.
- Refresh: reintento dentro de la gracia, llaves perdidas, usuario desactivado durante el reintento, choque de dos renovaciones y códigos de los 401 (`RefrescarSesionCommandTests`); `SesionUsuarioTests`; `CambiarPasswordTests`; `CifradoTokensTests` (sin Docker) y `RefreshReintentoTests` (integración).
- `EstadosViajeIdempotentesTests` y `LiberarReservaIdempotenteTests` (handlers con `UnidadDeTrabajoEnMemoria`), pruebas de dominio de los reintentos e `IdempotenciaViajesTests` (integración, requiere Docker).
- `UnidadDeTrabajoEnMemoria` (H-12): `IUnitOfWork` en memoria y tipado, con repositorios en memoria para sesiones, usuarios, empleados, roles, privilegios y viajes. Reemplaza el `DispatchProxy` con nombres de método como texto: renombrar un método rompe la compilación de la prueba, no su ejecución. `Application` expone sus tipos internos a `APIGasoline.Application.Tests` (`InternalsVisibleTo`).
- `ExceptionHandlingMiddlewareTests` y `RespuestasDeErrorHttpTests` (carpeta `Errores`): corren sin Docker con `ApiSinBaseDatosFactory`.
- `ChoqueAlRegistrarViajeTests`.

### Revisiones anteriores (A001 a A009, N001 a N006)

Correcciones de las revisiones de aislamiento multiempresa (A001 a A009) y de correcciones (N001 a N006). HTTPS (A004) queda pendiente.

### ⚠️ Cambios que pueden afectar a los clientes

- **Lote GPS simultáneo (N001):** si el mismo lote choca con otro envío al mismo tiempo, la API reintenta sola; si aun así no puede, responde **503 con `Retry-After`** en lugar de 500.
- **Administrar a otro usuario (A008):** desactivarlo, cambiarle el correo o cerrarle sesiones exige tener todos sus privilegios (403 si no).
- **Registrar un celular ya registrado en otra empresa (A006):** el mensaje del 409 ya no dice "de otra empresa".
- **Placas únicas por empresa (A006):** dos empresas pueden registrar las mismas placas (migración `PlacasUnicasPorEmpresa`); repetirlas en la misma empresa sigue respondiendo 409.
- **Conflictos al editar carros:** `POST` y `PUT /api/carros` aceptan `fechaEdicion` (cuándo se hizo el cambio en el celular). Gana el cambio más reciente, no el último que llega: si otro celular ya guardó uno posterior, el `PUT` responde **409 con `codigo: "CAMBIO_MAS_RECIENTE"`** y no aplica nada. Sin `fechaEdicion` se usa la hora del servidor (versiones viejas de la app funcionan igual). Una hora en el futuro se toma como la del servidor. Migración `CarroFechaEdicion` (columna `carro.fecha_edicion`, NULL en los carros existentes).
- **AutoMapper 15.1.4 (N005):** corrige GHSA-rvv3-g6hj-g44x, GHSA-6vhm-j9h7-f9gh y GHSA-gpwp-5797-mjff. Desde la versión 15 pide licencia: en producción se configura `AUTOMAPPER_LICENSE_KEY` en el `.env` (sin ella solo escribe un aviso en el log).

### Seguridad

- **A005:** `auditoria_evento`, `outbox_mensaje` y `sesion_usuario` entran al aislamiento: filtro de EF, guardián de escrituras y Row-Level Security (migración `AislamientoTablasTecnicas`). Los eventos de auditoría de asignaciones de roles quedan con la empresa de quien hizo el cambio.
- **N004:** la bitácora es de solo inserción para el login de la API (`DENY UPDATE, DELETE`, migración `BitacoraSoloInsercion` y `crear-logins.sql`).
- **A007:** la BD exige que el usuario de un empleado sea de la misma empresa o de ninguna (migración `EmpleadoUsuarioMismaEmpresa`).
- **A003:** tope de 16 hosts para firmar URLs de MinIO con `PublicEndpoint = auto`. En producción `MINIO_PUBLIC_ENDPOINT` queda fijo y `ALLOWED_HOSTS` limita el encabezado `Host` (`AllowedHosts` en el compose).
- **N005:** `System.Security.Cryptography.Pkcs` fijado en 10.0.14.

### Corregido

- **A001:** las fechas JSON con `Z` (UTC) se pasan a la hora local del servidor, como las que traen offset.
- **A002:** eliminar una carga ya no borra la foto del ticket (es evidencia).
- **N002, N003:** documentación de 400/413 y restos de MySQL.

### Documentación

- `docs/RiesgosAceptados.md`: riesgos aceptados por escrito (A004 sin HTTPS por ahora, A006 correo único global, N006 asignaciones sin paginar).

### Pruebas

- `FechasConZonaTests`, casos de A005 y A007 en `SeguridadPorFilasTests`, dos casos de techo de usuarios en la matriz de lo propio (el gestor de roles de las pruebas ahora también tiene `usuario.ver` y `usuario.gestionar`), `MigracionesTests` (A009) y lotes GPS encimados (N001).

## [2.0.0] - 2026-11-12

Versión que cierra la revisión de código CR-9e1766d9852c005af924 (hallazgos F001 a F017) y cambia el motor a SQL Server. El despliegue paso a paso está en `docs/Despliegue-AWS.md`.

### ⚠️ Cambios que rompen compatibilidad

- **Motor de base de datos:** de MySQL 8 a **SQL Server 2022**. Las migraciones de MySQL se retiraron; una base de MySQL no se migra sola.
- **Estructura organizacional:** la empresa es la raíz. `EmpresaDto` ya no tiene `corporativoId` ni `divisionId`; `CorporativoDto` y `DivisionDto` tienen `empresaId` y `DivisionDto` ya no tiene `corporativoId`. Corporativos y divisiones son de cada empresa y se ligan N:M (`/api/corporativos/{id}/divisiones/{divisionId}`).
- **Listados paginados:** carros, viajes, solicitudes, cargas, notificaciones y puntos GPS devuelven una página (50 por defecto, máximo 200; puntos 1000 y máximo 5000). El total viene en `X-Total-Count`. Una app que no pagina ve solo los 50 más recientes.
- **Reportes de flota:** sin fechas son del último mes (antes, todo el historial) y el periodo máximo es de 366 días.
- **El actor sale del token:** `empleadoConfirmadorId` (aprobar y rechazar solicitudes) y `empleadoId` (cambiar estatus de un carro) se ignoran; un usuario sin empleado ya no puede hacer esas acciones.
- **Empresa inactiva:** no puede iniciar sesión (403) ni renovar el token (401), y solo la plataforma la activa o desactiva.
- **Producción:** la API ya no usa `sa`. Hay que agregar `MSSQL_APP_PASSWORD` y `MSSQL_MIGRADOR_PASSWORD` al `.env`.

### Seguridad

- Aislamiento entre empresas en tres capas: filtro global de EF Core, guardián de escrituras (`AislamientoEmpresaInterceptor`) y **Row-Level Security** de SQL Server (`rls.aislamiento_empresa`).
- `usuario.empresa_id`: cada cuenta es de una empresa y nunca pasa a otra.
- **Lo propio:** sin el privilegio de "ver todos", un empleado no ve ni toca viajes, notificaciones, dispositivos ni solicitudes de otros.
- **Techo de privilegios:** nadie da, quita ni asigna más privilegios de los que tiene.
- Aprobar, rechazar y cambiar estatus quedan a nombre del empleado del token.
- Desactivar una empresa cierra sus sesiones.
- Producción con dos logins: `apigasoline_app` (solo datos) y `apigasoline_migrador` (dueño solo de su base), creados por el contenedor `db-init`.
- Unicidad global (placas, correo, token del celular) responde 409 sin decir de quién es el dato repetido.

### Agregado

- Corporativos y divisiones por empresa, con ligas N:M y centros de costo colgados de un corporativo y una división (opcionales).
- `corporativo.gestionar` pasa a ámbito empresa.
- Índices únicos contra duplicados por concurrencia: un viaje en curso por carro, una pausa abierta por viaje y un punto GPS por momento de captura. El mismo lote GPS reenviado no duplica puntos.
- Paginación (`?pagina=`, `?tamanoPagina=`) con `X-Total-Count`, `X-Pagina` y `X-Tamano-Pagina`; las URLs firmadas de fotos solo se generan para la página devuelta.
- Tope de filas en reportes PDF (5,000 cargas) y Excel (50,000).
- `GET /salud` (público): estado y versión de la API.
- Commands y Queries `sealed` con interfaces `ICommand`/`IQuery`, y pruebas de arquitectura que lo exigen.
- Orquestación local con .NET Aspire (`dotnet run --project APIGasoline.AppHost`).

### Pruebas y CI

- Pruebas de integración con SQL Server real (Testcontainers): matriz de fugas entre empresas, lo propio y techo de privilegios, Row-Level Security, empresa inactiva, concurrencia y paginación.
- Pruebas de arquitectura del aislamiento (ninguna tabla sin filtro ni regla) y de AutoMapper (`AssertConfigurationIsValid`).
- GitHub Actions: compilación en Release, todas las pruebas, revisión de migraciones pendientes, `migraciones.sql` como artefacto y aviso de paquetes vulnerables.

### Retirado

- `migraciones.sql` del repositorio (lo genera el CI), `BD/esquema-mysql.sql`, `docs/BaseDatos.dbml` (queda `BD/BaseDatos.dbml`), `docs/CompletarUbicacionCargas.sql`, el plan de Postman duplicado y los `TestResults`.
- Contraseñas fijas en `pruebas-carga` (ahora por variables de entorno).

## [1.x] - hasta octubre de 2026

Versión sobre MySQL 8 (modelo v1 a v10: auditoría, RBAC, centros de costo, pausas, sesiones con refresh token).
