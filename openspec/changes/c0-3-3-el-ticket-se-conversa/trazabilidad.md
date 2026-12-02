# Trazabilidad escenario → prueba · el ticket se conversa

Fecha: 2026-12-02 · Hecha por un agente distinto del que construyó · Pide: [proceso de calidad](../../../documents/proceso/calidad.md), criterio 4

Los 170 escenarios de las siete specs quedan cubiertos; ninguno parcial ni sin prueba. El veredicto sale de leer el cuerpo de cada prueba, no su nombre: `cubierto` solo si cada THEN y cada AND lo comprueba alguna prueba nombrada; `parcial` dice qué cláusula no se comprueba. Las pruebas no se corrieron para este documento: dice qué comprueban, no que pasen. Una primera pasada, con 141 escenarios, dejó 10 parciales; se cerraron con pruebas el mismo día y se volvieron a juzgar aquí, junto con los 17 escenarios que se agregaron a `adjuntos` y `pantallas-genericas`. Una tercera pasada, tras la decisión 28 del `design.md`, volvió a juzgar los escenarios que cambiaron y los seis nuevos, y dejó uno parcial, que se cerró con una prueba y se volvió a juzgar. Una quinta pasada, tras la decisión 29, volvió a juzgar los tres escenarios que cambiaron y los seis nuevos, y dejó dos parciales, que se cerraron ampliando sus pruebas y se volvieron a juzgar. Las salvedades están reunidas al final.

Rutas: servidor en `tests/Osme.Tests/` (todas contra Postgres real), componentes en `src/web/src/`, navegador en `src/web/e2e/`. Abreviaturas de archivo: **AT** `AttachmentsTests`, **AR** `AttachmentRulesTests`, **AF** `AttachmentFailureTests`, **CT** `CommentsTests`, **CD** `ConversationDeclarationTests`, **CLg** `ConversationLogTests`, **TC** `TicketConversationTests`, **AL** `ApiLimitsTests`, **TT** `TicketTests`, **TA** `TicketAttentionTests`, **PC** `PermissionCatalogTests`, **RT** `RolesTests`, **RA** `RolesApiTests`; **conv** `conversation.test.tsx`, **rec** `record.test.tsx`, **scr** `screens.test.tsx`, **adm** `admin.test.tsx`, **shl** `shell.test.tsx`; **e2e-c** `ticket-conversation.spec.ts`, **e2e-t** `ticket.spec.ts`, **e2e-a** `access.spec.ts`. Las pruebas del servidor de comentarios y adjuntos corren sobre el paquete de prueba `talk` (`tests/TestPackages/Talk/Talk.cs`), que solo declara documentos y roles: caso (comentarios y adjuntos), memo (solo comentarios), carpeta (solo adjuntos) y simple (ninguno).

## adjuntos

