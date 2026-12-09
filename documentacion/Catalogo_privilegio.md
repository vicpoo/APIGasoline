# Catálogo de privilegios — App de control de combustible (GasolineProject)

**Actualizado:** 18 de noviembre de 2026 · **Privilegios en el catálogo:** 42 (4 de plataforma y 38 de empresa)
**Fuente de verdad:** `APIGasoline.Application/Common/Security/Permisos.cs` (API) y `core/data/.../core/rbac/Privileges.kt` + `AppAccess.kt` (app móvil). Si se agrega una clave en un lado, se agrega también en el otro.

---

## 1. Modelo de autorización

La API (APIGasoline) y la app móvil (GasolineProject) usan **autorización basada en permisos** (*permission-based authorization*, RBAC por privilegios):

- Un **privilegio** es una acción concreta del sistema. Se identifica con una **clave** inmutable con formato `modulo.accion` (por ejemplo, `carro.crear`).
- Un **rol** es solo un nombre que agrupa uno o varios privilegios. Cada empresa puede llamar a sus roles como quiera ("Operador", "Supervisor de ruta", "Jefe de flota"...).
- La API y la app **nunca deciden por el nombre del rol**, solo por las claves de privilegio que tiene el usuario.
- **Privilegios efectivos** = unión de los privilegios **activos** de los roles **activos** del usuario que sean globales o de su propia empresa.
- **Ámbito del privilegio:**
  - `plataforma`: solo para roles globales de la desarrolladora (administrar empresas, corporativos, catálogo, outbox).
  - `empresa`: se pueden dar a los roles de cada empresa.
- **Comportamiento cuando falta el privilegio:**
  - **API:** responde `403 Forbidden` y dice qué privilegio falta (`"Necesitas el privilegio 'carro.crear'."`). Sin sesión responde `401`.
  - **App:** la pestaña, pantalla o botón no se muestra. Si se llega a una ruta protegida, se ve "No tienes permiso".
- **Alcance de los datos:** sin `plataforma.multiempresa`, cada quien ve solo la empresa de su token. Lo garantizan tres capas que no dependen del privilegio: filtro de EF, guardián de escrituras y Row-Level Security en SQL Server (un registro de otra empresa responde 404). En listas con "propios / todos" (viajes, solicitudes, notificaciones), sin el privilegio de "todos" la API devuelve solo lo del usuario.
- **Techo de privilegios:** nadie da más de lo que tiene.
  - Un privilegio solo lo pone o lo quita de un rol quien **tiene** ese privilegio.
  - Un rol solo lo asigna, quita, edita o borra quien tiene **todos** sus privilegios.
  - A otro usuario solo lo desactiva, le cambia el correo o le cierra sesiones quien tiene **todos** los privilegios de ese usuario.
  - Los roles globales solo los crea, modifica o asigna la plataforma.
  - Si no se cumple, la API responde `403` y dice qué privilegios faltan.

### 1.1. Cómo viajan los privilegios

```text
Login (POST /api/auth/login) ──► token JWT + perfil + privilegios + versionPrivilegios
                                   │
App: guarda los privilegios en el teléfono (funciona sin red)
     y al entrar pregunta GET /api/auth/privilegios (If-None-Match: versión)
        ├── 304: no cambiaron → usa los guardados
        └── 200: lista nueva → actualiza pestañas y botones al momento
API: en cada petición lee los privilegios de la BD (caché de 30 s);
     un cambio de rol aplica sin volver a iniciar sesión.
```

### 1.2. Siembra al arrancar la API

`SembrarSeguridadCommand` corre al iniciar la API:

1. Crea los privilegios del catálogo (`Permisos.Catalogo`) que falten. No modifica los existentes (el cambio de ámbito de `corporativo.gestionar` lo hizo la migración `EstructuraOrganizacional`).
2. Crea el rol global **Administrador** si no existe y le asigna todos los privilegios.
3. Si están configurados `Seguridad:AdminEmail` y `AdminPassword` (en producción, `ADMIN_EMAIL` y `ADMIN_PASSWORD` del `.env`), crea ese usuario si falta (no cambia su contraseña si ya existe) y le asegura el rol Administrador.
4. Los datos demo (empresas, roles y usuarios con contraseñas conocidas) solo se siembran en `Development`.

---

## 2. Cómo usar los privilegios

### 2.1. Para dar acceso a un usuario (administración)

