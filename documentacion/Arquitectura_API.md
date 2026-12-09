# Arquitectura y estructura de carpetas — API (APIGasoline)

**Actualizado:** 24 de noviembre de 2026 (versión 2.0.0 + correcciones de seguridad A001–A009 y N001–N006, desplegadas en AWS; hosts permitidos y riesgos aceptados; conflictos al editar carros entre celulares)
**Ubicación:** `C:\Users\Alexito\source\repos\APIGasoline`
**Tecnologías:** .NET 10 · ASP.NET Core Web API · Entity Framework Core 10.0.12 (**SQL Server 2022**) · MediatR 12.5 · AutoMapper 15.1.4 · MinIO 6.0.5 · Firebase Admin 3.7 · JWT Bearer · PDFsharp-MigraDoc 6.2 · ClosedXML 0.105 · .NET Aspire 13 (desarrollo) · xUnit + Testcontainers · Docker

---

## 1. Resumen

La API sigue **Clean Architecture** en 4 proyectos. Las dependencias siempre apuntan hacia adentro: el dominio no conoce a nadie y la capa HTTP no habla con la base de datos.

```text
            ┌──────────────────────────────┐
            │  APIGasoline (API / HTTP)     │  controladores, middleware, atributos, JWT
            └──────────────┬───────────────┘
                           │ _sender.Send(command)
            ┌──────────────▼───────────────┐
            │  APIGasoline.Application      │  casos de uso (CQRS + MediatR), DTOs, AutoMapper, reglas
            └──────┬───────────────▲───────┘
                   │ usa interfaces│ implementa interfaces
            ┌──────▼───────┐  ┌────┴──────────────────────┐
            │  Domain       │  │  Infrastructure            │  EF Core + SQL Server, Unit of Work,
            │  (puro)       │◄─┤  (servicios externos)      │  RLS, MinIO, Firebase, PDF/Excel, JWT
            └──────────────┘  └───────────────────────────┘
```

| Capa | Proyecto | Responsabilidad | Depende de |
|---|---|---|---|
| **API** | `APIGasoline` | Todo lo de HTTP: controladores, contratos de entrada, middleware de errores y de contexto de empresa, `[RequierePrivilegio]`, autenticación JWT, límite de intentos de login, usuario del token, convertidores de fecha. | Application, Infrastructure (solo para registrar servicios) |
| **Application** | `APIGasoline.Application` | Lógica de negocio y orquestación: Commands, Queries, Handlers, DTOs, perfiles de AutoMapper, validaciones, catálogo de privilegios, techo de privilegios, contexto de empresa. | Domain |
| **Infrastructure** | `APIGasoline.Infrastructure` | Servicios externos: base de datos (EF Core + SQL Server), filtros por empresa, guardián de escrituras, Row-Level Security, Unit of Work y repositorios, migraciones, MinIO, Firebase, PDF y Excel, JWT, hash de contraseñas, workers. | Application, Domain |
| **Domain** | `APIGasoline.Domain` | Lógica pura: entidades con sus reglas, enums, excepciones de dominio, interfaces de repositorios e `IUnitOfWork`, modelos de lectura y cálculo de rutas. | Nada (sin paquetes) |

Además hay un proyecto de apoyo:

| Proyecto | Para qué |
|---|---|
| `APIGasoline.AppHost` | Orquestador de **.NET Aspire** para desarrollo: levanta SQL Server 2022, MinIO y la API con un solo `dotnet run --project APIGasoline.AppHost`. |

---

## 2. Estructura de carpetas

