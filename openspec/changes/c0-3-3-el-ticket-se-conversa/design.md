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

### 22. Lo que salió al construir, decidido

Lo decidió David De Leon (DataDave-Dev) el 2026-12-02, en dos rondas de preguntas con opciones; eligió lo recomendado en todas. Los cuatro primeros puntos ya estaban construidos y esperaban autorización; los cuatro últimos se preguntaron antes de construir la bitácora.

1. **Nombres de las respuestas de comentarios y adjuntos**, como están: `items` y `hasMore`; de cada comentario `id`, `createdAt`, `by`, `body`, `isInternal` y `attachments`; de cada adjunto `id`, `name`, `size`, `createdAt`, `by`, `isRemoved`, `removedAt` y `removedBy`. **Descartado:** cambiarlos.
2. **Código de rechazo `invalid_attachment`**, en el campo `attachments`, cuando un comentario nombra un adjunto que no está en espera, es de otra cuenta, es de otro registro o no existe; no distingue entre los cuatro casos. Es el octavo código del change (precisa el punto 9 de la decisión 21). **Descartado:** responder 404 `not_found` (se confunde con que el registro no existe).
3. **La subida queda en espera con `?pending=true` en la dirección** (precisa el punto 3 de la decisión 21); sin él, el archivo queda en el registro. Se conoce antes de leer el cuerpo. **Descartado:** un campo `pending` del formulario (obliga a leer parte del cuerpo antes de saber qué se pide); una ruta aparte (otra ruta que exceptuar del tope de 1 MB).
4. **Limpieza al arrancar:** el servidor borra de la carpeta de adjuntos todo archivo que ningún adjunto vigente nombra, y lo anota en su registro. Resuelve el riesgo del archivo sin renglón. **Límite aceptado:** un archivo copiado a mano en esa carpeta se borra en el siguiente arranque. **Descartado:** borrar solo los temporales (lo que deja una caída ocuparía disco para siempre); no borrar y solo avisar.
5. **Forma del renglón de `attach` y `detach`** (precisa el punto 10 de la decisión 21): el elemento lleva el campo `attachment`, el nombre del archivo en `new` al adjuntar y en `old` al quitar, y el tamaño en bytes en una propiedad nueva, `size`. **Descartado:** nombre y tamaño juntos como texto en `old` o `new` (el tamaño deja de ser un número).
6. **El renglón de un archivo de una nota interna lo dice él mismo:** el elemento de `attach` y `detach` lleva `internal` en verdadero. El historial filtra por esa marca, sin consultar otras tablas. **Descartado:** guardar el identificador del adjunto y cruzar con `core.attachment` y `core.comment` en cada consulta.
7. **Textos de las tres acciones** en la vista Bitácora, el CSV, el Excel y la línea de tiempo: "Comentario", "Adjunto" y "Adjunto quitado"; en la columna Campo, "Comentario" o "Adjunto"; como valor del comentario, "Público" o "Nota interna". Los del servidor quedan como deuda hacia el `0-4-1`, igual que los demás de la Bitácora. **Descartado:** en verbo ("Comentó", "Adjuntó", "Quitó adjunto"), que rompe el estilo de "Alta" y "Edición".
8. **El nombre de un archivo se guarda como llega.** Un navegador manda las comillas de un nombre como `%22`, y no se distingue de un nombre que de verdad lo trae: el archivo queda con `%22` en su nombre. **Límite conocido.** **Descartado:** convertir `%22` a comillas (cambia el nombre de un archivo que se llame así); que la interfaz mande el nombre en la forma extendida (deja dos comportamientos según el cliente).

### 23. Textos de la interfaz que la decisión 20 no nombraba, y dos detalles de la bitácora

Lo autorizó David De Leon (DataDave-Dev) el 2026-12-02, en una ronda de preguntas con las propuestas a la vista, antes de escribir la interfaz; autorizó todo como se propuso. Los textos van en `messages.ts`.

