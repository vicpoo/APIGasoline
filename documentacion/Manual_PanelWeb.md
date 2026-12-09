# Manual de uso — Panel web de administración (Gasoline Admin)

**Proyecto:** webGasoline (panel web) · conectado a APIGasoline
**Para quién es:** administradores de la plataforma y administradores de cada empresa.
**Qué explica:** para qué sirve el panel, cómo se usa paso a paso, qué hace cada pantalla y cómo funcionan los permisos (roles, privilegios, global vs empresa).

---

## 1. ¿Para qué sirve el panel web?

Gasoline tiene dos partes que se complementan:

| | Panel web (este manual) | App móvil |
|---|---|---|
| **Quién la usa** | Administradores | Operadores, supervisores y encargados de flota |
| **Para qué** | **Preparar y mantener la organización y la seguridad**: quién puede entrar, a qué empresa pertenece, qué puede hacer | **Operar la flota**: vehículos, solicitudes, viajes, recargas de gasolina, auditoría y reportes |
| **Ejemplos** | Crear una empresa, dar de alta a un chofer, crear el rol "Operador" | Pedir un carro, iniciar un viaje, registrar una recarga |

En resumen, **el panel web prepara todo para que la app móvil funcione**. Si un chofer no puede entrar a la app, no ve la pestaña "Registrar" o no le aparece su empresa, el problema casi siempre se arregla aquí: en su usuario, su empleado o sus roles.

> El panel **no** maneja vehículos, solicitudes, viajes ni recargas. Eso se hace desde la app móvil.

---

## 2. Conceptos que hay que entender primero

### 2.1. La estructura de la organización

```text
Corporativo            (ej. Grupo ProSur)
 └── División          (ej. División Sureste)          ← opcional
      └── Empresa      (ej. Transportes Chiapas)       ← la que opera la flota
           ├── Centros de costo  (ej. OPS-01 Operaciones, VEN-01 Ventas)
           └── Empleados         (ej. Juan Pérez, chofer)
```

- **Corporativo:** el nivel más alto. Agrupa varias empresas de un mismo dueño o grupo.
- **División:** un subgrupo dentro de un corporativo (por región, por giro…). Es opcional.
- **Empresa:** la unidad que de verdad opera. Los vehículos, viajes, recargas, empleados y centros de costo **siempre** pertenecen a una empresa. Una empresa puede no tener corporativo ni división.
- **Centro de costo:** el área a la que se cargan los gastos de un viaje y de la gasolina (por ejemplo, "Operaciones" o "Ventas"). Cada uno pertenece a una empresa. Si una empresa tiene centros de costo, la app obliga al operador a elegir uno al iniciar el viaje y en cada recarga.

### 2.2. Usuario vs. Empleado (son dos cosas distintas)

| | Usuario | Empleado |
|---|---|---|
| **Qué es** | La **cuenta** para iniciar sesión (correo + contraseña) | La **persona** dentro de una empresa (nombre, foto, licencia) |
| **Pertenece a una empresa** | No directamente | **Sí**: el empleado es quien liga al usuario con su empresa |
| **Se necesita para** | Entrar a la app o al panel | Pedir vehículos, hacer viajes y que los roles de empresa funcionen |

Un usuario sin empleado puede iniciar sesión, pero **no tiene empresa**. Por eso no puede usar nada de la operación (viajes, solicitudes…) y tampoco se le pueden asignar roles de una empresa. La única excepción es un administrador de la plataforma con el privilegio `plataforma.multiempresa`.

**Regla práctica:** a todo el que vaya a usar la app móvil hay que crearle **usuario + empleado**.

### 2.3. Privilegios y roles

- **Privilegio:** un permiso para **una acción concreta**. Tiene una clave con el formato `modulo.accion`, por ejemplo:
  - `carro.crear`: agregar vehículos.
  - `viaje.registrar`: iniciar, pausar y terminar viajes.
  - `carga.registrar`: registrar recargas de gasolina.
- **Rol:** un **paquete de privilegios con un nombre** ("Operador", "Supervisor", "Jefe de flota"). Sirve para no tener que asignar los permisos uno por uno a cada persona.
- **Usuario ← Roles ← Privilegios:** a cada usuario se le asignan uno o varios roles, y lo que puede hacer es la **suma** de los privilegios de todos sus roles.