| Requisito | Escenario | Prueba | Veredicto |
|---|---|---|---|
| Un documento puede declarar que admite adjuntos | Documento que admite adjuntos | CD › `The_description_says_whether_the_document_takes_comments_and_attachments_and_whether_the_account_may_comment`; AT › `A_document_that_does_not_take_attachments_takes_none_and_one_that_takes_only_them_does` (la carpeta de `talk`, que no escribe tablas ni rutas, guarda el archivo) | cubierto |
| | Documento que no los admite | AT › la misma (el administrador sube a un memo: no encontrado, también en espera y al listar; en disco queda solo el de la carpeta) | cubierto |
| | Comentarios sin adjuntos | AT › `A_comment_of_a_document_without_attachments_carries_none` (rechazo señalando `attachments`; cero comentarios) | cubierto |
| Quien tiene permiso de comentar adjunta archivos a los registros que puede ver | Adjuntar un archivo | AT › `An_attachment_is_kept_with_its_name_kind_size_fingerprint_author_and_time_and_the_record_is_not_edited` (nombre, tamaño, quién y el instante del reloj del servidor; versión y fecha de modificación iguales) | cubierto |
| | Ve el registro pero no puede comentar | AT › `Seeing_a_record_is_not_being_able_to_attach_to_it_and_changing_it_is_not_either` (lector y editor: `forbidden`; cero renglones y cero archivos) | cubierto |
| | Adjuntar a un registro ajeno | AT › `A_record_somebody_else_created_takes_no_file_from_whoever_sees_only_its_own` (404 `not_found`; queda solo el adjunto que ya había) | cubierto |
| | Adjuntar sin sesión | AT › `Without_a_session_a_file_is_refused_and_nothing_is_kept` (archivo de 10 MB; 401) | cubierto |
| | Adjuntar a un registro en estado final | AT › `A_record_in_a_final_state_takes_no_file_and_lets_none_be_removed_but_keeps_delivering_them` (409 `final`; en disco solo el anterior) | cubierto |
| | El estado final se responde sin leer el archivo | AT › `A_record_in_a_final_state_refuses_a_file_before_reading_it` (un archivo de 10 MB más un byte recibe `final` y no `file_too_large`, que es lo que respondería de haberse leído; cero archivos en disco) | cubierto |
| | El disco no recibe el archivo | AT › `An_upload_the_disk_does_not_take_is_answered_as_a_failure_of_the_server_and_written_down` (con la carpeta de adjuntos borrada bajo el servidor, la subida responde 500 y su código no es `invalid_body`; el registro del servidor gana una entrada de nivel error que nombra la ruta de adjuntos); `A_file_that_cannot_be_written_is_a_failure_of_the_server_and_not_a_body_badly_made` (el receptor lanza `StorageFailedException` con el fallo de disco dentro) | cubierto |
| | Formulario roto después del archivo | AT › `A_form_broken_after_its_file_is_refused_and_leaves_no_temporary_file` (400 `invalid_body`; cero renglones y ningún archivo bajo la carpeta de adjuntos, temporales incluidos) | cubierto |
| | Decir si espera con otra cosa que sí o no | AT › `Whether_a_file_waits_is_said_with_true_or_false_and_nothing_else` (`True`, `1`, vacío y `yes`: `invalid_type` sobre `pending`; cero renglones y cero archivos); `Saying_that_a_file_does_not_wait_leaves_it_in_the_record` | cubierto |
| Solo se aceptan archivos de hasta 10 MB y de los tipos permitidos | Archivo de exactamente 10 MB | AT › `A_file_of_exactly_ten_megabytes_fits_and_one_byte_more_does_not` | cubierto |
| | Archivo de más de 10 MB | AT › la misma (413 `file_too_large`; un solo renglón y un solo archivo, los del que cupo) | cubierto |
| | Extensión no permitida | AT › `A_file_of_another_kind_or_whose_content_is_not_what_its_name_says_is_refused_and_leaves_nothing` (`exe`, `svg`, `html`, sin extensión y `png.exe`) | cubierto |
| | Imagen con extensión jpeg | AT › `Each_allowed_kind_is_kept_when_its_content_is_of_that_kind` (`foto.jpeg`) | cubierto |
| | Extensión en mayúsculas | AT › la misma (`FOTO.PNG`: la lista lo trae con ese nombre) | cubierto |
| | El contenido no corresponde a la extensión | AT › `A_file_of_another_kind_or_whose_content_…` (ejecutable llamado `foto.png`: `file_content_mismatch`; cero renglones y cero archivos) | cubierto |
| | Documento de oficina que no lo es | AT › la misma (zip cualquiera llamado `informe.docx`; libro de Excel sin su parte principal) | cubierto |
| | Texto con byte nulo | AT › la misma (`servidor.log` con un byte nulo) | cubierto |
| | Texto en una codificación antigua | AT › `Each_allowed_kind_is_kept_…` (`viejo.log`, que no es UTF-8 válido) | cubierto |
| | Archivo vacío | AT › `A_file_of_another_kind_or_whose_content_…` (`file_empty`, en `png` y en `txt`) | cubierto |
| | Nombre demasiado largo | AT › `A_name_fits_up_to_255_characters_and_not_one_more` (256 caracteres: `file_name_invalid` sobre el archivo) | cubierto |
| | Nombre con ruta | AT › `A_name_with_a_path_or_control_characters_or_nothing_before_the_extension_is_refused` (`../../servidor.png`, barra y barra invertida; ningún `.png` en toda la carpeta de datos) | cubierto |
| | Dos archivos con el mismo nombre | AT › `Two_files_with_the_same_name_are_both_kept_each_with_its_own_content` | cubierto |
| | Nombre con caracteres que engañan | AT › `A_name_with_a_path_or_control_characters_…` (los dos extremos de cada rango: U+202A y U+202E, U+2066 y U+2069, U+2061 y U+2064, U+FFF9 y U+FFFB, U+E0001 y U+E007F, más tres "tag" de en medio; y uno por uno U+061C, U+200B, U+2060, U+FEFF, U+180E, U+115F, U+1160, U+3164, U+2028 y U+2029: `file_name_invalid`, sin renglón ni archivo); AR › `Half_a_pair_in_a_name_is_no_name` (mitad alta o baja suelta, en cuatro posiciones; el par entero se acepta) | cubierto |
| | Nombre con los invisibles que una escritura necesita | AT › `A_name_with_the_invisible_characters_a_writing_needs_is_kept_as_it_came` (U+200C en persa, U+200D en un emoji compuesto, U+00AD, U+200E y U+200F: se guarda y la respuesta trae el nombre igual) | cubierto |
| | Marca de fin de índice dentro del comentario | AR › `A_comment_that_carries_the_mark_of_the_end_of_the_index_does_not_hide_the_real_one` (la regla del contenido lo da por `docx`); `An_office_document_is_one_whose_index_brings_its_main_part` (con un comentario cualquiera) | cubierto |
| | Documento de oficina con algo añadido al final | AR › `An_office_document_with_something_added_after_it_is_still_one` (un `docx` con 300 bytes de más, y otro con comentario y tres bytes de más: la regla del contenido los da por `docx`) | cubierto |
| | Dos servidores sobre la misma carpeta de datos | AT › `The_data_folder_is_of_one_server_at_a_time` (con un servidor en marcha, un segundo servidor sobre su carpeta no arranca y el error dice que otro ya corre ahí; tomar la carpeta con `DataFolder.Hold` lanza un error cuyo mensaje trae la ruta; la lista de archivos de la carpeta es la misma antes y después, con dos archivos sueltos puestos en `attachments`; el primero sigue recibiendo adjuntos) | cubierto |
| | Documento de oficina con demasiadas entradas | AT › `An_office_document_is_looked_for_its_main_part_among_two_thousand_entries_and_no_more` (2 001 entradas en `docx` y en `xlsx`: `file_content_mismatch`; 2 000 exactas con su parte principal: se guarda) | cubierto |
| Un registro y un comentario tienen un tope de adjuntos | El adjunto veintiuno | AT › `A_record_takes_twenty_attachments_and_removing_one_makes_room` (409 `too_many_attachments`; 20 archivos en disco) | cubierto |
| | El sexto adjunto de un comentario | AT › `A_comment_may_carry_only_attachments_and_up_to_five` (queda un solo comentario, el de cinco) | cubierto |
| | Quitar libera lugar | AT › `A_record_takes_twenty_attachments_and_removing_one_makes_room` | cubierto |
| | El tope cuenta lo que no se ve | AT › `The_limit_counts_what_is_not_seen_and_what_is_waiting_without_saying_how_many_there_are` (14 del registro, 5 de una nota interna y 1 en espera; el cuerpo entero de la respuesta, sin cuenta ni nombres) | cubierto |
| | Cien archivos en la vida del registro | AT › `A_record_takes_a_hundred_files_in_all_counting_the_removed_ones` (uno en espera y descartado no cuenta; con 99 quitados se acepta otro; con 100 en total, `too_many_attachments` para el registro y en espera; quitar el vigente responde bien y no hace lugar; quedan 100 quitados; otro registro no se ve afectado) | cubierto |
| Los adjuntos de un comentario se suben antes de publicarlo | Publicar un comentario con su adjunto | AT › `The_files_of_a_comment_go_up_before_it_and_are_seen_with_it_once_published` (otra cuenta lo lee con sus dos adjuntos y descarga uno) | cubierto |
| | Otro no ve lo que está en espera | AT › la misma (la otra cuenta pide los adjuntos del registro y la dirección del archivo); `A_file_left_waiting_is_not_in_the_comments_of_anybody_and_once_discarded_stops_counting` (pide los comentarios mientras espera: ni su identificador ni su nombre) | cubierto |
| | Publicar con el adjunto de otro | AT › `A_comment_is_not_published_with_a_file_of_somebody_else_of_another_record_already_published_or_unknown` (queda un comentario y un solo adjunto ligado a comentario: el ajeno no cambió) | cubierto |
| | Publicar con un adjunto de otro registro | AT › la misma (`elsewhere`) | cubierto |
| | Descartar lo que está en espera | AT › `Whoever_left_a_file_waiting_discards_it_and_nobody_else_does` (cero renglones y cero archivos); `A_file_left_waiting_is_not_in_the_comments_of_anybody_and_once_discarded_stops_counting` (con 19 más el que espera el registro está lleno; descartado, cabe otro) | cubierto |
| | Descartar lo que otro dejó en espera | AT › la misma (el administrador: `not_found`, el archivo sigue en disco y quien lo subió todavía lo descarta) | cubierto |
| | Un adjunto en espera caduca | AT › `A_file_left_waiting_for_twenty_four_hours_is_gone_and_stops_counting` (a las 23:59 siguen y el registro está lleno; pasado el día queda uno y cabe otro) | cubierto |
| | Quien dejó archivos en espera los recupera | AT › `Whoever_left_files_waiting_is_told_which_ones_and_nobody_else_is` (sus dos, el más antiguo primero, con las nueve propiedades de todo adjunto; fuera el de otra cuenta, el de otro registro, el publicado, el del registro y el descartado) | cubierto |
| Un adjunto se descarga con el permiso de ver su registro, siempre como archivo | Descargar un adjunto | AT › `A_download_is_always_a_file_to_save_with_its_own_name_and_no_kind_a_browser_would_open` (bytes iguales, `attachment`, nombre original, `application/octet-stream`, `nosniff`) | cubierto |
| | Una imagen no se muestra dentro del sistema | AT › la misma (`png` y `pdf`); e2e-c (descargar guarda el archivo y la pantalla sigue en el ticket) | cubierto |
| | Descargar el adjunto de un registro ajeno | AT › `A_record_somebody_else_created_takes_no_file_from_whoever_sees_only_its_own` (el mismo cuerpo que para un adjunto que no existe) | cubierto |
| | Descargar el adjunto de una nota interna | AT › `The_file_of_an_internal_note_does_not_exist_for_whoever_sees_only_its_own`; TC › `Technicians_leave_each_other_internal_notes_the_requester_gets_no_sign_of` | cubierto |
| | Descargar sin sesión | AT › `Without_a_session_nothing_is_listed_nor_downloaded_and_no_other_address_delivers_the_file` (401) | cubierto |
| | El archivo no se alcanza por otra dirección | AT › la misma (cuatro direcciones, otro registro que la cuenta también ve y un identificador que no existe) | cubierto |
| | La descarga no ejecuta nada | AT › `A_download_is_always_a_file_to_save_…` (`Content-Security-Policy: sandbox`, en `png`, `pdf` y `txt`) | cubierto |
| Un adjunto se quita y deja rastro | Quien lo subió lo quita | AT › `Whoever_added_an_attachment_removes_it_and_it_leaves_a_mark_in_its_place` (marca con quién y cuándo, sin nombre; descarga `not_found`; cero archivos; versión y fecha del registro iguales) | cubierto |
| | Quien modifica quita el de otro | AT › `Whoever_may_change_the_record_removes_the_attachment_of_another_and_whoever_only_comments_does_not` (el editor; queda un archivo en disco) | cubierto |
| | Quitar el adjunto de otro sin poder modificar | AT › la misma (`forbidden` para quien solo comenta, en los dos sentidos; los dos archivos siguen en disco y el que subió el asesor se descarga con sus mismos bytes) | cubierto |
| | Quien perdió el permiso de comentar | AT › `Whoever_lost_the_permission_to_comment_no_longer_removes_what_it_added` (`forbidden`; el archivo sigue en disco y la descarga entrega los mismos bytes) | cubierto |
| | Quitar en un registro en estado final | AT › `A_record_in_a_final_state_takes_no_file_and_lets_none_be_removed_but_keeps_delivering_them` (409 `final`; la descarga entrega los mismos bytes) | cubierto |
| | El comentario no cambia | AT › `Removing_the_only_attachment_of_a_comment_without_text_leaves_the_comment_with_the_mark` | cubierto |

