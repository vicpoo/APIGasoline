# Arquitectura y estructura de carpetas — App móvil (GasolineProject · Octrak)

**Actualizado:** 24 de noviembre de 2026 (correcciones del code review: base local SQLDelight cifrada con SQLCipher, fotos cifradas, paginación por llave, un solo `expect` de plataforma, bitácora `AppLogger`, reintentos con espera, conflictos entre celulares, un caso de uso por archivo, firma de release)
**Ubicación:** `D:\ProyectoProSur\front\GasolineProject` (rama `fixcodigo`)
**Nombre visible:** Octrak (`app_name`); el proyecto y los paquetes siguen como `GasolineProject` / `org.vicpoo.gasolineproject`
**Tecnologías:** Kotlin Multiplatform 2.2.20 (Android + iOS) · Compose Multiplatform 1.9.3 (Material 3 1.9.0) · Navigation Compose 2.9 (rutas tipadas) · Lifecycle ViewModel 2.9 · Koin 4.1.1 · Ktor 3.3.1 · kotlinx-serialization 1.9 · Coroutines/Flow 1.10 · **SQLDelight 2.4.0 + SQLCipher para Android 4.9.0** · DataStore 1.1.7 · Okio 3.9 · kotlinx-datetime 0.7.1 · Coil 3.3 · MapLibre Compose 0.12 · WorkManager 2.10 (Android) · Firebase Cloud Messaging · Android Keystore / iOS Keychain · Gradle 8.14 con *convention plugins* (`build-logic`) · R8 y firma de release

Documentación dentro del repositorio (más detallada y siempre al día con el código):
`README.md` (cómo compilar, ambientes de la API, Firebase, release, estado de iOS), `docs/ARQUITECTURA.md` (reglas y decisiones) y `docs/PRUEBAS.md` (pruebas automáticas y manuales).

---

## 1. Resumen

Una sola base de código en Kotlin para **Android e iOS**. La app está organizada **por capas**: un módulo de Gradle por capa (`:domain`, `:data`, `:platform`, `:ui`, más `:database` con el esquema de la base local) y, dentro de cada capa, **una carpeta por feature** (welcome, auth, license, profile, vehicles, reservations, trips, triprecording, reports). Las pantallas siguen **MVVM** con estado, eventos y efectos en archivos separados.

La app funciona **sin internet** (offline-first). Todo lo que se registra se guarda primero en una **base de datos local cifrada** (SQLDelight sobre SQLCipher) y se envía solo cuando hay red, con reintentos con espera si el servidor falla. Si dos celulares editan el mismo carro sin red, **gana el cambio más reciente**. Se adapta a teléfono y tablet, tiene tema claro y oscuro, recorre las listas largas de 10 en 10 **por llave**, muestra solo lo que el usuario puede hacer según sus privilegios (RBAC), mantiene la sesión abierta hasta 30 días (JWT corto + refresh token cifrado) y arma todas sus dependencias con **Koin DSL por capa**.

```text
          ┌──────────── :androidApp / iosApp (arranque de cada plataforma) ────────────┐
          ▼                                                                            ▼
     ┌─────────────────────────── :shared (composición de la app) ───────────────────────────┐
     │  App.kt · KoinInit · AppNavHost · MainScreen · ImageCache (Coil + fotos cifradas)       │
     └──────┬──────────────────┬──────────────────┬──────────────────┬───────────────────────┘
            ▼                  ▼                  ▼                  ▼
         :ui  ──────────►  :platform         :data ──────────► :database
     (pantallas,         (GPS, push, red,   (API, sesión,       (esquema SQLDelight:
      ViewModels,         WorkManager,       base local,         tablas, consultas,
      diseño)             SQLCipher,         colas,              migraciones)
                          Keystore, cámara)  sincronización)
            │                  │                  │
            └──────────────────┴────────┬─────────┘
                                        ▼
                                    :domain
                       (modelos, reglas, interfaces y casos de uso;
                        Kotlin puro: no conoce a nadie)
```

**Qué hace cada capa (en corto):**