1. **La sección de la línea de tiempo** se titula "Conversación" en un documento que admite comentarios e "Historial", como hasta ahora, en uno que no.
2. **Caja de comentar:** el área de texto se llama "Comentario"; el botón dice "Comentando…" mientras envía; sin texto y sin adjuntos, "Escribe un comentario o adjunta un archivo."; al publicar se anuncia "Comentario publicado."; si no se pudo, "No se pudo publicar. Inténtalo de nuevo."; en el tope, "Se muestran los 200 comentarios más recientes."
3. **Movimientos en la línea de tiempo:** "Comentario", "Adjunto" y "Adjunto quitado" (los de la decisión 22, punto 7).
4. **Adjuntos:** sin ninguno, "Todavía no hay adjuntos."; mientras sube, "Subiendo {nombre}…"; se anuncia "Archivo adjuntado: {nombre}." y "Adjunto quitado."; los nombres accesibles son "Descargar {nombre}" y "Quitar {nombre}"; descartar un archivo antes de publicar usa la misma palabra, "Quitar"; si no se pudo, "No se pudo subir. Inténtalo de nuevo." y "No se pudo quitar. Inténtalo de nuevo.". El renglón de un adjunto dice nombre, tamaño, quién y cuándo; el de uno quitado, "Adjunto quitado", quién lo quitó y cuándo.
5. **Motivos de rechazo:**
   - `file_too_large` y `body_too_large`: "El archivo pasa de 10 MB."
   - `file_type_not_allowed`: "Ese tipo de archivo no se permite. Se aceptan: jpg, jpeg, png, gif, webp, pdf, txt, csv, log, docx, xlsx y zip."
   - `file_content_mismatch`: "El contenido no corresponde al tipo del archivo."
   - `file_empty`: "El archivo está vacío."
   - `file_name_invalid`: "El nombre del archivo no es válido: hasta 255 caracteres y sin carpetas."
   - `too_many_attachments`: al subir, "Este registro ya tiene todos los adjuntos que admite."; al comentar, "Un comentario admite hasta 5 adjuntos."
   - `invalid_attachment`: "Uno de los archivos ya no está disponible. Quítalo y vuelve a adjuntarlo."
   - `empty_comment`: "Escribe un comentario o adjunta un archivo."
   - El estado final y la falta de permiso usan las frases que ya existen.
6. **Edición de roles**, bajo la casilla "Comentar": "Comentar exige poder ver, al menos los propios."
7. **El historial de un registro entrega `isInternal`** en cada movimiento, el mismo nombre que lleva un comentario.
8. **El tamaño de un archivo se escribe** "64 B", "47 KB" o "1.5 MB": un decimal a lo más y punto decimal, igual en la Bitácora, sus exportaciones y la pantalla, hasta que el `0-4-1` traiga formatos por idioma. **Descartado:** coma decimal.

### 24. Cada adjunto dice si quien pregunta puede quitarlo

Lo autorizó David De Leon (DataDave-Dev) el 2026-12-02, al llegar a la interfaz: la API entregaba de cada adjunto el nombre de quien lo subió, no su cuenta, y la pantalla no podía saber a quién ofrecerle "Quitar".

Cada adjunto, en la lista del registro, dentro de un comentario y en la respuesta de subirlo, lleva `canRemove`: el servidor aplica ahí la misma regla que al quitar (decisión 11: el propio para quien comenta, cualquiera para quien modifica, ninguno en estado final ni ya quitado; el que está en espera, solo quien lo dejó). La pantalla obedece ese dato y no repite la regla. **Descartado:** entregar `byId` con la cuenta de quien lo subió (repite la regla en la pantalla y expone el identificador de cuenta a todo el que ve el registro); ofrecer "Quitar" a todo el que comenta y dejar que el servidor rechace (la spec pide no ofrecerlo a quien no puede).

### 25. En la línea de tiempo del registro, el recuadro del comentario hace de movimiento

Lo autorizó David De Leon (DataDave-Dev) el 2026-12-02. Quien ve el historial recibe por cada comentario un movimiento "Comentario" de la bitácora además del comentario mismo: la línea de tiempo del detalle no dibuja ese movimiento, porque el recuadro ya lo dice. "Adjunto" y "Adjunto quitado" se dibujan siempre, con nombre y tamaño; los archivos de un comentario salen en su recuadro y además como renglón "Adjunto". La vista Bitácora no cambia. **Descartado:** ocultar también "Adjunto" (subir un archivo a la sección no dejaría renglón); dibujar todo (cada comentario saldría dos veces).

### 26. Dónde van las notas del release y el ejemplo de tabla hija, y quién corre las comprobaciones a la vista

Lo decidió David De Leon (DataDave-Dev) el 2026-12-02, respondiendo preguntas con opciones, al escribir los documentos (tareas 8) y antes de las comprobaciones a la vista (tareas 9).

