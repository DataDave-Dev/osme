## Context

Motivo y alcance: ver `proposal.md`. Alcance de la fase: `documents/fases/fase-00-base-ti-interno/diseno.md`, sección 2.1. Lo que este change hereda: `documents/decisiones/0039-edicion-bitacora-y-estados.md` y el `design.md` del change `0-3-1`, ya archivado.

**Verificado leyendo el código el 2026-12-01 (no ejecutándolo):**

- El motor no tiene comentarios, adjuntos, documento hijo ni campo de referencia a otro documento. `DocumentAttribute` declara etiqueta, plural, línea e icono; `FieldAttribute`, texto, opciones, obligatorio por estado y cuenta.
- Los permisos por documento son cuatro: ver (con alcance todos o propios), dar de alta, modificar y ver historial (`PermissionCatalog`). `FactoryRoleAttribute` los concede con `ReadAll`, `ReadOwn`, `Create`, `Update` y `History`.
- La bitácora es `core.change_log`, escrita a mano en `CoreSchema`, con la restricción `ck_change_log__action CHECK (action IN ('create', 'update'))` y dos disparadores que impiden `UPDATE`, `DELETE` y `TRUNCATE`.
- Toda ruta de `/api` pasa por `RequestBodies`: rechaza un cuerpo de más de 1 MB (`MaxBytes`) y lo lee entero a memoria antes de que la ruta lo vea.
- La carpeta de datos de la instalación es `Osme:DataPath` (de fábrica `data`, junto al servidor). Hoy solo guarda el certificado. No está bajo `wwwroot`, que es lo único que el servidor sirve como archivos.
- Un registro en estado final rechaza toda modificación con 409 y el código `final` (`DocumentsApi`).
- Guardar un alta lleva a la lista (`screens.tsx`, `window.location.assign(listPath(...))`).
- El detalle de un registro muestra el historial con `Activity` (`activity.tsx`), solo a quien tiene el permiso de verlo.
- El ticket declara cuatro estados, con `closed` como final, y dos roles de fábrica (`Ticket.cs`).

**Supuesto, sin verificar:**

- Que el lector de formularios de ASP.NET Core permite cortar una subida al pasar el tope sin haber leído el resto del cuerpo. Se verifica en la tarea 4.2, con una prueba que manda más de lo permitido.
- Que la restricción `ck_change_log__action` se puede reemplazar en una base que ya la tiene sin tocar los disparadores de solo inserción (es DDL, no `UPDATE`). Se verifica contra Postgres real en la tarea 5.1.
- Que borrar el archivo del disco después de confirmar la transacción no deja renglones apuntando a archivos inexistentes más que en una caída del servidor entre los dos pasos. Se revisa en la tarea 4.6.

## Goals / Non-Goals

**Goals:**

- Que cualquier documento declarado pueda llevar conversación y archivos sin que su módulo escriba tablas, rutas ni pantallas.
- Que una nota interna no exista para quien no debe verla: ni en pantalla, ni en la API, ni en el historial, ni por la dirección de su adjunto.
- Que un archivo subido por un usuario no pueda ejecutarse, abrirse dentro del sistema ni escribirse fuera de su carpeta.
- Que el ticket se converse de punta a punta: comentar, nota interna, adjuntar, descargar y quitar.

**Non-Goals:**

- Avisos al comentar y tickets por correo (entrega 0.3).
- Respaldo de la carpeta de adjuntos (entrega 0.7).
- Vista previa, formato en el texto, menciones y paginación de la conversación.
- Documento hijo y campo de referencia en el motor (el segundo llega en el `0-3-2`).
- Antivirus o inspección del contenido más allá de la firma del formato.

## Decisions

Todas las tomó David De Leon (DataDave-Dev) el 2026-12-01, respondiendo preguntas con opciones, antes de escribir este documento. Eligió lo recomendado en todas. Las seis primeras vienen de la propuesta, decididas al detallar el `0-3-1`.

### 1. Un comentario publicado no se edita ni se borra

Para corregir se escribe otro. **Descartado:** que el autor lo edite con rastro en la bitácora (pide guardar versiones del texto); que además lo borre (la conversación dejaría de ser el registro).

### 2. Notas internas: las ve y las escribe quien ve todos los registros del documento