| Paso | Endpoint | Privilegio necesario |
|---|---|---|
| 1. Crear el rol de la empresa (ej. "Operador") | `POST /api/roles` | `rol.gestionar` |
| 2. Consultar el catálogo para obtener los ids | `GET /api/privilegios` | `privilegio.ver` (o `rol.gestionar`) |
| 3. Darle privilegios al rol (uno por petición) | `POST /api/rol-privilegios` `{ rolId, privilegioId }` | `rol.gestionar` |
| 4. Asignar el rol al usuario | `POST /api/usuario-roles` `{ usuarioId, rolId }` | `rol.asignar` |
| 5. El usuario abre la app (o espera unos segundos): ve las pestañas nuevas | `GET /api/auth/privilegios` | — (autoservicio) |

Para quitar un acceso se borra la relación (`DELETE /api/rol-privilegios/{id}` o `DELETE /api/usuario-roles/{id}`) o se desactiva el rol.

> En cada paso aplica el **techo de privilegios** (sección 1): quien arma o asigna un rol debe tener los privilegios que reparte.

### 2.2. En el código de la API

```csharp
[RequierePrivilegio(Permisos.CarroCrear)]                          // uno
[RequierePrivilegio(Permisos.CarroVerDetalle, Permisos.ViajeRegistrar)] // cualquiera de varios
[HttpPost]
public async Task<IActionResult> Create(...) => Ok(await _sender.Send(command));
```

- Varios privilegios en el mismo atributo = basta con **uno** de ellos.
- Las reglas finas ("lo tuyo, o lo de otros con privilegio") van en Application: `AccesoPropioBehavior` (pipeline de MediatR) y `AlcanceUsuario`.
- El techo de privilegios está en `TechoPrivilegios` (`ExigirPrivilegioAsync`, `ExigirRolAsync`, `ExigirUsuarioAsync`).
- Todo endpoint pide sesión por defecto (`FallbackPolicy`); solo `login`, `refresh`, `logout` y `/salud` son públicos.

### 2.3. En el código de la app

```kotlin
// core/rbac/AppAccess.kt: catálogo único de reglas de la app
val FLEET_TAB = AccessRule.anyOf(CARRO_CREAR, CARRO_EDITAR, CARRO_ELIMINAR)

// Pestaña: TopLevelDestination(access = AppAccess.FLEET_TAB)
// Ruta protegida: privilegedComposable<VehiclesDestination.Form>(AppAccess.VEHICLE_FORM) { ... }
// Botón: permissionChecker.observe(Privileges.CARRO_EDITAR) en el ViewModel
```

`AccessRule(anyOf, allOf)`: se cumple si el usuario tiene **al menos uno** de `anyOf` y **todos** los de `allOf`.

### 2.4. Agregar un privilegio nuevo

1. API: agregar la constante y su `DefinicionPrivilegio` en `Permisos.cs` (la siembra lo crea al arrancar).
2. API: proteger el endpoint con `[RequierePrivilegio(Permisos.X)]`.
3. App: agregar la clave en `Privileges.kt` y, si abre una pantalla o pestaña, su regla en `AppAccess.kt`.
4. Documentarlo en este catálogo.

---
## 3. Resumen del catálogo (42)

