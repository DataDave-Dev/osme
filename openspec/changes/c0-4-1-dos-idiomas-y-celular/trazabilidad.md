# Trazabilidad escenario → prueba · dos idiomas y celular

Fecha: 2026-12-26 · Commit revisado: `7bc089f` (rama `feat/c0-4-1-cierre`) · Hecha por un agente distinto del que construyó · Pide: [proceso de calidad](../../../documents/proceso/calidad.md), criterio 4

De los **115 escenarios** de las ocho specs, **los 115 quedan cubiertos: ninguno parcial y ninguno sin cubrir**. **El criterio 4 se cumple** en este commit.

| Spec | Escenarios | Cubierto | Parcial | Sin cubrir |
|---|---|---|---|---|
| bitacora-de-cambios | 17 | 17 | 0 | 0 |
| catalogos | 13 | 13 | 0 | 0 |
| interfaz-adaptable | 15 | 15 | 0 | 0 |
| motor-de-documentos | 3 | 3 | 0 | 0 |
| pantallas-genericas | 20 | 20 | 0 | 0 |
| permisos-por-modulo | 17 | 17 | 0 | 0 |
| primer-arranque | 9 | 9 | 0 | 0 |
| traducciones | 21 | 21 | 0 | 0 |
| **Total** | **115** | **115** | **0** | **0** |

El veredicto sale de leer las specs como están hoy y el cuerpo de cada prueba, no su nombre, ni lo que dice `tasks.md`. `cubierto`: cada THEN y cada AND lo afirma alguna prueba nombrada. `parcial`: se dice qué línea no se afirma, o qué parte del WHEN nadie ejercita. `sin cubrir`: ninguna prueba lo ejercita. **Las pruebas no se corrieron para este documento**: dice qué comprueban, no que pasen. La lista de lo que falta y las salvedades están al final.

Rutas: servidor en `tests/Osme.Tests/` (contra Postgres real), componentes en `src/web/src/`, navegador en `src/web/e2e/`. Abreviaturas: **CLA** `ChangeLogApiTests`, **CLX** `ChangeLogXlsxTests`, **CLT** `ChangeLogTranslationTests`, **CT** `CatalogTranslationTests`, **CS** `CatalogStoreTests`, **CA** `CatalogApiTests`, **CD** `CatalogDeclarationTests`, **TP** `TicketPriorityTests`, **TK** `TicketAttentionTests`, **API** `ApiTests`, **RT** `RoleTranslationTests`, **RA** `RolesApiTests`, **R** `RolesTests`, **PC** `PermissionCatalogTests`, **CV** `ConversationDeclarationTests`, **SE** `SessionApiTests`, **TA** `TranslationApiTests`, **TR** `TranslationResolverTests`, **TT** `TranslationTests`, **PL** `PackageLogoTests`, **PK** `PackageLoaderTests`, **DU** `DocumentUpdateTests`; **acc** `access.test.tsx`, **shl** `shell.test.tsx`, **scr** `screens.test.tsx`, **chl** `changelog.test.tsx`, **adm** `admin.test.tsx`, **lng** `language.test.tsx`, **cnv** `conversation.test.tsx`, **tra** `translations.test.tsx`, **fmt** `format.test.tsx`, **dat** `date-picker.test.tsx`, **lnt** `lint.test.ts` (en `src/web/`); **e2e-l** `e2e/language-and-phone.spec.ts`, **e2e-a** `e2e/access.spec.ts`, **e2e-t** `e2e/ticket.spec.ts`.

## bitacora-de-cambios (17 escenarios)

