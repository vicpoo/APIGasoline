# Guía de Enmaquetado — GasolineProject (App móvil)

Documento de referencia del front (Android e iOS con Compose Multiplatform).
**Actualizado:** 6 de noviembre de 2026

Todo lo que aparece aquí ya está implementado en el sistema de diseño de la capa `:ui`
(`ui/src/commonMain/kotlin/.../ui/common/`). Si cambias un valor en el código, actualiza también esta guía.

| Qué | Dónde vive |
|---|---|
| Colores | `ui/common/theme/AppColors.kt` |
| Tipografía | `ui/common/theme/AppTypography.kt` |
| Espaciados, radios y tamaños | `ui/common/theme/AppDimens.kt` |
| Íconos | `ui/common/icons/AppIcons.kt` (SVG originales en `docs/icons/`) |
| Componentes reutilizables | `ui/common/components/` |
| Diseño adaptativo | `ui/common/adaptive/` |
| Textos, fuentes e imágenes | `ui/src/commonMain/composeResources/` (un solo `Res` para toda la app) |

> **Regla de oro:** ninguna pantalla escribe colores, tamaños de letra ni radios a mano.
> Todo se lee del tema: `AppTheme.colors`, `AppTheme.typography` y `AppTheme.dimens`.

---

# 1. Tipografía

La tipografía utilizada en toda la aplicación será:

- **Fuente:** Poppins (geométrica, sans-serif)
- **Pesos incluidos:** Regular (400), Medium (500), SemiBold (600), Bold (700)

### Tamaños

| Elemento | Estilo en código | Tamaño | Interlineado | Peso |
|---|---|---:|---:|---|
| Título de vista | `typography.title` | 24 sp | 32 sp | Regular |
| Subtítulo | `typography.subtitle` | 18 sp | 24 sp | Regular |
| Texto general | `typography.body` | 15 sp | 22 sp | Regular |
| Texto secundario | `typography.bodySecondary` | 14 sp | 20 sp | Regular |
| Texto de botón | `typography.button` | 15 sp | 20 sp | Regular |
| Texto pequeño (chips, ayudas, errores) | `typography.caption` | 12 sp | 16 sp | Regular |

Los tamaños siguen la escala de Material 3 para que se lean bien en teléfono. Los valores se cambian
en un solo lugar (`AppTextSize`) y se actualiza toda la app.

### Componentes de texto

| Componente | Estilo | Color |
|---|---|---|
| `TitleText` | title | `colors.title` |
| `SubtitleText` | subtitle | `colors.subtitle` |
| `BodyText` | body | `colors.text` |
| `SecondaryText` | bodySecondary | `colors.textSecondary` |
| `ErrorText` | caption | `colors.error` |

La tipografía deberá mantenerse consistente tanto en el **tema claro** como en el **tema oscuro**.

---

# 2. Paleta de colores

Son los únicos colores de la app (`AppPalette`).

| Nombre | Color | Uso |
|---|---|---|
| Blue | `#476D9E` | Botones principales y de confirmación, bordes de campos |
| Navy | `#080D38` | Títulos, subtítulos y botones de mantenimiento / ver recibo |
| Crimson | `#A83F50` | Cancelar / reintentar / no / eliminar / salir y errores |
| Gray | `#E0E0E0` | Fondo de labels y chips grises, divisores en tema claro y texto en tema oscuro |
| Ink | `#1F1F1F` | Texto general y secundario |
| White | `#FFFFFF` | Fondo del tema claro |
| Black | `#000000` | Fondo del tema oscuro |
| CardLight | `#F2F3F5` | Fondo de tarjetas en tema claro (contraste suave sobre el blanco) |
| CardDark | `#1C1C1E` | Fondo de tarjetas en tema oscuro (se separa del negro sin borde) |
| LineDark | `#3A3A3C` | Líneas divisoras en tema oscuro (gris tenue) |
| LightBlue | `#476D9E` | Reservado (mismo valor que Blue) |

> Las tarjetas **ya no llevan borde**: se distinguen por su fondo (`colors.card`).
> Para marcar una tarjeta elegida se usa el azul con transparencia (14 % en claro, 28 % en oscuro).

---

# 3. Tema Claro

## Fondo

- **Color de fondo:** `#FFFFFF`

## Textos

Los textos deberán utilizar colores oscuros para mantener contraste sobre el fondo blanco.

| Elemento | Color |
|---|---|
| Títulos | `#080D38` |
| Subtítulos | `#080D38` |
| Texto general | `#1F1F1F` |
| Texto secundario | `#1F1F1F` |
| Errores | `#A83F50` |