| # | Clave | Ámbito | Módulo | Para qué sirve | ¿En la app? |
|---|---|---|---|---|---|
| 1 | `plataforma.multiempresa` | Plataforma | Plataforma | Consultar y operar datos de cualquier empresa. | — |
| 2 | `empresa.gestionar` | Plataforma | Estructura | Crear, activar, desactivar y eliminar empresas. | — |
| 3 | `privilegio.gestionar` | Plataforma | Seguridad | Crear, editar y eliminar privilegios del catálogo. | — |
| 4 | `outbox.gestionar` | Plataforma | Notificaciones | Ver y reintentar los mensajes push. | — |
| 5 | `corporativo.ver` | Empresa | Estructura | Consultar corporativos y divisiones de su empresa. | — |
| 6 | `corporativo.gestionar` | Empresa | Estructura | Crear, editar, ligar y eliminar los corporativos y divisiones de su empresa. | — |
| 7 | `empresa.ver` | Empresa | Estructura | Consultar los datos de la empresa. | — |
| 8 | `empresa.editar` | Empresa | Estructura | Editar los datos de la empresa. | — |
| 9 | `centro_costo.ver` | Empresa | Centros de costo | Consultar los centros de costo. | Indirecto |
| 10 | `centro_costo.gestionar` | Empresa | Centros de costo | Crear, editar y eliminar centros de costo. | — |
| 11 | `usuario.ver` | Empresa | Usuarios | Consultar usuarios. | — |
| 12 | `usuario.gestionar` | Empresa | Usuarios | Crear, editar, eliminar usuarios, cambiar contraseñas y cerrar sesiones de otros (con techo). | — |
| 13 | `empleado.ver` | Empresa | Empleados | Consultar empleados. | — |
| 14 | `empleado.gestionar` | Empresa | Empleados | Crear, editar y eliminar empleados y sus fotos. | — |
| 15 | `rol.ver` | Empresa | Seguridad | Consultar roles y sus privilegios. | — |
| 16 | `rol.gestionar` | Empresa | Seguridad | Crear, editar y eliminar roles y decidir sus privilegios (con techo). | — |
| 17 | `rol.asignar` | Empresa | Seguridad | Asignar y quitar roles a los usuarios (con techo). | — |
| 18 | `privilegio.ver` | Empresa | Seguridad | Consultar el catálogo de privilegios. | — |
| 19 | `carro.ver` | Empresa | Vehículos | Ver la lista de vehículos. | ✅ |
| 20 | `carro.ver_detalle` | Empresa | Vehículos | Ver la información de un vehículo. | ✅ |
| 21 | `carro.crear` | Empresa | Vehículos | Agregar vehículos. | ✅ |
| 22 | `carro.editar` | Empresa | Vehículos | Editar vehículos (incluye la foto). | ✅ |
| 23 | `carro.eliminar` | Empresa | Vehículos | Eliminar o dar de baja vehículos. | ✅ |
| 24 | `carro.cambiar_estatus` | Empresa | Vehículos | Mandar a mantenimiento, liberar o cambiar el estado de un carro. | — |
| 25 | `asignacion.gestionar` | Empresa | Vehículos | Ver quién tiene cada vehículo y desvincularlo de un empleado. | — |
| 26 | `solicitud.crear` | Empresa | Solicitudes | Solicitar un vehículo. | ✅ |
| 27 | `solicitud.ver_propias` | Empresa | Solicitudes | Ver el estado de mis solicitudes. | ✅ |
| 28 | `solicitud.ver_todas` | Empresa | Solicitudes | Ver las solicitudes de toda la empresa. | ✅ |
| 29 | `solicitud.aprobar` | Empresa | Solicitudes | Aceptar solicitudes (y recibir sus avisos). | ✅ |
| 30 | `solicitud.rechazar` | Empresa | Solicitudes | Rechazar solicitudes con motivo. | ✅ |
| 31 | `viaje.ver_propios` | Empresa | Viajes | Ver el historial de mis viajes. | ✅ |
| 32 | `viaje.ver_todos` | Empresa | Viajes | Ver los viajes de toda la empresa. | ✅ |
| 33 | `viaje.ver_detalle` | Empresa | Viajes | Ver datos, pausas, mapa y cargas de un viaje. | ✅ |
| 34 | `viaje.registrar` | Empresa | Viajes | Iniciar, pausar, reanudar y terminar viajes (pestaña Viajes). | ✅ |
| 35 | `viaje.corregir_cerrado` | Empresa | Viajes | Corregir kilometraje y cargas de viajes ya cerrados; interrumpir viajes de otros. | — |
| 36 | `viaje.eliminar` | Empresa | Viajes | Eliminar viajes y puntos de ruta. | — |
| 37 | `carga.registrar` | Empresa | Combustible | Registrar una carga de gasolina. | ✅ |
| 38 | `carga.editar` | Empresa | Combustible | Corregir una carga ya enviada (con motivo). | ✅ |
| 39 | `carga.eliminar` | Empresa | Combustible | Eliminar una carga (con motivo). | ✅ |
| 40 | `auditoria.ver` | Empresa | Auditoría y reportes | Consultar auditoría y **reportes de la flota** (PDF / Excel). | ✅ |
| 41 | `auditoria.revisar` | Empresa | Auditoría | Crear revisiones de auditoría y registrar su resultado. | — |
| 42 | `notificacion.enviar` | Empresa | Notificaciones | Enviar notificaciones manuales y ver las de otros. | — |

> Las funciones de autoservicio no llevan privilegio (sección 6).
>
> "En la app = —" significa que hoy se usa desde el panel web o Postman. La API ya lo protege.

---

## 4. Detalle por módulo

Formato de cada privilegio: **para qué sirve** · **endpoints** · **en la app** · **reglas**.

### 4.1. Plataforma (solo roles globales)