- **domain** decide: qué es un viaje, una recarga, un carro, una reserva o una sesión, las reglas y los casos de uso. Define interfaces ("un repositorio de vehículos", "un proveedor de GPS", "una fábrica de la base local", "un cifrador de fotos") sin decir cómo se hacen.
- **data** trae y guarda: habla con APIGasoline (Ktor), maneja la sesión, guarda en la base local cifrada y envía lo pendiente.
- **database** solo describe la base local: tablas (`tables/`), consultas (`queries/`) y migraciones (`migrations/`). SQLDelight genera el código.
- **platform** usa el teléfono: GPS, conectividad, notificaciones, WorkManager, cámara, archivos, permisos, **SQLCipher**, **Keystore** (tokens y fotos), motor HTTP y datos del teléfono.
- **ui** muestra: pantallas en Compose, ViewModels, estados / eventos / efectos, navegación y el sistema de diseño.

---

## 2. Estructura de carpetas

```text
GasolineProject/
├── settings.gradle.kts                Módulos: :androidApp, :shared, :domain, :data, :database, :platform, :ui, :testing
├── build.gradle.kts · gradle.properties
├── gradle/libs.versions.toml          Catálogo de versiones (una sola fuente de versiones)
├── build-logic/convention/            gasoline.kmp.library (KMP Android + iOS, JVM 11) y gasoline.kmp.compose
├── README.md                          Cómo compilar, ambientes de la API, Firebase, release firmado, estado de iOS
├── keystore.properties.example        Formato del archivo de firma (el real NO se versiona)
├── docs/ARQUITECTURA.md               Reglas y decisiones de arquitectura
├── docs/PRUEBAS.md                    Qué cubre cada módulo, cómo usar :testing, listas de prueba manual
├── docs/icons/ · docs/brand/          Íconos SVG y logotipos de la marca
│
├── androidApp/                        GasolineApplication (initKoin con la URL de la API), MainActivity, Manifest,
│                                      network_security_config.xml (HTTP solo hacia la API), data_extraction_rules.xml
│                                      (sin respaldo), FileProvider, proguard-rules.pro, firma de release
├── iosApp/                            Proyecto de Xcode (usa el framework de :shared)
│
├── shared/                            ── COMPOSICIÓN ──
│   └── src/
│       ├── commonMain/.../
│       │   ├── App.kt                 Tema + cargador de imágenes + navegación raíz
│       │   ├── di/KoinInit.kt         initKoin(apiBaseUrl, isDebug): platform + domain + data + ui + navegación + imagen
│       │   ├── image/                 ImageCache (Coil con caché de disco de 100 MB, se borra al cerrar sesión)
│       │   │                          y LocalImageFetcher (muestra las fotos guardadas descifrándolas en memoria)
│       │   └── navigation/            AppNavHost, AuthNavGraph, MainScreen, TopLevelDestination, MainViewModel
│       └── androidHostTest/           KoinGraphTest (grafo real, pide cada ViewModel registrado)
│                                      ArchitectureTest (capas, expect, un estado por archivo)
│
├── domain/                            ── CAPA DE DOMINIO (Kotlin puro) ──
│   └── src/commonMain/.../domain/
│       ├── common/                    AppResult y AppError, AppClock, AppScope, AppLogger / AppLog, KeyValueStore, GeoPoint...
│       ├── session/ rbac/ settings/ push/ location/ connectivity/
│       ├── sync/                      PendingSyncTask, BackgroundSyncScheduler, SyncRejection, SyncRetry (reintentos)
│       │   └── usecase/               SyncAllPending, RunPendingSync, CountPending, PendingBeforeLogout...
│       ├── database/                  SqlDriverFactory (interfaz: la implementa platform)
│       ├── device/                    ClientDeviceInfo (plataforma y modelo del teléfono)
│       ├── files/                     AppDirectories, ImageCompressor, PickedFile, FileCipher, LocalImage
│       ├── auth/ license/ profile/ vehicles/ reservations/ trips/ triprecording/ reports/
│       │   └── usecase/               UN caso de uso por archivo (ej. triprecording/usecase/StartTripUseCase.kt)
│       └── di/                        Un archivo de Koin por feature (AuthDomainModule.kt...) + DomainModule.kt (lista)
│
├── database/                          ── ESQUEMA DE LA BASE LOCAL (SQLDelight) ──
│   └── src/commonMain/sqldelight/
│       ├── org/.../database/tables/   AppMetaEntity, CacheDocumentEntity, TrackPointEntity, VehicleEntity,
│       │                              ListItemEntity, ListStateEntity (solo CREATE TABLE)
│       ├── org/.../database/queries/  Consultas con nombre (generan AppMetaQueries, ListItemQueries...)
│       ├── migrations/                1.sqm, 2.sqm (de la versión N a la N+1; nunca se edita uno publicado)
│       └── databases/                 1.db, 2.db, 3.db (foto de cada versión para verificar las migraciones)
│
├── data/                              ── CAPA DE DATOS (sin androidMain ni iosMain) ──
│   └── src/commonMain/.../data/
│       ├── network/                   HttpClientFactory (Ktor + AuthPlugin; log solo en debug), AuthTokenManager,
│       │                              safeApiCall (registra errores temporales), ApiConfig/ApiRoutes, Paging
│       ├── database/                  LocalDatabase (abre la base fuera del hilo principal, una sola vez)
│       ├── local/                     LocalDocumentCache, LocalPagedList + KeySetPaginationManager,
│       │                              LegacyDataMigration (pasa los JSON viejos a la base), DataStoreKeyValueStore
│       ├── session/ push/ settings/
│       ├── auth/ profile/ vehicles/ reservations/ trips/ triprecording/ reports/
│       │                              Por feature: remote (API + DTOs), local, repository, sync
│       └── di/                        CoreDataModule.kt + un <Feature>DataModule.kt por feature → dataModules
│
├── platform/                          ── CAPA DE PLATAFORMA ──
│   └── src/
│       ├── commonMain/                Lanzadores de Compose (expect): cámara, documentos, compartir, permisos;
│       │                              di/PlatformModule (el ÚNICO expect val Module del proyecto)
│       ├── androidMain/               database (AndroidSqlDriverFactory: SQLCipher + llave en Keystore),
│       │                              files (KeystoreFileCipher, compresor que siempre quita el EXIF, temporales),
│       │                              session (KeystoreTokenStore), device, log (Logcat), location (GPS + servicio),
│       │                              connectivity, push (Firebase), sync (WorkManager)
│       ├── iosMain/                   Implementaciones de iOS (varias pendientes, ver sección 8)
│       └── androidDeviceTest/         Pruebas en emulador: SQLCipher, cifrado de fotos, EXIF
│
├── ui/                                ── CAPA DE PRESENTACIÓN ──
│   └── src/commonMain/
│       ├── composeResources/          UN SOLO Res: strings.xml, fuentes Poppins, imágenes
│       └── kotlin/.../ui/
│           ├── common/                Sistema de diseño (theme, components App*, icons, adaptive, map, rbac)
│           ├── welcome/ auth/ license/ profile/ vehicles/ reservations/ trips/ triprecording/ reports/
│           └── di/UiModule.kt         Un módulo de Koin por feature (ViewModels) → uiModules
│
└── testing/                           Fakes para pruebas: FakeApiServer (MockEngine), TestStorage (archivos en memoria +
                                       base SQLite en memoria + cifrado de prueba), fakes de sesión, permisos, red, reloj,
                                       bitácora y repositorios por feature, MainDispatcherTest
```