| Requisito | Escenario | Prueba | Cobertura | Qué falta |
|---|---|---|---|---|
| La vista Bitácora muestra los cambios de todos los documentos | Consultar la bitácora | CLA › `The_change_log_view_shows_the_changes_of_every_document_newest_first`; chl › `whoever has the view finds the change log in the navigation and sees the changes of every document` | cubierto | — (salvedad 1) |
| | Consultar la bitácora en inglés | CLT › `The_change_log_is_told_in_the_requested_language` (documentos, campos, estado y prioridad en inglés; "Impresora sin tóner" tal cual) | cubierto | — |
| | Nombre de un valor de fábrica en la bitácora | CLT › `The_name_of_a_factory_value_is_told_in_the_requested_language_until_the_customer_renames_it` (en los dos idiomas: Critical / Crítica; el renombrado, de "Alta" a "Para hoy" igual en ambos) | cubierto | — |
| | Filtrar por documento y fechas | CLA › `The_view_shows_the_hundred_newest_and_filters_by_document_and_dates_and_the_export_brings_everything_that_matches`; chl › `the filters ask the server for one document and for a range of whole days` | cubierto | — (salvedad 2) |
| | Cambios de un documento que la cuenta no puede leer | CLA › `Whoever_has_the_view_sees_the_changes_of_documents_they_cannot_read` | cubierto | — |
| | Cuenta sin la vista | chl › `without the view the change log is neither in the navigation nor at its address`; CLA › `Without_the_view_neither_the_change_log_nor_its_export_are_delivered` | cubierto | — |
| La bitácora se exporta a Excel y a CSV con permiso propio | Exportar con permiso | CLA › `The_export_is_a_csv_with_one_row_per_changed_field_that_keeps_the_accents`; CLT › `The_csv_comes_in_the_language_and_the_time_zone_asked_for` (`bitacora-….csv` y encabezados en español) | cubierto | — |
| | Exportar en inglés y en la zona horaria del navegador | CLT › `The_csv_comes_in_the_language_and_the_time_zone_asked_for`; CLT › `The_workbook_comes_in_the_language_and_the_time_zone_asked_for` (nombre, título, filtros, encabezados, acción, instantes y zona en el encabezado) | cubierto | — |
| | Zona horaria desconocida al exportar usa la del servidor | CLT › `A_time_zone_nobody_knows_is_the_one_of_the_server` (vacía, inexistente, y nombres que no son de la lista, como `UTC-11`, `localtime` o `posix/America/Tijuana`) | cubierto | — (salvedad 3) |
| | Exportar con filtros y más de 100 cambios | CLA › `The_view_shows_the_hundred_newest_…` | cubierto | — |
| | Vista sin permiso de exportar | chl › `exporting is offered only to whoever has that permission`; CLA › `The_view_without_the_permission_to_export_delivers_no_file` | cubierto | — |
| | Valor que parece fórmula | CLA › `A_value_that_looks_like_a_formula_is_written_as_text` | cubierto | — |
| | Fórmula escondida detrás de un punto y coma | CLA › `A_value_that_would_be_a_formula_once_split_is_written_as_text` (punto y coma, tabulador y saltos de línea; con espacios y comillas en medio) | cubierto | — (salvedad 4) |
| | Exportar a Excel | CLX › `The_sheet_has_a_title_what_was_filtered_the_headers_and_one_row_per_changed_field_newest_first`; CLX › `The_export_is_a_workbook_a_spreadsheet_opens_with_its_parts_in_place` | cubierto | — |
| | Valor que parece fórmula en el libro de Excel | CLX › `A_value_that_looks_like_a_formula_is_a_text_cell_never_a_formula` | cubierto | — |
| | Excel con filtros y más de 100 cambios | CLX › `The_workbook_brings_everything_that_matches_the_filters_with_no_cap` | cubierto | — |
| | Excel sin permiso de exportar | CLX › `Without_the_permission_to_export_there_is_no_workbook` | cubierto | — (salvedad 5) |

## catalogos (13 escenarios)

| Requisito | Escenario | Prueba | Cobertura | Qué falta |
|---|---|---|---|---|
| Un paquete trae valores de fábrica, y el cliente los edita | Primera carga | CS › `The_first_load_creates_the_factory_values_in_order_active_and_one_of_them_default`; TP › `A_new_installation_has_the_four_priorities_in_order_with_their_tones_and_medium_as_default` | cubierto | — |
| | Valor de fábrica intacto pedido en español y en inglés | CT › `Factory_catalog_values_translate_while_not_renamed_and_keep_client_name_once_renamed` (pasos 1 a 4); e2e-l › `the language changes from the menu of the account, everywhere but in what people wrote` | cubierto | — |
| | Editar el tono en inglés no marca el valor como renombrado | CT › la misma, paso 5 (el tono nuevo se lee; en español sigue "Baja") | cubierto | — |
| | Un valor de fábrica renombrado sobrevive al reinicio y se ve igual en todo idioma | CS › `A_second_start_creates_nothing_again_and_writes_nothing_over_what_the_customer_changed`; CT › la misma, paso 7 (en los dos idiomas) | cubierto | — (salvedad 6) |
| | Nombre de fábrica en otro idioma no puede repetirse mientras siga intacto | CT › la misma, paso 6 (422 `name_taken`; siguen siendo cuatro valores) | cubierto | — |
| | Un valor de fábrica desactivado no regresa | CS › `A_second_start_creates_nothing_again_…` | cubierto | — (salvedad 6) |
| | Un valor de fábrica intacto | CS › la misma (tono); CA › `A_factory_value_that_only_changes_place_is_not_marked_as_renamed` (lugar) | cubierto | — |
| | Valor de fábrica nuevo con un nombre que el cliente ya usa | CS › `A_new_factory_value_whose_name_the_customer_already_uses_is_not_created_and_the_log_says_so` | cubierto | — |
| | Valor de fábrica nuevo con un nombre ya usado en otro idioma | CT › `A_factory_value_whose_name_in_another_language_is_taken_is_not_created_and_the_log_says_so` (siguen cuatro valores, el del cliente se llama igual, y el registro nombra `itdesk.priority.high` y dice que ya existe) | cubierto | — (salvedad 25) |
| | Valor de fábrica nuevo sin choque | CS › `A_new_factory_value_of_a_later_version_is_created_last_and_the_default_stays` | cubierto | — |
| | Dos servidores arrancan a la vez | CS › `Two_servers_that_load_the_catalog_at_once_create_each_factory_value_once` | cubierto | — |
| | Catálogo sin predeterminado de fábrica | CD › `A_package_with_a_badly_declared_catalog_does_not_load_and_the_log_names_it_its_catalog_and_why`; CD › `A_badly_declared_catalog_or_reference_is_refused_saying_why` | cubierto | — (salvedad 7) |
| | Cuenta sin permiso no recibe valores traducidos del catálogo | CT › `Whoever_has_nothing_to_do_with_a_catalog_receives_none_of_its_values_in_any_language` (en español y en inglés, sin datos) | cubierto | — |