### Tamaños

- **Títulos:** 24 sp
- **Subtítulos:** 18 sp
- **Textos:** 15 sp
- **Texto secundario:** 14 sp

## Tarjetas y divisores

- **Fondo de tarjeta:** `#F2F3F5` (sin borde)
- **Divisores:** `#E0E0E0`

---

## Botones

### Botones principales

Color:

`#476D9E`

Texto: `#FFFFFF`

Se utilizarán para acciones principales dentro de la aplicación.

Componente: `PrimaryButton`

Ejemplos:

- Guardar
- Continuar
- Aceptar
- Iniciar sesión
- Agregar
- Descargar PDF

---

### Botones de confirmación

Color:

`#476D9E`

Texto: `#FFFFFF`

Se utilizarán para acciones donde el usuario confirma una operación.

Componente: `ConfirmButton`

Ejemplos:

- Confirmar
- Sí
- Aceptar
- Guardar cambios

---

### Botones de cancelar / reintentar / no

Color:

`#A83F50`

Texto: `#FFFFFF`

Se utilizarán para acciones alternativas, cancelaciones o acciones que indiquen rechazo.

Componente: `DangerButton`

Ejemplos:

- Cancelar
- No
- Reintentar
- Eliminar
- Salir

---

### Botones de mantenimiento / ver recibo

Color:

`#080D38`

Texto: `#FFFFFF`

Se utilizarán para acciones secundarias relacionadas con consulta, mantenimiento o información adicional.

Componente: `SecondaryButton`

Ejemplos:

- Ver recibo
- Ver detalles
- Mantenimiento
- Consultar
- Administrar
- Descargar Excel

---

# 4. Tema Oscuro

Usa **solo** los colores de la paleta. Se activa solo según el ajuste del teléfono.

## Fondo

- **Color de fondo:** `#000000`

## Textos

| Elemento | Color |
|---|---|
| Títulos | `#FFFFFF` |
| Subtítulos | `#FFFFFF` |
| Texto general | `#E0E0E0` |
| Texto secundario | `#E0E0E0` |
| Errores | `#A83F50` |

## Tarjetas y divisores

- **Fondo de tarjeta:** `#1C1C1E` (sin borde; se separa del negro por contraste)
- **Divisores:** `#3A3A3C` (gris tenue)

## Botones

Los botones usan los **mismos colores** que en el tema claro.

| Botón | Fondo | Texto | Borde |
|---|---|---|---|
| Principal | `#476D9E` | `#FFFFFF` | — |
| Confirmación | `#476D9E` | `#FFFFFF` | — |
| Cancelar / reintentar / no | `#A83F50` | `#FFFFFF` | — |
| Mantenimiento / ver recibo | `#080D38` | `#FFFFFF` | `#E0E0E0` (1 dp, para que no se pierda en el negro) |

---

# 5. Labels

Color de fondo:

`#E0E0E0`

Los labels deberán utilizarse para identificar o agrupar información dentro de los componentes de la interfaz.

Componente: `AppLabel`

### Tema claro

```text
Fondo: #E0E0E0
Texto: #1F1F1F
```

### Tema oscuro

```text
Fondo: #E0E0E0
Texto: #1F1F1F
```

### Medidas

```text
Esquinas: 12 dp
Padding: 16 dp horizontal · 8 dp vertical
Texto: bodySecondary (14 sp)
```

---

# 6. Bordes y esquinas

## Radio único

Todos los componentes base usan **el mismo radio de esquina**:

`12 dp` → `AppTheme.dimens.radius`

Aplica a:

- Tarjetas (`AppCard`, `ReviewCard`, `SheetSubjectCard`)
- Botones (`AppButton` y sus variantes)
- Campos de texto (`AppTextField`) y dropdowns (`AppDropdownField`)
- Labels (`AppLabel`) y banners (`OfflineBanner`)
- Barras de estado dentro de tarjetas (solicitudes)
- Imágenes, fotos de vehículos, recibos y mapas (`RouteMap`)
- Selector de foto (`PhotoPickerBox`)

## Excepciones (a propósito)

| Elemento | Forma | Motivo |
|---|---|---|
| Diálogos (`ResultDialog`, motivo de rechazo) | `24 dp` → `dimens.radiusDialog` | Se distinguen del contenido de la pantalla |
| Hojas inferiores (`ConfirmDialog`, formularios por pasos) | 28 dp arriba | Estándar de Material 3 para hojas |
| Hoja del viaje en curso | 24 dp arriba | Hoja sobre el mapa |
| Chips de estado, buscador (`AppSearchBar`, `AppSearchField`), botón "Agregar" | Pastilla (50 %) | Forma de píldora |
| Avatares y botones redondos de ícono | Círculo | Forma circular |
| Chips de filtro (`FilterChip`) | 8 dp (Material) | Forma por defecto de Material 3 |

