## Context

La [decisión 0011](../../../documents/decisiones/0011-comunidad-e-idiomas.md) establece que las pantallas salen en español e inglés desde la primera versión, y la [decisión 0004](../../../documents/decisiones/0004-stack-dotnet-react.md) junto con `documents/arquitectura/interfaz.md` (secciones 5 y 8) que la misma interfaz web se adapta a pantalla de celular sin aplicación nativa.

Lo que ya existe y se reutiliza:

- En la interfaz, `src/web/src/messages.ts` concentra todas las frases en una tabla en español y traduce los códigos de rechazo de la API (`ApiError.Code` y `FieldError`); la API nunca envía frases de error fijas en español (`src/Host/Api.cs`).
- Las tablas de catálogos declarados ya guardan `origin` (`<paquete>.<documento>.<clave>`) e `is_renamed` (`boolean NOT NULL DEFAULT false`), dejados listos en el change `0-3-2` (su decisión 13 y [decisión 0042](../../../documents/decisiones/0042-catalogos-lo-construido.md)) para mostrar en el idioma del usuario los valores de fábrica no renombrados.
- `core.role` ya guarda `origin` (`core.administrator`, `itdesk.technician`, `itdesk.requester`) e `is_system`, pero todavía no guarda `is_renamed` (`src/Core/Access/CoreSchema.cs`).
- El proyecto ya ejecuta verificaciones arquitectónicas dentro de las suites de pruebas de integración continua (`.github/workflows/ci.yml`): `BoundaryTests` en `dotnet test` y `self-contained.test.tsx` en `pnpm --dir src/web test`, con TypeScript (`~7.0.2`) y `oxlint` instalados en `src/web/package.json`.
- En el change `0-3-1` se corrigió el desborde horizontal básico de la barra superior a 320 y 390 px, quedando para este change el cajón lateral en celular, el buscador móvil, las tablas en pantalla angosta y el resumen para lector de pantalla en el alta inicial (issue #33).

**Verificado leyendo el código, no ejecutándolo:**
- Que `src/Host/Api.cs` responde solo códigos de error y errores por campo, sin frases visibles en español.
- Todos los puntos del servidor que hoy entregan textos visibles en español: `PackageManifest.Label` (`GET /api/packages` y `PermissionCatalog`), `DocumentDescription` y sus campos, opciones, estados y transiciones (`GET /api/meta` y `GET /api/meta/{key}`), las etiquetas de sistema en `DocumentModelBuilder.cs` (`Fecha de alta`, `Estado`, `Nombre`), los nombres de valores de catálogo en `DocumentStore` (`ListAsync`, `GetAsync`, `ActiveValuesAsync`, `ValueNamesAsync`), los nombres de roles en `Roles.cs` y `Accounts.cs`, y las etiquetas, acciones, encabezados y nombres de archivo de historial y bitácora en `ChangeLogApi.cs`.
- Que `core.role` tiene `origin` y `is_system`, y no tiene `is_renamed`.
- Que `src/web/package.json` usa `oxlint` (no ESLint), `vitest` y `typescript`, sin librerías de internacionalización externas.

**Supuesto, sin verificar:**
- Que `TimeZoneInfo.TryFindSystemTimeZoneById` en el runtime .NET del proyecto convierte sin diferencia identificadores IANA enviados por el navegador (como `America/Mexico_City`) tanto en Windows como en el contenedor Linux de integración continua.
- Que analizar los archivos `.tsx` con el compilador de TypeScript (`ts.createSourceFile`) dentro de `vitest` recorre toda la interfaz en menos de un segundo sin agregar dependencias a `package.json`. **2026-12-26: no se cumplió.** TypeScript 7 ya no trae esa función para JavaScript; la revisión quedó como dice la decisión 15.4.

## Goals / Non-Goals

**Goals:**

- Que toda persona vea y use OSME completo en español o en inglés, antes y después de iniciar sesión, cambiando el idioma al instante en su navegador.
- Que cada paquete (`Core`, `ItDesk` y futuros módulos, localizaciones o extensiones) entregue sus propias traducciones junto a su código, sin tocar el núcleo ni la interfaz para traducir sus documentos, campos, opciones, estados, transiciones, roles de fábrica y valores de fábrica.
- Que fechas y números se muestren con el formato del idioma activo y la zona horaria del navegador, y que la exportación de la Bitácora (CSV y Excel) salga en el idioma y la zona horaria pedidos.
- Que una prueba automática en servidor e interfaz falle en integración continua si falta una traducción en español o inglés o si aparece texto visible fijo en un componente.
- Que toda tarea de la entrega 0.1 (entrar, primer arranque, navegar, buscar opción, listar, filtrar y exportar bitácora, administrar usuarios/roles/catálogos y levantar/atender/comentar/adjuntar un ticket) se pueda hacer con comodidad desde un celular desde 320 px de ancho, con navegación en cajón superpuesto y listas como tarjetas apiladas.

**Non-Goals** (a dónde va cada uno: `proposal.md`, "Fuera de alcance"):

- Más idiomas además de español (`es`) e inglés (`en`).
- Cambiar etiquetas o traducciones desde pantalla por parte del cliente (entrega 0.5).
- Traducir textos capturados por usuarios (títulos, descripciones, comentarios, nombres personalizados de roles o de valores de catálogo).
- Guardar el idioma en `core.user_account` o configurar zonas horarias por empresa/sucursal (entrega 0.2).
- Aplicación móvil nativa.

## Decisions

Las decisiones 1 a 11 las tomó David De Leon (DataDave-Dev) el 2026-12-10, respondiendo en una ronda las preguntas con opciones presentadas por el agente tras leer `documents/` y antes de escribir este documento.

### 1. Idioma antes de entrar: el del navegador con español de respaldo, y selector visible sin sesión

Al abrir OSME en un navegador donde aún no se ha elegido idioma, la interfaz toma `es` o `en` según el idioma del navegador (`navigator.languages` / `navigator.language`), con `es` como respaldo para cualquier otro idioma. Las tres pantallas sin sesión (entrada, alta inicial y cambio obligatorio de contraseña) muestran un selector `ES / EN` que cambia el idioma al instante y lo recuerda en ese navegador. **Descartado:** detectar sin mostrar selector antes de entrar (obliga a iniciar sesión en otro idioma para poder cambiarlo) y español fijo antes de entrar (impide hacer el primer arranque o entrar en inglés).

### 2. El idioma se guarda en el navegador (`localStorage`) y viaja en `Accept-Language`

La elección de idioma se guarda en `localStorage` del navegador (y dentro de la aplicación se cambia desde el menú de cuenta en la barra superior) y cada petición a `/api` envía el idioma activo en la cabecera `Accept-Language` (o parámetro en descargas directas si hiciera falta, ver propuesta 5). No se agrega columna de idioma a `core.user_account` en este change. **Descartado:** guardar el idioma en `core.user_account` (agrega migración y rutas de perfil de cuenta cuando una preferencia local por navegador basta en la entrega 0.1; implica que al cambiar de dispositivo se vuelve a elegir o se toma el del navegador nuevo).

### 3. Zona horaria: la del navegador en pantalla, y la enviada o local del servidor al exportar

En pantalla, toda fecha y hora se formatea con `Intl.DateTimeFormat` en el idioma activo y la zona horaria del navegador. En las exportaciones generadas por el servidor (CSV y Excel de la Bitácora), el servidor usa la zona horaria que envíe el cliente en la petición o, si no viene o no es válida, la zona horaria local del servidor. **Descartado:** agregar configuración de zona horaria de la instalación en Ajustes y en el alta inicial (amplía alcance de pantallas de administración antes de la entrega 0.2, donde llegan empresas y sucursales con sus zonas).

### 4. Cada paquete aporta sus traducciones en archivos JSON embebidos

El núcleo (`Osme.Core`) y cada paquete (`Osme.Modules.ItDesk`, y cualquier paquete futuro) incluyen archivos JSON por idioma embebidos en su ensamblado (`locales/es.json` y `locales/en.json`), y el servidor resuelve con ellos las etiquetas de paquetes, documentos, campos, opciones, estados, transiciones, campos de sistema, roles de fábrica, valores de catálogo de fábrica y textos de exportación según el idioma pedido. **Descartado:** archivos `.resx` de .NET en el servidor y JSON en la interfaz (introduce dos formatos distintos y XML más pesado para quienes contribuyan traducciones desde la comunidad).

### 5. Respaldo en cadena en ejecución; cero faltantes permitidos en pruebas

En tiempo de ejecución, si un paquete no trae una clave en el idioma pedido, el sistema busca en cadena: `idioma pedido → en → es → texto declarado o clave`. En las pruebas automáticas del repositorio, cualquier clave faltante o vacía en `es` o `en` en el núcleo, los módulos oficiales o la interfaz hace fallar la suite. **Descartado:** mostrar la clave cruda en pantalla cuando falta en el idioma elegido (degrada la pantalla si en el futuro se instala una extensión de terceros que solo trae un idioma).

### 6. Roles de fábrica y valores de catálogo de fábrica se traducen mientras no se renombren

Los valores de catálogo de fábrica (`origin` presente e `is_renamed = false`) y los roles de fábrica y de sistema (`origin` presente e `is_renamed = false`) se entregan con el nombre del idioma pedido. En cuanto el administrador les cambia el nombre, quedan marcados como renombrados (`is_renamed = true`) y en adelante se muestra siempre el texto exacto que guardó el cliente, en cualquier idioma. **Descartado:** tratar los nombres sembrados como texto fijo desde el primer arranque (dejaría prioridades como "Baja/Media/Alta/Crítica" y roles como "Técnico de sistemas" en español cuando alguien cambia la interfaz a inglés).

### 7. Doble verificación automática contra textos sin traducir

La integración continua verifica dos cosas dentro de las pruebas:
1. **Paridad y cobertura de diccionarios y declaraciones:** toda clave existe y no está vacía tanto en `es` como en `en` (en `src/web` y en cada paquete .NET oficial), y todo paquete, documento, campo, opción, estado, transición, rol de fábrica y valor de fábrica declarado tiene traducción en ambos idiomas.
2. **Ausencia de texto visible fijo en JSX:** una verificación estática sobre `src/web/src` falla si un componente `.tsx` contiene texto literal visible en nodos JSX o en atributos legibles por personas (`aria-label`, `placeholder`, `title`, `alt`) fuera del módulo de traducciones.

**Descartado:** verificar únicamente la paridad entre `es` y `en` (no detecta si alguien escribe una frase fija directamente en un componente React).

### 8. Ancho mínimo de 320 px y punto de quiebre móvil en `< 768 px`

Toda pantalla del sistema funciona sin desbordamiento horizontal desde **320 px** de ancho. El punto de quiebre móvil es **`< 768 px`** (celular: 320 a 767 px; tableta: 768 a 1023 px; escritorio: 1024 px o más). **Descartado:** fijar el mínimo en 360 px (deja fuera pantallas chicas o ventanas partidas y contradice comprobaciones previas hechas a 320 px en `0-3-1` y `0-3-2`).

### 9. En celular (`< 768 px`), la barra lateral es un cajón superpuesto con el buscador adentro

Por debajo de 768 px, la barra lateral no ocupa ancho fijo junto al contenido: permanece cerrada por omisión y el botón del encabezado la abre como cajón superpuesto (*drawer*) sobre un fondo oscuro semitransparente; se cierra al elegir una opción, al pulsar `Escape` (devolviendo el foco al botón del encabezado) o al tocar fuera. En ese ancho, el buscador de opciones vive arriba dentro del propio cajón para despejar la barra superior. **Descartado:** que la barra lateral empuje el contenido o quede fija arriba en celular (en 320–390 px deja el contenido ilegible o empuja toda pantalla hacia abajo).

### 10. En celular (`< 768 px`), las tablas pasan a tarjetas apiladas

Por debajo de 768 px, las listas tabulares (documentos genéricos, catálogos con sus botones Subir/Bajar, Usuarios, Roles y Bitácora) muestran cada renglón como una tarjeta apilada: arriba el enlace o dato principal (y su estado o etiquetas principales), y debajo los demás campos visibles con su rótulo, sin desplazamiento horizontal. **Descartado:** mantener la tabla ancha con desplazamiento horizontal dentro de la tarjeta (obliga a desplazar a izquierda y derecha para leer cada fila o alcanzar acciones en el teléfono).

### 11. Alta inicial en pantalla angosta: lista visual oculta y resumen para lector de pantalla

En pantalla angosta (`< 820 px`, donde las pantallas sin sesión pasan la mitad petróleo arriba como franja), la lista visual de los cuatro pasos del alta inicial sigue oculta como manda `documents/arquitectura/interfaz.md` (sección 5), y se agrega un resumen oculto a la vista pero legible por lectores de pantalla (`sr-only`) que dice qué pasos ya están hechos y cuál es el paso actual, cerrando el issue #33. **Descartado:** mostrar la lista visual completa en pantalla angosta (ocupa media pantalla del teléfono antes del formulario y contradice `interfaz.md`).

## Risks / Trade-offs

- **[Guardar una edición en inglés sobre un valor de fábrica o rol no renombrado podría marcarlo como renombrado por error]** → si el formulario de edición abre en inglés con `"Low"` y la persona solo cambia el tono a `"success"` y guarda, envía `name: "Low"`, que difiere del `"Baja"` guardado en la base. Mitigación (propuesta 9): al editar un registro con `origin` e `is_renamed = false`, el servidor considera que el nombre **no cambió** si el texto recibido coincide (tras normalizar) con el nombre guardado en la base **o** con la traducción de fábrica de ese `origin` en cualquiera de los idiomas cargados del paquete; solo si es distinto pasa `is_renamed` a `true` y actualiza `name`.
- **[Un valor o rol creado por el cliente puede llamarse igual que la traducción a otro idioma de uno de fábrica]** → la base guarda `"Alta"` en `itdesk.priority`; si un administrador crea un valor propio llamado `"High"`, el índice `uq_priority__name` sobre `lower(name)` lo permite, y quien vea en inglés verá dos `"High"` hasta que renombre uno. Mitigación (propuesta 10): al dar de alta o renombrar en un catálogo o en roles, comprobar además en el servidor que el nombre no coincida (sin distinguir mayúsculas) con ninguna traducción de fábrica de un registro del mismo catálogo/tabla que siga con `is_renamed = false`, rechazándolo con `name_taken` / `taken`.
- **[Las pruebas de navegador están a una entrada del límite de 10 entradas por minuto]** (issue #35) → los recorridos e2e de cambio de idioma y de vista móvil reutilizan la sesión ya abierta en `ticket.spec.ts` (o cambian el idioma sin cerrar sesión), sin sumar inicios de sesión nuevos en `access.spec.ts`.
- **[Falsos positivos o huecos en la detección estática de texto fijo en JSX]** → si la prueba solo busca letras sueltas deja pasar atributos, y si revisa todo atributo rechaza `type="button"` o `className`. Mitigación (decisión 15.4): el texto entre etiquetas lo revisa `oxlint`, que entiende JSX; los atributos que lee una persona y los textos elegidos dentro de una expresión los revisa una prueba, que ignora lo que pasa por `t(...)`.
- **[En celular, dejar abierto el cajón lateral al agrandar la ventana o perder el foco con teclado]** → mientras el cajón móvil está abierto, atrapa o mantiene la navegación accesible con cierre por `Escape`, bloquea el desplazamiento del fondo y se cierra automáticamente si la ruta cambia o la ventana supera 767 px.

## Migration Plan

1. Al arrancar el servidor:
   - En una instalación nueva, `core.role` nace con `is_renamed boolean NOT NULL DEFAULT false`.
   - En una anterior, la columna la agrega `Roles.SeedAsync`, ya con los paquetes cargados, y **en ese mismo momento y una sola vez** decide qué roles de fábrica estaban renombrados: los que no se llaman como los declara su paquete. Un rol cuyo paquete no está cargado cuenta como renombrado, para no tapar con una traducción un nombre del cliente (ajustado el 2026-12-26, decisión 15.3).
2. No se elimina ni altera el tipo de ninguna columna existente: cumple `documents/arquitectura/base-de-datos.md`.
3. **Vuelta atrás:** un servidor anterior ignora `core.role.is_renamed` (tiene `DEFAULT false`) y sigue funcionando sobre la misma base sin restaurar respaldo.

### 12. Las dieciocho propuestas de construcción del agente, autorizadas

Las autorizó David De Leon (DataDave-Dev) el 2026-12-10, todas tal como se propusieron, antes de escribir código:

1. **Códigos de idioma admitidos y clave en `localStorage`.** Los idiomas admitidos son `"es"` y `"en"`. La preferencia en el navegador se guarda en `localStorage` bajo la clave `"osme.language"` (siguiendo `"osme.sidebar"` y `"osme.remembered_username"`). Si `localStorage` no está disponible o trae otro valor, se lee `navigator.languages` (o `navigator.language`): si el primero que empieza por `es` o `en` (sin distinguir mayúsculas, ej. `en-US` → `en`, `es-MX` → `es`) aparece, se usa ese; si ninguno coincide, se usa `"es"`. La interfaz actualiza también `<html lang="...">` y `document.title` al cambiar de idioma.
2. **Dónde y cómo se muestra el selector de idioma.**
   - **Sin sesión** (entrada, alta inicial, cambio obligatorio de contraseña): arriba a la derecha de la mitad clara, un control compacto de dos opciones (`Español` / `English`, con indicación de cuál está activo, `aria-pressed` o grupo accesible, altura táctil mínima de 36–44 px) que cambia el idioma sin recargar ni borrar lo ya escrito en el formulario.
   - **Con sesión**: dentro del menú de cuenta de la barra superior (`AccountMenu` en `shell.tsx`), entre la identificación de la cuenta y "Cambiar contraseña", una sección de idioma con las opciones `Español` y `English` (marcando el activo); al elegir otro idioma, se guarda en `osme.language`, se vuelven a pedir los metadatos de paquetes y documentos en curso (`/api/packages`, `/api/meta`, y la pantalla activa) y toda la pantalla cambia al instante sin cerrar la sesión.
3. **Cómo viaja el idioma al servidor.** Todas las llamadas `fetch` de `src/web/src/api.ts` envían la cabecera `Accept-Language: es` o `Accept-Language: en`. Para enlaces de descarga directa (`GET /api/change-log/export` y `GET /api/change-log/export.xlsx`), la interfaz pasa además `?lang=es` o `?lang=en` en la URL para que la descarga respete el idioma elegido en OSME aunque el navegador envíe su propio `Accept-Language` nativo en enlaces `<a href>` o navegación directa. En el servidor, un resolvedor único (`RequestLanguage`) mira primero `?lang=` (si es `es` o `en`), luego `Accept-Language` (primer token `es*` o `en*` por orden de peso `q`), y si ninguno coincide usa `"es"`.
4. **Cómo viaja la zona horaria al exportar.** En las rutas `GET /api/change-log/export` y `GET /api/change-log/export.xlsx`, la interfaz envía `?tz=<identificador IANA>` tomado de `Intl.DateTimeFormat().resolvedOptions().timeZone` (por ejemplo `America/Mexico_City`). El servidor intenta resolverlo con `TimeZoneInfo.TryFindSystemTimeZoneById`; si no viene o no se reconoce, usa `TimeZoneInfo.Local`. En el CSV y en el Excel, los instantes y los textos de encabezado ("Generado", filtros "desde"/"hasta" y encabezado de la columna de fecha) se expresan en esa zona indicando su nombre o desplazamiento (ej. `Fecha (America/Mexico_City)` o `Date (UTC-06:00)` cuando es la local sin identificador IANA), en lugar de `UTC` fijo.
5. **Ubicación y forma de los archivos JSON de traducción en paquetes .NET.**
   - Cada proyecto de paquete (`src/Core/Osme.Core.csproj` y `src/Modules/ItDesk/Osme.Modules.ItDesk.csproj`) embebe como `EmbeddedResource` los archivos `locales/es.json` y `locales/en.json`.
   - El JSON es un objeto plano de claves con punto a cadenas UTF-8. Convención de claves para un paquete:
     - `package.label`: nombre visible del paquete (`"TI interno"` / `"IT Desk"`).
     - `roles.<role>.label`: nombre de fábrica de cada `[FactoryRole]` (`roles.technician.label` → `"Técnico de sistemas"` / `"IT Technician"`; `roles.requester.label` → `"Solicitante"` / `"Requester"`).
     - `docs.<doc>.label`, `docs.<doc>.plural`, `docs.<doc>.description`: textos del `[Document]`.
     - `docs.<doc>.fields.<field>.label`: etiqueta de cada `[Field]`.
     - `docs.<doc>.fields.<field>.options.<opt>`: etiqueta de cada opción de un campo de opciones.
     - `docs.<doc>.states.<state>`: etiqueta de cada `[State]`.
     - `docs.<doc>.transitions.<from>.<to>`: etiqueta de cada `[Transition]`.
     - `docs.<doc>.values.<key>`: nombre de cada `[FactoryValue]` de un catálogo (`docs.priority.values.low` → `"Baja"` / `"Low"`).
   - En `Osme.Core`, `locales/es.json` y `locales/en.json` contienen además:
     - `roles.administrator.label` (`"Administrador"` / `"Administrator"`).
     - Campos y etiquetas del motor: `fields.created_at` (`"Fecha de alta"` / `"Created at"`), `fields.status` (`"Estado"` / `"Status"`), `fields.name` (`"Nombre"` / `"Name"`), `catalog.is_active` (`"Activo"` / `"Active"`), `catalog.is_default` (`"Predeterminado"` / `"Default"`), `catalog.position` (`"Lugar"` / `"Order"`), `boolean.yes` (`"Sí"` / `"Yes"`), `boolean.no` (`"No"` / `"No"`).
     - Textos de historial y exportación de la Bitácora (`changelog.*`: columnas, acciones, comentario/nota interna/público/adjunto, título de hoja, nombre de pestaña, filtros y nombre base del archivo: `bitacora` en `es` y `change-log` en `en`).
6. **Los textos en atributos C# quedan como respaldo legible.** Los atributos `[Package]`, `[Document]`, `[Field]`, `[State]`, `[Transition]`, `[FactoryRole]` y `[FactoryValue]` conservan su parámetro actual (sin romper la firma de `Osme.Core.Contracts` ni los paquetes de prueba de `tests/TestPackages/` que no traen `locales/*.json`): cuando un paquete trae `locales/*.json`, el servidor traduce por la clave convencional del punto 5 con la cadena de respaldo `idioma pedido → en → es → texto del atributo`. Así los paquetes de prueba existentes siguen funcionando sin escribirles archivos de traducción salvo en los que prueban traducciones.
7. **Traducciones en inglés para TI interno y Núcleo.**
   - Paquete `itdesk`: `"IT Desk"`. Roles: `technician` → `"IT Technician"`, `requester` → `"Requester"`.
   - Documento `ticket`: singular `"Ticket"`, plural `"Tickets"`, descripción `"Requests submitted to IT."`. Campos: `title` → `"Title"`, `description` → `"Description"`, `priority_id` → `"Priority"`, `solution` → `"Solution"`, `assignee_id` → `"Assigned to"`, `status` → `"Status"`, `created_at` → `"Created at"`. Estados: `open` → `"Open"`, `in_progress` → `"In progress"`, `resolved` → `"Resolved"`, `closed` → `"Closed"`. Transiciones: `open→in_progress` → `"Start"`, `in_progress→resolved` → `"Resolve"`, `resolved→closed` → `"Close"`, `resolved→in_progress` → `"Reopen"`.
   - Catálogo `priority`: singular `"Priority"`, plural `"Priorities"`, descripción `"How soon a ticket needs attention."`. Campo `name` → `"Name"`, `tone` → `"Tone"` con opciones `"Neutral"`, `"Info"`, `"Good"`, `"Warning"`, `"Urgent"`. Valores de fábrica: `low` → `"Low"`, `medium` → `"Medium"`, `high` → `"High"`, `critical` → `"Critical"`.
8. **Estructura de traducciones en la interfaz (`src/web`).** `src/web/src/messages.ts` se divide en diccionarios tipados con exactamente el mismo tipo TypeScript (`Messages`): `src/web/src/locales/es.ts` y `src/web/src/locales/en.ts`, reexportados por `messages.ts` junto con un contexto React (`LanguageProvider` / `useLanguage`) y la función `t(...)`. Como ambos diccionarios implementan el mismo tipo `Record<MessageKey, string>`, `tsc -b` impide además en tiempo de compilación que una clave exista en un idioma y no en el otro.
9. **Formato de fechas, horas y números según el idioma.** Un módulo único `src/web/src/format.ts` formatea:
   - Fechas con hora (listas, detalle, historial, comentarios, adjuntos, bitácora): `Intl.DateTimeFormat(locale, { dateStyle: 'medium', timeStyle: 'short' })` (con `es` o `en`, en la zona horaria del navegador).
   - Números y conteos (tamaños de adjuntos `KB`/`MB`, lugares de catálogo, topes de 100/200 movimientos, longitudes máximas en mensajes de validación): `Intl.NumberFormat(locale)` (separador decimal coma/punto y miles según `es` / `en`).
10. **Regla de edición y unicidad para roles y valores de catálogo de fábrica (`is_renamed`).**
    - En `core.role` se agrega `is_renamed boolean NOT NULL DEFAULT false` (ver Migration Plan). El rol `core.administrator` (`is_system = true`, que nunca se edita) se entrega traducido por el servidor (`"Administrador"` / `"Administrator"`).
    - Cuando se actualiza un valor de catálogo o un rol que tiene `origin IS NOT NULL` e `is_renamed = false`, si el `name` enviado (limpio) es igual al `name` guardado en la base **o** a cualquiera de las traducciones de fábrica de ese `origin` en el paquete, **no** se cambia `name` ni `is_renamed`; en caso contrario se guarda el `name` nuevo y `is_renamed = true`.
    - Cuando se crea o renombra un valor de catálogo o un rol, además del índice `uq_...__name` sobre `lower(name)`, el servidor rechaza con `name_taken` (en catálogos) o `taken` (en roles) si el nombre coincide sin distinguir mayúsculas con alguna traducción de fábrica (`es` o `en`) de otro registro de esa misma tabla que siga con `is_renamed = false`.
    - *Precisado el 2026-12-26 (decisión 15): el nombre del rol de administrador también está protegido; cambiar solo mayúsculas y minúsculas sí es renombrar; y a un registro solo se le revisa el nombre cuando de verdad lo cambia.*
11. **Siembra en instalaciones nuevas.** La base sigue sembrando en `name` el texto base (`es`) cuando nacen los roles y valores de fábrica, con `is_renamed = false`, porque la lectura traduce dinámicamente por `origin` mientras `is_renamed = false`. Si en una siembra de rol de fábrica el nombre base ya estuviera ocupado y se le agrega el sufijo ` (<paquete>)`, ese rol nace con `is_renamed = true` para que su sufijo desambiguador no se oculte. *Precisado el 2026-12-26 (decisión 15.5): "ocupado" se mira en los dos idiomas, y la misma regla vale para los valores de catálogo.*
12. **Verificación automática en el servidor (`TranslationTests`).** Una suite en `dotnet test` carga `Osme.Core` y todos los paquetes oficiales de `src/Modules/` (hoy `ItDesk`) y comprueba:
    - Que cada uno trae `locales/es.json` y `locales/en.json` con exactamente el mismo conjunto de claves y ningún valor en blanco.
    - Que cada `[Package]`, `[FactoryRole]`, `[Document]` (con su plural y descripción cuando los declara), `[Field]`, opción de `[Field]`, `[State]`, `[Transition]` y `[FactoryValue]` tiene su clave presente en `es` y en `en`.
    - Que las cadenas con marcadores `{0}` / `{name}` conservan los mismos marcadores en ambos idiomas.
13. **Verificación automática en la interfaz (`translations.test.ts`).** Una suite en `vitest` comprueba:
    - Que `locales/es.ts` y `locales/en.ts` tienen exactamente las mismas claves, ningún valor vacío y los mismos marcadores `{param}` en cada clave.
    - Analizando con `ts.createSourceFile` todos los archivos `src/web/src/**/*.{ts,tsx}` (excepto `*.test.{ts,tsx}` y `locales/*.ts`), que ningún componente contiene `JsxText` con letras visibles, literales de texto directos como hijos JSX, ni literales de texto fijos en los atributos `aria-label`, `placeholder`, `title` o `alt`. *Reemplazado el 2026-12-26 (decisión 15.4) por una regla de `oxlint` y una prueba de los atributos.*
14. **Comportamiento exacto de barra superior y cajón lateral en `< 768 px`.**
    - En `< 768 px`, la barra superior muestra: botón de menú (`>= 44×44 px`, `aria-expanded`, `aria-controls`), logo/nombre compacto, selector/menú de cuenta con las iniciales (`>= 44×44 px`; el nombre largo de la empresa y el nombre completo junto a las iniciales se ocultan de la barra superior y siguen visibles dentro del menú de cuenta para que en 320 px nada desborde ni se trunque encima de otro control).
    - El cajón lateral mide `min(280px, calc(100vw - 48px))`, entra desde la izquierda sobre un velo oscuro (`backdrop`), lleva arriba el campo de búsqueda de opciones y un botón de cerrar (`>= 44×44 px`), mueve el foco al abrirse, devuelve el foco al botón del encabezado al cerrarse con `Escape` o con el botón cerrar, y se cierra solo al activar cualquier enlace de navegación. Respeta `prefers-reduced-motion` (fundido sin deslizamiento, como pide `interfaz.md`, sección 4).
15. **Comportamiento exacto de tarjetas apiladas en `< 768 px`.**
    - Una sola pieza reutilizable de tabla adaptable (o disposición CSS/estructural sobre las tablas de documentos, catálogos, Usuarios, Roles y Bitácora) hace que en `< 768 px` cada registro se muestre como tarjeta con borde `#dfe6e9` y radio `12 px`: encabezado de la tarjeta con el enlace al registro (o título del renglón) y su etiqueta de estado/tono cuando la tiene; cuerpo con pares `Rótulo: Valor` para las demás columnas; y en catálogos con permiso de modificar, al pie de la tarjeta los botones "Subir" y "Bajar" de al menos `44 px` de alto conservando el foco y el anuncio existentes.
16. **Encabezados de pantalla, formularios y acciones del detalle en `< 768 px`.**
    - En `< 768 px`, las acciones del encabezado de pantalla (como "Volver a la lista", "Editar", "Asignar", "Tomar" y transiciones de estado, o "Exportar CSV" / "Exportar Excel" en Bitácora) se acomodan en filas flexibles que envuelven sin salirse de 320 px, con botones de al menos `44 px` de alto.
    - Los formularios y el detalle de un registro ya van en una sola columna por debajo de 720 px de área de contenido (`interfaz.md`, sección 5); se revisan filtros de Bitácora, caja de comentar, adjuntos y editor de permisos de Roles para que ningún control ni renglón rebase 320 px.
17. **Resumen accesible del alta inicial en pantalla angosta (issue #33).** En `access.tsx`, junto a "Paso n de 4", se incluye un texto con clase `sr-only` que nombra los pasos ya completados (cuando los hay) y el paso actual en el idioma activo (por ejemplo: `"Pasos completados: Empresa, Tu cuenta. Paso actual: Acceso."` / `"Completed steps: Company, Your account. Current step: Access."`), sin alterar la franja visual superior.
18. **Documentación al cerrar el change.** Actualizar `documents/arquitectura/interfaz.md` (secciones 5, 6 y 8: selector de idioma, cajón lateral móvil, tarjetas apiladas en celular), `documents/arquitectura/base-de-datos.md` (columna `is_renamed` en `core.role`), `documents/fases/fase-00-base-ti-interno/backlog-0.1.md` (estado del `0-4-1`, cierre del issue #33 en el backlog y notas para el release 0.1) y escribir la decisión `0043` en `documents/decisiones/` (numerada contra `origin/main` al momento de escribirla) registrando el mecanismo de traducciones por paquete y preferencia de idioma en navegador.

## Propuestas del agente, por autorizar

Ninguna. Las dieciocho quedaron autorizadas el 2026-12-10 (decisión 12).

### Decisión 13: Fechas reactivas al idioma, calendario propio y botón de barra lateral a la derecha del logo (`2026-12-11`, David De Leon)
- **Fechas y números reactivos (`1A`).** `records.ts` delega `formatDateTime` y `formatSize` a `format.ts` usando `getLanguage()` en cada renderizado en lugar de congelar un `Intl.DateTimeFormat` al cargar el módulo. `useLoad` incluye el idioma activo en la clave de petición y usa la clave base como `family` por omisión para recargar datos traducidos del servidor sin desmontar la pantalla. `changeLogExportUrl` incluye `lang` y `tz`.
- **Calendario propio bilingüe (`1A`).** Se reemplaza `<input type="date">` en `ChangeLogScreen` por `DateField` (`date-picker.tsx`), con entrada `dd/mm/aaaa` en español y `mm/dd/aaaa` en inglés y calendario flotante traducido al idioma activo (inicio en lunes en `es` y domingo en `en`).
- **Posición del botón de barra lateral y variables CSS (`2.1-A`, `2.2-A`).** En `.app-header` el botón `<PanelLeft />` pasa inmediatamente después del logo y del rótulo de módulo (cuando existe), manteniendo la barra lateral y el cajón móvil abriendo desde la izquierda (`margin-left: auto` en `.account` para móvil y `margin-left: 0` en `.sidebar` en `< 768 px`). Se corrigen las variables CSS indefinidas en `styles.css` usando los tokens reales de `:root`.

### Decisión 14: La barra lateral va a la izquierda desde 768 px (`2026-12-26`, David De Leon)
- **Qué se vio.** Entre 768 y 820 px la barra abierta se ponía arriba del contenido y ocupaba casi media pantalla. Venía de antes de este change y ninguna spec lo cubría.
- **Decidido.** Desde 768 px la barra va a la izquierda, como en escritorio. A 768 px quedan unos 520 px para el contenido, y las tablas anchas se desplazan dentro de su tarjeta.
- **Descartado.** Usar el cajón hasta 820 px, que cambiaba el límite de 768 px de la decisión 8, y llevarlo al backlog.

### Decisión 15: Qué se hace con lo que encontraron las revisiones (`2026-12-26`, David De Leon)

Las revisiones de seguridad y de código (tarea 10.5) y la trazabilidad (10.2) dejaron un hallazgo alto, medios y bajos. El alto (cambiar de idioma borraba lo escrito en algunos formularios) se corrigió sin preguntar, porque impedía cerrar. Lo demás lo decidió David De Leon, con opciones a la vista:

1. **Los nueve medios se corrigen aquí.**
   - Los avisos ya mostrados pasan al idioma nuevo: la pantalla guarda qué decir, no la frase.
   - Ningún otro rol puede llamarse "Administrador" ni "Administrator".
   - Un rol del cliente que ya se llamaba como la traducción de uno de fábrica se puede seguir editando.
   - Al crear, cambiar, bloquear o desactivar una cuenta, sus roles vuelven en el idioma pedido.
   - El idioma lo manda la pestaña donde se eligió: ni otra pestaña ni un navegador sin almacenamiento mezclan idiomas.
   - El encabezado de la fecha del CSV dice la zona horaria, como el del libro de Excel.
   - El calendario no se sale por la derecha.
   - El calendario se usa completo con teclado y lector de pantalla.
   - En celular, un título largo sin espacios se parte en vez de ensanchar la pantalla.
2. **Los once bajos se corrigen aquí.**
   - El cajón retiene el teclado y el desplazamiento, se cierra con "atrás" del navegador y olvida la búsqueda al cerrarse.
   - Al elegir idioma en el menú de la cuenta, el cursor vuelve a su botón.
   - Una fecha que no existe, o fuera del rango, se queda a la vista con el motivo, y no filtra.
   - Los roles van en el orden alfabético del nombre que se muestra.
   - Qué roles de fábrica estaban renombrados se decide una sola vez, al agregar la columna: una corrección de la etiqueta en el paquete no los marca.
   - Cambiar solo mayúsculas y minúsculas de un nombre sí se guarda.
   - Cifras y mes llevan el formato del idioma ("10.000", "Diciembre de 2026").
   - Sin zona horaria válida, la exportación nombra la zona del servidor y no su diferencia de hoy.
   - `tz` solo acepta nombres de la lista IANA.
   - El registro del servidor nombra un rol por su nombre guardado y su identificador, no por la traducción.
   - El nombre de un rol no acepta caracteres invisibles.
   - Además, la columna con el nombre y los apellidos se titula "Nombre completo".
3. **Fórmulas en el CSV: se corrige aquí.** Un valor con `;`, tabulador o salto de línea seguido de `=`, `+`, `-` o `@` abre una celda nueva en una hoja que separa por punto y coma. Ese signo lleva ahora también un apóstrofo delante. **Descartado:** dejarlo para otro change.
4. **Textos fijos: regla de `oxlint`.** `react/jsx-no-literals`, ya instalada, revisa el texto entre etiquetas dentro de `pnpm lint`. Los atributos y los textos elegidos dentro de una expresión los sigue revisando `translations.test.tsx`, que ahora nombra la pantalla y el texto. **Descartado:** traer otro analizador de TypeScript como dependencia nueva.
5. **Siembra: la misma regla en ambos idiomas.** Al crear un rol o un valor de fábrica, su nombre se compara en los dos idiomas. El rol cuyo nombre ya está tomado llega con su paquete entre paréntesis; el valor no se crea, y el registro del servidor lo dice.
6. **Traducciones que no se pueden leer: no se carga ese paquete.** El servidor arranca, salta el paquete y nombra en el registro el archivo y el lugar del error. **Descartado:** cargarlo sin traducciones y detener el servidor.
7. **Bitácora: traducido si sigue intacto.** El nombre de un valor de fábrica que nadie renombró se lee en el idioma pedido; en cuanto se renombra, los cambios se cuentan con los nombres guardados. **Descartado:** mostrar siempre el nombre guardado.

Al escribir la prueba del escenario "Mensaje de rechazo en el idioma elegido" se vio que un guardado rechazado por falta de permiso decía "No se pudo guardar". La spec pide leer el motivo, así que ahora dice "Tu cuenta no tiene permiso para esto.", texto que ya existía.

### Decisión 16: Qué se hace con lo que encontró la segunda revisión (`2026-12-26`, David De Leon)

Con la decisión 15 ya construida, tres agentes distintos y sin contexto revisaron seguridad, código y trazabilidad: cero hallazgos críticos, cero altos, uno medio y trece bajos, dos de ellos señalados en ambas revisiones.

**Corregidos sin preguntar, porque incumplían lo ya decidido o la spec:**

- El registro del servidor nombra un rol de fábrica por su nombre guardado (15.2).
- `tz` rechaza los nombres de Windows (`UTC-11`) y los archivos `posix`, `right` y `posixrules` del sistema, que no son de la lista IANA (15.2).
- El calendario se mide contra lo que se ve, sin contar la barra de desplazamiento (15.1).
- Los roles de la sesión van en el orden del nombre que se muestra (15.2).

**Decididos por David De Leon, con opciones a la vista:**

1. **El medio y los dos bajos donde cambiar de idioma podía perder o pisar un dato: se corrigen aquí.**
   - Una respuesta que se cruzó con un guardado no se usa: se vuelve a pedir. Vale para toda la interfaz, en `useLoad`.
   - Una acción a medias se envía con la versión del registro que había al abrirla.
   - Lo marcado en una cuenta o en un rol se combina con lo que acaba de llegar: lo que la persona tocó se queda y lo demás sigue al servidor. Roles y cuentas siguen sin llevar versión: dos personas que guardan a la vez, sin cambiar de idioma, todavía pueden pisarse. Eso es de antes de este change.
2. **Los cinco bajos sueltos: se corrigen aquí.** Fecha que solo existe en el otro idioma; Limpiar con una fecha equivocada; recargar con el cajón abierto; nombre de fábrica al editar un valor de catálogo; espacios o comillas antes del signo de una fórmula en el CSV.
3. **Textos fijos: se escribe el límite.** La verificación no ve un texto guardado en una variable, una lista o una función y dibujado después. La spec lo dice y esos casos se buscan en la revisión de código. **Descartado:** hacer fallar todo literal con espacio o mayúscula inicial, por la lista de excepciones que habría que mantener.
4. **Paquete que no carga: se acepta.** Mientras un paquete está caído, el servidor no sabe cómo se llaman sus roles en el otro idioma y alguien podría crear uno con ese nombre; al volver el paquete habría dos iguales en ese idioma. Es muy raro y se arregla renombrando uno. **Descartado:** avisar en el registro al arrancar.

**Al comprobar estas correcciones**, los mismos revisores las dieron por cerradas y encontraron tres bajos que las dejaban incompletas. Se corrigieron sin preguntar, porque lo que debía pasar ya estaba decidido: una recarga y un guardado que llegan casi juntos ya no devuelven el dato anterior; `tz=localtime`, un archivo que traen algunos sistemas, se rechaza como los otros; y mientras una acción pide un dato, desactivar o reactivar un valor de catálogo espera como las demás acciones.

**Sin comprobar:** cómo abren el CSV Excel, LibreOffice o Google Sheets reales, y si alguna versión toma por fórmula los signos de ancho completo (`＝`), que no llevan apóstrofo.

## Open Questions

Ninguna.