> **Importante:** el sistema **nunca decide por el nombre del rol**, solo por los privilegios que contiene. Un rol llamado "Administrador" sin privilegios no puede hacer nada. Un rol llamado "Chofer" con `empresa.gestionar`… podría crear empresas, aunque eso no pasa porque ese privilegio es de plataforma (ver 2.4).

Cuando le falta un privilegio a alguien:

- En la app y en el panel, la opción **no aparece** (botón, pestaña o menú).
- Si de todos modos intenta la acción, la API responde "Necesitas el privilegio '…'".

### 2.4. Global vs. Empresa (la diferencia más importante)

Hay **dos niveles** de alcance, y aplican tanto a los roles como a los privilegios.

#### Roles: Global o de Empresa

| | Rol **Global** | Rol **de Empresa** |
|---|---|---|
| **Cómo se crea** | Alcance = "Global (todas las empresas)" | Alcance = una empresa específica |
| **A quién se le puede asignar** | A cualquier usuario, sea de la empresa que sea | **Solo** a usuarios cuyo empleado es de **esa** empresa |
| **Quién lo ve** | Está disponible para todas las empresas | Es exclusivo de esa empresa |
| **Puede tener privilegios de plataforma** | Sí | **No** |
| **Para qué se usa** | Roles estándar iguales para todos (ej. "Operador" con los mismos permisos en todas las empresas) o roles del personal de la desarrolladora (ej. "Administrador") | Cuando una empresa quiere sus propios roles con otros nombres o permisos (ej. "Jefe de patio" solo en Transportes Chiapas) |

- **Ejemplo global:** creas un rol "Operador" global con `viaje.registrar` y `carga.registrar`. Ese mismo rol se le asigna a los choferes de *todas* las empresas.
- **Ejemplo de empresa:** Transportes Chiapas quiere que sus supervisores también aprueben solicitudes. Creas "Supervisor TC" con alcance *Transportes Chiapas*. Solo se le puede dar a empleados de esa empresa, y si alguien cambia de empresa deja de darle permisos.

> Un rol de empresa **nunca da permisos fuera de su empresa**. Aunque por error estuviera asignado a alguien de otra empresa, el sistema lo ignora.

> El alcance de un rol **no se puede cambiar** después de crearlo. Si te equivocaste, crea otro rol.

#### Privilegios: ámbito Plataforma o Empresa

| | Ámbito **Plataforma** | Ámbito **Empresa** |
|---|---|---|
| **Qué controla** | Cosas que están **por encima de las empresas** | Cosas **dentro** de una empresa |
| **A qué roles se puede dar** | **Solo a roles globales** | A cualquier rol (global o de empresa) |
| **Cuáles son** | `plataforma.multiempresa`, `corporativo.gestionar`, `empresa.gestionar`, `privilegio.gestionar`, `outbox.gestionar` | Todos los demás (vehículos, viajes, usuarios, empleados, roles…) |

Así se evita que un administrador de una empresa se dé a sí mismo permisos para crear otras empresas o ver datos ajenos. En la pantalla de privilegios de un rol de empresa, los privilegios de plataforma aparecen **bloqueados** (gris, sin poder marcarlos).

#### El privilegio `plataforma.multiempresa`

Decide **qué datos ve** una persona:

- **Sin él** (lo normal): el usuario solo ve y opera la información de **su propia empresa**, la de su empleado.
- **Con él**: puede consultar y operar **cualquier empresa**. Es para el personal de soporte o la desarrolladora.

### 2.5. Activo / Inactivo vs. Eliminar

Casi todo en el panel tiene un interruptor **Activo** y un botón **Eliminar**. No son lo mismo:

| Acción | Qué pasa | Cuándo usarla |
|---|---|---|
| **Desactivar** | El registro se conserva con todo su historial, pero deja de funcionar: un usuario inactivo no puede iniciar sesión, un rol inactivo no da permisos, un centro de costo inactivo ya no se elige | **Casi siempre.** Cuando alguien se va de la empresa, un rol ya no se usa, etc. |
| **Eliminar** | Se borra (en empresas es una baja: queda marcada como eliminada) | Solo para registros creados por error y **sin historial** |

Si un registro ya tiene historial, la API **no deja eliminarlo** y te pide desactivarlo:

- un usuario que ya hizo acciones;
- un centro de costo con viajes o cargas;
- un corporativo con divisiones o empresas.

---

## 3. Quién puede entrar al panel

Puede entrar quien cumpla **todo** esto:

1. Tiene un usuario **activo**.
2. Tiene el rol **Administrador**, **o** al menos un privilegio de administración del panel:
   - `usuario.*`
   - `rol.*`
   - `privilegio.*`
   - `corporativo.*`
   - `empresa.*`
   - `centro_costo.*`
   - `empleado.*`
3. Si tiene empleado, el empleado y su empresa no están dados de baja.

Si alguien inicia sesión con un usuario que no tiene ninguno de esos permisos (por ejemplo, un chofer), el panel lo manda a **"Acceso denegado"**. Los choferes solo usan la app móvil.

**El menú se adapta a cada persona.** Solo aparecen las secciones para las que el usuario tiene privilegio. Por ejemplo, un administrador de empresa que solo tiene `empleado.gestionar` verá únicamente *Inicio* y *Empleados*.

### El usuario Administrador inicial

Al instalar la API, se crea automáticamente:

- el rol **global "Administrador"**, con **todos** los privilegios del catálogo;
- un usuario administrador, con el correo y la contraseña que se configuran en el servidor (`ADMIN_EMAIL` / `ADMIN_PASSWORD`).

Con ese usuario se da de alta todo lo demás. **No lo uses para el día a día de las empresas**: es la cuenta maestra.

---

## 4. Flujo recomendado: poner en marcha una empresa nueva

Sigue este orden. Cada paso depende del anterior.

```text
1. Corporativo ─► 2. División ─► 3. Empresa ─► 4. Centros de costo
                                                       │
5. Roles (y sus privilegios) ◄─────────────────────────┘
        │
6. Usuario ─► 7. Empleado ─► 8. Asignar roles al usuario ─► 9. La persona entra a la app
```

| Paso | Pantalla | Qué haces | ¿Obligatorio? |
|---|---|---|---|
| 1 | Corporativos | Crear el grupo al que pertenece la empresa | Solo si la empresa es parte de un grupo |
| 2 | Divisiones | Crear la división dentro del corporativo | Opcional |
| 3 | Empresas | Crear la empresa y ligarla a su corporativo y división | **Sí** |
| 4 | Centros de costo | Crear las áreas a las que se cargan los gastos | Recomendado. Si existen, la app los pide al iniciar un viaje y en cada recarga |
| 5 | Roles | Revisar si ya existen roles globales que sirvan (ej. "Operador"). Si la empresa necesita roles propios, crearlos con su alcance y marcarles privilegios | **Sí** (al menos uno) |
| 6 | Usuarios | Crear la cuenta de la persona (correo + contraseña) | **Sí** |
| 7 | Empleados | Crear a la persona, elegir **su empresa** y **ligarla al usuario** del paso 6 | **Sí** para quien use la app |
| 8 | Usuarios → Roles | Marcar los roles de la persona | **Sí** |
| 9 | (App móvil) | La persona inicia sesión, sube su foto y **su licencia de conducir** (sin licencia no puede pedir vehículos) | — |

> **¿Por qué el empleado va antes de asignar roles?** Un rol de empresa solo se puede asignar a un usuario cuyo empleado sea de esa empresa. Si asignas el rol antes de crear el empleado, la API lo rechaza con "el rol es exclusivo de la empresa … y el usuario no pertenece a ella". Los roles globales sí se pueden asignar en cualquier momento.

### Cuando alguien se va de la empresa

1. En **Usuarios**, modifica su usuario y ponlo como **Inactivo**. Ya no podrá iniciar sesión, ni en la app ni en el panel.
2. No elimines el usuario ni el empleado: sus viajes, recargas y solicitudes siguen necesitándolos para el historial y la auditoría.

### Cuando alguien cambia de puesto

Solo cambia sus **roles** en *Usuarios → Roles*. No hace falta crear otro usuario. Los permisos nuevos aplican en unos segundos, sin que la persona tenga que volver a iniciar sesión.

---

## 5. Pantallas y funciones

En todas las listas:

- **Buscador:** filtra por nombre, clave o correo mientras escribes.
- **Filtros:** según la pantalla, por estado, empresa, corporativo o módulo.
- **Contador:** "X de Y registros" te dice cuántos quedan con el filtro.
- **Acciones de cada fila:** *Modificar* (ícono de lápiz) y *Eliminar* (ícono de basura). Antes de eliminar siempre se pide confirmación.
- **Avisos:** al guardar aparece un aviso de éxito ("¡Usuario agregado!"). Si la API rechaza algo, el mensaje de error aparece en la ventana del formulario y explica el motivo.