## bitacora-de-cambios

| Requisito | Escenario | Prueba | Veredicto |
|---|---|---|---|
| Comentar, adjuntar y quitar un adjunto quedan en la bitácora, sin el texto | Comentario en la bitácora | CLg › `A_comment_an_attachment_and_its_removal_each_leave_a_movement_without_the_text` (acción `comment` en ese registro, por la misma cuenta que lo dio de alta, con el instante del reloj del servidor, y sin el texto) | cubierto |
| | Adjunto en la bitácora | CLg › la misma (`foto.png` y su tamaño) | cubierto |
| | Adjunto quitado en la bitácora | CLg › la misma (acción `detach` con el nombre, por la misma cuenta y con el instante del reloj del servidor, posterior al del `attach`, que sigue) | cubierto |
| | Comentario rechazado | CLg › `What_is_refused_leaves_no_movement` (por permiso, vacío, tipo, adjunto ajeno, registro ajeno y estado final, en comentario, subida y quitar); `What_is_refused_for_lack_of_room_leaves_no_movement` (el adjunto veintiuno y el comentario con seis) | cubierto |
| | Adjunto en espera que caduca o se descarta | CLg › `A_file_left_waiting_that_is_discarded_or_expires_never_leaves_a_movement`; `The_files_of_a_comment_leave_nothing_while_they_wait_and_one_movement_each_when_it_is_published` | cubierto |
| | La vista Bitácora y su exportación | CLg › `The_change_log_view_and_its_two_exports_show_that_it_happened_and_never_the_text` (lo que la vista entrega a la pantalla, el CSV y el libro de Excel: "Nota interna", `entre nosotros.png (64 B)`, y en ninguno el texto) | cubierto |
| El historial no entrega lo de una nota interna a quien no la ve | Historial con alcance a los propios | CLg › `The_history_keeps_what_is_of_an_internal_note_from_whoever_sees_only_its_own_and_marks_it_for_the_rest` (recibe `comment` y `create`; ni la nota, ni su archivo, ni cuando se quitó); `What_is_of_an_internal_note_does_not_count_towards_the_limit_of_whoever_does_not_see_it` | cubierto |
| | Historial de quien ve todo | CLg › `The_history_keeps_…` (cinco movimientos, tres marcados como internos) | cubierto |

## comentarios