Con alcance a los propios no existen, ni en pantalla ni en la API ni en el historial. Sin permiso nuevo para ellas. **Descartado:** atarlas al permiso "modificar" (un rol que ve todo sin modificar no podría leerlas); adelantar el permiso por acción de negocio de la [decisión 0034](../../../documents/decisiones/0034-alcance-de-ti-interno-tras-el-catalogo.md), punto 5, que llega en la entrega 0.5.

### 3. Los adjuntos se guardan en disco, con tope de 10 MB y una lista corta de tipos

En la carpeta de datos de la instalación, con nombre generado por el servidor; la base guarda nombre original, tipo, tamaño y huella. Tipos: imágenes (jpg, png, gif, webp), pdf, txt, csv, log, docx, xlsx y zip. Se valida extensión y contenido; todo se descarga, nada se abre dentro del sistema. **Descartado:** guardar en la base de datos (la infla y encarece su respaldo); 5 MB (corto para una captura de pantalla grande o un registro) y 25 MB; solo imágenes y PDF; cualquier tipo salvo ejecutables (una lista de prohibidos siempre se queda corta).

### 4. Conversación e historial van en una sola línea de tiempo

Quien no puede ver el historial ve solo los comentarios. **Descartado:** dos secciones; dos pestañas (parte en dos lo que pasó en el ticket).

### 5. Los comentarios son una pieza del núcleo

El documento declara que admite comentarios y el núcleo los guarda en una tabla suya, como hace con la bitácora, resolviendo notas internas y permisos para todos los módulos. **Límite aceptado:** un módulo no puede agregar campos propios a un comentario. **Descartado:** que el motor gane el documento hijo y TI interno declare `ticket_comment` (mucho más motor para este change, y la regla de notas internas habría que generalizarla a un hijo cualquiera); que el comentario sea un documento con campo de referencia (obliga a adelantar el `0-3-2`).

La tabla hija `itdesk.ticket_comment` que `documents/arquitectura/base-de-datos.md` pone de ejemplo de nombre deja de ser el destino de los comentarios; el ejemplo se corrige en la tarea 8.2.

### 6. Permiso propio "Comentar" por documento

El motor lo genera como "modificar" y "ver historial". Vale sobre los registros que la cuenta puede ver y cubre comentar, adjuntar y quitar lo propio. De fábrica lo traen Técnico de sistemas y Solicitante. **Descartado:** que comente todo el que ve el registro (no se podría tener un rol que solo lea); que comente quien modifica más el autor del registro (mete en el motor una regla de "autor" que nada más usa).

### 7. No se adjunta en el formulario de alta: guardar abre el detalle

Al guardar un alta se abre el registro recién creado, y ahí se comenta o se adjunta. Vale para todo documento, admita o no comentarios. Cambia el requisito vigente de `pantallas-genericas`, que llevaba a la lista. **Descartado:** un control de archivos en el formulario genérico (hay que decidir qué pasa si el registro se guarda y un archivo falla); dejar el alta como está y que cada quien abra su ticket desde la lista; abrir el detalle solo en los documentos que admiten comentarios o adjuntos (dos comportamientos según lo que declare el documento).

### 8. En un registro en estado final no se comenta, no se adjunta y no se quita nada

Un ticket cerrado es un registro que ya no cambia; quien tenga algo más levanta otro. Coherente con la decisión 15.15 del `0-3-1`. **Descartado:** comentar sí y adjuntar no; permitir las dos cosas.

### 9. La bitácora guarda el hecho, sin el texto

Un renglón por comentario, por adjunto y por adjunto quitado, con acción propia: quién, cuándo, si fue nota interna y, del adjunto, nombre y tamaño. El texto vive solo en el comentario. En el historial de un registro, lo de una nota interna no se entrega a quien no ve notas internas. La vista Bitácora sigue mostrando todo a quien la tiene (decisión 8 del `0-3-1`): ahí se ve que hubo una nota interna y el nombre de sus archivos, nunca su texto. **Descartado:** guardar también el texto (queda duplicado y el de las notas internas saldría en la vista y en su Excel y CSV); no guardar nada (la Bitácora no sabría que hubo conversación).

### 10. Longitudes y topes