```text
APIGasoline/
├── APIGasoline.slnx                      Solución
├── Dockerfile · docker-compose.yml · docker-compose.prod.yml
├── .env.example · .env.production.example   Variables (contraseñas de SQL Server, MinIO, JWT, AutoMapper,
│                                         MINIO_PUBLIC_ENDPOINT, ALLOWED_HOSTS...)
├── .config/dotnet-tools.json             Herramienta dotnet-ef 10 (dotnet tool restore)
├── .github/workflows/ci.yml              CI: compila y corre todas las pruebas en cada pull request
├── BD/                                   Documentación de la base: README.md, BaseDatos.dbml, esquema-sqlserver.sql,
│   └── produccion/crear-logins.sql       logins de producción (apigasoline_app y apigasoline_migrador)
├── docs/                                 FuncionamientoAPI.md, CatalogoPrivilegios.md, Despliegue-AWS.md,
│                                         RiesgosAceptados.md (A004, A006, N006 aceptados por escrito)...
├── postman/                              Colecciones de pruebas por módulo
├── pruebas-carga/                        Pruebas de carga (credenciales por variables de entorno)
├── CHANGELOG.md                          Cambios por versión (Keep a Changelog)
│
├── APIGasoline.AppHost/                  ── ORQUESTADOR DE DESARROLLO (Aspire) ──
│
├── APIGasoline/                          ── CAPA API (HTTP) ──
│   ├── Program.cs                        Arranque: DI, JWT, FallbackPolicy, rate limiter, middleware, migraciones y siembra
│   ├── appsettings.json                  Conexión, Jwt, Minio, Outbox, Push, Seguridad, Sesiones
│   ├── Controllers/                      Un controlador por recurso (24). Solo arman el Command/Query y llaman _sender.Send(...)
│   ├── Contracts/<Modulo>/               Requests de entrada (body / multipart)
│   ├── Authorization/                    [RequierePrivilegio], PrivilegioRequirement, PrivilegioAuthorizationHandler, respuesta 403
│   ├── Middleware/
│   │   ├── ExceptionHandlingMiddleware   Excepciones → ProblemDetails (400/401/403/404/409/413/503)
│   │   └── ContextoEmpresaMiddleware     Inicializa la empresa de la petición justo después de autenticar
│   ├── Services/                         UsuarioActual (lee sub, sid, empleado_id, empresa_id del token)
│   ├── Configuration/                    Settings tipados (BaseDatos, Seguridad, límite de login, host de la petición)
│   └── Extensions/                       FormFile → ArchivoEntrada, paginación (X-Total-Count),
│                                         FechaFormularioExtensions y FechaHoraLocalJsonConverter (fechas UTC → hora local)
│
├── APIGasoline.Application/              ── CAPA APPLICATION (casos de uso) ──
│   ├── DependencyInjection.cs            AddApplication(): MediatR + pipeline + AutoMapper + contexto de empresa
│   ├── Common/
│   │   ├── Security/                     Permisos (catálogo de 42), ContextoEmpresa, TechoPrivilegios, AccesoPropioBehavior,
│   │   │                                 AlcanceUsuario, IRecursoPropio, VersionPrivilegios, PasswordPolicy
│   │   ├── Interfaces/                   Contratos que implementa Infrastructure: IFileStorageService, IPushNotificationService,
│   │   │                                 IJwtTokenGenerator, IPasswordHasher, IUsuarioActual, IContextoEmpresa, IDateTimeProvider...
│   │   ├── Sesiones/                     Revocación de sesiones (por usuario, por empresa)
│   │   ├── Mappings/                     Perfiles de AutoMapper (uno por entidad)
│   │   ├── Exceptions/                   BadRequest, NotFound, Forbidden, Conflict, Unauthorized, Almacenamiento, ReintentarMasTarde
│   │   ├── Storage/                      Llaves de MinIO, tipos y tamaño de archivo, ArchivoTransaccion, URLs prefirmadas
│   │   ├── Outbox/                       NotificadorPush, ProcesadorOutbox, mensajes push
│   │   ├── Auditoria/                    Reglas de corrección
│   │   ├── Messaging/                    ICommand / IQuery (sobre MediatR)
│   │   └── Constants/                    Nombres de roles sembrados
│   └── Features/<Modulo>/                Un módulo por recurso (26): Auth, Sesiones, Usuarios, Roles, Empresas, Corporativos,
│       │                                 Divisiones, CentrosCosto, Empleados, Carros, SolicitudesReserva, Viajes, PuntosRuta,
│       │                                 CargasCombustible, Reportes, Auditoria, Notificaciones, Outbox, Asignaciones...
│       ├── Commands/                     Escriben: XxxCommand + XxxCommandHandler (todos sealed)
│       ├── Queries/                      Leen: GetXxxQuery + GetXxxQueryHandler
│       ├── DTOs/                         Lo que se responde en JSON
│       ├── Common/                       Validadores y reglas del módulo
│       └── Notifications/                Eventos internos de MediatR (ej. RutaViajeModificadaNotification)
│
├── APIGasoline.Infrastructure/           ── CAPA INFRASTRUCTURE (servicios externos) ──
│   ├── DependencyInjection.cs            AddInfrastructure(): DbContext + interceptores, UoW, MinIO, Firebase, JWT, reportes, workers
│   ├── Persistence/
│   │   ├── AppDbContext.cs               DbContext + filtro global por empresa (AplicarFiltroPorEmpresa)
│   │   ├── AislamientoEmpresaInterceptor Guardián de escrituras: 403 si se toca otra empresa
│   │   ├── ContextoSesionSqlInterceptor  Manda SESSION_CONTEXT (empresa_id, ve_todas) en cada conexión → Row-Level Security
│   │   ├── SeguridadPorFilas.cs          Nombres de la política RLS y de las claves de sesión
│   │   ├── Configurations/               Mapeo Fluent API de cada tabla (nombres, tipos, índices, FKs compuestas, CHECK)
│   │   ├── Converters/                   Enums ↔ snake_case, Guid ↔ binary(16) en orden RFC 4122
│   │   ├── Repositories/                 Implementación de cada repositorio (27 en IUnitOfWork)
│   │   ├── UnitOfWork.cs                 Repositorios + SaveChanges (con reintento ante duplicado o interbloqueo) + transacciones
│   │   ├── ViolacionUnicidad / Interbloqueo   Traducen errores 2601/2627 (409) y 1205 (reintento / 503) de SQL Server
│   │   └── MigradorBaseDatos.cs          Aplica migraciones al arrancar con el login migrador
│   ├── Migrations/                       Migraciones de EF Core para SQL Server (InicialSqlServer y siguientes)
│   ├── Auditoria/                        AuditoriaInterceptor (escribe auditoria_evento en cada SaveChanges)
│   ├── Authentication/                   JwtTokenGenerator, ConsultaPrivilegios (caché 30 s), LimpiezaSesionesWorker
│   ├── Security/                         Pbkdf2PasswordHasher
│   ├── Storage/                          MinioFileStorageService (tope de 16 hosts para firmar), MinioBucketInitializer
│   ├── Push/                             FirebasePushService / NoOpPushService
│   ├── Outbox/                           OutboxWorker (BackgroundService, cada 5 s)
│   ├── Reportes/                         ReportePdfGenerator (MigraDoc), ReporteExcelGenerator (ClosedXML), fuentes Poppins
│   └── Services/                         DateTimeProvider (hora local, TZ=America/Mexico_City)
│
├── APIGasoline.Domain/                   ── CAPA DOMAIN (puro) ──
│   ├── Entities/                         25 entidades con sus reglas (Viaje.Pausar, Carro.AvanzarKilometraje, SesionUsuario.Rotar...)
│   ├── Enums/                            EstadoCarro, TipoVehiculo, EstadoViaje, EstadoSolicitudReserva, AmbitoPrivilegio,
│   │                                     MotivoRevocacionSesion...
│   ├── Interfaces/                       IUnitOfWork e interfaces de los repositorios
│   ├── ReadModels/                       Modelos de lectura (reporte de flota, revisión de combustible)
│   ├── Rutas/                            Cálculo de la ruta: filtro de puntos, distancia, simplificación, polyline, km/L
│   ├── Outbox/                           Tipos de mensaje y política de reintentos
│   └── Exceptions/                       DomainException
│
└── tests/
    ├── APIGasoline.Domain.Tests/         Reglas de entidades, rutas y outbox
    ├── APIGasoline.Application.Tests/    Handlers, reglas de Application, sesiones y mapeos de AutoMapper
    ├── APIGasoline.Architecture.Tests/   Capas, sealed, queries de solo lectura, aislamiento por tabla, migraciones con RLS
    └── APIGasoline.Api.IntegrationTests/ API completa contra SQL Server real (Testcontainers): matrices de fugas entre
                                          empresas, lo propio y techo de privilegios, RLS, concurrencia, paginación, fechas
```