1. **Las notas del release 0.1 se juntan en una sección del backlog de la entrega**, "Para las notas del release 0.1", que recoge también lo que la decisión 0039 mandó a esas notas. **Descartado:** un archivo propio de notas.
2. **El ejemplo de tabla hija de `base-de-datos.md` queda solo en `sales_order_line`**, y en su cuadro `sales.sales_order_line` en lugar de `itdesk.ticket_comment`: los comentarios son del núcleo. **Descartado:** otro ejemplo de TI interno.
3. **Las comprobaciones a la vista las corre el agente**, sobre la base local vaciada y el servidor real, y anota lo que vio y lo que no; un desarrollador acepta o repite el recorrido. **Descartado:** que las haga solo el desarrollador; recorrer sin vaciar la base.

### 27. Lo que señalaron las revisiones independientes, decidido

Lo decidió David De Leon (DataDave-Dev) el 2026-12-02, hallazgo por hallazgo, en tres rondas de preguntas con opciones. La revisión de seguridad dejó dos medios y seis bajos; la de código, cuatro medios y ocho bajos; ninguna, críticos ni altos. Eligió corregir todos en este change: ninguno fue al backlog ni se aceptó como riesgo.

De la revisión de seguridad:

1. **Ningún fallo deja un temporal.** La recepción de una subida borra lo recibido ante cualquier fallo, también cuando el archivo ya había llegado entero y lo que se rompe viene después; un formulario que no termina donde dice se rechaza como cuerpo inválido. La empresa de quien sube se averigua antes de recibir.
2. **Al arrancar no se borra nada si la base no conoce ningún adjunto** y la carpeta tiene archivos: se avisa en el registro del servidor. Precisa el punto 4 de la decisión 22. Cubre una base vacía o equivocada; **no cubre un respaldo anterior**, que sigue borrando lo subido después de él. **Descartado:** solo reescribir el riesgo; barrer solo temporales y quitados; cuarentena.
3. **`pending` solo vale `true` o `false`.** Cualquier otro valor se rechaza señalando `pending` con `invalid_type`, al subir y al listar; nunca se toma por "no". Precisa el punto 3 de la decisión 22.
4. **El estado final se responde antes de leer el archivo.** La comprobación dentro de la transacción se queda.
5. **Un registro con 100 adjuntos quitados no admite más archivos**, tampoco en espera: se rechaza con `too_many_attachments`. **Descartado:** 50; entregar solo las 20 marcas más recientes; las dos cosas.
6. **El índice de un docx o xlsx se recorre sin reservar memoria por entrada, hasta 2 000 entradas.** Con más, con el índice fuera de lugar o en la forma extendida (zip64), no es un documento de oficina: `file_content_mismatch`. Deja de usarse el lector de zip de .NET para esto. **Descartado:** 1 000; 10 000.
7. **El nombre de un archivo tampoco lleva caracteres Unicode de formato** (los que lo dibujan al revés o no se ven): `file_name_invalid`.
8. **La descarga lleva además `Content-Security-Policy: sandbox`.**

De la revisión de código:

9. **Un comentario no se publica mientras uno de sus archivos sigue subiendo.** Junto a la caja se lee "Espera a que terminen de subir los archivos." y lo escrito se conserva. **Descartado:** "Todavía se están subiendo archivos."; "Hay archivos subiendo. Espera a que terminen.". Corrige lo que la tarea 7.6 anotaba como puesto por el agente (que la caja no frenaba).
10. **Al publicar salen de la caja solo los archivos que viajaron con el comentario**; uno que llegó mientras tanto se queda para el siguiente.
11. **Descartar un archivo en espera que ya no existe lo saca de la caja** igual que si se hubiera quitado.
12. **El aviso que se anuncia es uno nuevo en cada cambio**, para que el mismo texto dos veces seguidas se diga dos veces.
13. **Un solo reloj ordenado.** `Comments`, `Attachments` y `DocumentStore` dejan de repetir la lógica de `OrderedClock`: usan el que reciben, o uno propio alrededor del reloj que se les dé.
14. **Entre dos instantes del reloj ordenado hay al menos un microsegundo**, que es lo que PostgreSQL distingue.
15. **Al quitar un adjunto, si es de una nota interna se pregunta con el renglón ya tomado**, para que publicar la nota y descartar su archivo a la vez no deje el movimiento sin la marca de interno.
16. **Si la conexión se corta al confirmar un adjunto, su archivo se queda en disco**: el renglón puede existir y nunca nombra un archivo que no está. Si el renglón no quedó, el siguiente arranque borra el archivo. Cuando es la base la que rechaza, el archivo se borra como antes.
17. **Los papeles `alert` y `status` de la lista de subidas van en un elemento interior**, no en el elemento de la lista.
18. **La lista de adjuntos y la conversación conservan lo que muestran mientras llega la recarga**, sin "Cargando…" ni salto; solo esas dos secciones. Tras "Quitar", el cursor queda en el renglón "Adjunto quitado" que toma su lugar; al descartar un archivo en espera, en "Adjuntar" de la caja. **Descartado:** siempre a "Adjuntar" de la sección; al título de la sección.
19. **Un archivo de más de 10 MB no se envía:** se nombra con "El archivo pasa de 10 MB." sin salir del navegador. El servidor lo sigue rechazando.
20. **La caja recupera los archivos que la cuenta dejó en espera.** `GET …/attachments?pending=true` entrega solo los de quien pregunta, en ese registro, con la forma de todo adjunto; la caja los pide al abrirse. **Descartado:** un campo `pending` en la respuesta de comentarios; llevarlo al backlog.

