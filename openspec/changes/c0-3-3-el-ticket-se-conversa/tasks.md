# Tareas · el ticket se conversa

Ordenadas por dependencia real: decisiones → núcleo (declaración y permiso) → comentarios → adjuntos → bitácora → módulo → interfaz → documentos → comprobaciones → cierre. Cada tarea se cierra con un comando o una comprobación visible, y la evidencia se anota aquí con fecha. Solo se marca lo que se comprobó. Pruebas primero, y contra Postgres real todo lo que toca la base.

## 1. Decisiones

- [x] 1.1 Decidir con un desarrollador las seis preguntas abiertas de la propuesta y lo demás que nadie había decidido. Cierra: `design.md` con cada decisión y lo descartado, y la propuesta sin preguntas de producto. **2026-12-01:** las tomó David De Leon (DataDave-Dev) en seis rondas de preguntas con opciones, antes de escribir `design.md`; eligió lo recomendado en todas (`design.md`, decisiones 5 a 20).
- [x] 1.2 Autorizar, cambiar o retirar las dieciséis propuestas de construcción del agente (`design.md`, "Propuestas del agente, por autorizar"). **Ninguna tarea de código empieza antes.** Cierra: esa sección queda vacía, cada respuesta anotada en `design.md` con quién y fecha, y las specs ajustadas donde una respuesta las cambie. **2026-12-01:** David De Leon (DataDave-Dev) autorizó las dieciséis, todas como se propusieron, en una ronda de preguntas; quedaron como la decisión 21 de `design.md`, y las specs de `adjuntos`, `permisos-por-modulo` y `bitacora-de-cambios` se ajustaron (`jpeg`, a qué documentos se ofrece el permiso y descartar un archivo en espera). `openspec validate` → válido.

## 2. Núcleo: declaración y permiso

- [x] 2.1 Pruebas primero: `DocumentModelBuilderTests` (un documento declara que admite comentarios, adjuntos, las dos cosas o ninguna, y la descripción lo publica) y `ApiTests` (`GET /api/meta/{key}` lo trae). Cierra: no compilan contra el código anterior. **2026-12-01:** escritas en `ConversationDeclarationTests`, junto con el paquete de pruebas `talk` (cuatro documentos: admite las dos cosas, solo comentarios, solo adjuntos, ninguna). Contra el código anterior no compilaron: 9 errores, todos por `Comments`, `Attachments` y `Comment` inexistentes. La descripción se comprueba por la API sobre `talk`, no en `ApiTests`.
- [x] 2.2 Las dos banderas en la declaración y en la descripción del documento. Cierra: `dotnet build` sin advertencias y las pruebas de 2.1 en verde. **2026-12-01:** `dotnet build` → 0 advertencias, 0 errores; las pruebas de 2.1 pasan dentro de las 13 de `ConversationDeclarationTests`.
- [x] 2.3 Pruebas primero: `PermissionCatalogTests` y `RolesTests` (el permiso de comentar existe por documento, no se guarda sin ver, no lleva alcance a los propios, un rol de fábrica lo declara, y un rol de fábrica ya creado no lo recibe). Cierra: fallan contra el código anterior. **2026-12-01:** escritas en `ConversationDeclarationTests` (no en `PermissionCatalogTests` ni `RolesTests`, para tenerlas juntas), con el paquete mal declarado `mute_commenter`. Se escribieron a la vez que las de 2.1 y no compilaron contra el código anterior; no se vieron fallar una por una.
- [x] 2.4 El permiso de comentar en el catálogo, en la validación de roles y en los roles de fábrica. Cierra: las pruebas de 2.3 en verde y el catálogo que entrega la API lo ofrece. **2026-12-01:** `dotnet test --filter` sobre `ConversationDeclarationTests`, `PermissionCatalogTests`, `DocumentModelBuilderTests`, `RolesTests` y `PackageLoaderTests` → 80 de 80; después se agregó la prueba de que `GET /api/permissions` ofrece comentar solo donde aplica y `ConversationDeclarationTests` quedó en 13 de 13. **Sin correr todavía** el `dotnet test` completo con este código.

## 3. Comentarios en el servidor