| Clave | Para qué sirve | Endpoints | Reglas |
|---|---|---|---|
| `plataforma.multiempresa` | Ver y operar datos de **cualquier empresa** (soporte de la desarrolladora). | Todos los que filtran por empresa aceptan `?empresaId=` solo con este privilegio. | Sin él, la API siempre usa la empresa del token, y el filtro de EF y la Row-Level Security ocultan las demás. |
| `empresa.gestionar` | Dar de alta, activar, desactivar y eliminar empresas (tenants). | `POST/DELETE /api/empresas`, también `GET`/`PUT`. | Solo la plataforma cambia si una empresa está activa. Desactivarla revoca las sesiones de sus usuarios (ya no inician sesión ni renuevan token). Borrado lógico: los empleados de una empresa eliminada ya no entran. |
| `privilegio.gestionar` | Mantener el catálogo de privilegios. | `POST/PUT/DELETE /api/privilegios`. | La clave es inmutable: el código depende de ella. |
| `outbox.gestionar` | Revisar los push que fallaron y reintentarlos. | `GET /api/outbox`, `POST /api/outbox/{id}/reintentar`. | — |

### 4.2. Estructura, centros de costo y administración de personas

| Clave | Para qué sirve | Endpoints | En la app | Reglas |
|---|---|---|---|---|
| `corporativo.ver` | Consultar corporativos y divisiones. | `GET /api/corporativos`, `GET /api/divisiones`. | — | Solo los de su empresa. |
| `corporativo.gestionar` | Administrar los corporativos y divisiones **de su empresa** y ligarlos entre sí. | `POST/PUT/DELETE /api/corporativos`, `/api/divisiones`, `/api/corporativos/{id}/divisiones/{divisionId}`. | — | Antes era de plataforma; desde la fase 8 cada empresa tiene su estructura. También permite consultarlos. |
| `empresa.ver` | Consultar la empresa. | `GET /api/empresas`. | — | Solo la propia, salvo `plataforma.multiempresa`. |
| `empresa.editar` | Editar el nombre y datos de la empresa. | `PUT /api/empresas/{id}`. | — | No puede activarla ni desactivarla (eso es de la plataforma). |
| `centro_costo.ver` | Consultar los centros de costo. | `GET /api/centros-costo`. | Indirecto: la app lo lee con `viaje.registrar` / `carga.registrar`. | — |
| `centro_costo.gestionar` | Administrar los centros de costo. | `POST/PUT/DELETE /api/centros-costo`. | — | La clave es única por empresa; solo los activos se pueden elegir. |
| `usuario.ver` | Consultar usuarios. | `GET /api/usuarios`. | — | — |
| `usuario.gestionar` | Administrar usuarios, cambiar la contraseña de **otros** y ver o cerrar sus sesiones. | `POST/PUT/DELETE /api/usuarios`, `POST /api/usuarios/{id}/cambiar-password`, `GET /api/usuarios/{id}/sesiones`, `DELETE …/sesiones/{sesionId}`, `POST …/sesiones/cerrar-todas`. | — | **Techo:** para desactivar a otro usuario, cambiarle el correo o cerrarle sesiones hay que tener todos sus privilegios (403 si no). Desactivar un usuario cierra sus sesiones. El correo es único en todo el sistema. Lo propio no necesita privilegio. |
| `empleado.ver` | Consultar empleados. | `GET /api/empleados`. | — | — |
| `empleado.gestionar` | Administrar empleados y sus fotos / licencia de **otros**. | `POST/DELETE /api/empleados`, `PUT /api/empleados/{id}`, fotos. | — | Los datos propios son autoservicio. |
| `rol.ver` | Consultar roles y qué privilegios tienen. | `GET /api/roles`, `GET /api/rol-privilegios`, `GET /api/usuario-roles`. | — | — |
| `rol.gestionar` | Crear roles y decidir sus privilegios. | `POST/PUT/DELETE /api/roles`, `/api/rol-privilegios`. | — | Un privilegio de plataforma solo va en roles globales. **Techo:** solo pone o quita un privilegio quien lo tiene; solo edita o borra un rol quien tiene todos sus privilegios. Los roles globales no se tocan desde una empresa. |
| `rol.asignar` | Dar o quitar roles a usuarios. | `POST/PUT/DELETE /api/usuario-roles`. | — | Solo roles de la empresa del usuario (los globales solo los asigna la plataforma). **Techo:** solo asigna o quita un rol quien tiene todos sus privilegios. |
| `privilegio.ver` | Consultar el catálogo (para armar roles). | `GET /api/privilegios`. | — | — |

### 4.3. Vehículos