Sin prueba propia, porque no hay forma razonable de provocarlos: el corte de conexión del punto 16 y la carrera del punto 15. Los demás tienen la suya.

### 28. Lo que señaló la segunda revisión independiente, y lo que seguía sin autorizar

Lo decidió David De Leon (DataDave-Dev) el 2026-12-02, en dos rondas de preguntas con opciones. Un agente distinto, sin el contexto de quien construyó, revisó las correcciones de la decisión 27: dos hallazgos medios y diez bajos; ninguno crítico ni alto. Eligió corregir todos en este change.

1. **Un fallo del disco al recibir un archivo es un error del servidor, no un cuerpo inválido.** Lo que falla al crear, escribir o releer el temporal llega como error interno (500) y queda en el registro del servidor. Solo lo que viene mal del cuerpo se responde como cuerpo inválido. Precisa el punto 1 de la decisión 27.
2. **La región que anuncia es siempre la misma; lo nuevo en cada cambio es su contenido.** Reemplaza la forma del punto 12 de la decisión 27, que volvía a montar la región entera. Razonado por el revisor; no se oyó con un lector de pantalla.
3. **"Quitar" sobre un adjunto que el servidor ya no tiene lo deja como quitado**, sin decir que falló (segundo clic mientras llega la recarga).
4. **La caja no repone un archivo que ya viajó con un comentario**, aunque la lista de los que esperan llegue tarde y todavía lo traiga.
5. **Qué caracteres hacen inválido un nombre. Reemplaza el punto 7 de la decisión 27.** Se rechazan solo los que engañan: los controles de dirección (U+202A a U+202E, U+2066 a U+2069), los invisibles sin uso ortográfico (U+200B, U+2060, U+FEFF), los caracteres "tag" (U+E0001 a U+E007F) y la mitad suelta de un par. Se aceptan U+200C y U+200D (persa, escrituras índicas, emoji compuestos), U+00AD y las marcas U+200E y U+200F. **Descartado:** toda la categoría de formato, revisada por carácter completo; dejarlo como estaba.
6. **Al arrancar, lo que estaba llegando (`incoming-*`) se borra siempre**, también con la base sin ningún adjunto: nunca es el archivo de un adjunto. Lo demás sigue sin tocarse con la tabla vacía. Precisa el punto 2 de la decisión 27.
7. **El fin del índice de un docx o xlsx es el que cuadra con el final del archivo**: la marca seguida de un comentario que llega justo hasta el último byte. Una marca igual dentro del comentario no se toma.
8. **Un registro admite 100 archivos en toda su vida, contando los quitados. Reemplaza el punto 5 de la decisión 27.** Se rechaza la subida cuando vigentes, en espera y quitados suman 100; los descartados antes de publicarse y los caducados no cuentan, porque no dejan renglón. Así nunca hay más de 100 quitados y quitar nunca se impide. **Descartado:** impedir quitar al llegar a 100; dejarlo en "hasta 119".
9. **El 409 por estado final, respondido sin leer el archivo, se comprobó en un navegador y no cambia.** El 2026-12-02, desde una página de Chromium con sesión, tres subidas seguidas de un archivo de 10 MB a un ticket cerrado recibieron `409 final`, ninguna un error de red. Comprobado solo en Chromium y sobre HTTPS local. **Descartado:** leer y tirar el cuerpo antes de responder; anotarlo como límite sin comprobar.
10. **Mientras se descarta un archivo de la caja o viaja un comentario, "Comentar" y los "Quitar" de la caja quedan desactivados.**
11. **"Espera a que terminen de subir los archivos." se retira sola cuando termina la última subida**, y no marca el área de texto como inválida.
12. **El renglón que espera el cursor tras "Quitar" se olvida en la primera lista que llega**, esté o no: una recarga posterior no mueve el cursor.
13. **Pruebas que faltaban:** `pending` inválido al listar, reloj que retrocede y reloj pedido por muchos a la vez, el fallo de disco, y el índice del zip (forma extendida, fuera del archivo, cuenta de más y de menos, archivo corto, marca en el comentario).
14. **Autorizados cuatro detalles de la interfaz que el agente puso al construir (tarea 7.6):** cada archivo elegido sube enseguida, sin botón de confirmar; elegir de nuevo quita de la vista los rechazos anteriores; se pueden elegir varios archivos a la vez; en la línea de tiempo un adjunto quitado se lee "Adjunto: nombre (tamaño)" bajo "Adjunto quitado". **Descartado:** decidirlos uno por uno.
15. **Tras publicar, la casilla "Nota interna" vuelve a quedar desmarcada**: cada nota interna se marca a propósito. Lo puso el agente al construir y quedó autorizado. **Descartado:** que conserve lo marcado.