### 2.1. Un módulo por dentro (ejemplo: Viajes)

```text
Features/Viajes/
├── Commands/   IniciarViajeCommand · PausarViajeCommand · ReanudarViajeCommand · FinalizarViajeCommand
│               InterrumpirViajeCommand · SincronizarViajeCommand · SubirFotoTableroCommand
│               CorregirKilometrajeViajeCommand · DeleteViajeCommand
├── Queries/    GetViajesQuery · GetViajeByIdQuery
├── DTOs/       ViajeDto · ViajePausaDto · OperadorViajeDto
└── Common/     ViajeValidator · AccesoViaje · PausasViaje · VentanaViaje · MomentoTablero
```

Para agregar una función nueva: Command/Query + Handler en `Features/<Modulo>` (clases `sealed`), el DTO y su mapeo de AutoMapper, el endpoint en el controlador con `[RequierePrivilegio]` y, si toca la BD, el método en el repositorio (interfaz en Domain, implementación en Infrastructure). Si agregas una **tabla**, las pruebas de arquitectura te obligan a darle filtro por empresa, regla en el guardián y política de Row-Level Security.

---

## 3. Patrones y arquitecturas

### 3.1. Clean Architecture (4 capas)

- **Qué es:** separar el código por responsabilidad en capas con dependencias hacia adentro.
- **Cómo lo usamos:** API → Application → Domain; Infrastructure implementa las interfaces que definen Domain y Application (inversión de dependencias). `CapasTests` (pruebas de arquitectura) falla si una capa usa a otra que no debe.
- **Para qué:** cambiar la base de datos (ya pasó: de MySQL a SQL Server), el almacenamiento o el proveedor de push sin tocar la lógica de negocio, y probar las reglas sin HTTP.

### 3.2. CQRS con MediatR