### 2.1. Una feature por dentro (ejemplo: vehicles)

```text
domain/.../domain/vehicles/
├── model/                 Vehicle, VehicleStatus, VehicleType, SyncState
├── repository/            VehicleRepository / VehicleReader / VehicleWriter (interfaces)
├── usecase/               ObserveVehiclesUseCase, RefreshVehiclesUseCase, SaveVehicleUseCase... (uno por archivo)
└── validation/            VehicleFormValidator

data/.../data/vehicles/
├── remote/                VehicleApi + KtorVehicleApi + DTOs (CarroDto, CarroRequestDto con fechaEdicion)
├── local/                 VehicleEntity + SqlVehicleLocalDataSource (tabla VehicleEntity; filtros y conteos en SQL;
│                          fotos pendientes cifradas)
├── mapper/                DTO ↔ entidad ↔ modelo
├── repository/            OfflineFirstVehicleRepository
└── sync/                  VehicleSyncer (PendingSyncTask; resuelve el 409 CAMBIO_MAS_RECIENTE)

ui/.../ui/vehicles/
├── list/ detail/ form/    XScreen, XViewModel, XUiState, XEvent, XEffect (+ secciones grandes en archivos aparte,
│                          ej. VehicleDetailContent.kt, VehicleFormSections.kt)
├── common/                Chip de estado, ícono y nombre de cada tipo
└── navigation/            VehiclesNavGraph (rutas tipadas + privilegedComposable)
```

