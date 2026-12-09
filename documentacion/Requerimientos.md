# Requerimientos - App de Combustible

## 1. Contexto y visión

Grupo corporativo compuesto por varias empresas organizadas en divisiones (inmobiliaria, automotriz, calzado, financiera, etc.). Las empresas poseen activos —vehículos— resguardados en estacionamientos, que sus usuarios utilizan para operaciones de campo (visitas a sucursales en otros municipios o estados, mantenimiento e inspección de plazas comerciales, etc.).

El propósito de la aplicación es **controlar el uso de los vehículos y el consumo de combustible**, generando datos con evidencia (recibos, ubicación, kilometraje, litros) que permitan al corporativo consultar y reportar los gastos de combustible, con miras futuras a conciliarlos contra los reportes de su proveedor de tarjetas de gasto (ej. Clara).

### Principios de diseño

- El **sistema es genérico** en cuanto a que no queda atado a las políticas operativas de una empresa concreta (ver sección 6). El dominio del activo **sí se acota a vehículos**.
- **Arquitectura multitenant:** las tablas transaccionales/generales llevan un `empresaId` que discrimina el tenant; los **catálogos generales no lo llevan** (son compartidos). Este esquema simple permite acoplar el sistema al modelo de seguridad interno.
- **Offline-first acotado al registro de uso (viajes):** las **cargas de combustible**, sus **fotos de ticket** y los datos del viaje deben capturarse sin conexión y sincronizar después. El **alta y el apartado/confirmación NO son offline**: requieren conexión porque el dato debe existir en tiempo real.

## 2. Plataformas

- **App de campo (móvil):** Kotlin Multiplatform. **Prioridad Android para el MVP.** Cubre apartado/uso del activo y registro de cargas con enfoque offline-first.
- **Sistema web (Prosur):** hub corporativo existente donde viven el **alta de activos, alta de usuarios y la reportería**. El acceso se rige por permisos del hub.

## 3. Alcance

### MVP

1. Alta de usuarios (web, Prosur).
2. Alta de activos vehiculares (web, Prosur).
3. Reserva/apartado de activos desde la app (requiere conexión), con confirmación en tiempo real por un rol autorizado.
4. Registro del uso del activo (móvil, offline-first): toma del activo, kilometraje, cargas de combustible con evidencia, y liberación/devolución.

> La **autenticación y el modelo de permisos** se apoyan en el sistema de seguridad interno del corporativo (los mismos del hub). Para la **primera etapa de desarrollo el foco es la lógica de negocio**; la integración de autenticación/permisos se aborda en una de las **últimas etapas del MVP**, por requerir capacitación especializada del sistema de permisos.

### Posterior al MVP

- Conciliación de gastos de la app contra reportes del proveedor de tarjetas.
- Registro de servicios correctivos y preventivos de los activos.

## 4. Roles (preliminar)

- **Administrador de empresa/división:** da de alta activos y usuarios, gestiona catálogos (web).
- **Usuario/operador:** aparta activos, registra el uso y las cargas de combustible (móvil).
- **Aprobador/confirmador:** confirma o rechaza el apartado de un activo.
- **Consultor/reportes:** consulta y descarga reportes en el hub.

> Un mismo usuario puede tener más de un rol según la empresa. Los roles se materializarán sobre el sistema de permisos interno en etapas posteriores.

## 5. Requerimientos funcionales

### 5.1 Gestión de activos (web)

- Alta, edición y baja de activos vehiculares.
- Atributos: marca, modelo, año, color, placas (y demás datos relevantes del vehículo).
- El activo pertenece a una empresa/división y está asociado a una ubicación/estacionamiento.
- Estados del activo: disponible, apartado/en uso, devuelto, en mantenimiento. _(Detalle a definir por el desarrollador.)_

### 5.2 Reserva / apartado (móvil, requiere conexión)

- El usuario aparta un activo disponible; a partir de ese momento **el activo deja de estar disponible para otros** hasta que se libere.
- La reserva **no está atada a un rango fijo de días**: el activo queda "en uso" hasta que el usuario lo libera.
- Requiere **confirmación de un rol aprobador**; la exigencia de confirmación es **configurable, y por defecto está activa**.
- Si el aprobador no confirma, el apartado **queda bloqueado** (no se puede usar el activo hasta la confirmación).
- Evitar doble apartado del mismo activo en uso simultáneo.

> El modelo exacto de reserva/uso (relación reserva ↔ viajes ↔ cargas, liberación, caducidad) queda **abierto a análisis del desarrollador**; aquí se fija la intención, no la mecánica detallada.

### 5.3 Registro de uso y cargas (móvil, offline-first)

- Al tomar el activo, el usuario registra kilometraje inicial y contenido del tanque.
- Por **cada carga de combustible** captura:
  - Kilometraje al momento de la carga.
  - **Litros cargados** (dato principal para consumo/conciliación futura).
  - Porcentaje del tanque (**solo apoyo visual**, opcional).
  - Precio/monto de la carga.
  - Comprobante/recibo de la gasolinera (foto, evidencia).
  - Ubicación de la carga.
- Un mismo apartado puede abarcar **varios días o varios viajes** con múltiples cargas.
- Al finalizar, el usuario **libera/devuelve** el activo en el estacionamiento de la empresa.

### 5.4 Servicios del activo (segunda etapa)

- Registro de servicios correctivos y preventivos asociados al activo.
- **Requiere más información para especificarse** (qué se captura, periodicidad, alertas, responsables, evidencia, etc.). Se pospone a una **segunda etapa** y por ahora solo se enuncia como intención.

### 5.5 Consulta y reportes (web, Prosur)

- **Primer alcance: generar información** (consulta y descarga de reportes de uso de activos y consumo de combustible).
- Filtrar, ordenar, buscar por empresa según permisos.
- La **conciliación queda fuera del alcance inicial**; los reportes deben servir de base para conciliar manualmente después.

## 6. Fuera de alcance de la app (políticas operativas)

- La política de que un usuario cubra el combustible no registrado es una **regla operativa de la empresa**, no una funcionalidad del sistema.
- La política de que "cada carga debe ser a tanque lleno" es de una empresa específica y **no debe imponerse a todos los tenants**; a lo sumo sería configurable, no una regla fija del sistema.

## 7. Requerimientos no funcionales

- **Multitenant:** las tablas transaccionales/generales incluyen `empresaId`; los catálogos generales son compartidos (sin `empresaId`). Esquema deliberadamente simple para acoplarse al sistema de seguridad interno.
- **Offline-first acotado:** aplica al **registro de uso/cargas** (datos + fotos de tickets) con sincronización posterior en condiciones de mala señal. El **alta y el apartado/confirmación operan en línea** (dato en tiempo real).
- **Integración con el sistema de seguridad/permisos interno** del corporativo (etapa tardía del MVP).
- **Movilidad:** captura en campo desde app Kotlin Multiplatform (Android primero).

## 8. Puntos abiertos / a definir

- Modelo detallado de reserva ↔ viajes ↔ cargas y reglas de liberación/caducidad (a análisis del desarrollador).
- Definición fina de estados del activo y transiciones.
- ~~Estrategia de sincronización y resolución de conflictos offline.~~ **Definida (24-nov-2026):** la app guarda todo primero en su base local cifrada y envía lo pendiente al haber red, con reintentos con espera; si dos celulares editan el mismo carro sin red, gana el cambio más reciente (`fechaEdicion`, 409 `CAMBIO_MAS_RECIENTE`). Detalle en `Arquitectura_AppMovil.md` (3.7) y `Arquitectura_API.md` (7.1).
- Formatos concretos de reportes.