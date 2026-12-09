# Historias de Usuario — App de Combustible

## Roles del sistema (actualizado)

- **Administrador de empresa:** personal interno de la desarrolladora. Web. Da de alta empresas y empleados, vinculándolos entre sí.
- **Gestor de activos:** empleado de la empresa cliente. App móvil. Da de alta los carros de su propia empresa.
- **Usuario/Operador:** empleado de la empresa cliente. App móvil. Solicita reservas, registra viajes y cargas de combustible.
- **Aprobador/Confirmador:** empleado de la empresa cliente. App móvil. Aprueba o rechaza solicitudes de reserva.
- **Consultor/reportes:** empleado de la empresa cliente. App móvil (consulta rápida) + Web Prosur (reportes formales).

---

## Épica 1: Alta de empresas y empleados (Web, Administrador)

### HU-ADM-01 — Alta de empresa
**Como** Administrador
**Quiero** registrar una nueva empresa en la plataforma
**Para** que pueda operar de forma aislada con sus propios carros y empleados

**Campos a capturar:**
- Nombre de la empresa
- División/giro (inmobiliaria, automotriz, calzado, financiera, etc.)
- Estado (activa/inactiva)

**Criterios de aceptación:**
- Cada empresa creada obtiene un `empresaId` único que discrimina todos sus datos transaccionales.
- Solo el Administrador puede dar de alta empresas.

---

### HU-ADM-02 — Alta de empleado y vinculación con empresa
**Como** Administrador
**Quiero** dar de alta un nuevo empleado con sus credenciales de acceso y vincularlo a una empresa
**Para** que ese empleado pueda loguearse y ver, desde su app móvil, únicamente los carros de esa empresa

**Campos a capturar:**
- Nombre completo
- Correo electrónico (será su usuario de acceso)
- Contraseña inicial (generada por el sistema o asignada por el Administrador)
- Empresa a la que se vincula (`empresaId`)
- Rol o roles asignados (Gestor de activos, Operador, Confirmador, Consultor/Reportes — un empleado puede tener más de uno)
- Estado del usuario (activo/inactivo)

**Criterios de aceptación:**
- No se puede duplicar un usuario con el mismo correo dentro de la misma empresa.
- El empleado inicia sesión con el correo y la contraseña que le fueron asignados.
- Un usuario puede tener múltiples roles simultáneamente (ej. Confirmador + Consultor, o Gestor de activos + Operador).
- Un empleado siempre queda vinculado a exactamente una empresa (a confirmar si se permite pertenecer a más de una).
- Un empleado dado de alta solo ve, desde su app móvil, los carros de la empresa a la que fue vinculado.

---

### HU-ADM-03 — Edición de empleado
**Como** Administrador
**Quiero** editar los datos, roles o la empresa vinculada de un empleado existente
**Para** mantener actualizada su información y permisos

**Criterios de aceptación:**
- Cambios de rol o de empresa vinculada se reflejan de inmediato en la app móvil del empleado.
- Se conserva un registro (log) de quién hizo el cambio y cuándo.

---

## Épica 1.5: Primer inicio de sesión (Móvil)

### HU-LOG-01 — Carga de licencia de conducir en el primer login
**Como** empleado (especialmente con rol Operador)
**Quiero** que la app me pida subir una foto o PDF de mi licencia de conducir en mi primer inicio de sesión
**Para** completar mi registro antes de poder usar la app normalmente

**Campos a capturar:**
- Archivo de la licencia de conducir (foto tomada con la cámara o PDF)
- Fecha de carga

**Criterios de aceptación:**
- Esta pantalla/paso solo aparece en el primer inicio de sesión del empleado (o mientras no haya subido su licencia).
- El empleado no puede continuar a la app (o al menos no puede solicitar reservas como Operador) hasta completar esta carga.
- El archivo debe poder capturarse y quedar en cola de subida si no hay conexión en ese momento (offline), sincronizando cuando la haya.
- El Administrador puede ver, desde la web, si un empleado ya subió su licencia o sigue pendiente.