- Un comentario admite hasta **10 000 caracteres**, como la descripción y la solución. **Descartado:** 5 000 y 2 000.
- Puede ir **sin texto si lleva al menos un adjunto**; vacío del todo se rechaza. **Descartado:** que siempre lleve texto.
- Caben **5 adjuntos por comentario y 20 por registro**, contando los del registro y los de sus comentarios. **Descartado:** 10 y 50; 5 por comentario sin tope por registro.
- El tope **cuenta también los adjuntos de notas internas y los que están en espera**. **Límite conocido:** un solicitante podría llegar al tope antes de ver 20 y deducir que hay archivos que no ve.
- **Un adjunto quitado libera su lugar.**
- El texto es **plano**: se guarda como se escribió y se muestra respetando los saltos de línea, sin Markdown, HTML ni enlaces automáticos.

### 11. Un adjunto se puede quitar

Lo quita quien lo subió, mientras conserve el permiso de comentar y pueda ver el registro, o quien puede modificar el registro, que quita cualquiera que pueda ver. No en estado final. El archivo se borra del disco; en la bitácora queda quién lo quitó, cuándo y su nombre, y en su lugar se lee "Adjunto quitado". **Descartado:** que solo lo quite quien modifica (el solicitante que subió por error una foto con datos tendría que pedirlo); que no se quite (solo se podría borrar a mano en el servidor).

### 12. El adjunto de una nota interna sigue a su nota

Solo lo descarga quien ve notas internas. Para los demás no existe, tampoco por su dirección directa. **Descartado:** que las notas internas no lleven adjuntos (los técnicos no podrían pasarse una captura en privado).

### 13. La subida va por una ruta propia, un archivo por petición

Solo esa ruta acepta más de 1 MB: 10 MB del archivo más 1 MB de margen para el formulario que lo envuelve (`multipart/form-data`), y se corta al pasar el tope sin leer el resto. Las demás rutas siguen en 1 MB. **Descartado:** el archivo como cuerpo crudo con el nombre aparte (menos habitual para quien use la API pública); subir a 10 MB el tope de toda la API (abre rutas que solo esperan JSON pequeño).

**Consecuencia:** los adjuntos de un comentario se suben antes de publicarlo y quedan **en espera**: solo los ve y los usa quien los subió. Un archivo en espera que no se publica en **24 horas** se borra. **Descartado:** 1 hora (quien tarda vuelve a subir) y 7 días (los huérfanos ocupan disco una semana).

### 14. Comentar o adjuntar no cuenta como edición del registro

No tocan la versión ni la fecha de modificación: nadie pierde lo que estaba editando porque otro comentó. **Descartado:** mover la fecha sin la versión ("modificado" pasaría a significar "comentado"); que cuente como edición completa (provoca avisos de edición simultánea por un comentario).

### 15. En una instalación existente no se hace nada con los roles de fábrica

Técnico y Solicitante ya creados no reciben "Comentar": el administrador los edita, y se dice en las notas del release 0.1. Igual que la decisión 15.12 del `0-3-1`. **Descartado:** que el arranque lo agregue a los roles de fábrica intactos (pide registrar si un rol fue tocado y precisar la [decisión 0020](../../../documents/decisiones/0020-roles-editables.md)).

### 16. El detalle entrega los 200 comentarios más recientes

Mismo tope que el historial; la pantalla dice cuando hay más. Ver los anteriores queda sin resolver hasta que haya paginación. **Descartado:** todos (un registro con miles pesa lo que pese); 100.

### 17. Qué se exige de un archivo

- **Contenido:** jpg, png, gif, webp, pdf y zip, los primeros bytes de su formato; docx y xlsx, un zip que trae su parte principal; txt, csv y log, ningún byte nulo, en cualquier codificación. **Descartado:** exigir UTF-8 válido al texto (rechaza registros en la codificación antigua de Windows); no mirar el contenido del texto (un binario renombrado a `.txt` entraría).
- **Nombre:** hasta 255 caracteres, sin ruta ni caracteres de control; se rechaza si los trae. Dos archivos pueden llamarse igual. **Descartado:** 100 caracteres.
- **Vacíos:** un archivo de 0 bytes se rechaza. **Descartado:** aceptarlo.

### 18. Una descarga es siempre un archivo genérico para guardar

