# Trazabilidad escenario → prueba · la prioridad se configura

Fecha: 2026-12-04 (segunda pasada, rehecha desde cero; **tercera pasada** el mismo día, de otro agente distinto, solo sobre tres escenarios de `catalogos`: ver "Tercera pasada" al final) · Hecha por agentes distintos del que construyó · Pide: [proceso de calidad](../../../documents/proceso/calidad.md), criterio 4

De los **110 escenarios** de las cinco specs (requisitos ADDED y MODIFIED), **108 quedan cubiertos, 1 parcial, ninguno sin cubrir y 1 solo se puede comprobar a la vista** (conteo de la tercera pasada; la segunda dejó 107 y 2). El veredicto sale de leer las specs como están hoy y el cuerpo de cada prueba, no su nombre, ni la pasada anterior de este archivo, ni lo que dice `tasks.md`: `completa` solo si cada THEN y cada AND lo afirma alguna prueba nombrada; `parcial` dice qué cláusula no se afirma. **Las pruebas no se corrieron para este documento**: dice qué comprueban, no que pasen. Los parciales, lo que solo se vio a la vista y las salvedades están reunidos al final.

Rutas: servidor en `tests/Osme.Tests/` (contra Postgres real), componentes en `src/web/src/`, navegador en `src/web/e2e/`. Abreviaturas: **CA** `CatalogApiTests`, **CD** `CatalogDeclarationTests`, **CS** `CatalogStoreTests`, **CM** `CatalogMigrationTests`, **TP** `TicketPriorityTests`, **TT** `TicketTests`, **DS** `DocumentStoreTests`, **API** `ApiTests`; **cat** `catalog.test.tsx`, **shl** `shell.test.tsx`, **adm** `admin.test.tsx`; **e2e-t** `e2e/ticket.spec.ts`.

Las pruebas de CA, CD, CS y CM corren sobre el paquete de prueba `shelf` (`tests/TestPackages/Shelf/`): catálogo `kind` (Small, Regular predeterminado, Big; máximo de nombre 20; tono y un campo propio `note`), un segundo catálogo `grade`, y documento `item` con una referencia obligatoria (`kind_id`, que reemplaza a `kind`) y otra opcional (`second_kind_id`). Roles: Keeper, Clerk (trabaja con items, nada sobre el catálogo), Visitor (solo ve items), Lister (solo ve el catálogo) y Adder (lo ve y da de alta). `shelf-old` (`ShelfOld/`) es el mismo paquete con la lista fija de antes. Paquetes que no deben cargar: `bad_shelf`, `staged_shelf`, `plain_shelf`, `own_shelf` (carpeta `bad-catalogs`) y `bad_plain` (carpeta `bad-documents`).

## catalogos (39 escenarios)