- [x] 3.1 Pruebas primero, contra Postgres real: la tabla de comentarios se crea al arrancar y rechaza `UPDATE`, `DELETE` y `TRUNCATE`, también del dueño de la tabla (`CoreSchemaTests`). Cierra: fallan sin la tabla. **2026-12-01:** escritas en `CommentsTests` (cuatro casos: dos `UPDATE`, `DELETE` y `TRUNCATE … CASCADE`), no en `CoreSchemaTests`; fallaron sin la tabla. `CoreSchemaTests` ganó la tabla en su lista y sus columnas.
- [x] 3.2 La tabla de comentarios y sus disparadores. Cierra: las pruebas de 3.1 en verde. **2026-12-01:** `core.comment` con sus llaves, sus tres índices y los disparadores `tg_comment__no_update_delete` y `tg_comment__no_truncate`; las pruebas de 3.1 pasan. `body` admite vacío (comentario solo con adjuntos) y `created_by` es obligatorio.
- [x] 3.3 Pruebas primero (`CommentsTests`, contra Postgres real y por la API): publicar; vacío y solo espacios; en el máximo y sobre el máximo; sin permiso; registro ajeno; autor y fecha enviados; documento que no admite comentarios; estado final; versión y fecha de modificación intactas; texto que la base no puede guardar. Cierra: fallan contra el código anterior. **2026-12-01:** escritas en `CommentsTests` contra el paquete `talk`, por la API y con Postgres real; con el código anterior fallaron todas (la ruta no existía). **Sin prueba propia todavía** de "texto que la base no puede guardar" en la ruta de comentarios: lo rechaza el paso común de toda la API, probado en `ApiLimitsTests` para otras rutas.
- [x] 3.4 Publicar un comentario. Cierra: las pruebas de 3.3 en verde. **2026-12-01:** `Comments` en el núcleo y `ConversationApi` en el servidor. El registro se sostiene con `FOR SHARE` mientras se escribe el comentario, para que no llegue a un estado final en medio. Las pruebas de 3.3 pasan.
- [x] 3.5 Pruebas primero: consultar (orden, los 200 más recientes y el aviso de que hay más, sin permiso de comentar, registro ajeno, sin sesión, nombre de quien comentó y nada más de su cuenta); notas internas (quien ve todo publica y lee; quien ve solo lo suyo no recibe la nota, ni su cuenta, ni se le cuenta en el tope, y no puede publicar una). Cierra: fallan contra el código anterior. **2026-12-01:** escritas en `CommentsTests`; fallaron con el código anterior. Cinco fallaron además después, por un defecto de las propias pruebas (comparaban arreglos por referencia); se corrigieron las pruebas, no el código.
- [x] 3.6 Consultar comentarios y notas internas. Cierra: las pruebas de 3.5 en verde. **2026-12-01:** `dotnet test --filter` sobre `CommentsTests` → 26 de 26. En la corrida anterior, con `CoreSchemaTests`, `ConversationDeclarationTests` y `BoundaryTests`, pasaron 54 de 59 y las 5 restantes eran las del defecto de prueba ya corregido. La respuesta entrega `items` y `hasMore`, y de cada comentario `id`, `createdAt`, `by`, `body`, `isInternal` y `attachments` (vacío hasta la sección 4): **esos nombres los puso el agente y nadie los ha autorizado.** **`dotnet test` completo, 2026-12-01:** 680 de 682; las dos que fallaron afirmaban el estado exacto anterior (`TicketTests`, la lista de tablas del núcleo, y `RolesApiTests`, el JSON del catálogo, que ahora trae `comment`). Se actualizaron a lo nuevo y pasan (2 de 2); **el conjunto completo no se volvió a correr después.**

## 4. Adjuntos en el servidor

> **Para retomar (2026-12-01, al cerrar la sesión).** El código de toda esta sección ya está escrito y compila sin advertencias (`AttachmentRules`, `Attachments`, `Uploads`, `ConversationApi`, la tabla `core.attachment`, el tope propio de la subida y la excepción de la puerta para el formulario), y sus pruebas están en `AttachmentsTests`. **Ninguna tarea de la sección está marcada:** la corrida de `AttachmentsTests` y `CommentsTests` seguía en curso al hacer el primer commit. La corrida terminó después del commit: **93 de 96** (11 min 57 s). Fallan tres de `AttachmentsTests`, **sin investigar todavía** (no se sabe si el defecto es del código o de la prueba):