**Regla de cada pantalla:** `XRoute` (pide el ViewModel, escucha efectos), `XScreen` (dibuja, sin estado), `XViewModel`, `XUiState`, `XEvent` y `XEffect` cada uno en su archivo. Si la pantalla crece, sus secciones van a otros archivos del mismo paquete.

---

## 3. Patrones y arquitecturas

### 3.1. Arquitectura por capas (multimódulo)

```text
ui ──► domain ◄── data ──► database
 │       ▲
 └──► platform
```

- `domain` no conoce a nadie: sin Ktor, DataStore, okio, Android ni Compose (solo el runtime de SQLDelight por la interfaz `SqlDriverFactory`, y `@Serializable` en `AuthTokens` y `Session`, excepción documentada).
- `data` y `platform` solo conocen `domain`; `data` además usa `database`. **`platform` no conoce `data`**: si una necesita algo de la otra, lo pide por una interfaz de `domain` (`KeyValueStore`, `SqlDriverFactory`, `FileCipher`, `ClientDeviceInfo`).
- `ui` usa casos de uso de `domain` y los lanzadores de `platform`. **Nunca** `data`. Los ViewModels también leen cuatro interfaces informativas de `domain` (red, "actualizado hace", privilegios, reloj).
- Entre módulos se usa `implementation`; solo se expone con `api` lo que es parte de la API pública (`data` no expone Ktor, DataStore ni okio; `ui` no expone `platform`).
- **`ArchitectureTest`** falla si una capa importa algo prohibido, si `domain` usa infraestructura, si hay un `expect` que no sea el módulo de plataforma o un composable, o si un `UiState` / `Event` / `Effect` no está en su propio archivo.

### 3.2. MVVM con flujo unidireccional

```text
Pantalla ──(XEvent)──► ViewModel ──► UseCase (domain) ──► Repository (data) ──► API / base local
   ▲                       │
   └────(XUiState)─────────┘   (StateFlow: la UI se redibuja sola)
   ◄────(XEffect)──────────    (una sola vez: navegar, mostrar diálogo)
```

### 3.3. SOLID y manejo de errores

- **S:** una cosa por clase (uploaders separados, `GpsSignalWatchdog` separado de `GpsTripTracker`, un caso de uso por archivo).
- **O / L / I / D:** features que se agregan a una lista; interfaces por uso (`VehicleReader` / `VehicleWriter`); todo se recibe por interfaz.
- **AppResult / AppError:** ninguna excepción llega a la UI. `safeApiCall` convierte todo en `Success` o `Failure(NoConnection | Unauthorized | Forbidden | NotFound | Server(code, message, problemCode, problemData) | Unknown)`. `problemCode` es el `codigo` del ProblemDetails (`VIAJE_EN_CURSO`, `CAMBIO_MAS_RECIENTE`).
- No hay `!!` en el código de la app (se usa `checkNotNull` o variables locales).

### 3.4. Inyección de dependencias (Koin DSL por capa)

| Capa | Archivo | Lista que expone |
|---|---|---|
| domain | `domain/di/<Feature>DomainModule.kt` | `domainModules` en `DomainModule.kt` |
| data | `data/di/CoreDataModule.kt` + `data/di/<Feature>DataModule.kt` | `dataModules` |
| platform | `platform/di/PlatformModule*.kt` | `platformModule` (único `expect val Module`) |
| ui | `ui/di/UiModule.kt` | `uiModules` (ViewModels) |

- `initKoin(apiBaseUrl, isDebug)` se llama en Android (`GasolineApplication`, con `BuildConfig.API_BASE_URL` y `BuildConfig.DEBUG`) y en iOS (`MainViewController`). La URL llega a los clientes HTTP con el qualifier `API_BASE_URL`.
- `platformModule` registra todo lo nativo: `FileSystem`, `HttpClientEngine` (OkHttp / Darwin), `TokenStore`, `ClientDeviceInfo`, `SqlDriverFactory`, `FileCipher`, `AppLogger`, GPS, red, push, WorkManager.
- **`KoinGraphTest`** arma el grafo real y pide cada ViewModel registrado: si se agrega uno y algo no se puede crear, falla.