- **Qué es:** separar las operaciones que **cambian** datos (Commands) de las que solo **leen** (Queries). MediatR hace de mediador entre el controlador y el handler.
- **Cómo lo usamos:**
  - El controlador no tiene lógica: arma el request y llama `await _sender.Send(new IniciarViajeCommand(...))`.
  - Cada Command/Query tiene su handler en Application. `QueriesSoloLeenTests` comprueba que ninguna Query escriba.
  - Las lecturas pesadas usan repositorios de solo lectura y modelos de lectura (ej. `IReporteFlotaRepository`).
  - **Notifications** de MediatR para efectos secundarios: `RutaViajeModificadaNotification` recalcula la ruta procesada cuando cambia un viaje.
  - **Pipeline Behavior:** `AccesoPropioBehavior` valida "lo tuyo, o lo de otros con privilegio" en los requests que implementan `IRecursoPropio`.

```csharp
// Controlador
[RequierePrivilegio(Permisos.ViajeRegistrar)]
[HttpPost("{viajeId:guid}/finalizar")]
public async Task<ActionResult<ViajeDto>> Finalizar(Guid viajeId, FinalizarViajeRequest request, CancellationToken ct)
    => Ok(await _sender.Send(new FinalizarViajeCommand(viajeId, request.FechaFin, request.KilometrajeFinal, ...), ct));
```

### 3.3. Unit of Work + Repository

- **Qué es:** un solo objeto (`IUnitOfWork`) da acceso a todos los repositorios y guarda los cambios **juntos** en una transacción.
- **Cómo lo usamos:**
  - `IUnitOfWork` (Domain) expone 27 repositorios (`Carros`, `Viajes`, `Sesiones`, `AuditoriaEventos`, `ReportesFlota`...) y `SaveChangesAsync`, `SaveChangesSalvoConcurrenciaAsync`, `BeginTransactionAsync`, `CommitTransactionAsync`, `RollbackTransactionAsync`.
  - `SaveChangesSalvoConcurrenciaAsync`: si otra petición simultánea guardó lo mismo (índice único) o SQL Server eligió esta como víctima de un interbloqueo (1205), devuelve `false` para que el handler vuelva a leer y reintente (lote de puntos GPS).
  - Los handlers nunca usan el `DbContext` directo.
- **Para qué:** que una operación (ej. aprobar una solicitud, rechazar las demás, crear la notificación y su push) se guarde completa o no se guarde nada.

### 3.4. Entity Framework Core + SQL Server

- **Qué es:** el ORM que mapea las entidades de C# a tablas de **SQL Server 2022**.
- **Cómo lo usamos:**
  - **Fluent API** en `Persistence/Configurations` (una clase por tabla): nombres en `snake_case`, `binary(16)` para UUID v7, enums como `varchar` + `CHECK`, índices (algunos filtrados) y **llaves foráneas compuestas** `(empresa_id, id)`.
  - **Migraciones** en `Infrastructure/Migrations`; se aplican al arrancar (`MigradorBaseDatos`, con el login `apigasoline_migrador`) o con `dotnet ef database update`. Revisar el modelo: `dotnet ef migrations has-pending-model-changes --project APIGasoline.Infrastructure --startup-project APIGasoline`.
  - **Interceptores:** en cada `SaveChanges`, primero `AislamientoEmpresaInterceptor` (guardián) y luego `AuditoriaInterceptor` (historial); en cada apertura de conexión, `ContextoSesionSqlInterceptor` (contexto para RLS).
  - **Concurrencia optimista:** `carro.estado` y `sesion_usuario.token_hash` son tokens de concurrencia; si dos personas modifican lo mismo a la vez responde 409.
  - **Gana el cambio más reciente (carros editados sin red):** `POST` y `PUT /api/carros` aceptan `fechaEdicion` (cuándo hizo el cambio el celular, aunque llegue tarde). `Carro.NormalizarFechaEdicion` usa la hora del servidor si no viene (apps viejas) o si viene en el futuro (reloj adelantado); `Carro.EsCambioAnterior` detecta que otro celular ya guardó un cambio posterior y el `PUT` responde **409 con `codigo: "CAMBIO_MAS_RECIENTE"`** sin aplicar nada; `Carro.RegistrarEdicion` anota la hora en `carro.fecha_edicion` (migración `CarroFechaEdicion`, NULL en los carros existentes). Con la misma hora se acepta.
  - **Errores de SQL Server traducidos:** duplicado (2601/2627) → 409 con mensaje por índice; interbloqueo (1205) → reintento y, si no se puede, 503 con `Retry-After`.

### 3.5. AutoMapper

- **Qué es:** librería que convierte entidades en DTOs sin escribir el mapeo a mano en cada handler.
- **Cómo lo usamos:** un `Profile` por entidad en `Application/Common/Mappings`. Los handlers hacen `_mapper.Map<CarroDto>(carro)`; las URLs de MinIO se agregan después. `MapeosTests` comprueba que todos los perfiles sean válidos.
- **Versión 15.1.4:** corrige las vulnerabilidades de recursión de la 14. Desde la 15 pide **licencia** (variable `AUTOMAPPER_LICENSE_KEY`); sin ella funciona pero escribe un aviso en el log.