Estas correcciones pasaron después por un tercer agente (decisión 29).

### 29. Lo que señaló la tercera revisión independiente, y lo que quedaba sin comprobar

Lo decidió David De Leon (DataDave-Dev) el 2026-12-02, en una ronda de preguntas con opciones, después de pedir que se comprobara lo que el cierre listaba como no comprobado. Un tercer agente, sin el contexto de quien construyó, revisó la decisión 28: un hallazgo medio y nueve bajos; ninguno crítico ni alto.

1. **Lo escrito de un archivo se vacía al disco antes de cerrarlo, y si falla es error del servidor.** Un archivo pequeño no toca el disco hasta entonces. Completa el punto 1 de la decisión 28. **Sin prueba propia:** no hay forma razonable de provocar un disco que acepta crear el archivo y no escribirlo; las pruebas cubren el fallo al crearlo.
2. **La caja tampoco repone un archivo descartado**, aunque la lista de los que esperan llegue tarde y lo traiga. Completa el punto 4 de la decisión 28.
3. **Si descartar un archivo de la caja falla, se dice aparte**, junto a la caja, sin marcar el área de texto como inválida.
4. **Qué caracteres hacen inválido un nombre: se suman a los del punto 5 de la decisión 28** los separadores de línea y de párrafo (U+2028, U+2029), U+061C, U+180E, los operadores invisibles (U+2061 a U+2064), las anotaciones interlineales (U+FFF9 a U+FFFB) y los rellenos Hangul (U+115F, U+1160, U+3164). El rango "tag" sigue rechazado: un nombre con la bandera de Inglaterra, Escocia o Gales no se acepta. **Descartado:** sumar solo U+2028 y U+2029; dejar la lista como estaba.
5. **El tope de 100 archivos en la vida de un registro se queda, como límite conocido:** quien puede comentar en un registro puede subir y quitar 100 veces y dejarlo sin poder recibir archivos de nadie; queda en la bitácora quién lo hizo. Va al backlog 0.1. **Descartado:** volver al tope sobre quitados; un tope por cuenta.
6. **"Quitar" y "Comentar" no se desactivan con `disabled` sino con `aria-disabled`**, y siguen sin hacer nada mientras algo viaja: el botón que tiene el cursor no lo pierde. Se ven igual que un botón desactivado. Cambia la forma del punto 10 de la decisión 28. **Descartado:** dejarlo como límite conocido.
7. **Un docx o xlsx con algo añadido después de su zip se acepta.** Si ninguna marca de fin de índice cuadra con el final del archivo, vale la última. Una marca dentro del comentario sigue sin tapar a la verdadera cuando esta cuadra. Amplía el punto 7 de la decisión 28. **Descartado:** dejarlo como límite conocido.
8. **La carpeta de datos es de un solo servidor a la vez.** Al arrancar, el servidor toma el archivo `osme.lock` de la carpeta de datos y lo suelta al detenerse; un segundo servidor sobre la misma carpeta no arranca, y dice cuál es la carpeta, antes de escribir o borrar nada en ella. **Descartado:** dejarlo como límite conocido. Lo eligió el desarrollador como "un archivo de candado en la carpeta de datos"; el nombre del archivo y que el segundo servidor no arranque los puso el agente al construir y quedan a la vista para la firma.
9. **Pruebas que faltaban:** los extremos de cada rango de caracteres, que una lista posterior no devuelve el cursor al renglón quitado, que los "Quitar" de la caja no hacen nada mientras viaja un comentario, que un archivo en espera descartado no cuenta para los 100, y los comentarios de documentación de `TieAsync` y `FindAsync` en su sitio.