---

## Épica 2: Gestión de carros (Móvil por Gestor de activos)

### HU-AST-01 — Alta de carro
**Como** Gestor de activos (desde la app móvil, para su propia empresa)
**Quiero** registrar un nuevo carro y asociarlo a una empresa
**Para** que esté disponible para reserva por los empleados de esa empresa

**Campos a capturar:**
- Empresa a la que pertenece (`empresaId` — automático si lo hace un Gestor de activos, ya que solo puede dar de alta carros de su propia empresa)
- Marca
- Modelo
- Año
- Color
- Placas
- tanque de gasolina
- Kilometraje inicial
- Estado inicial (por defecto: disponible)

**Criterios de aceptación:**
- Las placas deben ser únicas dentro del sistema.
- El carro queda en estado "disponible" al darse de alta.
- Un Gestor de activos solo puede dar de alta carros para la empresa a la que está vinculado; no puede elegir otra empresa.
- Solo los empleados vinculados a esa empresa ven el carro en su menú.

---

### HU-AST-02 — Edición de carro
**Como** Gestor de activos (de su propia empresa)
**Quiero** editar los datos de un carro ya registrado
**Para** corregir información o actualizar su ubicación/estado

**Criterios de aceptación:**
- No se puede editar un carro que está actualmente en uso sin antes liberarlo.
- Un Gestor de activos solo puede editar carros de su propia empresa.
- Los cambios quedan trazados (quién, cuándo, qué campo).

---

### HU-AST-03 — Baja de carro
**Como** Administrador o Gestor de activos (de su propia empresa)
**Quiero** dar de baja un carro
**Para** retirarlo del sistema cuando ya no forma parte de la flota

**Campos a capturar:**
- Motivo de baja
- Fecha de baja

**Criterios de aceptación:**
- No se puede dar de baja un carro que está actualmente en uso.
- El historial de viajes del carro se conserva aunque el carro esté dado de baja.

---

## Épica 3: Reserva de carros con cola de confirmación (Móvil, requiere conexión)

### HU-RES-01 — Solicitar reserva de un carro disponible
**Como** Operador
**Quiero** solicitar la reserva de un carro de mi empresa
**Para** poder usarlo en una operación de campo

**Campos a capturar:**
- Carro seleccionado (de la lista de carros de su empresa)
- Usuario que solicita
- Fecha/hora de la solicitud

**Criterios de aceptación:**
- Se puede solicitar un carro que esté "disponible" o que ya tenga otras solicitudes pendientes en cola (no bloqueadas por un uso activo).
- Un mismo usuario puede tener **varias solicitudes/reservas activas al mismo tiempo, sobre carros distintos** (1 usuario → N carros).
- Un carro solo puede tener **un usuario activo a la vez** una vez confirmado.
- La solicitud requiere conexión a internet — no es offline.
- El operador debe haber completado la carga de su licencia de conducir (HU-LOG-01) antes de poder solicitar un carro.
- Todas las solicitudes pendientes sobre un mismo carro quedan visibles al confirmador, ordenadas de la más antigua a la más reciente.
- Al crearse la solicitud, se dispara una notificación en segundo plano al confirmador (ver HU-NOT-01).

---

### HU-RES-02 — Confirmar o rechazar solicitudes en cola
**Como** Confirmador
**Quiero** ver las solicitudes pendientes de un carro ordenadas por antigüedad y aprobar a uno de los solicitantes
**Para** autorizar el uso del carro evitando conflictos entre empleados

**Campos a capturar:**
- Carro (referencia)
- Lista de solicitudes pendientes, ordenadas de más antigua a más reciente (usuario, fecha/hora de solicitud)
- Decisión (aprobar/rechazar) sobre la solicitud elegida