| Requisito | Escenario | Prueba | Veredicto |
|---|---|---|---|
| Un documento puede declarar que admite comentarios | Documento que admite comentarios | CD › `The_description_says_whether_the_document_takes_comments_and_attachments_and_whether_the_account_may_comment`; CT › `A_document_that_takes_only_comments_takes_them` (el memo de `talk`, sin tablas ni rutas propias) | cubierto |
| | Documento que no los admite | CT › `A_document_that_does_not_take_comments_takes_none_from_anybody` (carpeta y simple, el administrador: no encontrado al publicar y al leer; cero comentarios) | cubierto |
| Quien tiene permiso de comentar publica comentarios en los registros que puede ver | Publicar un comentario | CT › `Whoever_may_comment_publishes_in_a_record_it_sees_as_itself_and_at_the_time_of_the_server` (otra cuenta lo lee) | cubierto |
| | Comentario vacío | CT › `A_comment_without_text_and_without_attachments_is_refused` (vacío, solo espacios y sin el campo) | cubierto |
| | Comentario solo con adjuntos | AT › `A_comment_may_carry_only_attachments_and_up_to_five` (texto nulo en la respuesta y sus cinco adjuntos); `Removing_the_only_attachment_of_a_comment_without_text_…` | cubierto |
| | Texto en el máximo | CT › `The_text_fits_up_to_ten_thousand_characters_and_not_one_more` (vuelve con sus 10 000) | cubierto |
| | Texto sobre el máximo | CT › la misma (`too_long` sobre `body`; queda un solo comentario) | cubierto |
| | Ve el registro pero no puede comentar | CT › `Seeing_a_record_is_not_being_able_to_comment_it_and_changing_it_is_not_either` | cubierto |
| | Comentar un registro ajeno | CT › `A_record_somebody_else_created_does_not_exist_for_whoever_sees_only_its_own` (el mismo cuerpo que para un registro que no existe) | cubierto |
| | Autor o fecha enviados por quien llama | CT › `Whoever_may_comment_publishes_…` (envía `created_by`, `created_at` y `by`) | cubierto |
| | Comentar no es editar | CT › `Commenting_is_not_editing_the_record` (versión, fecha y autor de la modificación iguales; se guarda con la versión 1) | cubierto |
| Un comentario publicado no se edita ni se borra | La API no ofrece modificar ni borrar | CT › `The_api_offers_no_way_to_change_or_delete_a_comment` (tres métodos, dos rutas) | cubierto |
| | El servidor intenta corregir o borrar un comentario | CT › `The_database_refuses_to_change_delete_or_empty_the_comments` (dos `UPDATE`, `DELETE`, `TRUNCATE … CASCADE`) | cubierto |
| No se comenta en un registro en estado final | Comentar un registro en estado final | CT › `A_record_in_a_final_state_takes_no_comment_and_keeps_the_ones_it_had` (409 `final`) | cubierto |
| | Los comentarios anteriores se conservan | CT › la misma | cubierto |
| Los comentarios de un registro se consultan con el permiso de verlo | Consultar los comentarios | CT › `The_comments_of_a_record_come_newest_first_to_whoever_sees_it_even_without_commenting` (el orden y el texto); `Of_whoever_commented_only_the_name_is_delivered` (quién y cuándo en cada uno) | cubierto |
| | Ve el registro sin permiso de comentar | CT › `The_comments_of_a_record_come_newest_first_…` (el lector) | cubierto |
| | Comentarios de un registro ajeno | CT › `A_record_somebody_else_created_does_not_exist_…` (404 `not_found` al listar; la comparación cuerpo a cuerpo con uno inexistente se hace al publicar) | cubierto |
| | Datos de quien comentó | CT › `Of_whoever_commented_only_the_name_is_delivered` (solo `attachments`, `body`, `by`, `createdAt`, `id`, `isInternal`; el usuario no viaja) | cubierto |
| | Registro con más de 200 comentarios | CT › `Only_the_two_hundred_newest_comments_are_delivered_and_the_answer_says_there_are_more` | cubierto |
| | Sin sesión | CT › `Without_a_session_no_comment_is_delivered_nor_taken` | cubierto |
| Una nota interna solo existe para quien ve todos los registros del documento | Publicar una nota interna | CT › `Whoever_sees_every_record_leaves_and_reads_internal_notes_also_without_changing_records` | cubierto |
| | Quien ve solo los suyos no recibe la nota interna | CT › `For_whoever_sees_only_its_own_an_internal_note_does_not_exist` (un comentario, sin "hay más") | cubierto |
| | Quien ve solo los suyos intenta publicar una nota interna | CT › `Whoever_sees_only_its_own_cannot_leave_an_internal_note_not_even_as_a_comment` | cubierto |
| | El tope no cuenta lo que no se ve | CT › `What_is_not_seen_is_not_counted_when_saying_whether_there_are_more` | cubierto |

## motor-de-documentos

| Requisito | Escenario | Prueba | Veredicto |
|---|---|---|---|
| La API rechaza lo que no puede leer ni guardar antes de procesarlo (modificado) | Cuerpo de más de 1 MB | AL › `A_body_over_one_megabyte_is_refused_whether_it_says_its_size_or_not` (del `0-2-1`, sin cambios) | cubierto |
| | Cuerpo de exactamente 1 MB | AL › `A_body_of_exactly_one_megabyte_is_read` (del `0-2-1`, sin cambios) | cubierto |
| | La subida de un adjunto pasa de 1 MB | AT › `A_file_of_exactly_ten_megabytes_fits_and_one_byte_more_does_not` (una subida de 10 MB, más que los 5 del escenario, se lee y se guarda) | cubierto |
| | La subida de un adjunto pasa de su tope | AT › `A_body_over_eleven_megabytes_is_refused_whether_it_says_its_size_or_not` (12 MB: 413, con `body_too_large` si declara su tamaño y `file_too_large` si no; cero renglones y cero archivos); `A_file_over_the_limit_is_refused_without_reading_what_is_left_of_it` (de 30 MB enviados se leen entre 10 y 11; ningún temporal) | cubierto |
| | Publicar un comentario no pasa de 1 MB | AT › `Only_the_upload_takes_more_than_one_megabyte` (`body_too_large` en el comentario y en el alta; un formulario con archivo a la ruta de comentarios, 413) | cubierto |
| | Texto que la base no puede guardar | AL › `A_text_with_the_null_character_or_half_a_surrogate_pair_is_refused_naming_its_field`; `Renaming_a_role_with_such_a_text_is_refused_too`; `The_initial_setup_refuses_such_a_text_naming_its_field_and_stays_undone` (la primera cuenta tickets, roles, cuentas y movimientos antes y después; la del alta inicial, las empresas) | cubierto |
| | Marca de orden de bytes antes del cuerpo | AL › `A_byte_order_mark_before_the_body_does_not_let_such_a_text_through` (del `0-2-1`, sin cambios) | cubierto |
| | Nombre de campo que no se puede escribir | AL › `A_field_whose_name_is_such_a_text_makes_the_body_invalid` (del `0-2-1`, sin cambios) | cubierto |