Los botones de agregar, modificar o eliminar **solo aparecen si tienes el privilegio de gestión** de esa sección. Con el privilegio de "ver" solo puedes consultar.

### 5.1. Inicio de sesión

- Escribe tu correo y contraseña. El ícono del ojo muestra u oculta la contraseña.
- Si entraste desde un enlace a una sección (por ejemplo `/usuarios`), al iniciar sesión te regresa a esa sección.
- La sesión dura lo que indique el token de la API. Cuando vence, el panel te pide iniciar sesión de nuevo.
- **Errores comunes:**
  - "Credenciales inválidas": correo o contraseña incorrectos.
  - "El usuario está inactivo": alguien desactivó tu usuario.
  - "Tu usuario no tiene permisos para entrar al panel": no tienes rol Administrador ni privilegios de administración.

### 5.2. Inicio

Es el resumen de la organización:

- **Tarjetas** con el total de registros de cada sección a la que tienes acceso (usuarios, roles, empresas, empleados…). Al hacer clic en una tarjeta vas a esa sección.
- **Tu acceso:** tu correo, tus roles y cuántos privilegios tienes. Sirve para revisar rápido con qué permisos estás trabajando.

Cada vez que entras al panel, se vuelve a consultar tu perfil. Si alguien te quitó permisos, el menú se actualiza solo. Si perdiste el acceso al panel, te saca.

### 5.3. Seguridad → Usuarios

**Qué es:** las cuentas que pueden iniciar sesión en la app y en el panel.

**Columnas:**

- **Usuario:** el correo.
- **Roles:** los roles asignados. Solo se ve si tienes `rol.ver` o `rol.asignar`.
- **Estado:** Activo o Inactivo.
- **Registro:** la fecha de alta.

**Filtros:** búsqueda por correo y estado (Activos / Inactivos).

| Función | Cómo | Privilegio |
|---|---|---|
| Ver usuarios | Entrar a la sección | `usuario.ver` o `usuario.gestionar` |
| **Agregar usuario** | Botón *Agregar usuario* → correo, contraseña (8 a 100 caracteres; la API puede exigir mayúsculas, números o símbolos) y estado | `usuario.gestionar` |
| **Modificar** | Lápiz → cambiar correo o estado. **La contraseña no se cambia aquí** | `usuario.gestionar` |
| **Desactivar** | Modificar → Estado = Inactivo. La persona ya no puede iniciar sesión | `usuario.gestionar` |
| **Eliminar** | Basura → confirmar. **No puedes eliminarte a ti mismo** | `usuario.gestionar` |
| **Asignar roles** | Botón *Roles* → marcar o desmarcar → Guardar | `rol.asignar` |

**Ventana "Roles del usuario":**

- Lista todos los roles con su descripción y una etiqueta **Global** o **Empresa**.
- Los roles inactivos se ven en gris: puedes asignarlos, pero no dan permisos mientras estén inactivos.
- Al guardar, el panel quita los roles que desmarcaste y agrega los que marcaste.
- Si un rol de empresa no corresponde a la empresa del empleado, la API rechaza ese rol con un mensaje.

**Reglas de la API al eliminar:**

- Si el usuario está ligado a un empleado, no se puede eliminar. Primero elimina el empleado, o mejor, desactiva el usuario.
- Si el usuario ya tiene acciones en el historial de auditoría, no se puede eliminar. **Desactívalo.**

### 5.4. Seguridad → Roles

**Qué es:** los paquetes de privilegios.

**Columnas:**

- **Rol:** nombre y descripción.
- **Alcance:** *Global* o el nombre de la empresa.
- **Privilegios:** cuántos tiene.
- **Estado.**

| Función | Cómo | Privilegio |
|---|---|---|
| Ver roles | Entrar a la sección | `rol.ver`, `rol.gestionar` o `rol.asignar` |
| **Agregar rol** | Botón *Agregar rol* → nombre (ej. "Jefe de flota"), descripción, **Alcance** (Global o una empresa) y Activo | `rol.gestionar` |
| **Modificar** | Lápiz → nombre, descripción o activo. **El alcance no se puede cambiar** | `rol.gestionar` |
| **Eliminar** | Basura → confirmar. Los usuarios que lo tenían **pierden esos privilegios** | `rol.gestionar` |
| **Ver privilegios del rol** | Botón de privilegios del rol | `rol.ver` o `rol.gestionar` |
| **Cambiar privilegios del rol** | En la misma ventana: marcar o desmarcar → Guardar | `rol.gestionar` |