> No uses otro radio en un componente base. Si necesitas uno nuevo, agrégalo en `AppDimens`.

## Grosor de bordes

| Elemento | Grosor | Color |
|---|---|---|
| Tarjetas | Sin borde | Fondo `colors.card` |
| Botón con contorno | 1 dp | Color de la variante |
| Botón de mantenimiento en tema oscuro | 1 dp | `#E0E0E0` |
| Campo de texto | 1 dp (más grueso al enfocar) | `#476D9E` (60 % sin enfocar) · `#A83F50` con error |
| Buscador (`AppSearchField`) | 1 dp | Texto secundario al 20 % (claro) / 45 % (oscuro); en claro lleva sombra |
| Tarjeta seleccionada (ej. elegir carro o centro de costo) | Sin borde | Fondo `#476D9E` al 14 % (claro) / 28 % (oscuro) |

---

# 7. Espaciados

| Token | Medida | Uso típico |
|---|---:|---|
| `screenPadding` | 24 dp | Margen izquierdo y derecho de cada pantalla |
| `spaceXs` | 4 dp | Entre textos de una misma tarjeta |
| `spaceS` | 8 dp | Entre elementos relacionados |
| `spaceM` | 16 dp | Entre tarjetas y secciones |
| `spaceL` | 24 dp | Entre bloques grandes / final de listas |
| `spaceXl` | 32 dp | Separaciones amplias |
| `spaceXxl` | 48 dp | Pantallas de bienvenida / estados vacíos |

---

# 8. Tamaños

| Token / elemento | Medida |
|---|---:|
| Alto mínimo de botón (`buttonHeight`) | 52 dp |
| Botón de ícono (`iconButtonSize`) | 40 dp |
| Ícono (`iconSize`) | 24 dp |
| Íconos de la barra de navegación | 26 dp |
| Botón "Agregar" (`AppAddButton`) | 56 dp de alto |
| Ancho máximo de formularios en tablet (`maxContentWidth`) | 480 dp |
| Ancho máximo de listas en tablet (`maxContentWidthWide`) | 960 dp |

---

# 9. Botones (detalle)

Todos salen de `AppButton`; las pantallas usan los atajos.

| Componente | Variante | Uso |
|---|---|---|
| `PrimaryButton` | Primary | Acción principal |
| `ConfirmButton` | Confirm | Confirmar una operación |
| `DangerButton` | Danger | Cancelar, eliminar, reintentar |
| `SecondaryButton` | Secondary | Consultar, ver recibo, descargas secundarias |
| `AppTextButton` | — | Texto subrayado (ej. "Atrás" en formularios por pasos) |
| `AppAddButton` | — | Píldora azul abajo de la pantalla con "+" (altas) |
| `AppBackButton` | — | Botón circular gris de regresar |

### Reglas

```text
Alto mínimo: 52 dp
Esquinas: 12 dp
Padding: 16 dp horizontal · 8 dp vertical
Ícono opcional a la izquierda (leadingIcon)
Cargando: muestra un indicador y no se puede presionar (isLoading)
Deshabilitado: fondo al 50 % de opacidad
Contorno (outlined = true): solo borde de 1 dp y texto del color de la variante
```

---

# 10. Campos de texto y dropdowns

Componentes: `AppTextField`, `AppDropdownField` (comparten colores).

```text
Fondo: transparente
Borde: #476D9E (60 % sin enfocar, 100 % al enfocar)
Borde con error: #A83F50
Texto: color de texto del tema
Label: gris dentro del campo · #476D9E arriba al enfocar · rojo con error
Esquinas: 12 dp
```

El dropdown recibe una lista de `DropdownOption(id, label)`. Si no se manda `label`, el
`placeholder` hace de label.

---

# 11. Tarjetas

Componente: `AppCard`

```text
Fondo: colors.card (#F2F3F5 claro / #1C1C1E oscuro)
Borde: ninguno (se separa por contraste)
Esquinas: 12 dp
Padding interno: 8 dp
Presionable si recibe onClick
containerColor opcional (ej. azul tenue para marcar la elegida)
```

Otras:

- `ReviewCard` + `ReviewRow`: resumen de un formulario por pasos (mismo fondo, sin borde).
- `SegmentedProgress`: barra de avance en segmentos de los formularios por pasos.
- `EditSheet`: hoja inferior para editar una sección del formulario.
- `SheetSubjectCard`: encabezado de una hoja con la foto del carro, nombre, placas y una línea extra.
- `InfoRow`: fila "Etiqueta ........ Valor" con divisor (detalles).