> - `A_download_is_always_a_file_to_save_with_its_own_name_and_no_kind_a_browser_would_open` con el nombre `año "nuevo"; día.txt` (los otros dos nombres pasan);
> - `A_file_left_waiting_for_twenty_four_hours_is_gone_and_stops_counting`;
> - `Whoever_added_an_attachment_removes_it_and_it_leaves_a_mark_in_its_place`.
>
> Lo primero al retomar es correr solo esas tres con `dotnet test --filter "FullyQualifiedName~AttachmentsTests"` para ver el mensaje de cada una, corregir, volver a correr la sección completa y anotar aquí la evidencia tarea por tarea.
>
> **Pendiente de que un desarrollador lo autorice** (lo puso el agente): los nombres de la respuesta de comentarios y de adjuntos (`items`, `hasMore`, `id`, `createdAt`, `by`, `body`, `isInternal`, `attachments`, `name`, `size`, `isRemoved`, `removedAt`, `removedBy`); el código de rechazo `invalid_attachment`; el parámetro `?pending=true` de la subida; y la limpieza al arrancar, que borra de la carpeta de adjuntos todo archivo que ningún adjunto vigente nombra (así se resolvió el riesgo del archivo sin renglón).
>
> **Para correr las pruebas en otro equipo:** hace falta Postgres (`docker compose up -d`) y el archivo `.env` copiado de `.env.example`.

- [ ] 4.1 Pruebas primero, contra Postgres real: la tabla de adjuntos se crea al arrancar, con sus llaves e índices según `base-de-datos.md`; la carpeta de adjuntos se crea dentro de la carpeta de datos. Cierra: fallan sin la tabla.
- [ ] 4.2 Pruebas primero de la subida y su tope (`AttachmentsTests` y `ApiTests`): 10 MB exactos; 10 MB más un byte; cuerpo de más de 11 MB que declara su tamaño y que no lo declara, sin dejar archivo; sin sesión, rechazado sin leer el archivo; y que publicar un comentario y las demás rutas siguen en 1 MB. **Verifica el supuesto** de que la subida se corta sin leer el resto. Cierra: fallan contra el código anterior.
- [ ] 4.3 La ruta de subida con su tope propio y la tabla de adjuntos. Cierra: las pruebas de 4.1 y 4.2 en verde.
- [ ] 4.4 Pruebas primero de lo que se exige a un archivo: cada tipo permitido con contenido válido; extensión no permitida (`exe`, `svg`, `html`); mayúsculas; ejecutable renombrado; zip renombrado a `docx` y a `xlsx`; texto con byte nulo; texto en codificación antigua; vacío; nombre de 255 y de 256; nombre con ruta, con barra invertida y con caracteres de control; dos con el mismo nombre; y que ningún rechazo deja archivo en disco. Cierra: fallan contra el código anterior.
- [ ] 4.5 La validación de extensión, contenido, nombre y tamaño. Cierra: las pruebas de 4.4 en verde.
- [ ] 4.6 Pruebas primero de permisos y topes: sin permiso de comentar; registro ajeno; estado final; documento que no admite adjuntos; el veintiuno; quitar libera lugar; el tope cuenta lo interno y lo en espera sin decir cuántos hay; y que si guardar el renglón falla no queda archivo. **Revisa el riesgo** de archivo sin renglón. Cierra: fallan contra el código anterior y pasan después.
- [ ] 4.7 Pruebas primero de la espera: publicar un comentario con su adjunto; el sexto; otro no ve ni descarga lo que está en espera; publicar con el adjunto de otro, de otro registro o ya publicado; comentario solo con adjuntos; documento con comentarios y sin adjuntos; y la caducidad a las 24 horas con el reloj del servidor adelantado. Cierra: fallan contra el código anterior.
- [ ] 4.8 Adjuntos en espera, su publicación con el comentario y su limpieza. Cierra: las pruebas de 4.7 en verde.
- [ ] 4.9 Pruebas primero de la descarga: contenido idéntico byte a byte; cabeceras de archivo genérico, nombre original y no adivinar tipo, también para una imagen y un PDF; nombre con acentos y comillas; registro ajeno, adjunto quitado, inexistente y sin sesión; el de una nota interna para quien ve solo lo suyo, en la lista y por su dirección; y que el archivo no se alcanza por ninguna dirección estática. Cierra: fallan contra el código anterior.
- [ ] 4.10 Listar y descargar adjuntos. Cierra: las pruebas de 4.9 en verde.
- [ ] 4.11 Pruebas primero de quitar: quien lo subió; quien modifica quita el de otro; quien comenta sin modificar no quita el de otro; quien perdió el permiso; estado final; el archivo deja de existir en disco; el comentario no cambia. Cierra: fallan contra el código anterior.
- [ ] 4.12 Quitar un adjunto. Cierra: las pruebas de 4.11 en verde.