**Ventana "Privilegios del rol":**

- Los privilegios aparecen **agrupados por módulo** (carro, viaje, carga, solicitud, usuario…), con un buscador.
- **Marcar todos / Quitar todos:** marca o quita de golpe todo un módulo.
- Arriba se ve cuántos privilegios están seleccionados.
- Si el rol es de empresa, los privilegios de **plataforma** salen bloqueados (ver 2.4).
- Solo aparecen los privilegios **activos** del catálogo.
- Los cambios aplican a todos los usuarios con ese rol **en unos segundos**, sin volver a iniciar sesión. Si modificaste un rol que tú mismo tienes, el panel refresca tu perfil al guardar.

**Reglas:**

- No puede haber dos roles con el mismo nombre en el mismo alcance. Dos empresas sí pueden tener cada una su "Supervisor".
- Desactivar un rol es más seguro que eliminarlo: se conserva y se puede reactivar.

### 5.5. Seguridad → Privilegios

**Qué es:** el **catálogo** de todos los permisos que existen en el sistema.

**Columnas:**

- **Privilegio:** nombre y clave.
- **Módulo.**
- **Ámbito:** Plataforma o Empresa.
- **Estado.**

**Filtros:** búsqueda y módulo.

| Función | Cómo | Privilegio |
|---|---|---|
| Ver el catálogo | Entrar a la sección | `privilegio.ver` o `privilegio.gestionar` |
| **Agregar privilegio** | Clave `modulo.accion` (ej. `carro.crear`), nombre, módulo (si lo dejas vacío se toma de la clave), descripción, ámbito y activo | `privilegio.gestionar` (solo plataforma) |
| **Modificar** | Nombre, módulo, descripción, ámbito y activo. **La clave no se puede cambiar** | `privilegio.gestionar` |
| **Eliminar** | Basura → confirmar. Los roles que lo tenían dejan de tenerlo | `privilegio.gestionar` |

> **Cuidado:** esta pantalla es para el **equipo de desarrollo**. La API y la app solo reconocen las claves que están programadas en el código (`Permisos.cs` en la API y `Privileges.kt` en la app). Crear aquí un privilegio nuevo **no agrega ninguna función**: solo sirve si el código ya lo usa. En el día a día no hace falta tocar esta pantalla. Los privilegios base se crean solos al instalar la API.

**Reglas:**

- La clave es única. Si repites una, sale un error 409.
- No puedes pasar a *Plataforma* un privilegio que ya está asignado a roles de empresa.

### 5.6. Organización → Corporativos

**Qué es:** el nivel más alto de la organización.

**Columnas:** nombre, estado y fecha de registro.

| Función | Cómo | Privilegio |
|---|---|---|
| Ver | Entrar a la sección | `corporativo.ver` o `corporativo.gestionar` |
| **Agregar / Modificar** | Nombre (ej. "Grupo ProSur") y Activo | `corporativo.gestionar` (solo plataforma) |
| **Eliminar** | Basura → confirmar | `corporativo.gestionar` |

No se puede eliminar un corporativo que tiene **divisiones** o **empresas**. Primero muévelas o elimínalas, o mejor, desactívalo.

### 5.7. Organización → Divisiones

**Qué es:** los subgrupos de un corporativo.

**Columnas:** división, corporativo, estado y registro.

**Filtro:** por corporativo.

| Función | Cómo | Privilegio |
|---|---|---|
| Ver | Entrar a la sección | `corporativo.ver` o `corporativo.gestionar` |
| **Agregar / Modificar** | Corporativo (obligatorio), nombre y Activa | `corporativo.gestionar` |
| **Eliminar** | Basura → confirmar | `corporativo.gestionar` |

No se puede eliminar una división que tiene empresas.

### 5.8. Organización → Empresas

**Qué es:** las empresas que operan la flota.

**Columnas:** empresa, corporativo, división, estado y registro.

**Filtro:** por corporativo.