## pantallas-genericas

| Requisito | Escenario | Prueba | Veredicto |
|---|---|---|---|
| Guardar muestra el resultado, sea éxito o rechazo (modificado) | Alta aceptada | scr › `an accepted record opens the detail of the record just created, and going back shows it on top of the list`; `an accepted record of a document that takes comments opens its detail too`; e2e-t › `a ticket raised in the browser opens its detail, and shows up on top of the list` | cubierto |
| | Falta un campo obligatorio | scr › `a record without something required is not sent: the field says so, takes the cursor and clears once filled`; e2e-t › `a ticket without a title is not saved…` | cubierto |
| | Alta rechazada | scr › `a rejected record marks the field with the reason and keeps what was typed` | cubierto |
| | Doble clic en guardar | scr › `saving twice in a row creates a single record` | cubierto |
| El historial de un registro se ve como línea de tiempo (modificado) | Línea de tiempo con permiso | rec › `with the permission the history is a timeline, newest first, with who, when and what changed`; e2e-t | cubierto |
| | Detalle sin permiso de ver historial | rec › `without the permission to read the history the timeline holds only the comments, and the history is never asked for` (un solo renglón, sin "Alta"; el historial no se pide, así que tampoco hay movimientos de adjuntos); `without the permission there is no timeline and the history is never asked for` (documento sin comentarios); e2e-a (el solicitante) | cubierto |
| | La línea de tiempo se actualiza tras una acción | rec › `the timeline shows the new movement after an action, without reloading the page` | cubierto |
| | Historial en su tope | rec › `a history that reached its limit says where the rest is`; `a short history says nothing of a limit` | cubierto |
| La conversación de un registro va en su línea de tiempo | Comentarios e historial en una sola línea | rec › `comments and history go in one timeline by date, and the box of a comment stands for its movement` (cambio de estado, adjunto quitado, comentario, adjunto y alta, en ese orden) | cubierto |
| | Solo comentarios | rec › `without the permission to read the history the timeline holds only the comments…` | cubierto |
| | Una nota interna se distingue | rec › `an internal note carries its tag in words, and its lock says nothing to a screen reader` (etiqueta de atención; el candado con `aria-hidden`); e2e-c | cubierto |
| | Texto con marcado | rec › `the text of a comment is shown as written: no markup is drawn and no address becomes a link` | cubierto |
| | Conversación en su tope | rec › `a conversation that has more comments than the ones delivered says so, and a short one does not`; `a short conversation says nothing of a limit` | cubierto |
| | Documento sin comentarios | rec › `a document that takes no comments shows no conversation nor a box to comment, and never asks for comments`; conv › `a document that takes attachments and no comments has its section and no box to comment` | cubierto |
| Se comenta desde una caja sobre la línea de tiempo | Publicar un comentario | conv › `publishing a comment shows it on top of the timeline without reloading, empties the box and says so`; e2e-c | cubierto |
| | La casilla de nota interna | conv › `whoever sees every record is offered the internal note, and sends it marked`; `whoever sees only its own records is not offered the internal note`; e2e-a (el solicitante no la ve); e2e-c (el técnico la marca) | cubierto |
| | Sin permiso de comentar | conv › `without the permission to comment the conversation is read, with no box and nothing to attach` | cubierto |
| | Registro en estado final | conv › `a record in a final state has no box to comment, and its conversation and its files are still there` (los enlaces de descarga del comentario y del registro siguen) | cubierto |
| | Comentario vacío | conv › `a comment with no text and no files is not sent: the box says so and keeps the cursor`; e2e-c | cubierto |
| | El servidor rechaza | conv › `what the server rejects of a comment is said next to the box, and what was written stays`; `a comment rejected for its files says why and keeps the text and the files`; `a comment the record no longer takes says why` | cubierto |
| | Doble clic en comentar | conv › `commenting twice in a row publishes a single comment` | cubierto |
| | Comentar con una subida en curso | conv › `a comment is not published while one of its files is still going up: the box says to wait` (aviso junto a la caja, lo escrito sigue, el área sin `aria-invalid`, ninguna petición; al terminar la subida el aviso se va y el comentario sale con el archivo) | cubierto |
| | Un archivo llega mientras viaja el comentario | conv › `a file that arrives while the comment travels stays in the box for the next one` (el comentario viajó sin adjuntos y el archivo sigue en la caja) | cubierto |
| | Archivos en espera al volver a abrir | conv › `the files the account had left waiting are in the box when the record is opened again` (con su "Quitar", y viaja con el comentario siguiente); AT › `Whoever_left_files_waiting_is_told_which_ones_and_nobody_else_is` | cubierto |
| | Descartar un archivo que ya no está | conv › `a file left waiting that is no longer there is taken off the box all the same` (el servidor responde `not_found`: sin aviso, y el cursor en "Adjuntar") | cubierto |
| | Lista de archivos en espera que llega tarde | conv › `a file already published is not brought back to the box by a late list of what waits` (la lista tardía trae el que ya viajó y otro más viejo: a la caja solo vuelve el viejo) | cubierto |
| | Descartar mientras nada más puede enviarse | conv › `while a file left waiting is being discarded nothing else of the box can be sent` ("Comentar" y el "Quitar" del otro archivo con `aria-disabled`; el "Quitar" pulsado conserva el cursor; pulsados el otro "Quitar" y "Comentar" con texto escrito, no sale ningún `DELETE` ni ningún comentario, tampoco al terminar el descarte) | cubierto |
| | Dos envíos en el mismo instante | conv › `two submissions in the same instant publish a single comment` (dos `submit` seguidos sobre el formulario, una sola petición) | cubierto |
| Los adjuntos se suben, se descargan y se quitan desde el detalle | Adjuntar al registro | conv › `attaching to the record says the file is going up and then shows it, without reloading` (el nombre); e2e-c (`error.log` aparece con sus 14 B, sin recargar) | cubierto |
| | Archivo rechazado | conv › `a file the server rejects says why next to it, and the other files and what was written stay` (tipo no permitido); `a file refused with file_too_large says: El archivo pasa de 10 MB.`; e2e-c (`instalador.exe`) | cubierto |
| | Adjunto dentro de un comentario | conv › `a file chosen in the box waits for the comment, travels with it and is seen inside it` (dos enlaces de descarga dentro del recuadro; la pantalla elige uno y el comentario vuelve con dos); AT › `The_files_of_a_comment_go_up_before_it_…` (dos archivos de punta a punta en el servidor) | cubierto |
| | Quitar | conv › `removing a file leaves "Adjunto quitado" in its place, with no way to download it, and says so`; e2e-c | cubierto |
| | Quitar no se ofrece a quien no puede | conv › `removing is offered only on the files the server says the account may remove`; AT › `Each_attachment_says_whether_whoever_asks_may_remove_it` (el servidor lo niega a quien no modifica y no lo subió) | cubierto |
| | Sin permiso de comentar | conv › `without the permission to comment the conversation is read, with no box and nothing to attach` (la sección con su descarga; ni "Adjuntar" ni "Quitar") | cubierto |
| | Documento sin adjuntos | conv › `a document that takes no attachments has no section for them nor a way to attach, and never asks for them` | cubierto |
| | Archivo de más de 10 MB | conv › `a file over ten megabytes is not sent: it is named with the reason` (ninguna petición; el aviso dentro de un `li` sin `role`) | cubierto |
| | El cursor tras quitar | conv › `removing a file leaves "Adjunto quitado" in its place, with no way to download it, and says so` (el renglón que queda tiene el cursor) | cubierto |
| | Recargar no borra lo que se ve | conv › `asking again for the files and the conversation keeps what was shown while the answer travels` (la lista vieja y la conversación siguen, sin "Cargando…", hasta que llega la nueva) | cubierto |
| | El mismo aviso dos veces | conv › `the same announcement twice in a row is a new one each time` (la región `status` es el mismo elemento; su contenido es un nodo nuevo) | cubierto |
| | Quitar dos veces el mismo adjunto | conv › `removing a file the server no longer has leaves it removed, with no failure said` (el servidor responde `not_found`: queda "Adjunto quitado", sin aviso) | cubierto |
| | Quitar de la caja mientras viaja un comentario | conv › `while a comment travels the files of the box cannot be discarded` (el "Quitar" tiene `aria-disabled`; pulsado, no sale ningún `DELETE` y conserva el cursor) | cubierto |
| | Lista tardía con un archivo descartado | conv › `a file discarded is not brought back to the box by a late list of what waits` (la lista tardía trae el descartado y otro más viejo: a la caja solo vuelve el viejo) | cubierto |
| | Descartar un archivo de la caja falla | conv › `a file of the box that could not be discarded says so without marking the text, and stays` (alerta "No se pudo quitar. Inténtalo de nuevo." dentro de la conversación; el archivo sigue con su "Quitar" activo; el área de texto sin `aria-invalid`) | cubierto |
| | El cursor no vuelve al renglón quitado | conv › `once the cursor was left on a removed file, a later list does not take it back there` (tras quitar, el cursor está en el renglón; se publica un comentario y el renglón ya no lo tiene) | cubierto |