## interfaz-adaptable (15 escenarios)

| Requisito | Escenario | Prueba | Cobertura | Qué falta |
|---|---|---|---|---|
| Toda pantalla del sistema funciona desde 320 px de ancho sin desbordar | Atender un ticket de principio a fin en pantalla de celular | e2e-l › `a technician signs in from a phone and attends a ticket from start to end` (320 y 390 px; siete pantallas medidas) | cubierto | — (salvedad 8) |
| | Pantallas de administración y bitácora a 320 px | e2e-l › `every screen fits, with its lists as cards with labels on a phone and as tables from there on`; e2e-l › `from a small phone an administrator filters and exports the change log, and edits a value and a role`; e2e-l › `a catalog is put in order from a small phone, with the cursor kept and the move said` | cubierto | — (salvedad 9) |
| En pantalla de celular la navegación se abre como cajón superpuesto | Abrir la navegación y cambiar de pantalla en celular | e2e-l › `on a phone the navigation is a drawer that searches, closes and gives the cursor back` (la lista exacta de opciones, buscar, elegir y que se cierre) | cubierto | — |
| | Cerrar el cajón con Escape o tocando fuera | e2e-l › la misma; shl › `the drawer takes the cursor and leaves the rest out of reach; Escape closes it and gives the cursor back` | cubierto | — |
| | Volver atrás con el cajón abierto | e2e-l › la misma; shl › `going back closes the drawer and stays on the screen` | cubierto | — |
| | Recargar la página con el cajón abierto | e2e-l › la misma (recarga en Usuarios: el cajón está cerrado, y el primer "atrás" lleva a Tickets); shl › `loading the page again with the drawer open does not leave a going back that does nothing` | cubierto | — |
| | Teclado dentro del cajón | e2e-l › la misma (14 veces Tab, y la pantalla de atrás no se desplaza); shl › `the drawer takes the cursor and leaves the rest out of reach; …` | cubierto | — |
| | Cuenta sin permiso en el cajón móvil | e2e-l › `a technician signs in from a phone …` (Tickets sí; Usuarios, Roles, Ajustes de acceso y Bitácora no); shl › `the drawer has only what the account may see` | cubierto | — (salvedad 10) |
| En pantalla de celular las listas se muestran como tarjetas apiladas | Lista de tickets en celular | e2e-l › `every screen fits, …` (390 px); e2e-l › `a technician signs in from a phone …` (se abre por su enlace) | cubierto | — (salvedad 11) |
| | Lista de un catálogo en celular | e2e-l › `every screen fits, …` (320 px, alto de los botones); e2e-l › `a catalog is put in order from a small phone, …` (foco y anuncio) | cubierto | — |
| | Pasar a pantalla ancha mantiene la tabla | e2e-l › `every screen fits, …` (768 y 1440 px) | cubierto | — (salvedad 12) |
| El campo de fecha se usa completo con teclado y en celular | Elegir un día con el teclado | dat › `the calendar is used from the keyboard: it takes the cursor, the arrows move it and Enter chooses`; e2e-l › `the calendar of a date fits wherever its field is, and is used by touch and by keyboard` | cubierto | — |
| | Calendario en cualquier ancho | e2e-l › la misma (Desde y Hasta en siete anchos, de 320 a 1440; 44 px en celular) | cubierto | — |
| | Fecha que no existe o no cabe en el rango | dat › `a date that does not exist is told and not erased, and is no longer the one that filters`; dat › `a date out of range says which ones can be chosen, and counts as soon as it fits` (antes del inicio y después del fin); dat › `a date that is wrong is cleared from the calendar` | cubierto | — (salvedades 13 y 21) |
| | Fecha que solo existe en el otro idioma | dat › `what is no date in a language and is one in the other counts when it changes to that one` (12/31/2026) | cubierto | — (salvedad 21) |