### 3.6. MinIO (almacenamiento de archivos)

- **Qué es:** almacenamiento de objetos compatible con S3 donde viven las fotos (vehículos, licencias, perfil, tablero, tickets, evidencias).
- **Cómo lo usamos:**
  - Interfaz `IFileStorageService` (Application) con implementación `MinioFileStorageService` (Infrastructure).
  - La BD guarda solo la **llave** (`empresa/{empresa_id}/viaje/{viaje_id}/tablero/inicial-{uuid}.jpg`), que sale de la BD y nunca del cliente; al responder se genera una **URL prefirmada** de 60 minutos.
  - `ArchivoValidator`: tipos permitidos y máximo 5 MB (**400** si se excede). El servidor corta los cuerpos de más de 6 MB (**413**).
  - `ArchivoTransaccion`: si la operación de BD falla, borra el archivo recién subido.
  - Las fotos de evidencia no se borran: corregir una carga, cambiar la foto del tablero o **eliminar una carga** conservan el archivo.
  - Con `Minio:PublicEndpoint = auto` las URLs se firman con el host de la petición, con un tope de 16 hosts distintos. Solo para desarrollo: en producción se fija con `MINIO_PUBLIC_ENDPOINT` (servidor actual: `13.222.72.73:9000`), porque el host lo controla el cliente (A003).
  - `MinioBucketInitializer` crea el bucket al arrancar. Si MinIO no responde, la API devuelve 503.

### 3.7. Patrón Outbox (notificaciones push)

- **Qué es:** guardar el mensaje a enviar en la BD **en la misma transacción** que el cambio de negocio y enviarlo después con un proceso aparte.
- **Cómo lo usamos:** `NotificadorPush` crea la `notificacion` y el `outbox_mensaje`; `OutboxWorker` (cada 5 s) los toma con `WITH (UPDLOCK, READPAST, ROWLOCK)` y los manda por Firebase, con reintentos y espera creciente.
- **Para qué:** nunca se pierde un push ni se envía uno de algo que no se guardó, aunque haya varias instancias de la API.

### 3.8. Autorización basada en permisos (RBAC por privilegios)

- **Todo endpoint pide sesión** (`FallbackPolicy`). Solo son anónimos `login`, `refresh`, `logout`, `/salud` y OpenAPI (solo en Development).
- `[RequierePrivilegio("modulo.accion", ...)]` en cada endpoint → `PrivilegioAuthorizationHandler` revisa si el usuario tiene **alguno** de los privilegios (los lee de la BD con caché de 30 s; solo cuenta roles globales o de la empresa del token y exige usuario activo).
- Las reglas finas van en Application: `AccesoPropioBehavior` y `AlcanceUsuario` ("lo tuyo o lo de otros"), y **`TechoPrivilegios`**: nadie da, quita ni asigna más privilegios de los que tiene, ni administra (desactiva, cambia el correo o cierra sesiones) a un usuario con más privilegios que él.
- Nunca se decide por el nombre del rol. El detalle está en `Catalogo_privilegio.md`.

### 3.9. Multiempresa (aislamiento en capas)

El aislamiento entre empresas **no depende de que cada handler lo recuerde**. Lo imponen cuatro capas independientes:

| Capa | Dónde | Qué hace |
|---|---|---|
| 1. Filtro de lecturas | `AppDbContext.AplicarFiltroPorEmpresa` | Todas las tablas menos `privilegio`. Un registro de otra empresa "no existe" (404) y las listas no lo traen. |
| 2. Guardián de escrituras | `AislamientoEmpresaInterceptor` | Antes de cada `SaveChanges` rechaza con 403 crear, modificar o borrar filas de otra empresa, o cambiar `empresa_id`. Falla cerrado si una tabla no tiene regla. |
| 3. Row-Level Security | Política `rls.aislamiento_empresa` en SQL Server | Filtra y bloquea dentro de la BD aunque una consulta se salte EF. `ContextoSesionSqlInterceptor` manda la empresa en cada conexión. Sin ese contexto no se ve ninguna fila. |
| 4. Integridad referencial | FK compuestas `(empresa_id, id)` | La BD rechaza un viaje de A que apunte a un carro de B. Además, el usuario de un empleado debe ser de la misma empresa (RLS). |

- **Contexto de empresa:** `ContextoEmpresaMiddleware` lo inicializa justo después de autenticar; si hay usuario y no se inicializó, `ContextoEmpresa` lanza excepción (falla cerrado). Sin usuario (login, refresh, workers, siembra) y con `plataforma.multiempresa` se ven todas las empresas.
- **Placas** únicas por empresa; **correo** único en todo el sistema (el login es solo con correo).
- Las pruebas `AislamientoEmpresaTests` (arquitectura) y la matriz de fugas (integración) vigilan que ninguna tabla nueva quede fuera.