**Criterios de aceptación:**
- Al aprobar una solicitud, el carro pasa a estado "ocupado" y queda bloqueado para todos los demás usuarios.
- **Al aprobar una solicitud, todas las demás solicitudes pendientes sobre ese mismo carro se rechazan automáticamente** (no quedan en espera).
- El usuario aprobado y los usuarios rechazados reciben cada uno una notificación en segundo plano con el resultado (ver HU-NOT-02).
- El usuario aprobado ve el carro en su vista con acceso al registro de viaje.
- Esta confirmación requiere conexión en tiempo real.

---

## Épica 4: Registro de viaje (Móvil, offline-first)

### HU-USO-01 — Iniciar viaje
**Como** Operador con un carro aprobado
**Quiero** iniciar el viaje desde un mapa (como Strava)
**Para** que el sistema registre automáticamente la ruta recorrida

**Campos a capturar:**
- Carro (referencia a la reserva aprobada)
- Fecha, hora y minuto de inicio
- distancia
- kilometraje inicial
- kilometraje final
- Ubicación de inicio (GPS, primer punto de la ruta)

**Criterios de aceptación:**
- Solo se puede iniciar el viaje si la reserva del carro ya fue aprobada.
- Al presionar "iniciar viaje", la app comienza a trackear la ruta en segundo plano (puntos GPS periódicos) sin requerir conexión.
- El trackeo debe poder iniciar y continuar completamente offline; los puntos se almacenan en la base de datos local del dispositivo.
- Requiere permiso de ubicación en segundo plano concedido por el usuario (ver HU-NFR-01).

---

### HU-USO-02 — Finalizar viaje y registrar kilometraje
**Como** Operador
**Quiero** finalizar el viaje y registrar el kilometraje del carro
**Para** que el sistema calcule automáticamente la distancia recorrida

**Campos a capturar:**
- Carro / viaje en curso (referencia)
- Kilometraje al finalizar
- Fecha, hora y minuto de finalización
- Ubicación final (GPS, último punto de la ruta)

**Criterios de aceptación:**
- La distancia total del viaje se calcula automáticamente (kilometraje final − kilometraje inicial); no se captura como dato manual aparte.
- El mapa del viaje muestra la ruta completa trackeada desde el inicio hasta el fin.
- No se captura ni se muestra velocidad promedio.
- Este registro puede capturarse completamente sin conexión y sincronizar después.

---

### HU-USO-03 — Registrar una carga de combustible
**Como** Operador
**Quiero** registrar una carga de combustible con evidencia durante el viaje
**Para** dejar constancia del gasto y que el sistema calcule el consumo total

**Campos a capturar:**
- Carro / viaje en curso (referencia)
- **Litros cargados** (dato principal, obligatorio)
- Precio/monto de la carga
- Foto del comprobante/recibo de la gasolinera (evidencia, obligatoria)
- Fecha, hora y minuto de la carga

**Criterios de aceptación:**
- El registro debe poder capturarse completamente sin conexión (datos + foto), y sincronizar al recuperar conexión.
- Un mismo viaje/reserva puede tener múltiples cargas asociadas, distribuidas en varios días.
- El consumo total de gasolina del periodo de uso se calcula como la **suma de los litros cargados** en ese periodo (no como rendimiento km/litro).
- Si la sincronización falla, el registro permanece en la base de datos local hasta el siguiente intento (no se pierde información).

---

### HU-USO-04 — Liberar/devolver el carro
**Como** Operador
**Quiero** liberar el carro al finalizar todos mis viajes con él
**Para** que vuelva a estar disponible para que otros empleados lo soliciten

**Campos a capturar:**
- Carro (referencia)
- Kilometraje final acumulado
- Fecha, hora y minuto de liberación
- Observaciones (opcional)