## motor-de-documentos (3 escenarios)

| Requisito | Escenario | Prueba | Cobertura | Qué falta |
|---|---|---|---|---|
| El servidor publica la descripción de cada documento | Pedir la descripción de un documento existente | TA › `A_document_is_described_whole_in_spanish` (todos los campos y estados); TK › `The_ticket_declares_its_four_states_its_transitions_the_solution_and_who_it_is_assigned_to` (transiciones); API › `Publishes_the_description_of_a_document` (tipo y obligatorio) | cubierto | — |
| | Pedir la descripción de un documento en inglés | TA › `A_document_is_described_whole_in_english_keeping_its_internal_keys` | cubierto | — |
| | Pedir la descripción de un documento que no existe | API › `What_does_not_exist_is_not_found_and_reveals_nothing` | cubierto | — |

## pantallas-genericas (20 escenarios)

| Requisito | Escenario | Prueba | Cobertura | Qué falta |
|---|---|---|---|---|
| La lista de un documento se dibuja a partir de su descripción | Lista con registros | scr › `the list shows the records in the order received, with the columns of the description`; e2e-t › `a ticket raised in the browser opens its detail, and shows up on top of the list` | cubierto | — (salvedad 1) |
| | Lista con registros en celular | e2e-l › `every screen fits, …` (320 y 390 px); scr › `the list shows the records in the order received, …` (el orden) | cubierto | — (salvedades 1 y 11) |
| | Lista vacía | scr › `an empty list says so and offers to create the first one` | cubierto | — (salvedad 1) |
| | El servidor no responde | scr › `when the server does not answer the list says so and retries on request` | cubierto | — (salvedad 1) |
| Las pantallas sin sesión dicen a qué se entra | Entrada con empresa | acc › `the sign-in screen says which company is entered, with the logo of the module, a welcome and the licence`; acc › `nobody signed in shows the sign-in screen and nothing else` (el panel); acc › `the sign-in screen goes to English whole, with the company as it was named and what was typed` (el selector) | cubierto | — |
| | Cambiar el idioma en la pantalla de entrada | acc › `the sign-in screen goes to English whole, …` (rótulo del módulo, bienvenida, etiquetas, botón y "Acme") | cubierto | — |
| | Módulo sin logo | acc › `when the module brings no logo the screens before a session show the one of OSME` | cubierto | — |
| | Mostrar la contraseña | acc › `the password of the sign-in can be shown and hidden again, and only there` | cubierto | — |
| | Alta inicial | acc › `the initial setup and the temporary password carry the same half, without the welcome of the sign-in`; acc › `the initial setup offers the language and names no company; changing it in a step keeps what was typed`; acc › `the password of the sign-in can be shown …` | cubierto | — |
| | Cambio obligatorio de contraseña | acc › `the initial setup and the temporary password carry the same half, …`; acc › `whoever must change the password is offered the language, and changing it keeps what was typed` | cubierto | — |
| | Logo pedido sin sesión | PL › `A_logo_is_served_without_a_session_because_the_sign_in_screen_shows_it`; PL › `A_package_serves_its_two_logos_as_images_that_cannot_run_scripts` | cubierto | — |
| | Lista de paquetes sin sesión | PL › `Without_a_session_nothing_else_of_the_packages_is_served`; TA › `Packages_and_permissions_are_delivered_in_the_requested_language` (401 y sin datos) | cubierto | — |
| La cuenta se maneja desde un menú en la barra superior | Abrir el menú de cuenta | shl › `the name of the account opens its menu: who it is, changing the password and leaving`; shl › `the language in sight is marked in the menu of the account, and choosing one leaves the cursor on its button` | cubierto | — |
| | Cambiar de idioma desde el menú de cuenta | shl › `account menu switches language and updates screen without signing out`; e2e-l › `the language changes from the menu of the account, …` | cubierto | — |
| | Cerrar con Escape | shl › `the name of the account opens its menu: …` | cubierto | — |
| | Cerrar al hacer clic fuera | shl › la misma | cubierto | — |
| | Salir desde el menú | shl › `leaving goes to the sign-in screen` | cubierto | — |
| El buscador de opciones está en la barra superior | Buscar una opción | shl › `the search leaves in sight only the options that match, whatever the case and the accents` | cubierto | — (salvedad 1) |
| | Buscar con la navegación oculta | shl › `the sidebar hides and comes back with its button, and the browser remembers it` | cubierto | — |
| | Buscar dentro del cajón en celular | e2e-l › `on a phone the navigation is a drawer …` ("usu" deja solo Usuarios); shl › `what was searched is gone the next time the drawer opens` | cubierto | — (salvedad 1) |