### 3.10. Sesiones con refresh token rotativo

- Al iniciar sesión se crea una `sesion_usuario` (solo se guarda el **hash** SHA-256 del refresh token). Cada renovación rota el token; si alguien reutiliza uno viejo se revoca la sesión (señal de robo).
- Expiración deslizante (30 días) y absoluta (90 días). `LimpiezaSesionesWorker` borra cada 6 horas las que expiraron o se cerraron hace tiempo.
- Desactivar un usuario, desactivar una empresa o cambiar la contraseña revoca sus sesiones. El access token (JWT) dura 15 minutos.
- Límite de 10 intentos de login por minuto por IP (rate limiter).

### 3.11. Modelo de dominio rico

- Las entidades no son solo datos: aplican sus reglas y lanzan `DomainException` (400) si no se cumplen. Ejemplos: `Viaje.Pausar()` (una pausa a la vez), `Viaje.Finalizar()` (km final ≥ inicial), `Carro.AvanzarKilometraje()`.
- El cálculo de la ruta (filtro de puntos, distancia, Douglas-Peucker, polyline, comparación con el odómetro) es lógica pura en `Domain/Rutas`.

### 3.12. Fechas

- La API trabaja en **hora local del servidor** (`TZ=America/Mexico_City` en el contenedor; `DateTimeProvider.Now = DateTime.Now`).
- La app manda la hora local del teléfono **con offset** (`2026-11-18T13:15:00-06:00`) y se convierte a hora local. Una fecha con `Z` (UTC) también se convierte (`FechaHoraLocalJsonConverter` en JSON, `FechaFormularioExtensions` en multipart). Una fecha sin zona se toma tal cual.

### 3.13. Otros patrones usados

| Patrón | Dónde |
|---|---|
| **Inyección de dependencias** | `AddApplication()` y `AddInfrastructure()`; todo se pide por interfaz en el constructor. |
| **Strategy (implementación intercambiable)** | `IPushNotificationService`: `FirebasePushService` o `NoOpPushService` según `Push:Proveedor`. `IReportePdfGenerator` / `IReporteExcelGenerator`. |
| **Options pattern** | Settings tipados: `JwtSettings`, `MinioSettings`, `OutboxSettings`, `PushSettings`, `SeguridadSettings`, `LimiteAuthSettings`. |
| **Middleware de errores** | `ExceptionHandlingMiddleware` convierte excepciones en ProblemDetails con el código correcto (incluye 409 por índice único y 503 con `Retry-After` por interbloqueo). |
| **Seed (siembra)** | `SembrarSeguridadCommand` crea el catálogo de privilegios y el rol global Administrador. Los datos demo (contraseñas conocidas) solo se siembran en `Development`. |
| **ETag / 304** | `GET /api/auth/privilegios` responde 304 si los privilegios de la app no cambiaron. |
| **Idempotencia** | Los ids de viajes y cargas los puede generar el cliente; reenviar puntos GPS o un viaje sincronizado no los duplica (índices únicos + relectura). |
| **Paginación** | Listados con `pagina` / `tamanoPagina` (máximo 200), total en `X-Total-Count`. |
| **Hosts permitidos** | `AllowedHosts` viene de la variable `ALLOWED_HOSTS` del compose (separados por `;`). Una petición con otro encabezado `Host` recibe 400 (A003). En producción: `13.222.72.73;localhost`. Sin la variable se acepta cualquier host (`*`). |

---

## 4. Flujo de una petición

```text
App / Postman ── HTTP + Authorization: Bearer <token> (+ X-Origen: movil | web)
   ▼
Filtro de hosts ── AllowedHosts: un encabezado Host que no está en ALLOWED_HOSTS recibe 400
   ▼
ExceptionHandlingMiddleware ── atrapa cualquier excepción y responde ProblemDetails
   ▼
Rate limiter ── 10 intentos de login por minuto por IP
   ▼
Autenticación JWT ── valida firma, emisor, audiencia y expiración
   ▼
ContextoEmpresaMiddleware ── fija la empresa de la petición (o "todas" para la plataforma)
   ▼
Autorización ── FallbackPolicy + [RequierePrivilegio] → 401 sin sesión / 403 sin privilegio
   ▼
Controlador ── arma el Command/Query → _sender.Send(...)
   ▼
MediatR ── AccesoPropioBehavior ("lo tuyo, o lo de otros con privilegio")
   ▼
Handler (Application) ── validaciones, techo de privilegios, reglas
   ▼
Entidad (Domain) ── aplica sus reglas
   ▼
Unit of Work ── repositorios → EF Core (filtro por empresa) → SQL Server (RLS con SESSION_CONTEXT) + MinIO
   │            SaveChanges: guardián de escrituras (403) → AuditoriaInterceptor escribe auditoria_evento
   │            en la misma transacción
   ▼
Notifications de MediatR (recalcular ruta) / Outbox (push)
   ▼
AutoMapper → DTO → JSON
```