| Función | Cómo | Privilegio |
|---|---|---|
| Ver | Entrar a la sección | `empresa.ver` o `empresa.gestionar` |
| **Agregar empresa** | Nombre, corporativo (opcional) y división (opcional; solo aparecen las del corporativo elegido) | `empresa.gestionar` (solo plataforma) |
| **Modificar** | Nombre, corporativo, división y Activa | `empresa.editar` o `empresa.gestionar` |
| **Eliminar** | Basura → confirmar. Es una **baja**: la empresa queda marcada como eliminada | `empresa.gestionar` |

**Notas:**

- Si cambias el corporativo y la división elegida no pertenece al nuevo, la división se limpia sola.
- `empresa.editar` es de ámbito empresa: sirve para que el administrador de una empresa corrija los datos de **su** empresa, pero no pueda crear ni eliminar empresas.
- Si una empresa se da de baja, sus empleados **ya no pueden iniciar sesión** ("La empresa del empleado fue dada de baja").

### 5.9. Organización → Centros de costo

**Qué es:** las áreas a las que se cargan los viajes y la gasolina.

**Columnas:** clave, nombre, empresa y estado.

**Filtros:** búsqueda (por clave o nombre) y empresa.

| Función | Cómo | Privilegio |
|---|---|---|
| Ver | Entrar a la sección | `centro_costo.ver` o `centro_costo.gestionar` |
| **Agregar / Modificar** | Empresa (obligatoria), clave (ej. `OPS-01`), nombre (ej. "Operaciones") y Activo | `centro_costo.gestionar` |
| **Eliminar** | Basura → confirmar | `centro_costo.gestionar` |

**Cómo afecta a la app móvil:**

- Si la empresa tiene **al menos un** centro de costo activo, el operador **debe elegir uno** al iniciar un viaje y al registrar cada recarga.
- Si la empresa no tiene ninguno, ese campo no aparece.
- Si un centro de costo ya tiene viajes o cargas, **no se puede eliminar**. Desactívalo y dejará de ofrecerse en la app.

### 5.10. Organización → Empleados

**Qué es:** las personas de cada empresa, cada una ligada a un usuario.

**Columnas:**

- **Empleado:** foto, nombre y correo del usuario.
- **Empresa.**
- **Licencia:** si ya la subió, con el botón *Ver licencia* para abrir la foto.

**Filtros:** búsqueda (por nombre o correo) y empresa.

| Función | Cómo | Privilegio |
|---|---|---|
| Ver | Entrar a la sección | `empleado.ver` o `empleado.gestionar` |
| **Agregar empleado** | Nombre completo, **empresa** y **usuario**. En la lista de usuarios solo aparecen los que todavía no tienen empleado | `empleado.gestionar` |
| **Modificar** | Nombre, empresa o usuario | `empleado.gestionar` |
| **Eliminar** | Basura → confirmar | `empleado.gestionar` |

**Notas:**

- **Un usuario solo puede tener un empleado.**
- La **foto de perfil** y la **licencia de conducir** las sube cada persona desde la app móvil. Aquí solo se consultan.
- Sin licencia registrada, el empleado **no puede pedir vehículos** en la app.
- Si cambias a un empleado de empresa, sus roles de la empresa anterior dejan de darle permisos. Asígnale los de la nueva empresa.
- Esta lista se limita a tu empresa, salvo que tengas `plataforma.multiempresa`.
- Si no tienes permiso para ver empresas o usuarios, el formulario te pide escribir sus IDs a mano.

### 5.11. Otras pantallas

- **Acceso denegado:** iniciaste sesión, pero tu usuario no puede entrar al panel (ver sección 3).
- **Sin permiso:** sí puedes entrar al panel, pero no tienes el privilegio de esa sección en particular. Pasa, por ejemplo, si escribes la dirección `/roles` a mano.
- **Cerrar sesión:** botón abajo a la izquierda, junto a tu nombre y tus roles.
- **En celular:** el menú se abre con el botón ☰ de arriba a la izquierda.

---

## 6. Roles sugeridos (ejemplos listos para usar)

Estos roles cubren los puestos típicos. Créalos **globales** si quieres que todas las empresas los usen igual, o **de empresa** si cada empresa los quiere distintos.

### Operador (chofer)

Usa la app para pedir un carro, hacer el viaje y registrar las recargas.

- **Vehículos:**
  - `carro.ver`
  - `carro.ver_detalle`
- **Solicitudes:**
  - `solicitud.crear`
  - `solicitud.ver_propias`
- **Viajes:**
  - `viaje.ver_propios`
  - `viaje.ver_detalle`
  - `viaje.registrar`