Lo que se comprobó a petición del desarrollador, ese día:

- **La carrera del punto 15 de la decisión 27 tiene prueba:** otra transacción publica la nota interna y retiene el renglón del archivo mientras se pide quitarlo; el movimiento queda marcado como interno. Con la consulta en su forma anterior la prueba falla.
- **El corte de conexión del punto 16 de la decisión 27 tiene prueba:** un disparador hace esperar la confirmación en PostgreSQL y un intermediario de red de la prueba corta la conexión en ese momento; la respuesta es error del servidor, el renglón queda y su archivo también. Sin la corrección la prueba falla. Una tercera prueba cubre que, cuando es la base la que rechaza al confirmar, no quedan ni renglón ni archivo.
- **Firefox:** las pruebas de navegador pasan 8 de 8.
- **Safari (WebKit): no se pudo.** El WebKit de Playwright no arranca en este equipo: le faltan bibliotecas del sistema que piden instalación con permisos de administrador.
- **Lector de pantalla: no se pudo.** No hay ninguno instalado en este equipo. El anuncio de la región `status` (decisión 28, punto 2) sigue razonado, no oído.

Las correcciones de esta decisión 29 no pasaron por un cuarto agente.

## Risks / Trade-offs

- [Archivos subidos por cualquiera con sesión y permiso] → lista corta de tipos, firma del contenido, nombre generado en disco, descarga siempre como archivo genérico, nada se sirve desde `wwwroot`. Pide revisión de seguridad independiente antes de archivar.
- [Un zip, un docx o un PDF pueden traer contenido dañino para quien los abra en su equipo] → el sistema no los abre ni los descomprime; no hay antivirus. Límite conocido.
- [El disco se llena] → 20 archivos de 10 MB por registro, pero sin tope por instalación ni por cuenta; quien puede levantar tickets puede ocupar 200 MB por cada uno. Decidido dejarlo sin tope en este change (decisión 21, punto 13); va al backlog 0.1.
- [Una ruta que acepta 11 MB sin sesión válida] → el tope y la sesión se comprueban antes de leer el cuerpo; se prueba en la tarea 4.2.
- [La carpeta de adjuntos no entra en ningún respaldo] → hasta la entrega 0.7; va en las notas del release 0.1.
- [Arrancar contra una base que no es la de la carpeta borra adjuntos legítimos, sin vuelta atrás] → el servidor no borra nada, salvo lo que estaba llegando, si la base no conoce ningún adjunto (decisiones 27, punto 2, y 28, punto 6). Un respaldo anterior de la misma base sí conoce algunos: lo subido después de él se borra al arrancar. Límite conocido; va en las notas del release 0.1.
- [Un adjunto listado cuyo archivo no está, o un archivo sin renglón, si la conexión se corta al confirmar] → se prefiere conservar el archivo (decisión 27, punto 16); el arranque siguiente borra el que quedó sin renglón.
- [El archivo y su renglón no se guardan en una sola transacción] → primero el archivo, luego el renglón; si el renglón falla se borra el archivo. Una caída entre los dos pasos deja un archivo sin renglón, que la limpieza al arrancar borra (decisión 22, punto 4).
- [Quien puede comentar puede agotar los 100 archivos de un registro subiendo y quitando] → límite conocido (decisión 29, punto 5); va al backlog 0.1.
- [Dos servidores sobre la misma carpeta de datos] → el segundo no arranca (decisión 29, punto 8). El candado es el del sistema de archivos: en una carpeta de red que no lo respete no protege.
- [Un nombre con comillas subido desde un navegador queda con `%22`] → límite conocido (decisión 22, punto 8).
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

Ninguna. Las dieciséis propuestas de construcción quedaron autorizadas el 2026-12-01 (decisión 21). Lo que salió al construir se decidió el 2026-12-02 (decisión 22). Los textos de la interfaz que la decisión 20 no nombraba se autorizaron el mismo día (decisión 23). Lo que señalaron las revisiones independientes se decidió el 2026-12-02 (decisión 27), y lo de la segunda revisión, con los cuatro detalles de interfaz que faltaban, el mismo día (decisión 28); y lo de la tercera revisión, también ese día (decisión 29).