### 3.5. Sesión larga y segura

- **Access token (JWT) de 15 minutos** + **refresh token** rotativo; sesión hasta **30 días sin abrir la app** (máximo 90).
- Tokens **cifrados**: Android Keystore AES-256-GCM (`KeystoreTokenStore`, en platform; el texto cifrado lo guarda data en DataStore por `KeyValueStore`) / iOS Keychain. Copia en memoria (`CachedTokenStore`).
- `AuthTokenManager`: renueva antes de que venza (menos de 1 min); si una petición recibe 401 renueva y la reintenta **una vez**; una sola renovación a la vez (`Mutex`). Si la API rechaza el refresh token, se cierra la sesión local. **Sin red no se cierra**.
- Al cerrar sesión se revoca el refresh token y corre cada `LogoutListener`; si alguno falla se reintenta y queda ERROR en la bitácora.

### 3.6. Base de datos local cifrada (SQLDelight + SQLCipher)

- **Esquema** en `:database` (módulo aparte con target `jvm()`, porque el plugin de SQLDelight no funciona con el plugin de librería KMP de Android). Versión actual: **3**. Después de cambiar el esquema: `:database:generateCommonMainAppDatabaseSchema` y `:database:verifyCommonMainAppDatabaseMigration`.
- **Cifrado (Android):** toda la base con SQLCipher. La contraseña son 32 bytes al azar, guardados cifrados con una llave del Keystore en `noBackupFilesDir/local_db.key`; se pasa como llave cruda (sin PBKDF2). Si la llave se pierde (restablecer el teléfono), la base se borra, se crea vacía y se vuelve a descargar (ERROR en la bitácora).
- **Qué guarda:**

| Tabla | Contenido |
|---|---|
| `TrackPointEntity` | Puntos GPS, uno por fila; los lotes para la API se leen por llave (`seq >= N`) |
| `VehicleEntity` | Vehículos; filtro de borrados pendientes y conteo de pendientes en SQL |
| `ListItemEntity` + `ListStateEntity` | Historial de viajes, mis solicitudes y las de la empresa, una fila por elemento |
| `CacheDocumentEntity` | Documentos que se leen completos: viajes y recargas sin enviar, cola de solicitudes, badge, asignados, centros de costo, reportes, bitácora de envíos (volúmenes y límites en `docs/ARQUITECTURA.md`) |
| `AppMetaEntity` | Marcas internas (migración de archivos terminada) |

- **Fotos pendientes** (recibos, odómetro, vehículos): cifradas con AES-256-GCM y otra llave del Keystore (`KeystoreFileCipher`, formato `GPF1` + IV + datos + etiqueta). Se descifran al subirlas y, para mostrarlas, `LocalImageFetcher` las descifra en memoria para Coil.
- **Migración desde la versión anterior** (`LegacyDataMigration`, al abrir la app): los JSON, los puntos `.jsonl` y `vehicles.json` pasan a la base y se borran; las fotos se cifran en su lugar. Primero se guarda y después se borra el archivo: si la app se cierra a la mitad no se pierde ni se duplica nada. Probado con un viaje sin enviar (`LegacyDataMigrationTest`).
- **DataStore** queda solo para sesión, tokens cifrados, dueño de los datos, "actualizado hace", tema y registro del celular para push.

### 3.7. Offline-first y sincronización