| Requisito | Escenario | Prueba | Cobertura | Qué falta |
|---|---|---|---|---|
| Un documento se declara catálogo y sus valores se administran como cualquier registro | Agregar un valor | CA › `A_new_value_is_born_active_last_and_not_default_whatever_is_sent` (activo, no predeterminado, lugar 4); CA › `Adding_a_value_stays_in_the_change_log_with_who_and_when` (una entrada `create`, con la cuenta y la hora); CS › `A_value_the_customer_adds_is_born_active_last_and_not_default` | completa | — |
| | Quien da de alta intenta nacer predeterminado | CA › `A_new_value_is_born_active_last_and_not_default_whatever_is_sent` (segunda alta, "Forced", con `is_default`, `position` e `is_active`: 422; la lista de campos señalados es exactamente `is_active`, `is_default` y `position`, cada uno con `unknown_field`; "Forced" no está después en la lista del catálogo) | completa (tercera pasada) | — (salvedad 9) |
| | Valor sin nombre | CA › `A_value_without_a_name_is_refused_and_nothing_is_stored` (ausente, nulo y vacío: `name` / `required`; siguen 3 filas en `shelf.kind`); CA › `A_name_over_the_maximum_of_the_catalog_or_empty_is_refused` (solo espacios) | completa | — |
| | Cuenta sin permiso sobre el catálogo | CA › `Whoever_can_create_the_document_gets_the_values_without_any_permission_on_the_catalog` (Clerk: lista, valor, historial y `/api/meta/shelf.kind` → 404); TP › `A_requester_chooses_a_priority_and_sees_it_in_the_ticket_without_seeing_the_catalog` (lista y valor → 404) | completa | — (salvedad 1) |
| | Catálogo que declara estados | CD › `A_package_with_a_badly_declared_catalog_does_not_load_and_the_log_names_it_its_catalog_and_why` (`staged_shelf`: no se carga; el aviso nombra `staged_shelf`, `Stage` y el motivo); CD › `A_badly_declared_catalog_or_reference_is_refused_saying_why` (`WithStates`, `WithComments`, `WithAttachments`) | completa | — (salvedad 2) |
| | Documento con registros que pasa a declararse catálogo | CA › `A_server_started_over_a_document_with_records_now_declared_a_catalog_leaves_its_package_out_and_says_so` (tabla `shelf.kind` creada a mano sin columnas de catálogo y con un registro; arranca el servidor completo con el paquete `shelf`: `/api/meta` responde 200 y no trae nada de `shelf.`; hay un aviso que contiene "shelf", "kind" y "already has records"; el registro sigue ahí); CS › `A_document_that_already_has_records_is_told_apart_when_it_is_declared_a_catalog` y CS › `A_plain_document_with_a_place_of_its_own_and_records_is_still_told_apart_when_declared_a_catalog` (la detección en el almacén) | completa (tercera pasada) | — (salvedad 10) |
| | Catálogo de más de cien valores | CA › `A_catalog_is_listed_whole_and_offered_whole_however_long_it_is` (153 en la lista y 153 para elegir; el último de la lista es "Extra 150") | completa | — (salvedad 3) |
| El nombre de un valor no se repite nunca dentro de su catálogo | Nombre repetido | CA › `A_name_the_catalog_already_has_is_refused_letter_case_and_spaces_aside` (`name` / `name_taken`; siguen tres valores); cat › `a name the catalog already has is said under the name, and what was typed stays` ("Ya existe un valor con ese nombre.") | completa | — |
| | Mayúsculas y espacios | CA › la misma teoría (`SMALL`, `  small  `); CA › `Renaming_a_value_to_the_name_of_another_is_refused_and_to_its_own_name_in_other_case_is_not` (renombrar a `BIG`) | completa | — |
| | Nombre de un valor desactivado | CA › `Refusing_the_name_of_a_deactivated_value_leaves_it_deactivated` (`name_taken`; Big sigue con `is_active` falso; tres valores); CA › `The_name_of_a_deactivated_value_is_still_taken` | completa | — |
| | Dos altas a la vez con el mismo nombre | CA › `Two_values_added_at_once_with_one_name_leave_a_single_one` (seis a la vez: una creada, las demás `name_taken`; lugares 1 a 4) | completa | — |
| | El nombre se guarda limpio | CA › `A_name_is_stored_without_the_spaces_around_and_with_single_ones_inside` | completa | — |
| | Nombre sobre el máximo | CA › `A_name_over_the_maximum_of_the_catalog_or_empty_is_refused` (21 caracteres: `too_long` con `maxLength` 20; 20 se acepta); TP › `A_priority_without_a_tone_is_born_neutral_and_its_name_takes_sixty_characters` | completa | — |
| | Nombre con caracteres que no se ven | CA › `A_name_with_characters_nobody_sees_is_refused` (siete casos: espacio de ancho cero U+200B, cambio de dirección U+202E, tabulador con campana U+0007, ZWJ U+200D, carácter de etiqueta U+E0061 fuera del plano básico, selector de variación U+FE0F y relleno U+3164: `name` / `invalid_format`; siguen tres valores) | **parcial** (tercera pasada) | El THEN y el AND se afirman en los siete casos. El WHEN nombra "ZWJ y ZWNJ": ningún caso envía ZWNJ (U+200C), en esta prueba ni en otra. Lo demás del WHEN tiene caso: control, formato, ZWJ, selector de variación, relleno, y uno fuera del plano básico. |
| | El mismo nombre escrito con marcas combinadas | CA › `A_name_written_with_combining_marks_is_the_same_name_as_the_one_written_whole` ("Crítica" y luego "Cri◌́tica": `name_taken`) | completa | — |
| Un valor no se borra: se desactiva y se reactiva | Desactivar un valor en uso | CA › `A_value_in_use_is_deactivated_and_the_records_that_have_it_keep_it` (inactivo; el registro lo sigue trayendo con nombre y tono); TP › `A_deactivated_priority_stays_in_the_tickets_that_have_it_and_is_offered_no_more` (en uso, y ya no sale entre los valores para elegir) | completa | — |
| | Reactivar | CA › `A_reactivated_value_is_offered_again_in_the_place_it_had` (para elegir: sin Small, y luego Small de nuevo primero); CA › `A_deactivated_value_is_reactivated_and_can_be_chosen_again` | completa | — |
| | Borrar por la API | CA › `There_is_no_way_to_delete_a_value_through_the_api` (404 o 405; siguen tres valores) | completa | — |
| | Ver sin modificar | CA › `An_action_asks_for_the_permission_to_modify_the_catalog_and_no_other` (Lister, `deactivate`: 403 `forbidden`; el valor sigue en versión 1 y activo) | completa | — |
| | Desactivar sobre una versión vieja | CA › `An_action_with_a_version_that_is_no_longer_the_one_of_the_value_is_a_conflict` (409 `conflict`; sigue activo, en su lugar y en la versión que tenía); cat › `deactivating a value somebody else changed says so, offers to reload and leaves it active` | completa | — |
| | Queda en la bitácora | CA › `Deactivating_and_reactivating_stay_in_the_change_log_with_who_did_it` (dos cambios de `is_active`); CA › `Deactivating_and_reactivating_say_in_the_log_who_and_when_each_time` (cuenta y hora en las dos entradas) | completa | — |
| Todo catálogo tiene exactamente un valor predeterminado, que no se desactiva | Cambiar el predeterminado | CA › `Making_another_value_the_default_leaves_a_single_one_and_both_changes_in_the_log` (un solo predeterminado; `is_default` No→Sí en uno y Sí→No en el otro) | completa | — |
| | Desactivar el predeterminado | CA › `The_default_cannot_be_deactivated` (409 `is_default`; sigue activo, predeterminado y en versión 1); cat › `an action the server refuses says why in words` ("Para desactivarlo, marca antes otro valor como predeterminado.") | completa | — |
| | Predeterminado desactivado | CA › `A_deactivated_value_cannot_be_made_the_default` (409 `inactive`; Regular sigue predeterminado) | completa | — |
| | Dos cambios de predeterminado a la vez | CA › `Two_changes_of_default_at_once_leave_exactly_one` | completa | — |
| | Un valor de fábrica se desactiva como cualquier otro | CA › `A_value_in_use_is_deactivated_and_the_records_that_have_it_keep_it` (Big, de fábrica y no predeterminado, queda inactivo); TP › `A_deactivated_priority_stays_…` (Crítica) | completa | — |
| Los valores de un catálogo llevan un orden que el cliente cambia | Subir un valor | CA › `Moving_a_value_up_swaps_it_with_the_one_before_and_both_stay_in_the_log` (el tercero queda segundo; orden Small, Big, Regular) | completa | — |
| | Subir el primero | CA › `The_first_does_not_go_up_nor_the_last_down` (versiones sin cambio; mismo orden) | completa | — |
| | El orden se respeta al elegir | CA › `The_values_a_field_offers_come_in_the_order_of_the_catalog_without_the_deactivated_ones` (tras subir Big: Big, Regular) | completa | — |
| | Dos movimientos a la vez | CA › `Two_moves_at_once_leave_every_value_in_a_place_of_its_own` (lugares 1, 2, 3) | completa | — |
| | Mover sin permiso de modificar | CA › `An_action_asks_for_the_permission_to_modify_the_catalog_and_no_other` (Lister, `move`: 403; el valor sigue en el lugar 3) | completa | — |
| Un paquete trae valores de fábrica, y el cliente los edita | Primera carga | CS › `The_first_load_creates_the_factory_values_in_order_active_and_one_of_them_default`; TP › `A_new_installation_has_the_four_priorities_in_order_with_their_tones_and_medium_as_default` | completa | — |
| | Un valor de fábrica renombrado sobrevive al reinicio | CS › `A_second_start_creates_nothing_again_and_writes_nothing_over_what_the_customer_changed` (sigue "Tiny", siguen tres valores, `is_renamed` verdadero); TP › `A_renamed_priority_shows_with_its_new_name_…` (`is_renamed`) | completa | — (salvedad 4) |
| | Un valor de fábrica desactivado no regresa | CS › la misma (Big sigue inactivo tras el segundo arranque) | completa | — (salvedad 4) |
| | Un valor de fábrica intacto | CS › la misma (cambio de tono: `is_renamed` falso); CA › `A_factory_value_that_only_changes_place_is_not_marked_as_renamed` (cambio de lugar) | completa | — |
| | Valor de fábrica nuevo con un nombre que el cliente ya usa | CS › `A_new_factory_value_whose_name_the_customer_already_uses_is_not_created_and_the_log_says_so` (un solo "Urgent", sin origen; aviso con `shelf.kind.urgent` y el nombre) | completa | — |
| | Valor de fábrica nuevo sin choque | CS › `A_new_factory_value_of_a_later_version_is_created_last_and_the_default_stays` (Huge activo en el lugar 4; Regular sigue predeterminado aunque el nuevo diga serlo) | completa | — |
| | Dos servidores arrancan a la vez | CS › `Two_servers_that_load_the_catalog_at_once_create_each_factory_value_once` (cuatro a la vez; tres valores) | completa | — |
| | Catálogo sin predeterminado de fábrica | CD › `A_package_with_a_badly_declared_catalog_does_not_load_…` (`plain_shelf`, ninguno: no se carga; el aviso nombra `plain_shelf` y `Sort`); CD › `A_badly_declared_catalog_or_reference_is_refused_saying_why` (`NoDefault`, `NoValues`, `TwoDefaults`) | completa | — (salvedad 2) |