---

## 5. Procesos en segundo plano

| Proceso | Cuándo | Qué hace |
|---|---|---|
| Migraciones (`MigradorBaseDatos`) | Al arrancar | Aplica las migraciones pendientes con el login migrador. |
| Siembra de seguridad | Al arrancar | Catálogo de privilegios y rol global Administrador (demo solo en Development). |
| `MinioBucketInitializer` | Al arrancar | Crea el bucket si no existe. |
| `OutboxWorker` | Cada 5 s | Envía los push pendientes por Firebase. |
| `LimpiezaSesionesWorker` | Cada 6 h | Borra las sesiones que expiraron o se cerraron hace más de `Sesiones:LimpiezaRetencionDias` días. |
| `RutaViajeModificadaNotification` | Al cambiar un viaje, sus puntos o sus cargas | Recalcula la ruta procesada. |
| `AuditoriaInterceptor` | En cada `SaveChanges` | Escribe el historial de cambios. |

---

## 6. Pruebas y despliegue

- **Pruebas** (`dotnet test`, xUnit):

  | Proyecto | Qué prueba |
  |---|---|
  | `APIGasoline.Domain.Tests` | Reglas de entidades, rutas y outbox. |
  | `APIGasoline.Application.Tests` | Handlers, sesiones, reglas y validez de AutoMapper. |
  | `APIGasoline.Architecture.Tests` | Capas, clases `sealed`, queries de solo lectura, que toda tabla esté aislada por empresa, que las migraciones que tocan datos fijen el contexto de RLS. |
  | `APIGasoline.Api.IntegrationTests` | La API completa contra **SQL Server real en Docker** (Testcontainers): matriz de fugas entre empresas, lo propio y techo de privilegios, RLS con SQL directo, concurrencia, paginación, fechas con zona. Requiere Docker encendido. |

  El CI (`.github/workflows/ci.yml`) compila y corre todas las pruebas en cada pull request.
- **Desarrollo:** `dotnet run --project APIGasoline.AppHost` (Aspire levanta SQL Server, MinIO y la API) o `docker compose up`.
- **Producción (AWS EC2, `13.222.72.73`):** la API opera con `apigasoline_app` (solo datos, bitácora de solo inserción) y migra con `apigasoline_migrador`; los crea el servicio `db-init` con `BD/produccion/crear-logins.sql`. No usar `down -v` porque borra los volúmenes de SQL Server y MinIO.

### 6.1. Procedimiento de actualización en el servidor

```bash
cd ~/APIGasoline
git pull origin main

# 1. Respaldo ANTES del up, si el cambio trae migraciones
docker compose -f docker-compose.prod.yml exec db sh -c '/opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -b -Q "BACKUP DATABASE [apigasoline] TO DISK = N'"'"'/var/opt/mssql/backup/antes-update.bak'"'"' WITH INIT, CHECKSUM"'
docker compose -f docker-compose.prod.yml cp db:/var/opt/mssql/backup/antes-update.bak ~/respaldo-$(date +%F).bak

# 2. Reconstruir y levantar (todos los servicios: db-init corre una vez y termina en Exited (0))
docker compose -f docker-compose.prod.yml up -d --build

# 3. Verificar
docker compose -f docker-compose.prod.yml ps -a
docker compose -f docker-compose.prod.yml logs --tail 80 api | grep -E "Migraci|Seguridad|listening|Exception|fail"
curl -s http://localhost/salud                                                   # 200
curl -s -o /dev/null -w "%{http_code}\n" -H "Host: malo.com" http://localhost/salud   # 400
```

Si solo cambian variables del `.env` (sin código nuevo), basta `docker compose -f docker-compose.prod.yml up -d api`.

### 6.2. Variables obligatorias del `.env` en producción

| Variable | Valor actual / ejemplo | Para qué |
|---|---|---|
| `MSSQL_SA_PASSWORD`, `MSSQL_APP_PASSWORD`, `MSSQL_MIGRADOR_PASSWORD` | generadas con `openssl rand` | Logins de SQL Server (sa solo para administrar). |
| `JWT_KEY` | `openssl rand -hex 32` | Firma de los tokens. |
| `MINIO_ROOT_USER`, `MINIO_ROOT_PASSWORD` | — | Acceso a MinIO. |
| `MINIO_PUBLIC_ENDPOINT` | `13.222.72.73:9000` | Host con que se firman las URLs de fotos (A003). |
| `ALLOWED_HOSTS` | `13.222.72.73;localhost` | Encabezados `Host` aceptados (A003). Agregar el dominio cuando exista. |
| `AUTOMAPPER_LICENSE_KEY` | vacía hasta tener licencia | Sin ella la API funciona y escribe un aviso en el log. |
| `PUSH_PROVEEDOR` | `Firebase` | Requiere `secrets/apigasoline-firebase.json`. |