## permisos-por-modulo (17 escenarios)

| Requisito | Escenario | Prueba | Cobertura | Qué falta |
|---|---|---|---|---|
| Las vistas que se pueden conceder salen de los paquetes cargados | Catálogo con un módulo cargado | RA › `The_catalog_offers_the_views_of_the_core_and_each_document_of_the_loaded_packages_with_its_actions`; adm › `the permissions are drawn from the catalog, and marking create marks seeing the own ones`; adm › `a document that takes a conversation offers the permission to comment, which marks seeing the own ones`; adm › `marking change or history marks seeing the own ones, and not seeing takes both away`; adm › `marking the export of the change log marks its view, and taking the view away takes the export` | cubierto | — (salvedad 1) |
| | Catálogo de permisos pedido en inglés | TA › `Packages_and_permissions_are_delivered_in_the_requested_language` (IT Desk, Priority, Ticket) | cubierto | — |
| | Documento que no admite comentarios ni adjuntos | CV › `The_catalog_the_role_editor_is_drawn_from_offers_commenting_only_where_there_is_something_to_comment`; adm › `a document that takes a conversation offers …` (el documento sin "Comentar"); CV › `A_role_does_not_keep_commenting_without_reading_nor_with_the_scope_of_ones_own_nor_on_a_document_that_takes_neither` | cubierto | — (salvedad 14) |
| | Un documento nuevo aparece sin tocar la interfaz | PC › `A_new_document_shows_up_in_the_catalog_just_by_loading_its_package`; adm › `a document added to the catalog shows up in the editor without touching the interface` | cubierto | — |
| | Quien no tiene la vista pide el catálogo | RA › `Without_the_Roles_view_nothing_of_roles_answers_and_nothing_changes` | cubierto | — |
| Un paquete trae roles de fábrica, y el cliente los edita | Primera carga de un módulo | RA › `The_list_of_roles_shows_the_administrator_with_everything_and_the_factory_roles`; R › `The_first_load_of_a_package_creates_its_factory_roles_ready_to_assign` | cubierto | — |
| | Roles de fábrica intactos pedidos en español y en inglés | RT › `Factory_and_system_roles_translate_while_not_renamed_and_keep_client_name_once_renamed` (pasos 1 a 3); RT › `The_roles_of_whoever_is_inside_come_in_the_order_of_the_names_that_are_shown` (la sesión, en los dos idiomas); en español, RA › `The_list_of_roles_shows_…` y SE › `The_right_username_and_password_get_in_and_the_answer_names_the_account_and_its_roles` | cubierto | — |
| | Editar permisos en inglés no marca el rol como renombrado | RT › la misma, paso 4 (los permisos nuevos se leen; en español sigue "Técnico de sistemas") | cubierto | — |
| | Un rol de fábrica renombrado conserva el nombre del cliente en todo idioma | RT › la misma, pasos 6 y 7 (en los dos idiomas; el nombre repetido se rechaza) | cubierto | — |
| | Nombre de fábrica en otro idioma no puede repetirse mientras siga intacto | RT › la misma, paso 5 (422 `taken`) | cubierto | — (salvedad 15) |
| | Nadie más se llama como el rol de administrador | RT › `No_other_role_takes_the_name_of_the_administrator_in_any_language` | cubierto | — (salvedad 15) |
| | Rol del cliente que ya se llamaba como la traducción de uno de fábrica | RT › `A_role_of_the_customer_named_like_a_factory_one_that_came_later_can_still_be_edited` (el permiso nuevo, y "Requester" en la respuesta y en la base) | cubierto | — |
| | Rol de fábrica nuevo con un nombre ya usado en otro idioma | RT › `A_factory_role_whose_name_in_another_language_is_taken_arrives_with_its_package_in_brackets` ("Solicitante (itdesk)" en los dos idiomas; el registro lo dice, con el motivo) | cubierto | — |
| | Instalación anterior con un rol de fábrica renombrado | RT › `An_installation_of_before_tells_once_which_factory_roles_the_customer_had_renamed` ("Mesa de ayuda" en los dos idiomas; los demás traducidos; la etiqueta corregida después) | cubierto | — |
| | Un rol de fábrica editado sobrevive al reinicio | R › `An_edited_factory_role_survives_a_restart_and_no_second_one_appears` | cubierto | — (salvedad 6) |
| | Un rol de fábrica desactivado no regresa | R › `A_deactivated_factory_role_does_not_come_back` | cubierto | — (salvedad 6) |
| | Rol de fábrica sobre un documento ajeno | PC › `A_package_with_a_badly_declared_factory_role_does_not_load_and_the_log_says_why` | cubierto | — |