## 5. Bitácora

- [ ] 5.1 Pruebas primero, contra Postgres real: una base creada por el `0-3-1` admite las tres acciones nuevas tras arrancar y sigue rechazando `UPDATE`, `DELETE` y `TRUNCATE`. **Verifica el supuesto** de que la restricción se reemplaza sin tocar los disparadores. Cierra: fallan contra el código anterior.
- [ ] 5.2 Pruebas primero (`ChangeLogTests`): un movimiento por comentario, por adjunto y por adjunto quitado, en la misma transacción; sin el texto; lo rechazado no deja nada; lo en espera no deja nada ni al caducar; el historial no entrega lo de una nota interna a quien ve solo lo suyo ni lo cuenta en su tope; la vista Bitácora, el CSV y el Excel lo muestran sin el texto. Cierra: fallan contra el código anterior.
- [ ] 5.3 Las tres acciones en la bitácora, en el historial, en la vista y en sus dos exportaciones. Cierra: las pruebas de 5.1 y 5.2 en verde.

## 6. TI interno

- [ ] 6.1 Pruebas primero (`TicketTests`): el ticket admite comentarios y adjuntos; en una instalación nueva el técnico y el solicitante comentan y adjuntan; el solicitante no deja ni recibe notas internas ni sus archivos; ticket cerrado; ticket reabierto; comentar no mueve estado, asignado ni solución; rol a la medida que ve todo sin modificar. Cierra: fallan contra el código anterior.
- [ ] 6.2 La declaración del ticket y sus roles de fábrica. Cierra: las pruebas de 6.1 en verde y `dotnet test` completo, con el número de casos anotado.

## 7. Interfaz

- [ ] 7.1 Pruebas primero (`screens.test.tsx`): guardar un alta abre el detalle del registro creado, en un documento con y sin comentarios. Cierra: fallan contra el código anterior.
- [ ] 7.2 Guardar un alta abre el detalle. Cierra: las pruebas de 7.1 en verde.
- [ ] 7.3 Pruebas primero (`record.test.tsx`): comentarios e historial en una sola línea de tiempo por fecha; solo comentarios sin permiso de historial, sin pedir el historial; nota interna con su etiqueta y el candado oculto al lector; texto con marcado que se ve tal cual; el tope de 200; documento sin comentarios. Cierra: fallan contra el código anterior.
- [ ] 7.4 Los comentarios en la línea de tiempo. Cierra: las pruebas de 7.3 en verde.
- [ ] 7.5 Pruebas primero: la caja de comentar (publicar sin recargar, anuncio, caja vacía, casilla de nota interna solo para quien ve todo, sin permiso, estado final, vacío, rechazo que conserva lo escrito, doble clic); los adjuntos (sección, subir, rechazo junto al archivo, dentro del comentario, descartar antes de publicar, quitar, "Adjunto quitado", sin permiso, documento sin adjuntos); y la casilla de comentar en la edición de roles. Cierra: fallan contra el código anterior.
- [ ] 7.6 La caja de comentar, la sección de adjuntos y el permiso en la edición de roles, con sus textos en `messages.ts` y sus estilos. Cierra: `pnpm --dir src/web test` completo, con el número de casos anotado; `pnpm --dir src/web lint` sin avisos; `pnpm --dir src/web build` sin errores.
- [ ] 7.7 Pruebas de navegador (`e2e/`): actualizar las que daban por hecho que el alta vuelve a la lista y agregar el recorrido del solicitante que comenta y adjunta, el técnico que responde y deja una nota interna, y el solicitante que no la ve. Cierra: `pnpm --dir src/web e2e` contra el servidor y Postgres reales, en Linux, con el resultado anotado.

## 8. Documentos

