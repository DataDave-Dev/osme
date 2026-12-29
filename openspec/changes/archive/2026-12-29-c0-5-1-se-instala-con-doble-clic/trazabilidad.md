# Trazabilidad escenario → prueba · se instala con doble clic

Fecha: 2026-12-29 · Hecha por quien construyó; la revisión independiente la comprueba · Pide: [proceso de calidad](../../../documents/proceso/calidad.md), criterio 4

De los **47 escenarios** de las dos specs, **43 quedan cubiertos por una prueba automática** y **4 por una comprobación con fecha**, porque piden reiniciar la PC, un navegador de verdad o una etiqueta empujada a GitHub (tareas 5.3 y 7.2).

`cubierto`: cada THEN y cada AND lo afirma una prueba nombrada, o la comprobación con fecha que dice la fila.

Abreviaturas: **INS** `installer/windows/test.ps1`, que instala OSME de verdad en el Windows de GitHub, en cada cambio (se cita el texto de cada comprobación); **REG** `installer/windows/tests/checks.iss`, reglas con máquinas inventadas; **SA** `SystemAccountTests`, **IS** `InstalledServerTests`, **FS** `FirstStartTests`, **UA** `UsersApiTests`, en `tests/Osme.Tests/`; **acc** `src/web/src/access.test.tsx`.

## instalacion-en-windows (38 escenarios)

| Escenario | Prueba | Cobertura |
|---|---|---|
| Instalación en una máquina limpia | INS › `and opens the browser`, `the password it showed works`, `system signs in with a temporary password`, `and changes it`, `the first setup is done`, `IT desk is there` | cubierto. En una PC sin herramientas de desarrollo, tarea 7.1 |
| Después de reiniciar | INS › `and both start with the machine` | cubierto, y en un Windows 11 reiniciado y con la sesión cerrada el 2026-12-29, tarea 7.2 |
| Se cae la base de datos | INS › `with its database fallen, both come back on their own` | cubierto |
| La máquina ya tiene otro PostgreSQL | INS › `both services run`, `the other PostgreSQL is still running` (después de instalar y después de desinstalar) | cubierto |
| Idioma | INS › instalación con pantallas sin pedir idioma en un Windows en inglés: cada página se pasa por el texto en inglés de su botón (`en-1.png` a `en-5.png`) | cubierto |
| Windows 10 | REG › `Windows 10`, `Warns on Windows 10`, `Does not warn on Windows 11`, `Does not warn on Server 2022` | cubierto. El aviso y que deja continuar se vieron el 2026-12-28 con una versión simulada de Windows 10 (Wine, 10.0.19045) |
| Windows no soportado | REG › `Windows 8.1`, `Windows 7`, `Server 2019`, `Server 2012`, `Windows 11 on ARM`, `Windows 10 of 32 bits` | cubierto. El mensaje se vio el 2026-12-28 con un Windows 8.1 simulado (Wine) |
| Carpeta de datos ajena | INS › `it says which folder is not of OSME`, `which stays as it was`, `a folder somebody else made again is not taken either` | cubierto |
| Datos de OSME puestos desde un respaldo | INS › `it is not used as it is, and it says not to delete it`, `and done as it says, it has the data of the backup` | cubierto |
| Sin espacio | INS › `without room it says how much is missing`, `and the machine is as it was`; REG › `Just enough`, `One byte short` | cubierto |
| Puerto libre | INS › instalación con pantallas: `and opens the browser` (en `https://localhost:5080`) | cubierto |
| Puerto ocupado | INS › `OSME took the next port`, `and the Start menu goes to it`, `who had 5080 still has it`; REG › los casos de puertos ocupados y reservados | cubierto |
| Casilla marcada | INS › `one rule, for private and domain networks only`, `and for the port of OSME only` | cubierto. Entrar desde otra PC y un celular, tarea 7.2 |
| Casilla sin marcar | INS › `without the box, no rule` | cubierto |
| Red pública | INS › `it says that others cannot get in from a public network`, `and says nothing of it from a private one` | cubierto |
| Instalación nueva | INS › `the password it showed works`, `only to change it` | cubierto |
| No queda escrita | INS › `not in the log of Windows`, `nor in a file, but for the one put there to try this` | cubierto |
| Con datos de una instalación anterior | INS › `system signs in with the password it had`, `the last screen shows no password, and says which accounts to use` | cubierto |
| Recuperarla | INS › `the one there was no longer works`, `system was signed out`, `and nobody else`, `the new one works`, `OSME did not stop` | cubierto |
| Sin permiso de administrador | INS › `Windows asks for an administrator`, `and without one the password is the same` | cubierto |
| Abrir OSME en la máquina del servidor | INS › `this machine trusts the certificate in use, and no other of OSME`, `so there is no warning` (con el almacén de Windows, que es el que usan los dos navegadores) | cubierto, y con Edge y Chrome en un Windows 11 el 2026-12-29, tarea 7.2 |
| Certificado renovado | INS › `the certificate is another`, `the new one is trusted and the old one is not` | cubierto |
| Cuentas de los servicios | INS › `each with an account of its own` | cubierto |
| Otra persona usa la misma máquina | INS › `but not …` (configuración, certificado, base, registro de la base y adjunto), `that others cannot read` (la copia) | cubierto |
| La base desde la red | INS › `the database only listens to this machine` | cubierto |
| Dos instalaciones | INS › `each installation has a key of its own for its database` | cubierto |
| Versión más nueva | INS › `a newer one is installed`, `there is a copy of the data`, `whole`, `on the same port`, `with the same data` | cubierto |
| Versión más vieja | INS › `an older one says it cannot`, `and changes nothing`; REG › `An older version`, `Ten goes after nine` | cubierto |
| No cabe la copia | INS › `without room for the copy, it says how much is missing`, `and nothing changes` | cubierto |
| No arranca después de actualizar | INS › `when OSME does not start, the last screen says so and where the copy is` | cubierto |
| Reparar | INS › `the missing file is back`, `with the same data` | cubierto |
| Segunda actualización | INS › `the second time there is one copy, the last one` | cubierto |
| Desinstalar | INS › `no service is left`, `nor the program`, `nor anything in the Start menu`, `nor the rule of the network`, `nor the trust in its certificate`, `the data is, and it says where` | cubierto |
| Reinstalar | INS › `system signs in with the password it had`, `with the same data` | cubierto |
| Nombres con acento | INS › `names go in their order`, `people go by the order of their names`, en un Windows en inglés | cubierto. El orden lo pone la base y no depende del idioma de Windows; en uno en español se ve de paso en 7.1 |
| Un cambio rompe el instalador | Fallo a propósito, corrida 52347651483 de `installer`: en rojo | cubierto |
| Etiqueta de una versión | Etiqueta `v0.1.0` empujada el 2026-12-28, corrida 52386191093 de `installer`: borrador con el instalador y su huella, sin publicar | cubierto |
| Etiqueta equivocada | Etiqueta `v0.0.9` empujada por David De Leon (DataDave-Dev) el 2026-12-28, corrida 52382482101 de `installer`: en rojo, y sin borrador | cubierto |