## motor-de-documentos (25 escenarios)

| Requisito | Escenario | Prueba | Cobertura | Qué falta |
|---|---|---|---|---|
| Un campo puede apuntar a un valor de un catálogo | Apuntar a un valor activo | CA › `A_record_is_stored_with_an_active_value_and_shows_its_name_and_tone` (identificador, "Big", `danger`; también en la lista) | completa | — |
| | Apuntar a algo que no es un valor del catálogo | CA › `An_identifier_that_is_of_no_value_of_the_catalog_is_refused` (identificador ajeno y texto: `not_found_reference` en el campo; ningún item); CA › `The_identifier_of_a_record_of_another_document_is_refused` | completa | — |
| | Apuntar a un valor desactivado | CA › `A_record_refused_for_pointing_at_a_deactivated_value_stores_nothing` (`kind_id` / `inactive`; 0 items y 0 renglones de bitácora); CA › `A_deactivated_value_is_refused_in_a_new_record` | completa | — |
| | Campo obligatorio que llega vacío | CA › `A_required_reference_that_comes_empty_takes_the_default_and_an_optional_one_stays_empty` (ausente y nulo → "Regular"); CA › `Emptying_a_required_reference_in_an_edit_takes_the_default` | completa | — |
| | Campo obligatorio vacío sin predeterminado a la vista | CS › `A_required_reference_left_empty_is_refused_when_the_catalog_has_no_default_at_hand` (`kind_id` / `required`; 0 items) | completa | — (se fuerza quitando el predeterminado en la base; la carrera real no se reproduce) |
| | El valor guardado se desactiva | CA › `A_record_whose_value_was_deactivated_is_edited_without_touching_it_and_cannot_move_to_another_deactivated_one` (200; sigue "Big") | completa | — |
| | El valor guardado se renombra | CA › `A_record_shows_the_name_and_the_tone_its_value_has_now_and_its_log_the_name` ("Tiny"); TP › `A_renamed_priority_shows_with_its_new_name_in_the_tickets_that_had_it` | completa | — |
| | Valores para quien puede dar de alta | CA › `Whoever_can_create_the_document_gets_the_values_without_any_permission_on_the_catalog` (Clerk: 200 y tres valores); CA › `The_values_a_field_offers_come_in_the_order_of_the_catalog_without_the_deactivated_ones` (orden, sin desactivados, y cada valor con exactamente `id`, `isDefault`, `name`, `tone`); TP › `A_priority_the_company_adds_is_offered_to_a_requester` (el solicitante los recibe en orden) | completa | — (salvedad 5) |
| | Valores para quien solo ve | CA › `Whoever_only_sees_the_document_or_has_no_session_gets_no_values` (Visitor: 403 `forbidden`, sin `data`) | completa | — |
| | Valores sin sesión | CA › `Asking_for_values_without_a_session_says_the_same_whether_the_document_and_the_field_exist_or_not` (401, y la misma respuesta con campo o documento inexistentes) | completa | — |
| | Quien ve el registro sin ver el catálogo | CA › `A_record_is_stored_with_an_active_value_and_shows_its_name_and_tone` (Clerk); TP › `A_requester_chooses_a_priority_and_sees_it_in_the_ticket_without_seeing_the_catalog` (consulta el ticket: "Alta", `warning`; la lista del catálogo → 404) | completa | — |
| | Muchas altas a la vez | CA › `More_records_at_once_than_the_server_has_connections_are_all_stored` (40 altas con un máximo de 10 conexiones: todas 201 y 40 filas con referencia) | completa | — |
| | Referencia a un documento que no es catálogo | CD › `A_package_with_a_badly_declared_reference_does_not_load_and_the_log_says_why` (`bad_shelf`: solo carga el núcleo; aviso con `bad_shelf`, `parcel`, `crate_id`); CD › `A_reference_must_point_at_a_catalog_of_its_own_package` (inexistente y de otro paquete); CD › teoría, `ReferenceToAnotherPackage` | completa | — (salvedad 2) |
| | Documento mal declarado que no es catálogo ni referencia | CD › `A_badly_declared_document_that_is_no_catalog_stops_the_load_as_it_always_did` (`bad_plain`: `PackageLoader.Load` lanza nombrando `Chest`) | completa | — (salvedad 6) |
| Un campo de opción se reemplaza por una referencia conservando los datos | Base con registros anteriores | CM › `Old_records_end_up_at_the_factory_value_of_their_option_and_the_old_field_is_gone` (cada item con su valor; versión y fecha iguales; sin `kind` ni su restricción; sin renglones `update`) | completa | — |
| | Opción anterior sin correspondencia | CM › la misma ("A odd one" → Regular, el predeterminado) | completa | — |
| | El registro del servidor dice cuántos quedaron con el predeterminado | CM › `The_log_of_the_server_says_how_many_records_took_the_default_for_want_of_a_value` (aviso con `shelf.item`, `kind`, `1`) | completa | — (el "1" se busca como carácter dentro del mensaje) |
| | El historial anterior al paso | CM › `The_history_of_before_the_step_reads_the_old_field_by_the_label_and_the_names_of_now` (servidor de antes y luego el de ahora: etiqueta "Kind", `big` → "Big"; `odd` queda como se guardó) | completa | — (salvedad 7) |
| | Segundo arranque | CM › `A_second_start_does_nothing_again_and_keeps_a_reference_changed_in_between` (dos arranques más; la referencia cambiada se conserva y nada se mueve al predeterminado nuevo) | completa | — |
| | Base nueva | CM › `A_new_database_is_born_with_the_reference_alone` | completa | — |
| | El paso falla a la mitad | CM › `A_step_that_cannot_finish_leaves_the_database_as_it_was_and_says_why` (columna y datos de antes; sin catálogo); CM › `A_server_that_cannot_do_the_step_does_not_start`; CM › `A_step_that_cannot_finish_says_why_in_the_log_of_the_server` | completa | — |
| | Dos servidores arrancan a la vez | CM › `Servers_that_start_at_once_do_the_step_once_and_all_of_them_finish` (cuatro a la vez, ninguno falla; tres valores y cada item con el suyo) | completa | — |
| Declarar un documento basta para poder guardarlo (MODIFIED) | Primer arranque con un documento declarado | API › `A_valid_record_is_stored_and_shows_up_in_the_list_and_by_identifier`; DS › `Inserts_reads_by_identifier_and_lists_newest_first` | completa | — |
| | La declaración gana un campo | DS › `A_second_start_with_one_more_field_keeps_the_records` (el anterior con el campo vacío; el nuevo lo guarda) | completa | — |
| | La declaración pierde un campo | CM › `A_field_that_leaves_the_declaration_with_nothing_replacing_it_keeps_its_column` (sin `Replaces`: la columna `kind` y sus cuatro datos siguen) | completa | — |