---

# 12. Chips y píldoras

| Componente | Uso | Colores |
|---|---|---|
| `StatusChip` | Estado de un carro o solicitud | Los decide la pantalla, siempre del tema |
| `PendingSyncChip` | "Pendiente" (guardado en el teléfono, falta enviar) | Fondo `#E0E0E0` · texto `#1F1F1F` |
| `SyncErrorChip` | "Error al sincronizar" | Fondo `#A83F50` · texto `#FFFFFF` |
| `AppFilterChip` | Filtros del buscador (estado y tipo de vehículo) | Seleccionado: azul tenue y borde `#476D9E` · sin seleccionar: borde gris |
| `FilterChip` (Material) | Filtros (solicitudes, periodos de reportes) | Seleccionado `#476D9E` / texto blanco |

### Colores de estado de vehículo

| Estado | Fondo | Texto |
|---|---|---|
| Disponible | `#476D9E` | `#FFFFFF` |
| En uso / Ocupado | `#080D38` | `#FFFFFF` |
| En mantenimiento | `#A83F50` | `#FFFFFF` |
| Dado de baja / Desconocido | `#E0E0E0` | `#1F1F1F` |

Se usan igual en la pestaña de vehículos y en Reportes.

---

# 13. Estados de pantalla

| Componente | Cuándo se usa |
|---|---|
| `LoadingView` | Primera carga sin datos guardados |
| `ErrorView` | Error con botón **Reintentar** (rojo) |
| `EmptyView` | Lista sin datos |
| `OfflineBanner` | Sin conexión o cambios pendientes; muestra "Actualizado hace X". Fondo `#E0E0E0`, texto `#1F1F1F` |
| Aviso de envíos pendientes | Pestaña Registrar: "N registros sin enviar · Ver" (fondo `#E0E0E0`, ícono `Upload`). Si el servidor rechazó algo: fondo rojo al 12 %, texto e ícono `Warning` en `#A83F50`. Abre "Envíos pendientes" |
| `AccessDeniedView` | Ruta a la que el usuario no tiene privilegio |
| `ErrorText` | Error en línea debajo de un campo o formulario |

Las listas usan **jalar para recargar** (`PullToRefreshBox`).

---

# 14. Diálogos y hojas

| Componente | Forma | Uso |
|---|---|---|
| `ConfirmDialog` | Hoja inferior (28 dp arriba), oscurece toda la pantalla | "¿Está seguro de…?": **Sí** azul y **No** rojo. Con ícono opcional (ej. `Warning` rojo en el aviso de datos de otra cuenta al iniciar sesión) |
| `ResultDialog` | Diálogo centrado (24 dp) | Resultado de una operación |
| `OptionsBottomSheet` | Hoja inferior | Menú de acciones (ej. Galería / Cámara) |
| `ImageViewerDialog` | Pantalla completa | Ver recibo / foto |

---

# 15. Encabezados y contenedor de pantalla

- **`ScreenHeader`**: título de las pantallas principales de cada pestaña. Fila de 48 dp con el
  título, un botón opcional a la derecha (ej. campana) y subtítulo opcional. Todas las pestañas lo
  usan para que el título quede en la misma posición.
- **`AppScreen`**: contenedor base. Aplica fondo, márgenes seguros (barra de estado, teclado,
  notch), scroll y centra el contenido en tablets.

---

# 16. Imágenes, fotos y mapas

| Componente | Uso |
|---|---|
| `AppImage` | Imagen de URL, archivo o bytes con placeholder gris (fondo `#E0E0E0` + ícono). Usa `AsyncImage` de Coil (rápido en listas) y cachea la foto aunque la URL firmada de MinIO venza |
| `UserAvatar` | Foto redonda de una persona (ícono de persona si no hay foto) |
| `EditableAvatar` | Foto de perfil con botón de cámara |
| `PhotoPickerBox` | Recuadro punteado para agregar foto / vista previa con X para quitarla |
| `RouteMap` | Mapa con la ruta del viaje (OpenStreetMap) |
| `LiveRouteMap` | Mapa del viaje en curso (MapLibre): ruta `#476D9E` con contorno blanco, posición actual en `#A83F50`, cargas en círculo azul con la bomba blanca |

Todas las imágenes rectangulares y mapas usan esquinas de **12 dp**.

---

# 17. Íconos

Se usan solo desde `AppIcons` (no se usan íconos de Material directo).