- **Lectura:** las pantallas observan la base local como `Flow`; al abrir se pide la versión nueva a la API en silencio. `LastRefreshStore` + `OfflineBanner` muestran "Actualizado hace X".
- **Escritura sin red:** viajes, puntos GPS, pausas, recargas con foto, foto del odómetro, vehículos y solicitudes se guardan con un **UUID del celular** y su estado (`PENDING_CREATE` / `PENDING_UPDATE` / `PENDING_DELETE`, o en la cola de solicitudes). Guardar nunca depende de la red.
- **Orden de envío de un viaje:** registrar → recargas → pausas → puntos GPS en lotes de 100 → finalizar con kilometraje → foto del odómetro → borrar del teléfono.
- **Todas las features** implementan `PendingSyncTask`; `SyncAllPendingUseCase` las corre en orden: viajes y recargas → solicitudes → vehículos → registro del celular.
- **Cuándo se envía:** al guardar, cada minuto con un viaje en curso, al volver la red, al abrir la app y con **WorkManager** (cada 15 min y en cuanto hay red, aunque la app esté cerrada). En iOS, solo con la app abierta.
- **Reintentos con espera (3.3.1):** 4xx (salvo 408 y 429) = el dato está mal, se marca y no se reenvía solo. 5xx, 408, 429 y timeout = temporal: `safeApiCall` lo registra y `RunPendingSyncUseCase` le dice al Worker que reintente con espera exponencial (desde 30 s) o, si la API mandó **`Retry-After`**, a esa hora (entre 30 s y 1 h). Máximo 5 intentos por vuelta; después espera la siguiente periódica. Nunca se reenvía en el mismo proceso un POST que crea datos (evita duplicados).
- **Conflictos entre celulares (3.3.2):** cada cambio a un carro guarda `editedAt` y se manda como `fechaEdicion`. Si otro celular guardó un cambio posterior, la API responde **409 `CAMBIO_MAS_RECIENTE`**: el celular descarta su cambio, se queda con la versión del servidor y le avisa al usuario. Gana el cambio más reciente, no el último que llega.
- **"Envíos pendientes"** (`SyncStatusScreen`): qué sigue en el teléfono y por qué, botón **Enviar ahora** y bitácora de intentos (150 entradas).
- **Datos de otra cuenta** (`LocalDataOwner`): si la sesión vence y entra la misma cuenta, lo pendiente se conserva; si entra **otra**, se borra antes (avisando si había algo sin enviar). Los viajes en curso no se borran al cerrar sesión: quedan en pausa para su dueño.

### 3.8. Seguridad en el teléfono

| Tema | Cómo |
|---|---|
| Red | La URL viene de `BuildConfig.API_BASE_URL`. HTTP sin TLS **solo** hacia `13.222.72.73` (`network_security_config.xml`); cualquier otro host exige HTTPS. HTTPS pendiente en la API (riesgo A004 aceptado). |
| Respaldo | `allowBackup="false"` + `data_extraction_rules.xml`: nada sale en el respaldo de Google ni al cambiar de teléfono. |
| Datos guardados | Base cifrada (SQLCipher), fotos cifradas (AES-GCM), tokens cifrados (Keystore). Todo en almacenamiento interno. |
| Fotos que se suben | Siempre se recodifican (se quita el EXIF con la ubicación); si no se puede, se rechazan en vez de subir la original. |
| Archivos compartidos | El nombre que manda la API se limpia (`safeFileName`) y se verifica que no escriba fuera de la carpeta. |
| Temporales | Fotos de cámara y reportes en `cacheDir`: se borran al abrir la app (más de 1 h) y al cerrar sesión, igual que la caché de imágenes de Coil (100 MB). |
| Bitácora | `AppLogger` (Logcat / NSLog): en release solo avisos y errores; nunca tokens, contraseñas, encabezado `Authorization` ni coordenadas. El log de Ktor solo existe en debug. `AppScope` tiene un manejador de errores que los registra. |
| Firebase | `google-services.json` ya no está en git (`.example` + guía en el README). La API key del historial debe restringirse en Google Cloud Console. |
| Release | R8 (`isMinifyEnabled` + `isShrinkResources`) y firma con `keystore.properties` (no versionado). |

### 3.9. Diseño adaptativo, tema y RBAC

- `WindowSize` (`Compact` < 600 dp, `Medium` < 840 dp, `Expanded`), `AdaptiveNavScaffold` (barra inferior o riel lateral), `ListDetailLayout` en tablet.
- Tema claro / oscuro con los mismos tokens; selector en Perfil (`ThemeMode.SYSTEM` por defecto, preferencia del teléfono). Ver `paletaColores.md`.
- RBAC: `Privileges`, `AccessRule` y `AppAccess` en `domain/rbac`; pestañas filtradas, `privilegedComposable` en rutas y botones según `PermissionChecker`. Privilegios guardados con la sesión y actualizados con ETag. La seguridad real está en la API.

### 3.10. Rendimiento