## pantallas-genericas (26 escenarios)

| Requisito | Escenario | Prueba | Cobertura | Qué falta |
|---|---|---|---|---|
| La navegación es una barra lateral con las opciones agrupadas por módulo (MODIFIED) | Cuenta que ve documentos de un módulo y vistas del núcleo | shl › `an option of the core shows only to whoever has its view` (opciones: Request y Usuarios; grupos: el módulo y Acceso) | completa | — (con el módulo de muestra, no con TI interno) |
| | Un módulo nuevo aparece sin tocar la interfaz | shl › `an administrator gets every option, grouped by the module that brings it` (el módulo `sample` solo existe en lo que el servidor simulado entrega); shl › `the catalogs of a module go under their own title, after its documents` | completa | — |
| | Grupo sin nada que mostrar | shl › `a module with nothing the account can see does not show its group` | completa | — |
| | Cuenta que ve un catálogo | shl › `the catalogs of a module go under their own title, after its documents` (Request y, en la lista "Catálogos", Kinds); e2e-t › `a priority is added, moved up, …` (Catálogos › Prioridades en la barra real) | completa | — |
| | Cuenta que no ve ningún catálogo | shl › `a module of which the account sees no catalog shows no title of catalogs` | completa | — |
| | Cuenta que solo ve catálogos de un módulo | shl › `an account that only sees catalogs of a module gets its group with them alone` (lista "Catálogos" con Kinds; sin Request) | completa | — |
| | El buscador encuentra un catálogo | shl › `the search finds a catalog under the title of its module` ("kin" → solo Kinds, bajo "Sample module") | completa | — |
| La pantalla de un catálogo muestra sus valores en orden y lo que se puede hacer con cada uno | Lista de un catálogo | cat › `the list of a catalog shows every value in the order received, the default and the deactivated one tagged, each with its tone` | completa | — |
| | Subir un valor desde la lista | cat › `moving a value up sends the version read, shows the new order without leaving the list, keeps the cursor and says it`; e2e-t › `a priority is added, moved up, …` | completa | — |
| | Primero y último | cat › `the first value does not go up nor the last one down, and each button says which value it is of` | completa | — |
| | Desactivar desde el detalle | cat › `deactivating a value sends the version read, tags it as inactive, offers to reactivate it and says it` | completa | — |
| | Detalle del predeterminado | cat › `the detail of the default offers neither to deactivate it nor to make it the default, and says why` | completa | — |
| | Quien solo ve el catálogo | cat › `whoever only sees the catalog gets its values and nothing to do with them` (lista sin Subir ni Bajar; detalle sin Editar ni acciones) | completa | — |
| | Otra persona cambió el valor | cat › `deactivating a value somebody else changed says so, offers to reload and leaves it active` | completa | — |
| | Un movimiento que falla no pierde el cursor | cat › `a move that fails leaves the cursor on its button, which is never taken out of reach` (`aria-disabled` y no `disabled` mientras se envía; foco en el botón tras el conflicto) | completa | — |
| | Nombre repetido al agregar | cat › `a name the catalog already has is said under the name, and what was typed stays` | completa | — |
| | Pantalla angosta | Ninguna prueba automática: jsdom no mide. `tasks.md`, tarea 9.5 (2026-12-04): a 320, 390 y 760 px, `scrollWidth` igual al ancho de la ventana en la lista del catálogo; "Subir" y "Bajar" visibles dentro del ancho (a 320 px, de x=195 a x=287) y de 44 px de alto | **solo a la vista** | La comprobación la corrió el agente que construyó, emulando el ancho en Chromium de escritorio, no en un celular; la tarea 9.5 sigue sin marcar, a la espera de que un desarrollador la acepte (tarea 10.4). |
| Un campo de referencia se elige en una lista desplegable | Alta con el predeterminado | cat › `creating offers the active values in the order of the catalog, with the default chosen`; e2e-t › `a priority is added, moved up, …` | completa | — |
| | Editar un registro con un valor desactivado | cat › `editing a record whose value was deactivated shows it chosen and marked, next to the active ones, and saving without touching it does not send it`; CA › `A_record_whose_value_was_deactivated_is_edited_without_touching_it_…` (el servidor lo acepta) | completa | — |
| | Un valor nuevo aparece sin tocar la interfaz | e2e-t › `a priority is added, moved up, …` ("Inmediata", recién agregada, sale en la lista del alta de tickets); TP › `A_priority_the_company_adds_is_offered_to_a_requester` | completa | — |
| | Los valores no cargan | cat › `values that cannot be loaded are said, can be asked for again and the form is not saved with the field blank` | completa | — |
| | Los valores de un campo opcional no cargan | cat › `a field that may stay empty and whose values cannot be loaded does not let the form be saved either` (nada se envía; foco en "Reintentar") | completa | — |
| Un valor de catálogo con tono se muestra como etiqueta | Valor con tono | cat › `a record shows its value by name, as a tag of its tone, in the list and in the detail, and never its identifier` (etiqueta `danger`, marca con `aria-hidden`) | completa | — |
| | Valor de tono neutro | cat › la misma ("Medium" sin etiqueta) | completa | — |
| | Cambia el tono de un valor | CA › `A_record_shows_the_name_and_the_tone_its_value_has_now_and_its_log_the_name` (el registro trae el tono nuevo); cat › `a record shows its value by name, as a tag of its tone, …` (la lista pinta el tono que el registro trae) | completa | — (salvedad 8) |
| | Valor desactivado en un registro | cat › la misma ("Old", desactivado, con su etiqueta `warning`); CA › `A_value_in_use_is_deactivated_and_the_records_that_have_it_keep_it` (nombre y tono siguen llegando) | completa | — |