## primer-arranque (9 escenarios)

| Requisito | Escenario | Prueba | Cobertura | Qué falta |
|---|---|---|---|---|
| El alta inicial se llena en cuatro pasos | Primer paso | acc › `the setup is asked in four steps, one at a time, and says which one is being filled` | cubierto | — (salvedad 1) |
| | Avanzar al paso siguiente | acc › la misma | cubierto | — |
| | Lector de pantalla en pantalla angosta conoce los pasos hechos | e2e-a › `from an empty installation to a requester who only sees their own tickets` (tercer paso a 819 y a 320 px: la lista no se ve y el resumen está); acc › `the initial setup says the step in sight and those already done, for whoever does not see the list` | cubierto | — (salvedades 1 y 16) |
| | Avanzar sin un dato obligatorio | acc › `a step is not left with something required empty: it says which, takes the cursor there and sends nothing`; e2e-a › la misma | cubierto | — (salvedad 1) |
| | El dato opcional no frena | acc › `a step is not left with something required empty: …` | cubierto | — |
| | Avanzar no juzga el formato | acc › `going on judges nothing but what is empty, and going back asks for nothing` | cubierto | — |
| | Retroceder conserva lo escrito | acc › `going back keeps what was typed in every step` | cubierto | — |
| | Retroceder con un obligatorio vacío | acc › `going on judges nothing but what is empty, …` | cubierto | — |
| | El cursor al cambiar de paso | acc › `changing of step, forward or back, leaves the cursor in the first field of the step that arrives` | cubierto | — |

## traducciones (21 escenarios)