**Criterios de aceptación:**
- Tras liberar, el carro vuelve a estado "disponible" y puede volver a recibir solicitudes de reserva.
- La liberación puede registrarse offline junto con el resto del cierre del viaje, sincronizando cuando haya conexión (a confirmar si el cambio de estado visible para otros usuarios requiere ese momento de sincronización).

---

## Épica 5: Consulta y reportes

### HU-REP-01 — Consulta rápida de historial (Móvil)
**Como** Consultor/reportes
**Quiero** consultar desde la app móvil el historial de viajes, cargas y estado de los carros de mi empresa
**Para** tener una vista rápida sin depender de una computadora

**Campos a capturar (filtros):**
- Carro
- Rango de fechas
- Usuario/operador

**Criterios de aceptación:**
- Los resultados respetan los permisos del usuario (solo su empresa).
- Se puede filtrar y buscar; incluye el mapa de ruta de cada viaje consultado.

---

### HU-REP-02 — Reportes formales y descarga 
**Como** Consultor/reportes
**Quiero** consultar y descargar reportes formales de uso de carros y consumo de combustible
**Para** analizarlos o usarlos como base para conciliación manual o presentación al corporativo

**Campos a capturar (filtros):**
- Empresa/división
- Carro
- Rango de fechas
- Formato de exportación (a definir: CSV, Excel, PDF)

**Criterios de aceptación:**
- El reporte incluye, como mínimo: carro, operador, fechas de inicio/fin de viaje, distancia recorrida, litros totales cargados, monto, ubicaciones.
- El reporte solo contiene datos de empresas a las que el usuario tiene acceso.
- La conciliación automática contra el proveedor de tarjetas queda fuera de este alcance (es posterior al MVP).

---

## Épica 6: Notificaciones en segundo plano (Móvil)

### HU-NOT-01 — Notificar al confirmador de una nueva solicitud
**Como** Confirmador
**Quiero** recibir una notificación en segundo plano cuando un usuario solicita apartar un carro
**Para** poder revisar y decidir sin tener que estar revisando la app constantemente

**Campos a capturar:**
- Carro solicitado
- Usuario solicitante
- Fecha/hora de la solicitud

**Criterios de aceptación:**
- La notificación llega aunque la app esté cerrada o en segundo plano.
- Al tocar la notificación, la app abre directamente la vista de solicitudes pendientes de ese carro.

---

## Épica 7: Gestión de estatus del carro en uso (Móvil)  

### HU-EST-01 — Confirmador cambia el estatus de un carro a disponible o en mantenimiento

**Como** Confirmador
**Quiero** cambiar el estatus de un carro que está actualmente en uso (ocupado) a "disponible" o a "en mantenimiento"
**Para** poder liberarlo para otros usuarios o retirarlo de circulación cuando sea necesario, sin depender de que el Operador lo libere primero

**Campos a capturar:**
- Carro (referencia)
- Nuevo estatus (disponible / en mantenimiento)
- Motivo del cambio (texto libre u opciones predefinidas, ej. "emergencia", "el operador no respondió", "reporte de falla")
- Fecha/hora del cambio

**Criterios de aceptación:**
- El Confirmador solo puede hacer este cambio sobre carros de su propia empresa.
- Al cambiar el estatus, el viaje en curso (si lo hay) se cierra automáticamente con los datos disponibles hasta ese momento (kilometraje, ruta parcial), quedando marcado como "interrumpido por Confirmador".
- El Operador que tenía el carro recibe una notificación en segundo plano indicando el nuevo estatus y el motivo (ver HU-NOT-03).
- Si el nuevo estatus es "disponible", el carro vuelve a aparecer en la lista de carros disponibles y puede recibir nuevas solicitudes de reserva.
- Si el nuevo estatus es "en mantenimiento", el carro **no** aparece disponible para reserva hasta que alguien (Confirmador o Gestor de activos) lo regrese manualmente a "disponible".
- Si existían otras solicitudes pendientes en cola para ese carro, se cancelan automáticamente si el nuevo estatus es "en mantenimiento"; si el nuevo estatus es "disponible", la cola vuelve a estar activa según las reglas de HU-RES-02.
- Esta acción requiere conexión (misma naturaleza que HU-RES-02).