## permisos-por-modulo (7 escenarios)

| Requisito | Escenario | Prueba | Cobertura | Qué falta |
|---|---|---|---|---|
| Un catálogo se concede a un rol como cualquier otro documento | Conceder un catálogo a un rol | CA › `The_role_editor_is_offered_each_catalog_and_told_that_reading_it_takes_no_scope_of_own`; CD › `A_catalog_offers_its_four_permissions_and_reading_it_takes_no_scope_of_own`; adm › `a catalog is offered like any document, without the scope of the own ones, and marking an action marks seeing all` (ver: solo "No" y "Todos"); CA › `A_role_cannot_grant_reading_only_ones_own_values_of_a_catalog` | completa | — |
| | Un rol a la medida administra un catálogo | CA › `A_role_made_to_measure_runs_the_catalog_it_grants` (agrega, renombra, mueve y desactiva); CA › `A_role_that_grants_one_catalog_does_nothing_in_another` (en `grade`: lista, alta, renombrar y mover rechazados; nada cambió) | completa | — |
| | Ver un catálogo sin modificarlo | cat › `whoever only sees the catalog gets its values and nothing to do with them`; CA › `An_action_asks_for_the_permission_to_modify_the_catalog_and_no_other` (Lister: las cuatro acciones → 403 `forbidden`; el valor intacto) | completa | — |
| | Dar de alta sin modificar | CA › `Whoever_only_adds_to_the_catalog_adds_and_cannot_deactivate_what_was_added` (201 y luego 403) | completa | — |
| Elegir un valor de catálogo no pide permiso sobre el catálogo | Elegir sin ver el catálogo | CA › `Whoever_can_create_the_document_gets_the_values_without_any_permission_on_the_catalog`; TP › `A_requester_chooses_a_priority_and_sees_it_in_the_ticket_without_seeing_the_catalog` | completa | — |
| | Elegir no abre el catálogo | CA › `Whoever_can_create_the_document_gets_the_values_…` (lista, valor e historial → 404); TP › `A_requester_chooses_a_priority_…` (`/api/meta`, de donde sale la navegación, solo trae `itdesk.ticket`); shl › `a module of which the account sees no catalog shows no title of catalogs` | completa | — (salvedad 1) |
| | Quien no puede dar de alta ni modificar | CA › `Whoever_only_sees_the_document_or_has_no_session_gets_no_values` (Visitor: 403, sin datos) | completa | — |