## sesion-y-cuentas (9 escenarios)

| Escenario | Prueba | Cobertura |
|---|---|---|
| Entrar con la contraseña del registro | FS › `System_gets_in_with_the_password_of_the_log_changes_it_and_is_left_before_the_initial_setup`; acc › `the system account with the temporary password changes it first, and then comes the initial setup` | cubierto |
| La contraseña no sale por la API | FS › `A_new_installation_says_nobody_is_signed_in_and_nothing_else_from_any_machine`; UA › `The_list_brings_every_account_and_nothing_of_any_password` | cubierto |
| No se vuelve a escribir | FS › `The_start_writes_the_temporary_password_once_and_a_restart_writes_none` | cubierto |
| Como servicio de Windows | SA › `Where_the_log_must_not_carry_it_the_password_stays_out_and_the_log_says_how_to_ask_for_one`; INS › `not in the log of Windows` | cubierto |
| Restablecer | SA › `A_reset_gives_a_new_temporary_password_ends_the_sessions_and_lifts_the_lock`, `The_reset_is_asked_by_its_argument_exactly_wherever_it_goes` | cubierto |
| Arranque normal | SA › `A_second_start_leaves_one_system_account_with_the_same_password_and_writes_none` | cubierto |
| Entrar tras restablecer | UA › `After_a_reset_from_the_server_system_gets_in_only_to_change_its_password_and_the_rest_is_as_it_was`; SA › `A_reset_leaves_the_company_the_other_accounts_and_the_roles_as_they_were` | cubierto |
| Con el servidor en marcha | IS › `With_a_server_running_it_changes_the_password_ends_only_the_sessions_of_system_and_the_server_goes_on`; INS › `and nobody else`, `OSME did not stop` | cubierto |
| En una base recién creada | IS › `On_an_empty_database_it_creates_the_account_says_only_its_password_and_ends` | cubierto |