| Requisito | Escenario | Prueba | Cobertura | Qué falta |
|---|---|---|---|---|
| La persona elige español o inglés antes y después de iniciar sesión | Navegador en inglés la primera vez | e2e-l › `the entrance speaks the language of the browser, and Spanish when it is neither of the two`; tra › `detects browser language and falls back to Spanish` | cubierto | — |
| | Navegador en otro idioma cae a español | las mismas (`fr-FR`) | cubierto | — |
| | Cambiar de idioma antes de entrar conserva lo escrito | e2e-l › `changing the language keeps what was typed, words what is missing and is remembered`; acc › `the initial setup offers the language and names no company; …`; lng › `the entrance words again, in the new language, what it had said of a sign-in` | cubierto | — |
| | Cambiar de idioma dentro de la aplicación | e2e-l › `the language changes from the menu of the account, everywhere but in what people wrote` (de inmediato, y al recargar sigue en inglés y con la sesión) | cubierto | — (salvedad 17) |
| | Cambiar de idioma con un aviso a la vista | lng › `a form that was not saved says it in the new language`; lng › `what was done to an account, and why it was refused, are said in the new language`; lng › `the detail words again why a change was refused, with the label of the field`; lng › `a catalog words again a move, naming the value as it is called now, and why an action was refused` | cubierto | — |
| | Cambiar de idioma con una acción a medias que otra persona ya resolvió | lng › `an action half done goes with the version it was opened on, so what somebody else saved meanwhile is not written over` (se envía lo escrito con la versión de cuando se abrió, y sale el aviso); DU › `The_second_to_save_over_an_old_version_is_refused_and_the_first_change_stays` (contra la base) | cubierto | — (salvedad 22) |
| | Guardar justo después de cambiar de idioma | lng › `what was asked for before saving and arrives after it is asked for again, and does not undo what is in sight`; lng › `what was read before saving does not win over what was saved when both answers arrive together, …` (las dos respuestas casi a la vez) | cubierto | — (salvedad 23) |
| | Otra persona quita un rol o un permiso mientras la pantalla está abierta | lng › `a role somebody else took away from an account is not given back by whoever had it open`; lng › `a permission somebody else took away from a role is not given back, and what the person marked stays` | cubierto | — |
| | Nombre de fábrica al editarlo en otro idioma | lng › `editing a value of a catalog, its name follows the language and is not sent as if it had been changed` ("Baja" pasa a "Low"; solo se envían las notas) | cubierto | — |
| | Dos pestañas en idiomas distintos | lng › `a page keeps its language although another tab changes it or nothing can be remembered` (tras el aviso del navegador: la pantalla sigue en inglés, la siguiente también, y todo lo que pide va en inglés); e2e-l › `the language changes from the menu of the account, …` (al recargar toma el idioma recordado) | cubierto | — (salvedad 24) |
| | El contenido capturado por personas no se traduce | e2e-l › `the language changes from the menu of the account, …` (título, descripción y comentario tal cual, entre etiquetas y acciones en inglés) | cubierto | — |
| | Mensaje de rechazo en el idioma elegido | e2e-l › la misma (frases completas de validación); scr › `a refusal for lack of permission is said in the language in sight, without its code`; scr › `a permission lost with the form open is said in the language in sight, and what was typed stays` | cubierto | — |
| Cada paquete aporta sus propias traducciones y existe respaldo cuando falta una | Un paquete nuevo se ve en inglés sin tocar el núcleo ni la interfaz | TA › `A_new_package_with_its_texts_is_seen_in_english_without_touching_the_core` | cubierto | — |
| | Paquete de terceros con un solo idioma | TA › `A_package_only_in_english_is_seen_in_english_by_whoever_uses_spanish_and_the_rest_in_spanish` | cubierto | — |
| | Paquete sin traducciones usa el texto declarado | TR › `Package_without_locales_returns_declared_text`; PL › `The_list_of_packages_says_the_visible_name_of_each_and_whether_it_has_a_logo` | cubierto | — (salvedad 18) |
| | Paquete con un archivo de traducciones ilegible | PK › `Skips_and_logs_a_package_whose_texts_cannot_be_read_and_loads_the_rest` (cargan el núcleo, `anglo` y `polyglot`; el registro nombra `garbled`, su archivo y la línea) | cubierto | — |
| | Lista de paquetes en el idioma pedido exige sesión | TA › `Packages_and_permissions_are_delivered_in_the_requested_language` (401 y sin datos, en los dos idiomas); PL › `Without_a_session_nothing_else_of_the_packages_is_served` (`unauthenticated`) | cubierto | — |
| Fechas y números siguen el formato del idioma elegido | Fecha y cifra en español y en inglés | cnv › `the size and the date of a file go to the format of the language, and stay the same instant` (1,5 KB pasa a 1.5 KB en pantalla); fmt › `a date takes the order of the language, and both say the same instant in the time zone of the browser`; fmt › `a number takes the separators of the language` | cubierto | — |
| Una verificación automática impide textos visibles sin traducir | Todo traducido en español e inglés | TT › `Core_and_official_modules_have_complete_parity_and_declared_coverage_in_es_and_en`; tra › `es and en dictionaries have identical keys, non-empty values and matching placeholders`; tra › `no component in src/web/src contains hardcoded visible text outside translations` | cubierto | — (salvedad 19) |
| | Falta una traducción en un idioma | TT › `What_is_missing_in_a_language_is_named`; TT › `A_blank_text_and_a_lost_placeholder_are_named`; tra › `a text without translation is named with its language and its key` | cubierto | — |
| | Texto visible escrito fijo en una pantalla | lnt › `a fixed text between tags does not pass the lint, which points at the screen and the text` (entre etiquetas); tra › `a fixed text is named with its screen, wherever a person would read or hear it` (atributos y alternativas dentro de una expresión); lnt › `a screen worded by its keys passes the lint` y tra › `what is worded by its key, or is read by nobody, is no fixed text` (lo traducido pasa) | cubierto | — (salvedad 20) |

## Lo que queda por cubrir

**Sin cubrir (0)**

Ninguno.

**Parciales (0)**

Ninguno.

Que haya prueba no quiere decir que pase: eso lo dicen las corridas anotadas en `tasks.md`.

### Salvedades

Quedan como `cubierto` porque alguna prueba afirma cada THEN y cada AND, pero por un camino que conviene tener a la vista.