## tickets-de-ti (13 escenarios)

| Requisito | Escenario | Prueba | Cobertura | Qué falta |
|---|---|---|---|---|
| Se puede levantar un ticket de sistemas (MODIFIED) | Levantar un ticket desde el navegador | e2e-t › `a ticket raised in the browser opens its detail, and shows up on top of the list` (en la lista, con "Media" y su fecha); TT › `A_ticket_without_priority_is_stored_with_the_default_one_and_its_date` | completa | — |
| | Ticket sin título | e2e-t › `a ticket without a title is not saved and the title is marked as required` | completa | — |
| | Prioridad que no existe | TP › `A_priority_that_is_no_value_of_the_catalog_is_refused_and_nothing_is_stored` (`priority_id` / `not_found_reference`; ningún ticket); TP › `A_deactivated_priority_stays_…` (una desactivada: 422) | completa | — |
| | Prioridad con el campo anterior | TP › `The_field_of_before_is_refused_as_unknown_when_raising_and_when_changing` (`priority` / `unknown_field`; sigue un solo ticket) | completa | — |
| La prioridad del ticket es un catálogo que la empresa configura | Instalación nueva | TP › `A_new_installation_has_the_four_priorities_in_order_with_their_tones_and_medium_as_default`; e2e-t › `a priority is added, moved up, …` | completa | — |
| | La empresa agrega una prioridad | TP › `A_priority_the_company_adds_is_offered_to_a_requester` (el solicitante la recibe para elegir y levanta un ticket con ella) | completa | — |
| | La empresa cambia la predeterminada | TP › `When_the_company_changes_the_default_a_ticket_without_priority_takes_the_new_one` | completa | — |
| | La empresa desactiva una prioridad en uso | TP › `A_deactivated_priority_stays_in_the_tickets_that_have_it_and_is_offered_no_more` (el ticket sigue en Crítica; no se ofrece; levantar y editar otro con ella → 422) | completa | — |
| | La empresa renombra una prioridad | TP › `A_renamed_priority_shows_with_its_new_name_in_the_tickets_that_had_it` | completa | — |
| | Un solicitante elige prioridad sin ver el catálogo | TP › `A_requester_chooses_a_priority_and_sees_it_in_the_ticket_without_seeing_the_catalog` (Alta; `/api/meta` sin el catálogo; lista → 404); TP › `The_factory_roles_bring_no_permission_on_the_catalog` | completa | — |
| | Un técnico no administra las prioridades | TP › `A_technician_neither_sees_nor_runs_the_catalog_of_priorities` (`/api/meta` sin el catálogo; alta y desactivar → 404; siguen cuatro) | completa | — |
| | El solicitante ve la prioridad de su ticket | TP › `A_requester_chooses_a_priority_…` (al consultar su ticket: "Alta", `warning`); cat › `a record shows its value by name, as a tag of its tone, in the list and in the detail, …` | completa | — |
| Los tickets anteriores conservan su prioridad | Actualizar una instalación con tickets | TP › `Tickets_from_when_the_priority_was_a_fixed_list_keep_it_and_nothing_else_of_them_changes` (Baja, Media, Alta; título, estado, solución, versión y fecha iguales; 0 renglones de bitácora del ticket; sin la columna `priority`); TP › `A_ticket_from_before_keeps_who_attends_it_and_what_was_said_in_it` (cuenta asignada y comentario) | completa | — |