- **Listas paginadas por llave** (historial, mis solicitudes, solicitudes de la empresa): `LocalPagedList` + `KeySetPaginationManager`. Al abrir se ve la primera página (10); al bajar, primero los 10 siguientes **ya guardados** (consulta por llave, sin OFFSET y sin red) y, cuando ya se ve todo lo guardado, la página siguiente de la API (`?pagina=&tamanoPagina=10`, total en `X-Total-Count`). Recargar no recorta lo que ya se veía.
- **Ruta GPS** por fila: agregar un punto ya no reescribe un archivo; los lotes se leen por llave.
- La base se abre una sola vez y fuera del hilo principal (`LocalDatabase`).
- Release con R8; medir velocidad siempre con el APK release.

### 3.11. Otros patrones usados

| Patrón | Dónde |
|---|---|
| **Repository** | `OfflineFirstVehicleRepository`, `TripsRepositoryImpl`, `ReservationRepositoryImpl`: única fuente de datos para el ViewModel. |
| **Use Case** | `domain/<feature>/usecase/`: una acción por archivo (`FinishTripUseCase`, `SyncNowUseCase`). |
| **expect / actual** | Solo `platformModule` y los composables de plataforma (cámara, documentos, compartir, permisos, mapa). Lo demás va por interfaz. |
| **Keyset pagination** | `KeySetPaginationManager` (listas) y `seq >= N` (puntos GPS). |
| **Outbox local** | Cola de solicitudes sin red y viajes / recargas pendientes en la base. |
| **Migración de datos** | `LegacyDataMigration` (archivos → base) y migraciones `.sqm` del esquema. |
| **Navegación tipada** | Rutas `@Serializable`; cada feature es dueña de su subgrafo. |
| **Observer (Flow / StateFlow)** | Base local (SQLDelight), sesión, privilegios, red y pendientes. |
| **Design system** | `ui/common` con componentes `App*`. |
| **Pruebas con fakes** | `:testing`; base en memoria y API falsa con MockEngine. |

---

## 4. Flujo de una pantalla (ejemplo: Historial)

```text
TripHistoryRoute (ui/trips/history)
  └─ koinViewModel<TripHistoryViewModel>()
        ├─ ObserveTripsUseCase ──► TripsRepositoryImpl ──► LocalPagedList "trips" (ListItemEntity, por llave)
        ├─ refresh(): RefreshTripsUseCase ──► GET /api/viajes (páginas ya vistas) ──► reemplaza las filas
        ├─ loadMore(): primero los 10 siguientes guardados (pageAfter); si no hay más,
        │      GET /api/viajes?pagina=siguiente ──► agrega filas; LoadTripDetailsUseCase ──► cargas y ruta
        ├─ ConnectivityMonitor: al volver la red recarga sola
        └─ LastRefreshStore: "Actualizado hace X"
  └─ TripHistoryScreen(state) ── tarjetas con RouteMap; OfflineBanner sin red
```

---

## 5. Comunicación con APIGasoline

| Tema | Cómo lo maneja la app |
|---|---|
| Dirección | `BuildConfig.API_BASE_URL = http://13.222.72.73/api/` (debug y release; se cambia en `androidApp/build.gradle.kts`). HTTP solo hacia ese host (`network_security_config.xml`). Para emulador o celular contra una API local, ver el README. |
| Fechas | Hora local del teléfono con offset (`AppClock.toLocalIso()`). |
| Ids del teléfono | Viajes y recargas con `Uuid.random()`; reenviar no duplica. |
| Errores | ProblemDetails: 401 → renueva; 403 → `Forbidden` con el mensaje; 404 → `NotFound`; resto → `Server(status, detail, codigo, extras)`. |
| Errores temporales | 5xx, 408, 429 y timeout: reintento con espera exponencial y respetando `Retry-After` (incluye el 503 del lote GPS). |
| Conflictos de carros | `POST` / `PUT /api/carros` con `fechaEdicion`; 409 `CAMBIO_MAS_RECIENTE` = gana el servidor y se avisa al usuario. |
| Privilegios | `GET /api/auth/privilegios` con ETag (304). |
| Fotos | URLs prefirmadas de MinIO (60 min); Coil cachea por la URL sin la firma. |
| Dispositivo | Al iniciar sesión se manda plataforma y modelo (`ClientDeviceInfo`) para la lista de sesiones. |