Responde como binario, con su nombre original y la orden de no adivinar el tipo: el navegador nunca muestra una imagen ni un PDF en una pestaña con la sesión de OSME. **Descartado:** responder con el tipo real y pedir que se guarde (algunos navegadores y lectores lo abrirían).

### 19. Construcción del servidor, autorizada

- **Dos banderas independientes** en la declaración: admite comentarios y admite adjuntos. Adjuntar en un comentario pide las dos. El ticket declara las dos.
- **Dos tablas del núcleo escritas a mano**, `core.comment` y `core.attachment`, ligadas al registro por documento e identificador, sin llave foránea, como la bitácora. `core.comment` solo admite inserciones, con disparadores como los de la bitácora.
- **Tres acciones nuevas en la bitácora:** `comment`, `attach` y `detach`. La restricción de la tabla se amplía al arrancar, también en una instalación que ya existe.
- **Margen de 1 MB** para el formulario que envuelve el archivo.

### 20. Pantalla, autorizada

- **La caja de comentar va arriba de la línea de tiempo**, porque lo más reciente va arriba: área de texto, "Adjuntar", la casilla "Nota interna" (solo para quien ve todos los registros) y el botón "Comentar". No aparece en un registro en estado final ni sin el permiso.
- **Los adjuntos del registro van en su sección**, "Adjuntos", bajo los datos: nombre, tamaño, quién, cuándo, "Adjuntar" y "Quitar". Los de un comentario se ven dentro de su recuadro.
- **Sin permiso de historial, solo comentarios:** quien no puede ver el historial ve en la línea de tiempo únicamente los comentarios que le tocan; no ve altas, cambios ni los movimientos de adjuntar y quitar.
- **Una nota interna** lleva la etiqueta de atención (ámbar) con candado y las palabras "Nota interna", y un fondo ámbar tenue. **Descartado:** etiqueta neutra con candado (se distingue menos al recorrer la conversación).
- **Textos:** permiso "Comentar"; acciones "Comentar", "Adjuntar" y "Quitar"; secciones "Conversación" y "Adjuntos"; "Nota interna"; "Adjunto quitado". Los de la interfaz van en `messages.ts`; el nombre del permiso, en el servidor, como deuda hacia el `0-4-1` (igual que la decisión 16.9 del `0-3-1`).

### 21. Las dieciséis propuestas de construcción del agente, autorizadas

Las autorizó David De Leon (DataDave-Dev) el 2026-12-01, todas como se propusieron, en una ronda de preguntas, después de escribir este documento y antes de escribir código.

1. **Nombres en la declaración.** `Comments` y `Attachments` en `[Document]`; `Comment` en `[FactoryRole]`, junto a `Update` y `History`.
2. **Clave del permiso.** `<documento>.comment`, sin alcance a los propios, y **solo se ofrece en los documentos que admiten comentarios o adjuntos**. **Descartado:** ofrecerlo en todo documento, aunque no sirva de nada.
3. **Rutas de la API.**
   - `GET /api/docs/{key}/{id}/comments`
   - `POST /api/docs/{key}/{id}/comments`
   - `GET /api/docs/{key}/{id}/attachments`
   - `POST /api/docs/{key}/{id}/attachments` (la subida; con un parámetro que dice si queda en el registro o en espera para un comentario)
   - `GET /api/docs/{key}/{id}/attachments/{attachment}` (la descarga)
   - `DELETE /api/docs/{key}/{id}/attachments/{attachment}`