| Clave | Para qué sirve | Endpoints | En la app | Reglas |
|---|---|---|---|---|
| `carro.ver` | Ver la lista de vehículos. | `GET /api/carros`; `GET /api/cambios-estatus-carro`. | Lista de **Inicio** y de **Gestión de carros**. | Solo los de su empresa. |
| `carro.ver_detalle` | Ver un vehículo por id. | `GET /api/carros/{id}`. | Detalle del carro (Inicio y Gestión). | También lo acepta `viaje.registrar` (carro asignado). |
| `carro.crear` | Agregar un vehículo. | `POST /api/carros` (JSON). | Botón **Agregar vehículo** en Gestión de carros. | Placas únicas **dentro de la empresa** (dos empresas pueden registrar las mismas). **La foto se sube después con `PUT /api/carros/{id}/foto`, que pide `carro.editar`**: para agregar carros con foto, el rol necesita los dos privilegios. |
| `carro.editar` | Editar datos y foto del vehículo. | `PUT /api/carros/{id}`, `PUT/DELETE /api/carros/{id}/foto`. | Botón **Editar** en el detalle (Gestión). | Funciona sin red: se envía después. |
| `carro.eliminar` | Eliminar o dar de baja un vehículo. | `DELETE /api/carros/{id}`, `POST /api/carros/{id}/baja`. | Botón **Eliminar** en el detalle (Gestión). | Con historial responde 409: se da de **baja** y el historial se conserva. |
| `carro.cambiar_estatus` | Mandar a mantenimiento, liberar o cambiar el estado. | `POST /api/cambios-estatus-carro`, `PUT …/foto-evidencia`; también consultarlos. | — (panel web). | Si el carro estaba en uso, el viaje se interrumpe y se avisa al operador. El operador puede reportar una falla con `viaje.registrar`. Quien hizo el cambio sale del token. |
| `asignacion.gestionar` | Ver qué empleado tiene cada vehículo y quitárselo. | `GET /api/asignaciones`, `POST /api/asignaciones/{solicitudReservaId}/desvincular`; también liberar la reserva de otro empleado (`POST /api/solicitudes-reserva/{id}/liberar`). | — (panel web). | Desvincular finaliza la reserva y deja el carro disponible. 409 si hay un viaje en curso o en pausa, o si la reserva ya no está aprobada. |

### 4.4. Solicitudes de vehículo

| Clave | Para qué sirve | Endpoints | En la app | Reglas |
|---|---|---|---|---|
| `solicitud.crear` | Pedir un vehículo con un motivo. | `POST /api/solicitudes-reserva`; `POST …/{id}/cancelar` (la propia). | Botón **Solicitar** en el detalle del carro (Inicio). Sin red queda "Por enviar". | Exige licencia subida. Cada quien pide solo para sí. Se avisa a quien tenga `solicitud.aprobar`. |
| `solicitud.ver_propias` | Ver el estado de mis solicitudes. | `GET /api/solicitudes-reserva` y `/{id}` (filtrado a las propias). | **Campana** de Inicio → Mis solicitudes, con filtros, motivo del rechazo y detalle. | La API filtra sola: solo las del usuario. |
| `solicitud.ver_todas` | Ver las solicitudes de toda la empresa. | `GET /api/solicitudes-reserva`, `/{id}`. | Pestaña **Solicitudes** (lista y detalle). | — |
| `solicitud.aprobar` | Aceptar solicitudes. | `POST …/{id}/aprobar`; también cancelar y eliminar. | Botón **Aceptar** en el detalle (pestaña Solicitudes). | El carro pasa a ocupado; **las demás pendientes del mismo carro se rechazan**; se avisa al solicitante. El aprobador sale del token. Quien lo tiene recibe los avisos de solicitudes nuevas y de reportes de falla. |
| `solicitud.rechazar` | Rechazar solicitudes. | `POST …/{id}/rechazar`. | Botón **Rechazar** con motivo obligatorio. | El motivo lo ve el solicitante en su campana. |

### 4.5. Viajes