## permisos-por-modulo

| Requisito | Escenario | Prueba | Veredicto |
|---|---|---|---|
| Las vistas que se pueden conceder salen de los paquetes cargados (modificado) | Catálogo con un módulo cargado | RA › `The_catalog_offers_the_views_of_the_core_and_each_document_of_the_loaded_packages_with_its_actions` (el ticket con sus cinco acciones; las cinco del núcleo); adm › `the permissions are drawn from the catalog…`, `a document that takes a conversation offers the permission to comment…`, `marking the export of the change log marks its view…` (una casilla cada una) | cubierto |
| | Documento que no admite comentarios ni adjuntos | CD › `The_catalog_the_role_editor_is_drawn_from_offers_commenting_only_where_there_is_something_to_comment`, `Only_a_document_that_takes_comments_or_attachments_gets_the_permission_to_comment`; adm › `a document that takes a conversation offers…` (el memo sin "Comentar"); CD › `A_role_does_not_keep_commenting_without_reading_nor_with_the_scope_of_ones_own_nor_on_a_document_that_takes_neither` (`unknown_permission`, en el servicio de roles que llama la API; por HTTP ese código lo prueba RA › `What_breaks_the_rules_of_a_role_…` con otro permiso) | cubierto |
| | Un documento nuevo aparece sin tocar la interfaz | PC › `A_new_document_shows_up_in_the_catalog_just_by_loading_its_package`; adm › `a document added to the catalog shows up in the editor without touching the interface` | cubierto |
| | Quien no tiene la vista pide el catálogo | RA › `Without_the_Roles_view_nothing_of_roles_answers_and_nothing_changes` (del `0-2-1`, sin cambios) | cubierto |
| Un permiso que depende de otro no se guarda solo (modificado) | Modificar sin ver | RA › `Changing_without_reading_and_exporting_without_the_view_are_refused_through_the_api`; RT › `Changing_or_reading_the_history_without_reading_is_refused_naming_the_document`; adm › `marking change or history marks seeing the own ones, and not seeing takes both away`, `a document that takes a conversation offers the permission to comment, which marks seeing the own ones` | cubierto |
| | Comentar sin ver | CD › `A_role_does_not_keep_commenting_without_reading_…` (`comment_without_read` nombrando `talk.case`; no se crea ningún rol; en el servicio de roles, no por HTTP) | cubierto |
| | Comentar con alcance a los propios | CD › la misma (`invalid_scope` nombrando `talk.case.comment`; en el servicio de roles, no por HTTP); `Commenting_needs_reading_and_takes_no_scope_of_its_own` | cubierto |
| | Exportar sin la vista | RT › `Exporting_the_change_log_without_its_view_is_refused` (el rol queda como estaba); RA › `Changing_without_reading_and_exporting_without_the_view_…` | cubierto |
| | Modificar con alcance a los propios | RA › `Changing_without_reading_and_exporting_without_the_view_…` (`invalid_scope` nombrando `gamma.report.update`); RT › `Changing_reading_the_history_and_the_change_log_do_not_take_the_scope_of_ones_own` | cubierto |
| Comentar exige su propio permiso | Ver sin comentar | CT › `The_comments_of_a_record_come_newest_first_to_whoever_sees_it_even_without_commenting`; AT › `A_download_is_always_a_file_to_save_…` (el lector descarga un adjunto del registro); CT › `Seeing_a_record_is_not_being_able_to_comment_it_…`; AT › `Seeing_a_record_is_not_being_able_to_attach_to_it_…` | cubierto |
| | Modificar sin comentar | CT › `Seeing_a_record_is_not_being_able_to_comment_it_and_changing_it_is_not_either` (el editor: `forbidden`, cero comentarios) | cubierto |
| | Comentar sin modificar | CT › `Commenting_does_not_let_change_the_record` (el asesor) | cubierto |