1. **"En el idioma activo."** En estos escenarios se afirma solo en español. El inglés se afirma en los recorridos que se citan y, para lo demás, por la paridad de los dos diccionarios.
2. **Filtrar por documento y fechas.** El servidor se comprueba por conteo; el documento junto con los dos límites de fecha a la vez solo se comprueba en lo que pide la interfaz.
3. **Zona horaria desconocida.** Se prueba con el CSV, no con el libro de Excel. Los dos la resuelven con la misma función.
4. **Fórmula detrás de un punto y coma.** Se prueba la función que escribe cada celda del CSV, no un archivo descargado.
5. **Excel sin permiso.** Se afirma el rechazo (403), no el cuerpo de la respuesta.
6. **"El servidor se reinicia."** Es una segunda carga sobre la misma base, no un proceso nuevo. Que un valor renombrado se vea igual en los dos idiomas se afirma sin reinicio de por medio; las dos mitades las cubren pruebas distintas.
7. **Catálogo sin predeterminado de fábrica.** Con la carga de un paquete solo se prueba el caso "ninguno"; "más de uno" se prueba en la regla de la declaración.
8. **Atender un ticket en celular.** El técnico entra a 320 px; a 390 px sigue con la misma sesión. La entrada se mide en los dos anchos en e2e-l › `the entrance fits from a small phone to a desk, in both languages`.
9. **Administración a 320 px.** La bitácora se filtra por documento, no por fechas, y se exporta en CSV.
10. **Cuenta sin permiso en el cajón.** "Prioridades" no está en la lista de lo que el técnico no debe ver. Se llega por dos pasos: el servidor no se la ofrece (TP › `A_technician_neither_sees_nor_runs_the_catalog_of_priorities`) y el cajón muestra solo lo que el servidor ofrece (shl).
11. **Tarjetas en celular.** Se afirma que cada dato lleva el rótulo de su columna, sin nombrar estado, prioridad ni fecha, y solo en el primer registro.
12. **Pasar a pantalla ancha.** El escenario dice 1024 px; se prueba a 768 y a 1440. Las listas tienen un solo corte de estilo, en 767 px.
13. **"La lista no se filtra por esa fecha."** Se afirma sobre el valor que entrega el campo, no sobre la lista de la bitácora. Que la lista pide lo que entrega el campo lo afirma chl con fechas válidas.
14. **Documento que no admite comentarios.** El escenario dice "por la API"; el rechazo de este permiso se comprueba en el servicio de roles que la API llama. Con una petición se comprueba el mismo rechazo con otro permiso que no existe (RA › `What_breaks_the_rules_of_a_role_is_refused_naming_the_field_and_what_it_is_about`).
15. **Nombre de rol repetido.** En las pruebas de idioma se afirma el código `taken`, no el campo. Que ese código señala el nombre lo afirma la misma prueba de RA de la salvedad 14, con otro rol.
16. **Resumen de pasos para el lector de pantalla.** Se afirma que el texto está en la página, no que un lector lo reciba. Se leyó el estilo: lo saca de la vista sin quitarlo del lector.
17. **Cambiar de idioma dentro de la aplicación.** Las etiquetas de las opciones de un campo en inglés se afirman en la API (TA), no en pantalla. "Vuelve a abrir más tarde" es recargar la página.
18. **Paquete sin traducciones.** Con un servidor en marcha solo se consulta en español; el inglés se prueba en la clase que traduce.
19. **Todo traducido.** TT recorre los paquetes que encuentre en `artifacts/packages` sin afirmar que TI interno esté entre ellos: con la carpeta vacía revisaría solo el núcleo y pasaría. La cobertura de lo declarado se salta `created_at`, `status` y `name`, que traduce el núcleo.
20. **Texto fijo.** La verificación son dos: el lint para el texto entre etiquetas y una prueba para los atributos y las expresiones. Cada una se prueba sobre fragmentos de ejemplo. El texto guardado antes en una variable, una lista o una función queda fuera por decisión escrita en la spec.
21. **"El motivo desaparece", "borra … el motivo".** Se afirma que el campo deja de estar marcado como inválido, no que el texto ya no esté. Se leyó el código: la marca y el texto salen del mismo dato.
22. **Acción a medias.** Se prueba con una transición que pide un campo, no con asignar. En la prueba de la interfaz el rechazo lo da un servidor simulado; que el de verdad no guarda encima lo afirma DU.
23. **Guardar justo después de cambiar de idioma.** Se prueba en la pantalla de un rol. Las demás cargan sus datos con la misma función, `useLoad`.
24. **Dos pestañas.** La otra pestaña se simula: se escribe lo que recuerda el navegador y se manda el aviso que él mandaría. "Hasta que se vuelva a abrir" es recargar la página.
25. **Valor del cliente que queda como estaba.** Se afirma su nombre y que sigue sin origen de fábrica, no su tono ni su lugar. Del motivo en el registro se busca que diga que ya existe, no el nombre en choque.

### Diferencias con `tasks.md`

Las cinco tareas que una revisión anterior señaló (2.3, 4.1, 6.1, 6.3 y 7.1) tienen su corrección anotada con fecha 2026-12-26, y las pruebas que describen esas correcciones están en este commit. Las demás tareas no se revisaron una por una. La **10.2** pide cero escenarios sin cubrir y cero parciales: es lo que hay en este commit.