| Ícono | Uso |
|---|---|
| `Home` | Pestaña Inicio |
| `Car` | Pestaña Viajes / vehículos |
| `Fleet` | Pestaña Gestión de carros |
| `Requests` | Pestaña Solicitudes |
| `Link` | Pestaña Asignados |
| `History` | Pestaña Historial |
| `Chart` | Pestaña Reportes |
| `User` | Pestaña Perfil / avatar sin foto |
| `Bell` | Campana de "Mis solicitudes" |
| `Pdf`, `Xls` | Descargar reporte en PDF / Excel |
| `Play`, `Pause`, `Stop`, `Route`, `Gps`, `Fuel` | Registro de viaje y cargas |
| `Motorbike`, `Pickup`, `Truck` | Tipos de vehículo (moto, camioneta, camión; `Car` para carro) |
| `Upload`, `Warning` | Envíos pendientes y avisos |
| `Clock`, `Calendar`, `Filter` | Fechas, periodos y filtros |
| `Camera`, `Gallery`, `BackgroundEraser` | Fotos |
| `Pencil`, `Trash`, `Plus`, `Close`, `Check` | Editar, eliminar, agregar, cerrar, confirmar |
| `Search`, `ChevronLeft`, `ChevronDown`, `Eye`, `EyeOff` | Navegación y formularios |
| `CloudOff` | Sin conexión |
| `Badge`, `BadgeCheck`, `BadgeX` | Licencia |
| `FileDocument`, `FileDollar`, `FileEdit`, `FileX` | Documentos y recibos |
| `Logout` | Cerrar sesión |

---

# 18. Navegación principal

- **Teléfono:** barra inferior **solo con íconos** (26 dp). Ícono activo `#476D9E`, los demás gris.
- **Tablet:** riel lateral con los mismos íconos.
- La barra solo se ve en la pantalla inicial de cada pestaña; detalles y formularios se abren a
  pantalla completa.
- Si el usuario solo tiene una pestaña (Perfil), la barra no se muestra.

### Pestañas (RBAC por privilegios)

| Pestaña | Ícono | Privilegio necesario |
|---|---|---|
| Inicio | `Home` | `carro.ver` **y** `solicitud.crear` |
| Viajes | `Car` | `viaje.registrar` |
| Gestión de carros | `Fleet` | `carro.crear` o `carro.editar` o `carro.eliminar` |
| Solicitudes | `Requests` | `solicitud.ver_todas` |
| Asignados | `Link` | `asignacion.gestionar` |
| Historial | `History` | `viaje.ver_propios` o `viaje.ver_todos` |
| Reportes | `Chart` | `auditoria.ver` |
| Perfil | `User` | Todos |

Las reglas viven en `AppAccess` (`domain/rbac`) y cada ruta se protege con `privilegedComposable`.

---

# 19. Diseño adaptativo

| Clase de ancho | Rango | Diseño |
|---|---|---|
| Compact | < 600 dp | Teléfono: una columna, barra inferior |
| Medium | 600 – 839 dp | Tablet vertical / plegable: riel lateral, más columnas |
| Expanded | ≥ 840 dp | Tablet horizontal: lista y detalle lado a lado (`ListDetailLayout`) |

- El contenido se centra y se limita a 480 dp (formularios) o 960 dp (listas).
- Las listas de tarjetas usan rejilla adaptable (`GridCells.Adaptive`).
- Se lee el tamaño con `LocalWindowWidth.current`.

---

# 20. Checklist para una pantalla nueva

- [ ] Colores solo de `AppTheme.colors`
- [ ] Textos con `AppTheme.typography` (o `TitleText`, `BodyText`…)
- [ ] Espacios con `AppTheme.dimens` (márgenes de 24 dp)
- [ ] Esquinas con `dimens.radius` (12 dp)
- [ ] Botones con `PrimaryButton` / `ConfirmButton` / `DangerButton` / `SecondaryButton`
- [ ] Título con `ScreenHeader` si es pantalla principal de pestaña
- [ ] Estados: `LoadingView`, `EmptyView`, `ErrorView` / `ErrorText` y `OfflineBanner`
- [ ] Textos en `ui/src/commonMain/composeResources/values/strings.xml` (nada escrito en el código)
- [ ] Archivos separados: `XScreen`, `XViewModel`, `XUiState`, `XEvent` y `XEffect` (si tiene efectos)
- [ ] La pantalla solo usa casos de uso de `domain` (nunca clases de `data`)
- [ ] Íconos de `AppIcons`
- [ ] Revisada en tema claro, tema oscuro, teléfono y tablet
- [ ] Ruta protegida con `privilegedComposable(AppAccess.X)`