## Resumen

| Capability | Escenarios | Completa | Parcial | Sin cubrir | Solo a la vista |
|---|---|---|---|---|---|
| catalogos | 39 | 38 | 1 | 0 | 0 |
| motor-de-documentos | 25 | 25 | 0 | 0 | 0 |
| pantallas-genericas | 26 | 25 | 0 | 0 | 1 |
| permisos-por-modulo | 7 | 7 | 0 | 0 | 0 |
| tickets-de-ti | 13 | 13 | 0 | 0 | 0 |
| **Total** | **110** | **108** | **1** | **0** | **1** |

### Parciales (1)

1. **catalogos › Nombre con caracteres que no se ven.** CA › `A_name_with_characters_nobody_sees_is_refused` afirma el rechazo (`name` / `invalid_format`) y que no se guarda nada en siete casos. El escenario, como quedó escrito tras R3, nombra expresamente ZWJ y ZWNJ; hay caso de ZWJ (U+200D) y ninguno de ZWNJ (U+200C). Falta ese caso. (Tercera pasada; la segunda lo daba por completo con el texto anterior del escenario.)

Dejaron de ser parciales en la tercera pasada: "Quien da de alta intenta nacer predeterminado" y "Documento con registros que pasa a declararse catálogo" (ver sus filas y las salvedades 9 y 10).

### Sin cubrir (0)

Ninguno.

### Solo a la vista (1)

- **pantallas-genericas › Pantalla angosta.** Sin prueba automática posible en jsdom. Comprobado a la vista según `tasks.md`, tarea 9.5 (2026-12-04), con medidas: sin desborde a 320, 390 y 760 px; "Subir" y "Bajar" de x=195 a x=287 a 320 px y de 44 px de alto. La corrió el agente que construyó, en Chromium de escritorio emulando el ancho; falta la aceptación de un desarrollador (tarea 10.4).