4. **Columnas de `core.comment`:** `id`, `document_key`, `record_id`, `company_id`, `body`, `is_internal`, `created_at`, `created_by`.
5. **Columnas de `core.attachment`:** `id`, `document_key`, `record_id`, `comment_id`, `company_id`, `original_name`, `content_type`, `size_bytes`, `sha256`, `is_pending`, `created_at`, `created_by`, `removed_at`, `removed_by`. El renglón de un adjunto quitado se conserva; su archivo no.
6. **Huella:** SHA-256 del contenido, calculada mientras se recibe.
7. **Dónde queda el archivo:** `<carpeta de datos>/attachments/<identificador del adjunto>`, sin extensión y sin nada del nombre original.
8. **Tipo guardado:** el que corresponde a la extensión, no el que dice el navegador.
9. **Códigos de rechazo nuevos:** `file_too_large`, `file_type_not_allowed`, `file_content_mismatch`, `file_empty`, `file_name_invalid`, `too_many_attachments` y `empty_comment`. Para el estado final se reutiliza `final`.
10. **Forma del renglón de bitácora.** `changes` con un solo elemento: para `comment`, el campo `comment` y como valor nuevo `internal` o `public`; para `attach` y `detach`, el campo `attachment` y el nombre y el tamaño del archivo.
11. **Cuándo se limpian los archivos en espera:** al arrancar el servidor y después cada hora.
12. **La subida se escribe por partes a un archivo temporal** dentro de la carpeta de adjuntos y se mueve a su nombre final cuando pasa todas las comprobaciones; nunca está entera en memoria.
13. **Subidas simultáneas y espacio total:** sin tope por cuenta ni por instalación en este change; el riesgo de llenar el disco queda anotado abajo y va al backlog 0.1. **Descartado:** fijar un tope ahora, que pide un valor.
14. **Decisión de proyecto:** escribir la `0041` con lo que vale para todos los módulos (comentarios y adjuntos como piezas del núcleo, el permiso "Comentar", las reglas de archivos), al cerrar el change.
15. **La extensión `jpeg` también se acepta.** Es el mismo formato que jpg y muchas cámaras y teléfonos guardan así. Precisa la lista de la decisión 3. **Descartado:** solo `jpg`.
16. **Quien subió un archivo en espera puede descartarlo** antes de publicar; se borra sin dejar rastro en la bitácora. **Descartado:** que solo desaparezca al caducar.

## Risks / Trade-offs

- [Archivos subidos por cualquiera con sesión y permiso] → lista corta de tipos, firma del contenido, nombre generado en disco, descarga siempre como archivo genérico, nada se sirve desde `wwwroot`. Pide revisión de seguridad independiente antes de archivar.
- [Un zip, un docx o un PDF pueden traer contenido dañino para quien los abra en su equipo] → el sistema no los abre ni los descomprime; no hay antivirus. Límite conocido.
- [El disco se llena] → 20 archivos de 10 MB por registro, pero sin tope por instalación ni por cuenta; quien puede levantar tickets puede ocupar 200 MB por cada uno. Decidido dejarlo sin tope en este change (decisión 21, punto 13); va al backlog 0.1.
- [Una ruta que acepta 11 MB sin sesión válida] → el tope y la sesión se comprueban antes de leer el cuerpo; se prueba en la tarea 4.2.
- [La carpeta de adjuntos no entra en ningún respaldo] → hasta la entrega 0.7; va en las notas del release 0.1.
- [El archivo y su renglón no se guardan en una sola transacción] → primero el archivo, luego el renglón; si el renglón falla se borra el archivo. Una caída entre los dos pasos deja un archivo sin renglón, que la limpieza de la decisión 21, punto 11, no ve. Se revisa en la tarea 4.6.
- [El tope de 20 delata que hay adjuntos que el solicitante no ve] → aceptado (decisión 10).
- [La vista Bitácora muestra que hubo notas internas y el nombre de sus archivos] → decidido así (decisión 9); de fábrica solo la tiene el administrador.
- [Una instalación existente no recibe "Comentar" en sus roles] → hasta que un administrador edite los roles, solo el administrador comenta (decisión 15).
- [Guardar un alta ya no vuelve a la lista] → cambia para todo documento y rompe las pruebas de navegador que lo daban por hecho; se actualizan en la tarea 7.6.
- [La conversación se corta a 200 comentarios] → sin paginación (decisión 16).

## Migration Plan

- `core.comment`, `core.attachment` y sus disparadores se crean al arrancar, como el resto del esquema `core`.
- La restricción de acciones de `core.change_log` se reemplaza al arrancar por la que admite las tres acciones nuevas.
- La carpeta de adjuntos se crea al arrancar, dentro de la carpeta de datos.
- Los tickets ya guardados quedan sin comentarios ni adjuntos; no se migra nada.
- Los roles de fábrica ya creados no cambian (decisión 15).
- Regreso: una versión anterior del servidor ignora las tablas y la carpeta nuevas, pero su restricción de acciones ya no coincide con lo guardado; volver atrás no borra nada.

## Open Questions

Ninguna. Las dieciséis propuestas de construcción quedaron autorizadas el 2026-12-01 (decisión 21).