---

## 6. Pruebas

| Módulo | Qué se prueba | Comando |
|---|---|---|
| domain | Casos de uso, validadores, reintentos | `:domain:testAndroidHostTest` |
| data | Repositorios con API falsa y base en memoria: sesión, GPS, sincronizadores, conflictos, paginación por llave, migración de archivos | `:data:testAndroidHostTest` |
| platform | Nombres de archivo seguros, temporales | `:platform:testAndroidHostTest` |
| platform (emulador) | SQLCipher, cifrado de fotos con Keystore, EXIF | `:platform:connectedAndroidDeviceTest` |
| ui | Todos los ViewModels | `:ui:testAndroidHostTest` |
| shared | `KoinGraphTest`, `ArchitectureTest` | `:shared:testAndroidHostTest` |
| database | Migraciones `.sqm` | `:database:verifyCommonMainAppDatabaseMigration` |

Al 24 de noviembre de 2026: **476 pruebas en la JVM, todas pasan** (domain 102, data 166, platform 13, ui 187, shared 8). Las listas de prueba manual (Android 7–9, actualizar desde la versión anterior, release con R8) están en `docs/PRUEBAS.md`.

---

## 7. Agregar una feature nueva

1. `domain/<feature>/`: modelos, interfaz del repositorio y `usecase/` (uno por archivo) → nuevo `domain/di/<Feature>DomainModule.kt` y agrégalo a `domainModules`.
2. Si guarda datos: tabla en `database/.../tables/`, consultas en `queries/` y, si ya hay versiones publicadas, una migración `N.sqm`.
3. `data/<feature>/`: API, almacenamiento local y `RepositoryImpl` (y su `PendingSyncTask` si guarda sin red, y su `LogoutListener`) → `data/di/<Feature>DataModule.kt` en `dataModules`.
4. `ui/<feature>/`: por pantalla `XRoute`/`XScreen`, `XViewModel`, `XUiState`, `XEvent`, `XEffect`, más `navigation/` → ViewModels en `UiModule.kt` y su prueba.
5. Textos en `ui/src/commonMain/composeResources/values/strings.xml`; grafo en `shared/navigation`; regla en `AppAccess` si necesita privilegio.

---

## 8. Estado de iOS

Compila y comparte domain, data y ui, pero no tiene paridad con Android: base local **sin cifrar**, fotos sin cifrar y sin quitar EXIF, **GPS, cámara, selector de fotos y push pendientes**, sincronización solo con la app abierta, datos en `Documents` (falta moverlos a `Application Support`). Todo está marcado con `TODO(iOS` en el código y detallado en el README.

---

## 9. Comandos útiles

| Acción | Comando |
|---|---|
| Compilar Android (debug) | `.\gradlew :androidApp:assembleDebug` |
| Todas las pruebas en la JVM | `.\gradlew :domain:testAndroidHostTest :data:testAndroidHostTest :platform:testAndroidHostTest :ui:testAndroidHostTest :shared:testAndroidHostTest --continue` |
| Pruebas en emulador | `.\gradlew :platform:connectedAndroidDeviceTest` |
| Esquema de la base | `.\gradlew :database:generateCommonMainAppDatabaseSchema` y `:database:verifyCommonMainAppDatabaseMigration` |
| Release firmado | Crear `keystore.properties` (ver `keystore.properties.example`) y `.\gradlew :androidApp:assembleRelease` (APK) o `:androidApp:bundleRelease` (AAB para Google Play) |
| iOS | Abrir `iosApp/` en Xcode |

**Notas:**
- `okio-fakefilesystem` (pruebas) va en **3.14.0**, separado de `okio` (3.9.1): la 3.9.1 usa el `Clock` viejo y `FakeFileSystem()` falla con kotlinx-datetime 0.7.
- Si Gradle muestra `Incremental compilation failed ... Falling back to non-incremental compilation` después de mover muchas clases, no es un error del código: compila completo. Se quita con `.\gradlew clean`.
- El APK de release pesa ~73 MB porque incluye SQLCipher y MapLibre para cuatro arquitecturas; publicado como **AAB**, Google Play baja a cada celular solo la suya.