### Salvedades de escenarios dados por completos

Ninguna deja una cláusula sin afirmar; dicen con qué alcance se afirma, para que un desarrollador decida si le basta.

1. **"Igual que para un documento que no existe"** (catalogos › Cuenta sin permiso; permisos › Elegir no abre el catálogo): las pruebas afirman el 404; ninguna compara el cuerpo de la respuesta con el de un documento inexistente.
2. **Declaraciones que no cargan**: la carga del paquete con su aviso se prueba con un caso de cada escenario (estados, ningún predeterminado, referencia a un documento que no es catálogo). Las demás variantes (comentarios, adjuntos, dos predeterminados, referencia a un documento inexistente o de otro paquete) se prueban en el constructor del modelo, que rechaza la declaración nombrando el tipo y el motivo, no cargando un paquete.
3. **Más de cien valores**: se cuentan los 153 en la lista y entre los valores para elegir; el orden solo se afirma por el último de la lista. El orden de ambas rutas lo afirman otras pruebas con pocos valores.
4. **"El servidor se reinicia"** (valores de fábrica): el reinicio es una segunda llamada a `EnsureStructureAsync` sobre la misma base, no un segundo servidor completo.
5. **Valores para quien puede dar de alta**: que la cuenta sin permiso sobre el catálogo los recibe se afirma con Clerk y con el solicitante; que cada valor trae solo identificador, nombre, tono y predeterminado, y que no vienen los desactivados, se afirma con el administrador sobre la misma ruta.
6. **Documento mal declarado que no es catálogo ni referencia**: se afirma que `PackageLoader.Load` lanza; no se arranca un servidor completo con `bad_plain`. `Program.cs` llama al cargador sin atrapar el error.
7. **El historial anterior al paso**: en el paquete de prueba, el campo de antes y la referencia de ahora llevan la misma etiqueta ("Kind"), así que la prueba no distingue de cuál de los dos sale; sí distingue de mostrar el nombre interno.
8. **Cambia el tono de un valor**: el tono nuevo se afirma al consultar un registro, no en la respuesta de la lista; que la lista trae el dato vigente del valor lo afirma TP › `A_renamed_priority_shows_…` (nombre y tono en la lista), y que la pantalla lo pinta, la prueba de componentes.
9. **Quien da de alta intenta nacer predeterminado** (tercera pasada): la prueba envía los tres datos juntos en una sola alta y como texto (`"true"`, `"1"`, `"false"`), no cada uno por separado ni como booleano o número. "No se guarda nada" se afirma buscando el nombre "Forced" en la lista del catálogo, no contando filas.
10. **Documento con registros que pasa a declararse catálogo** (tercera pasada): que el aviso "nombra el paquete y el documento" se afirma con que el mensaje contenga "shelf" y "kind"; la tabla de antes se crea a mano con solo `id`, no con el servidor de una versión anterior del paquete. Que los paquetes que dependen del excluido también quedan fuera (R2) no lo pide el escenario ni lo ejercita ninguna prueba: no hay paquete de prueba que dependa de `shelf`.

### Cambios frente a la pasada anterior

La pasada anterior contaba 100 escenarios (85 completos, 12 parciales, 3 sin cubrir). Hoy las specs tienen 110 y esta pasada no parte de aquella: cada veredicto se volvió a sacar. "Muchas altas a la vez" ya tiene prueba; "Quien da de alta intenta nacer predeterminado" dice ahora en la spec que se rechaza, y la prueba lo afirma a medias (parcial); "Documento con registros que pasa a declararse catálogo" queda parcial. El criterio 4 pide "ninguno sin cubrir": no hay ninguno sin cubrir, quedan dos parciales y uno que solo se vio a la vista.


### Tercera pasada (2026-12-04, agente distinto del que construyó y del de la segunda pasada)

Solo se volvieron a mirar tres escenarios de `catalogos`, leyendo `specs/catalogos/spec.md` como está hoy y el cuerpo de las pruebas; **no se corrió nada**. Lo demás de este archivo es de la segunda pasada y no se revisó.

- **Quien da de alta intenta nacer predeterminado: completa.** THEN "se rechaza señalando cada uno de esos datos como campo desconocido": 422 y la lista exacta de tres campos con `unknown_field`. AND "no se guarda nada": "Forced" no aparece en la lista.
- **Documento con registros que pasa a declararse catálogo: completa.** THEN "el paquete no se carga y el servidor arranca": servidor completo, `/api/meta` 200 sin nada de `shelf.`. AND "el registro del servidor nombra el paquete y el documento, y dice que ya tiene registros": aviso con "shelf", "kind" y "already has records".
- **Nombre con caracteres que no se ven: parcial.** El texto del escenario cambió (R3) y ahora nombra ZWNJ, que ningún caso envía. THEN y AND sí se afirman en los siete casos que hay.

Resultado: 110 escenarios, 108 completos, 1 parcial, 0 sin cubrir, 1 solo a la vista.