| Clave | Para qué sirve | Endpoints | En la app | Reglas |
|---|---|---|---|---|
| `viaje.ver_propios` | Ver el historial de mis viajes. | `GET /api/viajes` (filtrado a los propios). | Pestaña **Historial**. | La API filtra sola. |
| `viaje.ver_todos` | Ver los viajes de toda la empresa. | `GET /api/viajes`; `POST /api/viajes/{id}/ruta-procesada/recalcular`; `GET /api/rutas-procesadas/alertas`. | Pestaña **Historial** con los viajes de todos. | También permite listar empleados (nombre del operador). |
| `viaje.ver_detalle` | Ver un viaje con sus pausas, mapa y cargas. | `GET /api/viajes/{id}`, `…/puntos-ruta`, `…/ruta-procesada`, `…/ruta-procesada/mapa`, `GET /api/cargas-combustible?viajeId=`. | **Detalle del viaje** (datos, mapa, cargas y recibos). | — |
| `viaje.registrar` | Usar la pestaña **Viajes**: iniciar, pausar, reanudar, terminar. | `POST /api/viajes`, `…/pausar`, `…/reanudar`, `…/finalizar`, `POST /api/viajes/sincronizar`, `POST …/puntos-ruta`, `PUT …/foto-tablero/{inicial|final}`, `POST …/liberar`. | Pestaña **Viajes** (carros asignados, viaje en curso con mapa, terminar con foto del odómetro), **Actualizar licencia** en Perfil. | Requiere solicitud aprobada y licencia. Funciona **sin red**: se guarda en el teléfono y se sincroniza solo. Un carro no puede tener dos viajes en curso; km final ≥ inicial. |
| `viaje.corregir_cerrado` | Corregir viajes ya cerrados o de otro operador. | `POST /api/viajes/{id}/corregir-kilometraje`, `POST …/interrumpir`. | — | Siempre con motivo; queda en `auditoria_evento`; recalcula la ruta procesada. También necesario para editar/eliminar cargas de un viaje cerrado. |
| `viaje.eliminar` | Borrar un viaje o puntos de ruta. | `DELETE /api/viajes/{id}`, `DELETE /api/puntos-ruta/{id}`. | — | Uso administrativo. |

### 4.6. Cargas de gasolina

| Clave | Para qué sirve | Endpoints | En la app | Reglas |
|---|---|---|---|---|
| `carga.registrar` | Registrar una carga con litros, monto y foto del ticket. | `POST /api/cargas-combustible` (multipart); lee `GET /api/centros-costo`. | Botón **Registrar carga** en el viaje en curso (funciona sin red). | Foto del ticket obligatoria; litros ≤ capacidad del tanque. |
| `carga.editar` | Corregir una carga ya enviada. | `PUT /api/cargas-combustible/{id}`. | Editar una carga desde el viaje en curso. | Pide motivo y queda en la auditoría; con el viaje cerrado además `viaje.corregir_cerrado`. |
| `carga.eliminar` | Eliminar una carga. | `DELETE /api/cargas-combustible/{id}`. | Eliminar una carga desde el viaje en curso. | Mismas reglas que editar. |

### 4.7. Auditoría, reportes y notificaciones

| Clave | Para qué sirve | Endpoints | En la app | Reglas |
|---|---|---|---|---|
| `auditoria.ver` | Consultar el módulo de auditoría y los **reportes de la flota**. | `GET /api/auditoria/eventos`, `/revisiones`, `/revision-combustible`; `GET /api/reportes/flota`, `/pdf`, `/excel`; `GET /api/cargas-combustible`; `GET /api/rutas-procesadas/alertas`. | Pestaña **Reportes**: km recorridos, viajes, cargas, litros y gasto por carro; descarga en PDF y Excel. | Solo la empresa del token (salvo `plataforma.multiempresa`). La API genera los archivos. |
| `auditoria.revisar` | Dejar constancia de una revisión. | `POST /api/auditoria/revisiones`, `PUT …/{id}/resultado`. | — | Estados: pendiente de información, revisado, con observaciones. |
| `notificacion.enviar` | Enviar avisos manuales y ver los de otros empleados. | `POST /api/notificaciones`; ver notificaciones de otros. | — | Las propias se consultan sin privilegio. |

---
## 5. Funciones de la app móvil por privilegio

La app arma sus pestañas y botones con las reglas de `core/rbac/AppAccess.kt`. Una pestaña aparece si el usuario cumple su regla; si solo tiene Perfil, la barra de pestañas no se muestra.

### 5.1. Pestañas

| Pestaña (ícono) | Regla (`AppAccess`) | Privilegios |
|---|---|---|
| Inicio (casa) | `HOME_TAB` | `carro.ver` **y** `solicitud.crear` |
| Viajes (carro) | `TRIP_RECORDING` | `viaje.registrar` (además debe tener licencia subida) |
| Gestión de carros (libreta) | `FLEET_TAB` | `carro.crear` o `carro.editar` o `carro.eliminar` |
| Solicitudes (llave) | `COMPANY_REQUESTS` | `solicitud.ver_todas` |
| Historial (hoja con reloj) | `TRIP_HISTORY` | `viaje.ver_propios` o `viaje.ver_todos` |
| Reportes (gráfica) | `REPORTS` | `auditoria.ver` |
| Perfil (persona) | `PROFILE` | Todos |

### 5.2. Funciones dentro de cada pestaña