### 6.3. Consultas de mantenimiento

Por Row-Level Security, cualquier consulta manual debe fijar antes `EXEC sys.sp_set_session_context N'apigasoline.ve_todas', 1;` (sin eso no se ve ninguna fila). Ejemplo, revisar que ningún empleado tenga un usuario de otra empresa (A007):

```sql
EXEC sys.sp_set_session_context N'apigasoline.ve_todas', 1;
SELECT e.empleado_id, e.empresa_id, u.usuario_id, u.empresa_id
FROM dbo.empleado AS e JOIN dbo.usuario AS u ON u.usuario_id = e.usuario_id
WHERE u.empresa_id IS NOT NULL AND u.empresa_id <> e.empresa_id;
```

---

## 7. Estado de las revisiones de seguridad

| Revisión | Hallazgos | Estado (24/11/2026) |
|---|---|---|
| Revisión inicial | F001–F019 | Corregidos. F010 y F017 cerrados con N001 y N002/N003. |
| Revisión de correcciones | N001–N006 | N001 a N005 corregidos. N006 aceptado (ver abajo). |
| Aislamiento multiempresa | A001–A009 | A001, A002, A003, A005, A007, A008 y A009 corregidos. A006 corregido en placas y dispositivos; el correo global queda aceptado. A004 aceptado. |

**Riesgos aceptados** (detalle y condiciones para reabrirlos en `docs/RiesgosAceptados.md`):

| ID | Riesgo | Motivo | Se reabre |
|---|---|---|---|
| A004 | API (80) y MinIO (9000) sin HTTPS | No hay dominio ni certificado todavía; opera una sola empresa en pruebas | Al tener dominio y antes de una segunda empresa real |
| A006 | Correo único en toda la BD | El login es solo con correo | Si se agrega login por empresa |
| N006 | `GetAsignacionesQuery` sin paginar | Acotado por el tamaño de la flota | Más de ~300 carros o empleados, o más de 1 s de respuesta |

**Para cerrar A004:** dominio apuntando a la IP elástica → proxy con TLS (Caddy o nginx) en el compose → `UseForwardedHeaders` con el proxy como único conocido (para que el límite de login siga siendo por IP) → MinIO con SSL o detrás del proxy → `MINIO_PUBLIC_ENDPOINT` y `ALLOWED_HOSTS` con el dominio → app móvil con `API_BASE_URL` en `https://` y sin la excepción de HTTP para `13.222.72.73` en `network_security_config.xml` (la app ya no usa `usesCleartextTraffic`: permite HTTP solo hacia ese host).

### 7.1. Contrato con la app móvil

| Tema | Qué espera la API | Qué hace la app |
|---|---|---|
| Fechas | Hora local; acepta offset (`-06:00`), `Z` (se convierte) o sin zona | Manda hora local con offset (`AppClock.toLocalIso`) |
| Ids de viajes y cargas | Puede generarlos el cliente; reenviar el mismo id no duplica | UUID v4 aleatorio (`Uuid.random()`) |
| Lote GPS simultáneo | 503 con `Retry-After` si pierde un interbloqueo | Lo trata como temporal: no descarta el lote y lo reenvía (`Step.Deferred`) |
| Errores temporales | 5xx, 408, 429 o timeout; `Retry-After` cuando aplica | WorkManager reintenta con espera exponencial (desde 30 s) o a la hora de `Retry-After` (30 s a 1 h), hasta 5 veces por vuelta; nunca reenvía en el mismo proceso un POST que crea datos |
| Carros editados sin red | `fechaEdicion` en `POST`/`PUT /api/carros`; 409 `CAMBIO_MAS_RECIENTE` si otro celular guardó un cambio posterior | Manda la hora en que se hizo el cambio (`editedAt`); con el 409 descarta su cambio, se queda con la versión del servidor y avisa al usuario |
| Errores | ProblemDetails (`detail`, y `codigo` en algunos 409 como `VIAJE_EN_CURSO` o `CAMBIO_MAS_RECIENTE`) | `safeApiCall` muestra el `detail` del servidor y pasa el `codigo` a quien lo necesita |
| Administrar a otro usuario | 403 si el actor no tiene todos sus privilegios (A008) | La app no tiene esas pantallas; aplica al panel web |
| Paginación | `pagina`, `tamanoPagina` (≤ 200), `X-Total-Count` | Pide de 10 en 10 con scroll infinito; guarda cada página en su base local y la recorre por llave antes de pedir la siguiente |