## tickets-de-ti

| Requisito | Escenario | Prueba | Veredicto |
|---|---|---|---|
| TI interno trae de fábrica los roles técnico de sistemas y solicitante (modificado) | Un técnico ve los tickets de todos | TT › `A_technician_sees_the_tickets_of_everyone` | cubierto |
| | Un técnico modifica y ve el historial | TT › `ItDesk_brings_the_technician_and_the_requester_ready_to_assign_with_their_permissions`; TA › `A_ticket_goes_from_open_to_closed_…`; rec › `whoever can change a record sees its data, its state as a tag and what can be done from that state`; e2e-c (el técnico ve los movimientos en la línea de tiempo) | cubierto |
| | Un solicitante no modifica su ticket | TA › `A_requester_sees_the_state_who_attends_and_the_solution_of_their_ticket_and_can_do_nothing_to_it`; e2e-a | cubierto |
| | Un solicitante comenta y adjunta en su ticket | TC › `The_ticket_takes_comments_and_attachments_and_both_factory_roles_may_comment_it`; e2e-a (la caja de comentar, sin casilla "Nota interna"); e2e-c (el solicitante comenta y adjunta desde la caja y desde la sección) | cubierto |
| | Un solicitante ve solo los suyos | TT › `A_requester_sees_only_the_tickets_they_raised_and_another_ones_ticket_is_not_found`; e2e-a | cubierto |
| | Un solicitante abre el ticket de otro por su dirección | TT › la misma; scr › `a record opens with all its fields, and one that does not exist says so` (del `0-2-1`, una prueba por capa) | cubierto |
| | Cuenta sin rol de TI interno | TT › `An_account_with_no_role_over_tickets_is_not_offered_them_and_the_document_answers_as_if_it_did_not_exist`; shl › `an account without roles gets in and is told it has nothing assigned` (del `0-2-1`) | cubierto |
| | Un rol a la medida da acceso a tickets | TT › `A_role_made_to_measure_that_only_sees_lists_the_tickets_and_cannot_raise_one`; shl › `an account that only sees a document gets that option and is not offered to create`; e2e-a (la cuenta de consulta) | cubierto |
| Un ticket se conversa | El solicitante explica y muestra el problema | TC › `The_requester_explains_and_shows_the_problem_the_technician_answers_and_the_ticket_does_not_move` (el técnico lee el comentario y descarga la foto); e2e-c | cubierto |
| | El técnico responde | TC › la misma; e2e-c (el solicitante recarga y lee la respuesta) | cubierto |
| | Comentar no mueve el ticket | TC › la misma (el ticket entero, igual antes y después: estado, asignado, solución y versión) | cubierto |
| | Ticket cerrado | TC › `A_closed_ticket_takes_no_comment_nor_file_and_keeps_showing_them_and_a_reopened_one_takes_them_again` (comentario, archivo y quitar: 409 `final`; la conversación se lee y el adjunto se descarga); en pantalla, con el documento genérico y no con un ticket: conv › `a record in a final state has no box to comment…`, `removing is offered only on the files the server says…`; AT › `Each_attachment_says_whether_…` (cerrado, el servidor no deja quitar ninguno) | cubierto |
| | Ticket reabierto | TC › `A_closed_ticket_takes_no_comment_…_and_a_reopened_one_takes_them_again` (reabierto, se comenta y se sube `otra vez.png`, que después se descarga) | cubierto |
| Los técnicos se coordinan con notas internas que el solicitante no ve | Nota interna entre técnicos | TC › `Technicians_leave_each_other_internal_notes_the_requester_gets_no_sign_of` (el compañero la lee y descarga la captura; el solicitante recibe cero comentarios, cero adjuntos y `404` en la captura); e2e-c (el solicitante no la ve en su ticket) | cubierto |
| | El solicitante no puede dejar una nota interna | TC › la misma (`forbidden`; sigue habiendo un solo comentario) | cubierto |
| | Un rol a la medida que ve todo sin modificar | TC › `A_role_made_to_measure_that_sees_every_ticket_and_comments_reads_and_leaves_internal_notes_without_changing_any` (`canUpdate` falso y el cambio de estado `forbidden`); rec › `whoever can only see a record is offered nothing to do with it` | cubierto |

## Lo que queda parcial

Nada. Los diez escenarios que la primera pasada dejó parciales (cuatro de `adjuntos`, tres de `bitacora-de-cambios`, dos de `motor-de-documentos` y uno de `tickets-de-ti`) quedaron cubiertos en la segunda, y el que dejó la tercera (`adjuntos` · El disco no recibe el archivo: faltaban la respuesta de la API y la entrada en el registro del servidor) quedó cubierto con `An_upload_the_disk_does_not_take_is_answered_as_a_failure_of_the_server_and_written_down`, todos con las pruebas que nombra su renglón. Los dos que dejó la quinta (`adjuntos` · Dos servidores sobre la misma carpeta de datos y `pantallas-genericas` · Descartar mientras nada más puede enviarse) quedaron cubiertos al ampliarse sus pruebas.

## Cubiertos con salvedad

Quedan como `cubierto` porque cada THEN y cada AND lo comprueba una prueba, pero por un camino que conviene tener a la vista:

- **adjuntos · El disco no recibe el archivo.** La entrada del registro se reconoce por su nivel (error) y por nombrar la ruta de adjuntos, no por decir que la causa fue el disco; el disco que falla se imita borrando la carpeta de adjuntos, es decir, falla al crear el archivo. El fallo al vaciar lo escrito al disco (decisión 29, punto 1) no tiene prueba, y el `design.md` lo dice.
- **adjuntos · Nombre con caracteres que engañan.** Los rangos se prueban por sus dos extremos, no carácter por carácter (quedan sin caso propio U+202B a U+202D, U+2067, U+2068, U+2062, U+2063 y U+FFFA); la mitad suelta de un par se prueba en la regla del nombre, no con una subida, porque una petición no la puede llevar.
- **adjuntos · Marca de fin de índice dentro del comentario** y **Documento de oficina con algo añadido al final.** Se prueban en la regla del contenido (`AttachmentRules.HasContentOf`) con archivos armados a mano, no con una subida por la API; del segundo solo `docx`, que es lo que nombra el escenario.
- **adjuntos · Cien archivos en la vida del registro.** Los 100 se arman con 99 quitados y uno vigente; ninguno de los que suman está en espera (en espera van el que se rechaza y uno descartado antes, que no cuenta).
- **adjuntos · Dos servidores sobre la misma carpeta de datos.** "No escribe ni borra nada" se comprueba comparando la lista de archivos de la carpeta antes y después, no su contenido. La ruta de la carpeta en el mensaje se comprueba al tomar la carpeta con `DataFolder.Hold`; del segundo servidor que no arranca se comprueba el texto "Another server is already running", que sale del mismo mensaje.
- **pantallas-genericas · Comentar con una subida en curso.** "La última subida" se prueba con una sola subida en curso.
- **motor-de-documentos · La subida de un adjunto pasa de su tope.** El escenario dice "se rechaza por cuerpo demasiado grande, declare su tamaño o no". Las dos responden 413, pero la prueba fija dos códigos: `body_too_large` cuando declara su tamaño y `file_too_large` cuando no. Que no se lea lo que falta se mide llamando directo al receptor de subidas (`Uploads.ReceiveAsync`) con un cuerpo de 30 MB, no con una petición HTTP; para el cuerpo que declara su tamaño no se mide la lectura, se deduce del código.
- **adjuntos · El estado final se responde sin leer el archivo.** "Antes de leerlo" se comprueba por el orden de las respuestas (un archivo un byte sobre el tope recibe `final` y no `file_too_large`), no midiendo cuánto se leyó; y con un solo tamaño, 10 MB más un byte.
- **pantallas-genericas · El cursor tras quitar.** El escenario dice "con el teclado"; la prueba quita con un clic y comprueba que el cursor queda en el renglón "Adjunto quitado".
- **pantallas-genericas · El cursor no vuelve al renglón quitado.** La prueba comprueba que, publicado un comentario, el renglón quitado ya no tiene el cursor; no comprueba dónde quedó, ni que la lista de adjuntos se haya vuelto a pedir (lo da por hecho al publicar).
- **pantallas-genericas · Descartar un archivo de la caja falla.** El fallo se imita con la red caída; no hay caso con un rechazo del servidor.
- **pantallas-genericas · Recargar no borra lo que se ve.** Solo la petición de adjuntos se deja sin responder; la de la conversación responde enseguida, así que de ella se comprueba que sigue a la vista, no que aguante una respuesta lenta.
- **motor-de-documentos · Texto que la base no puede guardar.** Lo guardado se cuenta en tickets, roles, cuentas y bitácora; para la entrada no se cuentan sesiones, y para renombrar un rol solo se comprueba el rechazo.
- **permisos-por-modulo · Comentar sin ver, Comentar con alcance a los propios y Documento que no admite comentarios ni adjuntos.** El escenario dice "por la API" y el rechazo se comprueba en el servicio de roles (`db.Roles.CreateAsync`), no con una petición HTTP. Por HTTP hay pruebas de los rechazos hermanos (`update_without_read`, `invalid_scope`, `unknown_permission`), no de `comment_without_read`.
- **permisos-por-modulo · Ver sin comentar.** La descarga que hace la cuenta sin permiso de comentar es la de un adjunto del registro, no la del adjunto de un comentario; las dos salen por la misma ruta.
- **tickets-de-ti · Ticket cerrado.** Que no se ofrezca comentar, adjuntar ni quitar se comprueba en pantalla con el documento genérico de las pruebas de componentes; la prueba de navegador que cierra un ticket (e2e-t) no mira la caja de comentar ni la sección de adjuntos.
- **tickets-de-ti · Un técnico modifica y ve el historial.** Que se le ofrezca editar, cambiar el estado y asignar sale de los permisos del rol de fábrica más la prueba de componentes genérica; en el navegador esas acciones las recorre el administrador (e2e-t), no el técnico.
- **comentarios · Comentarios de un registro ajeno** y **adjuntos · Adjuntar a un registro ajeno.** El "igual que para un registro que no existe" se comprueba por estado y código (`404`, `not_found`); la comparación del cuerpo entero se hace en publicar un comentario y en descargar un adjunto.
- **bitacora-de-cambios · Comentario en la bitácora y Adjunto quitado.** El quién se comprueba como "la misma cuenta en los cuatro movimientos del registro", el alta incluida, no contra el identificador de la cuenta; el cuándo, como un instante a menos de un segundo del reloj del servidor y posterior al del movimiento anterior.

Tercera pasada: 2026-12-02, sobre las specs y las pruebas como quedaron tras la decisión 28 del `design.md`. Se releyeron `AttachmentsTests`, `AttachmentRulesTests`, `OrderedClockTests` y `conversation.test.tsx`; `OrderedClockTests` no se cita porque ningún escenario depende de él de forma directa.

Cuarta pasada: 2026-12-02, solo sobre `adjuntos` · El disco no recibe el archivo, tras agregarse su prueba por la API. Pasa de parcial a cubierto.

Quinta pasada: 2026-12-02, sobre las specs y las pruebas como quedaron tras la decisión 29 del `design.md`. Se leyeron `AttachmentFailureTests` (nuevo) y lo que cambió en `AttachmentsTests`, `AttachmentRulesTests` y `conversation.test.tsx`. Seis escenarios nuevos (dos de `adjuntos`, cuatro de `pantallas-genericas`) y tres vueltos a juzgar: 170 en total, 168 cubiertos, 2 parciales. `pantallas-genericas` · Descartar mientras nada más puede enviarse pasa de cubierto a parcial porque su texto cambió y la prueba no pulsa los botones ni mira el cursor. Las tres pruebas de **AF** (`A_file_discarded_while_its_internal_note_is_published_is_removed_as_of_an_internal_note`, `A_connection_cut_while_an_attachment_is_confirmed_leaves_its_file_with_its_row`, `An_attachment_the_base_refuses_to_confirm_leaves_neither_row_nor_file`) comprueban los puntos 15 y 16 de la decisión 27, que no tienen escenario propio en las specs: no cambian ningún veredicto ni quitan ninguna salvedad. Los botones que antes se comprobaban con `disabled` se comprueban ahora con `aria-disabled`; los renglones que lo citan siguen valiendo.

Sexta pasada: 2026-12-02, solo sobre los dos parciales de la quinta, tras ampliarse `The_data_folder_is_of_one_server_at_a_time` (arranca un segundo servidor y compara la carpeta antes y después) y `while a file left waiting is being discarded nothing else of the box can be sent` (pulsa los otros botones durante el descarte y mira el cursor). Los dos pasan de parcial a cubierto: 170 de 170.