| Pestaña | Función | Privilegio |
|---|---|---|
| **Inicio** | Ver los carros de la empresa | `carro.ver` |
| | Ver el detalle de un carro | `carro.ver_detalle` |
| | Solicitar el carro (con motivo; sin red queda pendiente de enviar) | `solicitud.crear` |
| | Campana: Mis solicitudes (filtros, estado, motivo del rechazo, detalle) | `solicitud.ver_propias` |
| **Viajes** | Ver mis carros asignados (solicitudes aprobadas) | `viaje.registrar` |
| | Iniciar viaje (centro de costo, km inicial, foto del tablero) | `viaje.registrar` |
| | Viaje en curso: mapa en vivo, pausar y reanudar | `viaje.registrar` |
| | Registrar carga de gasolina (litros, monto, foto del ticket) | `carga.registrar` |
| | Corregir una carga | `carga.editar` |
| | Eliminar una carga | `carga.eliminar` |
| | Terminar viaje (km final y foto del odómetro; sin red se guarda y se envía después) | `viaje.registrar` |
| **Gestión de carros** | Ver la flota | `carro.ver` |
| | Ver el detalle | `carro.ver_detalle` |
| | Agregar vehículo | `carro.crear` (+ `carro.editar` para subir la foto) |
| | Editar vehículo y su foto | `carro.editar` |
| | Eliminar / dar de baja | `carro.eliminar` |
| **Solicitudes** | Ver las solicitudes de la empresa (pendientes / todas) | `solicitud.ver_todas` |
| | Ver el detalle (solicitante, carro, licencia, quién resolvió) | `solicitud.ver_todas` |
| | Aceptar | `solicitud.aprobar` |
| | Rechazar con motivo | `solicitud.rechazar` |
| **Historial** | Ver mis viajes cerrados | `viaje.ver_propios` |
| | Ver los viajes de toda la empresa | `viaje.ver_todos` |
| | Ver el detalle del viaje (mapa, duración, cargas y recibos) | `viaje.ver_detalle` |
| **Reportes** | Ver el resumen de la flota o de un carro por periodo | `auditoria.ver` |
| | Descargar el reporte en PDF o Excel y compartirlo | `auditoria.ver` |
| **Perfil** | Ver mis datos, cambiar mi nombre y mi foto, cerrar sesión | — (autoservicio) |
| | Actualizar mi licencia de conducir | `viaje.registrar` |
| **Toda la app** | Recibir notificaciones push y abrir la pantalla correspondiente | — (autoservicio) |

---

## 6. Funciones sin privilegio (autoservicio)

Las puede usar cualquier usuario con sesión, **solo sobre su propia información**. Para hacerlas sobre otro empleado se necesita `empleado.gestionar` (o `usuario.gestionar` para la contraseña). En la API esto lo valida `AccesoPropioBehavior` ("lo tuyo, o lo de otros con privilegio").

| Función | Endpoint | Por qué no lleva privilegio |
|---|---|---|
| Iniciar sesión | `POST /api/auth/login` | Es público: antes de iniciar sesión no hay privilegios. |
| Ver mi perfil y mis privilegios | `GET /api/auth/perfil`, `GET /api/auth/privilegios` | Cada quien necesita saber qué puede hacer. |
| Subir o actualizar mi licencia | `PUT /api/empleados/{id}/foto-licencia` | Es obligatoria para pedir carros: si se restringiera, nunca podría pedir uno. |
| Subir o quitar mi foto de perfil | `PUT/DELETE /api/empleados/{id}/foto-perfil` | Información propia. |
| Cambiar mi nombre | `PUT /api/empleados/{id}` | Información propia (no puede cambiarse de empresa ni de usuario). |
| Cambiar mi contraseña | `POST /api/usuarios/{id}/cambiar-password` | Información propia. |
| Registrar / quitar mi celular para push | `POST /api/dispositivos`, `DELETE /api/dispositivos/{id}` | Cada quien registra sus dispositivos. |
| Renovar el token y cerrar sesión | `POST /api/auth/refresh`, `POST /api/auth/logout` | Son públicos: usan el refresh token, no el access token. |
| Ver mis sesiones abiertas y cerrarlas | `GET /api/auth/sesiones`, `DELETE /api/auth/sesiones/{id}`, `POST /api/auth/sesiones/cerrar-otras` | Cada quien controla sus dispositivos (por ejemplo, si le roban el celular). |
| Ver mis notificaciones y marcarlas como leídas | `GET /api/notificaciones`, `POST …/marcar-leida` | Cada quien ve solo las suyas. |

---

## 7. Dependencias entre funciones

Algunas pantallas necesitan leer datos de otro módulo. En esos casos el endpoint acepta también el privilegio de la función que depende de él:

| Endpoint | Privilegio propio | También lo acepta | Por qué |
|---|---|---|---|
| `GET /api/carros/{id}` | `carro.ver_detalle` | `viaje.registrar` | La pestaña Viajes muestra el carro asignado. |
| `GET /api/solicitudes-reserva` y `/{id}` | `solicitud.ver_propias` / `solicitud.ver_todas` | `viaje.registrar` | La pestaña Viajes busca las reservas aprobadas del operador. |
| `GET /api/viajes/{id}` · `…/puntos-ruta` | `viaje.ver_detalle` | `viaje.registrar` | La app consulta el viaje en curso. |
| `GET /api/centros-costo` | `centro_costo.ver` | `viaje.registrar`, `carga.registrar` | Se elige el centro de costo al iniciar el viaje y en cada carga. |
| `GET /api/cargas-combustible` | `viaje.ver_detalle` | `auditoria.ver` | Las cargas se ven en el detalle del viaje y en la auditoría. |
| `GET /api/empleados` | `empleado.ver` / `empleado.gestionar` | `viaje.ver_todos`, `solicitud.aprobar` | Para mostrar el nombre del operador o del solicitante. |
| `POST /api/cambios-estatus-carro` | `carro.cambiar_estatus` | `viaje.registrar` | El operador puede reportar una falla del carro que usa. |
| `POST /api/solicitudes-reserva/{id}/liberar` | `viaje.registrar` (la propia) | `asignacion.gestionar` (la de otro) | El operador devuelve el carro al terminar; un administrador puede liberar la de otro. |
| `GET /api/roles` | `rol.ver` / `rol.gestionar` | `rol.asignar` | Para elegir qué rol asignar. |
| `GET /api/privilegios` | `privilegio.ver` / `privilegio.gestionar` | `rol.gestionar` | Para elegir qué privilegios dar a un rol. |

---

## 8. Roles sugeridos (ejemplos)

Los nombres son solo ejemplos: cada empresa los puede llamar como quiera. Lo que importa son los privilegios.

| Rol de ejemplo | Privilegios | Qué ve en la app |
|---|---|---|
| **Operador (chofer)** | `carro.ver`, `carro.ver_detalle`, `solicitud.crear`, `solicitud.ver_propias`, `viaje.registrar`, `viaje.ver_propios`, `viaje.ver_detalle`, `carga.registrar`, `carga.editar`, `carga.eliminar` | Inicio (con campana), Viajes, Historial (los suyos), Perfil. |
| **Supervisor / Confirmador** | `carro.ver`, `carro.ver_detalle`, `carro.cambiar_estatus`, `solicitud.ver_todas`, `solicitud.aprobar`, `solicitud.rechazar`, `viaje.ver_todos`, `viaje.ver_detalle`, `viaje.corregir_cerrado` | Solicitudes, Historial (de todos), Perfil. Recibe avisos de solicitudes nuevas y fallas. |
| **Jefe de flota** | `carro.ver`, `carro.ver_detalle`, `carro.crear`, `carro.editar`, `carro.eliminar`, `carro.cambiar_estatus`, `asignacion.gestionar`, `centro_costo.ver` | Gestión de carros, Perfil (asignaciones desde el panel web). |
| **Auditor / Reportes** | `auditoria.ver`, `auditoria.revisar`, `viaje.ver_todos`, `viaje.ver_detalle`, `carro.ver` | Historial (de todos), Reportes, Perfil. |
| **Administrador de empresa** | `empresa.ver`, `empresa.editar`, `corporativo.ver`, `corporativo.gestionar`, `centro_costo.ver`, `centro_costo.gestionar`, `usuario.ver`, `usuario.gestionar`, `empleado.ver`, `empleado.gestionar`, `rol.ver`, `rol.gestionar`, `rol.asignar`, `privilegio.ver` | Perfil (administra desde el panel web). Por el techo de privilegios, solo puede repartir los privilegios que él mismo tiene. |
| **Administrador (global, sembrado)** | Todos | Todas las pestañas. |

Un usuario puede tener varios roles: sus privilegios se suman.

---

## 9. Resumen

| Concepto | Cantidad |
|---|---|
| Privilegios en el catálogo | 42 |
| De ámbito plataforma | 4 |
| De ámbito empresa | 38 |
| Usados por la app móvil | 18 (5 de vehículos, 5 de solicitudes, 4 de viajes, 3 de cargas y `auditoria.ver`) |
| Funciones sin privilegio (autoservicio) | 10 |

Las claves son las mismas en la API (`APIGasoline.Application/Common/Security/Permisos.cs`) y en la app (`core/data/.../core/rbac/Privileges.kt`).