- **Recargas:**
  - `carga.registrar`
  - `carga.editar`
  - `carga.eliminar`
- **Organización:**
  - `centro_costo.ver`

### Supervisor de flota

Aprueba solicitudes, ve todos los viajes de la empresa y corrige errores.

- **Todo lo del Operador**, más:
- **Solicitudes:**
  - `solicitud.ver_todas`
  - `solicitud.aprobar`
  - `solicitud.rechazar`
- **Viajes:**
  - `viaje.ver_todos`
  - `viaje.corregir_cerrado`
- **Vehículos:**
  - `carro.cambiar_estatus`
- **Auditoría y reportes:**
  - `auditoria.ver`
  - `auditoria.revisar`

### Administrador de empresa

Mantiene a la gente y los vehículos de **su** empresa desde el panel y desde la app.

- **Vehículos:**
  - `carro.crear`
  - `carro.editar`
  - `carro.eliminar`
- **Usuarios y empleados:**
  - `usuario.ver`
  - `usuario.gestionar`
  - `empleado.ver`
  - `empleado.gestionar`
- **Roles:**
  - `rol.ver`
  - `rol.asignar`
- **Organización:**
  - `centro_costo.ver`
  - `centro_costo.gestionar`
  - `empresa.ver`
  - `empresa.editar`
- **Notificaciones:**
  - `notificacion.enviar`
- Opcional: `rol.gestionar`, si la empresa va a crear sus propios roles.

### Administrador (plataforma)

Ya existe: lo crea la API al instalarse. Es global y tiene **todos** los privilegios, incluidos los de plataforma. Es solo para el equipo que administra Gasoline.

---

## 7. Preguntas frecuentes y problemas comunes

**Un chofer no puede entrar a la app.**
Revisa en *Usuarios* que esté **Activo**. Revisa en *Empleados* que tenga empleado y que su empresa no esté dada de baja.

**El chofer entra, pero no le aparece la pestaña "Registrar" o no puede pedir carro.**
Le faltan privilegios. En *Usuarios → Roles*, revisa que tenga un rol con `viaje.registrar`, `solicitud.crear`, etc. Para pedir carro, además, debe haber subido su licencia en la app.

**Al asignar un rol sale "el rol es exclusivo de la empresa … y el usuario no pertenece a ella".**
Ese rol es de otra empresa, o el usuario todavía no tiene empleado. Crea primero el empleado en la empresa correcta, o usa un rol global.

**No puedo marcar un privilegio en un rol (sale gris).**
Es un privilegio de **plataforma** y el rol es **de empresa**. Esos privilegios solo van en roles globales.

**Cambié los privilegios de un rol, ¿la gente tiene que volver a iniciar sesión?**
No. Los cambios aplican en unos segundos. En la app se actualizan en la siguiente sincronización.

**No me deja eliminar un usuario, un centro de costo o un corporativo.**
Ya tiene historial o registros que dependen de él. **Desactívalo** en su lugar (ver 2.5).

**¿Cómo cambio la contraseña de un usuario?**
El panel todavía no tiene esa opción. Se hace desde la API (`PUT /api/usuarios/{id}/password`, con `usuario.gestionar`), o cada persona cambia la suya.

**Veo la sección en el menú, pero me sale un error al cargar.**
Puede ser que la API te haya quitado el privilegio hace poco. Recarga la página: el panel vuelve a consultar tu perfil.

---

## 8. Notas para el equipo

- **Los datos que ve cada quien:**
  - La pantalla de *Empleados* se limita a la empresa del usuario, salvo que tenga `plataforma.multiempresa`.
  - Hoy, las listas de *Usuarios*, *Roles*, *Empresas* y *Centros de costo* devuelven **todos** los registros, no solo los de la empresa de quien consulta.
  - Mientras eso no se limite en la API, conviene que los privilegios de esas secciones solo los tenga personal de confianza (roles globales).
- **Funciones del panel que dependen de la API:**
  - El panel no guarda reglas propias: todo lo que valida (nombres repetidos, alcance de roles, eliminar con historial…) lo decide la API.
  - El panel solo muestra el mensaje de la API.
- **Privilegios nuevos:** si se agrega una función que necesita un privilegio nuevo, la clave se agrega en `Permisos.cs` (API), en `Privileges.kt` (app) y, si la usa el panel, en `core/auth/permisos.ts` (web).