---

### HU-EST-02 — Operador libera su carro o lo marca como en mantenimiento

**Como** Operador con un carro asignado
**Quiero** liberar el carro (renunciar a su uso) dejándolo disponible para otros, o marcarlo como "en mantenimiento" si detecto una falla
**Para** no bloquear el carro innecesariamente cuando ya no lo necesito o cuando no puede seguir usándose

**Campos a capturar:**
- Carro / viaje en curso (referencia)
- Nuevo estatus elegido (disponible / en mantenimiento)
- Si es "en mantenimiento": motivo/descripción de la falla (obligatorio), evidencia opcional (foto)
- Kilometraje al momento del cambio
- Fecha, hora y minuto del cambio

**Criterios de aceptación:**
- Esta acción cierra el viaje en curso de la misma forma que HU-USO-04 (liberar/devolver el carro), calculando distancia y guardando kilometraje final.
- Si el Operador elige "disponible": el carro queda listo de inmediato para nuevas solicitudes de reserva (mismo comportamiento que HU-USO-04).
- Si el Operador elige "en mantenimiento": el carro **no** aparece disponible para reserva hasta que un Confirmador o Gestor de activos lo regrese a "disponible" (ver HU-EST-01); el Confirmador de la empresa recibe una notificación indicando qué carro se reportó y por qué.
- Esta acción puede iniciarse offline (mismo comportamiento offline-first que HU-USO-04), pero el cambio de estatus visible para otros usuarios (especialmente "en mantenimiento") solo se confirma al sincronizar.
- Si existían otras solicitudes pendientes en cola para ese carro, se cancelan automáticamente si el nuevo estatus final (tras sincronizar) es "en mantenimiento".

---

### HU-NOT-03 — Notificar cambio de estatus forzado por el Confirmador

**Como** Operador
**Quiero** recibir una notificación en segundo plano cuando el Confirmador cambia el estatus del carro que tenía asignado
**Para** enterarme de inmediato de que perdí el acceso al carro y por qué

**Campos a capturar:**
- Carro
- Nuevo estatus (disponible / en mantenimiento)
- Motivo
- Fecha/hora del cambio

**Criterios de aceptación:**
- La notificación llega aunque la app esté cerrada o en segundo plano.
- Al tocar la notificación, la app muestra el resumen del viaje que quedó cerrado (kilometraje, ruta parcial hasta el corte).

---

## Notas de trazabilidad (actualización)

- Nuevo estatus de carro: además de "disponible" y "ocupado", se agrega **"en mantenimiento"** — un carro en este estatus no puede recibir solicitudes de reserva hasta que se regrese manualmente a "disponible".
- Historias que **requieren conexión en tiempo real**: se agrega HU-EST-01 (junto con HU-RES-01/02).
- Historias **offline-first** con confirmación al sincronizar: se agrega HU-EST-02 (mismo patrón que HU-USO-04).
- Puntos aún abiertos:
  - Si el Gestor de activos también puede ejecutar HU-EST-01 (no solo el Confirmador), o si queda exclusivo del Confirmador.
  - Si "en mantenimiento" requiere un flujo adicional de aprobación para regresar a "disponible" (ej. que alguien confirme que la reparación ya se hizo) o basta con el cambio manual de estatus.
  - Qué pasa con las solicitudes en cola que se cancelan por mantenimiento: ¿se notifica a esos usuarios o simplemente desaparecen de su vista?
---

### HU-NOT-02 — Notificar al operador el resultado de su solicitud
**Como** Operador
**Quiero** recibir una notificación en segundo plano cuando mi solicitud de reserva es aceptada o rechazada/cancelada
**Para** saber de inmediato si puedo usar el carro o si debo buscar otra opción