- [ ] 8.1 Decisión de proyecto `0041` con lo que vale para todos los módulos (decisión 21, punto 14), y su entrada en el índice de decisiones. Cierra: el archivo existe y el índice lo nombra.
- [ ] 8.2 `documents/arquitectura/base-de-datos.md`: las dos tablas nuevas, las tres acciones de la bitácora y el ejemplo de tabla hija, que ya no es `ticket_comment`. Cierra: el documento describe lo que el servidor crea.
- [ ] 8.3 `documents/arquitectura/interfaz.md`: el comentario en su recuadro, la nota interna, la caja de comentar y la sección de adjuntos en el detalle. Cierra: sin marcas **[P]** nuevas sin autorizar.
- [ ] 8.4 Backlog 0.1: estado del `0-3-3` y los pendientes que salgan de este change, cada uno con su issue si no es de seguridad. Entre los pendientes, el tope de espacio y de subidas simultáneas (decisión 21, punto 13). Notas del release 0.1: los roles de fábrica ya creados no reciben "Comentar", y la carpeta de adjuntos no entra en ningún respaldo. Cierra: los archivos lo dicen.

## 9. Comprobaciones a la vista

- [ ] 9.1 Recorrido en un navegador real, con el servidor real y Postgres, sobre una base vacía: levantar un ticket y llegar a su detalle; comentar; adjuntar al ticket y a un comentario cada tipo permitido; descargar y comparar el contenido; un rechazo por tipo y uno por tamaño; nota interna con archivo, vista por otro técnico y no por el solicitante; quitar un adjunto; ticket cerrado. Cierra: comprobación visible por una persona, anotada aquí con fecha y con lo que no se vio.
- [ ] 9.2 Teclado y lector de pantalla en lo nuevo: la caja de comentar, elegir y descartar archivos, la casilla de nota interna, "Quitar", el anuncio al publicar. Cierra: comprobación anotada, diciendo si se oyó un lector o solo se revisó lo que recibe.
- [ ] 9.3 Contraste de lo nuevo (recuadro de comentario, nota interna sobre su fondo ámbar, "Adjunto quitado"), medido. Cierra: tabla de contrastes anotada, todos sobre su mínimo.
- [ ] 9.4 Pantalla angosta (320, 390 y 760 px): la caja de comentar, los recuadros y la sección de adjuntos no desbordan. Cierra: comprobación anotada.
- [ ] 9.5 En el disco del servidor: los archivos quedan dentro de la carpeta de adjuntos con nombre generado, un adjunto quitado ya no está, y uno en espera desaparece al caducar. Cierra: listado de la carpeta anotado antes y después.

## 10. Cierre de calidad

Lo que pide `documents/proceso/calidad.md` (decisión 0028).

- [ ] 10.1 Criterios 1 a 3: `dotnet build` sin advertencias, `dotnet test`, `pnpm --dir src/web test`, `pnpm --dir src/web lint`, `pnpm --dir src/web build` y `pnpm --dir src/web e2e`, todos con el código final y su resultado anotado.
- [ ] 10.2 Criterio 4: `trazabilidad.md` del change, cada escenario de `specs/` con su prueba y ninguno sin cubrir.
- [ ] 10.3 Criterios 5 y 7: ningún pendiente de autorizar (tarea 1.2) y reglas de arquitectura verificadas: aviso de licencia en cada archivo nuevo, ningún texto visible fijo fuera de lo autorizado como deuda, las tablas según `base-de-datos.md`, ninguna dependencia nueva sin decidir, y el núcleo sin nombrar a TI interno.
- [ ] 10.4 Criterio 6: comprobación manual en equipo real (tareas 9.1 a 9.5), aceptada por un desarrollador.
- [ ] 10.5 Criterios 8 y 9: revisión de seguridad y revisión de código por agentes distintos, sin el contexto de quien construyó. La de seguridad mira en particular la subida, la validación de archivos, dónde se escriben, la descarga y lo que una cuenta con alcance a los propios puede deducir de las notas internas. Cierra: informes sin críticos ni altos; cada medio y bajo decidido por un desarrollador, uno por uno.
- [ ] 10.6 Firma del cierre por un desarrollador, con nombre y fecha.

## Workflow follow-up

- Tras archivar, seguir con el `0-3-2` (catálogos configurables), que aún no tiene carpeta ni nombre.
- El `0-4-1` hereda los textos visibles que este change deja fijos en el servidor (el nombre del permiso "Comentar").