**Campos a capturar:**
- Carro
- Resultado (aceptada / rechazada / cancelada)
- Fecha/hora de la decisión

**Criterios de aceptación:**
- La notificación llega aunque la app esté cerrada o en segundo plano.
- Si fue aceptada, al tocar la notificación se abre la vista para iniciar el viaje.
- Si fue rechazada/cancelada, se indica el motivo si está disponible.

---

## Requerimientos técnicos de segundo plano (transversales)

> No son historias de usuario en sentido estricto, pero condicionan la implementación de las épicas 3, 4 y 6.

### HU-NFR-01 — Permisos en segundo plano
**Descripción:** la app debe solicitar y gestionar permisos de ubicación en segundo plano y de notificaciones push al usuario, con manejo adecuado si el usuario los rechaza (degradar funcionalidad, explicar por qué se necesitan).

### HU-NFR-02 — Ubicación en segundo plano para el mapa tipo Strava
**Descripción:** mientras un viaje está activo, la app debe poder capturar la ubicación GPS en segundo plano (con la app minimizada o la pantalla apagada) para trackear la ruta completa sin depender de que el usuario mantenga la app abierta.

### HU-NFR-03 — Mensajería/notificaciones push en segundo plano
**Descripción:** el sistema debe poder enviar notificaciones push a los dispositivos móviles aunque la app no esté abierta, para los eventos de HU-NOT-01 y HU-NOT-02.

### HU-NFR-04 — Base de datos local (offline)
**Descripción:** la app móvil debe contar con una base de datos local (on-device) que almacene viajes, puntos de ruta, kilometrajes, cargas de combustible y la licencia de conducir capturados sin conexión, y los sincronice automáticamente con el servidor al recuperar internet, sin pérdida de datos ni duplicados.

---

## Notas de trazabilidad

- Historias marcadas como **offline-first**: HU-LOG-01 (carga de licencia), HU-USO-01, HU-USO-02, HU-USO-03, HU-USO-04 (cierre del viaje).
- Historias que **requieren conexión en tiempo real**: HU-RES-01, HU-RES-02.
- Historias que dependen de infraestructura en segundo plano: HU-USO-01 (ubicación), HU-NOT-01, HU-NOT-02 (mensajería) — ver HU-NFR-01 a HU-NFR-04.
- Cambios de modelo respecto a la versión anterior:
  - El Administrador asigna correo y contraseña al crear al empleado (HU-ADM-02).
  - Se agrega el paso obligatorio de primer inicio de sesión con carga de licencia de conducir (HU-LOG-01).
  - Se agrega el rol **Gestor de activos**: empleado de la empresa cliente que puede dar de alta, editar y dar de baja carros de su propia empresa desde la app móvil (HU-AST-01/02/03 actualizadas).
- Puntos aún abiertos:
  - Si un empleado puede pertenecer a más de una empresa o solo a una.
  - Si el Gestor de activos gestiona carros desde la app móvil (como se definió aquí) o si en algún momento también necesita una vista web.
  - Si la carga de licencia de conducir es obligatoria para todos los roles o solo para quienes tengan el rol Operador.
  - Si la liberación del carro (HU-USO-04) puede completarse 100% offline o si el cambio de estado visible para otros usuarios exige un paso en línea.
  - ~~Estrategia de sincronización y resolución de conflictos offline (especialmente para la ruta GPS, las cargas y la licencia).~~ **Definida (24-nov-2026):** viajes, ruta GPS, cargas y fotos se guardan en la base local cifrada del celular con un id propio y se reenvían sin duplicar; en carros editados sin red gana el cambio más reciente (409 `CAMBIO_MAS_RECIENTE`). Ver `Arquitectura_AppMovil.md` (3.7).
  - Formatos concretos de reportes en Prosur.
  - Canal exacto de notificaciones (push nativo, WebSocket, etc.) para HU-NOT-01/02.