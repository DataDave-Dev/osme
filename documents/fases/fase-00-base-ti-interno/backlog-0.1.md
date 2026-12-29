# Fase 0 · backlog de la entrega 0.1 — esqueleto que camina

Fecha: 2026-11-27 · Relacionado: [diseño de la fase 0](diseno.md), [Scrum](../../proceso/scrum.md)

## Meta de la entrega

Alguien instala OSME en Windows con doble clic, crea su empresa y su cuenta, entra y atiende un ticket de sistemas de principio a fin, en español o inglés, desde computadora o celular.

## Cómo se lleva

El backlog vive en OpenSpec, en `openspec/changes/`. Cada change es una rebanada vertical que funciona de punta a punta y mide más o menos un sprint.

| Scrum | OpenSpec |
|---|---|
| Elemento del backlog | Un change |
| Por qué, qué entra y qué no | `proposal.md` |
| Historia de usuario | Un Requirement en `specs/` |
| Criterios de aceptación | Sus Scenarios |
| Decisiones técnicas | `design.md` |
| Tareas del sprint | `tasks.md` |
| Terminado | `openspec archive <change>` |

## Clave de cada change

Regla completa en [proceso/openspec.md](../../proceso/openspec.md). Cada change lleva una clave **FASE-SPRINT-CHANGE**. Ejemplo: `0-1-1` es fase 0, sprint 1, change 1.

- El sprint es aquel en que el change **empieza**, contado dentro de la fase. Si un change se alarga a otro sprint, conserva su clave: las claves no se renumeran, porque los documentos se citan por ellas.
- La carpeta antepone una `c` a la clave (`c0-1-1-...`) porque OpenSpec no acepta nombres que empiecen con número.
- Hoy está planeado un change por sprint, salvo el sprint 3, que lleva tres (`0-3-1`, `0-3-2` y `0-3-3`). Si en un sprint caben dos, el segundo será `0-1-2`.
- La tabla de abajo va en el orden en que se construye, que no siempre es el de la clave: el `0-3-3` va antes que el `0-3-2` (David De Leon, DataDave-Dev, 2026-12-01).

## Orden

| Clave | Change | Qué funciona al terminar | Estado |
|---|---|---|---|
| 0-1-1 | `c0-1-1-un-ticket-de-punta-a-punta` | El servidor carga núcleo y TI interno; se levanta un ticket desde el navegador y queda guardado | Terminado y archivado el 2026-11-27 |
| 0-2-1 | `c0-2-1-entrar-al-sistema` | Primer arranque crea empresa y administrador; inicio de sesión; roles editables y permisos por módulo; se abre a la red local | Terminado y archivado el 2026-11-30 |
| 0-2-2 | `c0-2-2-cuenta-de-sistema` | La instalación siempre tiene la cuenta de administración `system`; el primer arranque se hace entrando con ella; se recupera desde el servidor ([decisión 0029](../../decisiones/0029-cuenta-de-sistema.md)) | Terminado, firmado y archivado el 2026-11-30; queda pendiente la comprobación desde otro equipo o celular (su tarea 7.2), llevada a los pendientes de abajo |
| 0-2-3 | `c0-2-3-alta-inicial-por-pasos` | El alta inicial se llena en cuatro pasos con revisión y estrena un estilo propio ([decisión 0030](../../decisiones/0030-alta-inicial-por-pasos.md)) | Terminado, firmado y archivado el 2026-11-30; la comprobación manual la corrió el agente y la aceptó un desarrollador, sin celular físico |
| 0-2-4 | `c0-2-4-la-entrada-recuerda-el-usuario` | La entrada ofrece recordar el usuario en ese navegador; la contraseña nunca se guarda | Terminado, firmado y archivado el 2026-11-30; la comprobación manual la corrió el agente y la aceptó un desarrollador, sin celular físico |
| 0-2-5 | `c0-2-5-la-aplicacion-estrena-componentes` | Sistema de componentes: colores de estado, iconos, estructura nueva y piezas reutilizables en toda la interfaz; el módulo declara plural, propósito, icono y tonos ([decisión 0032](../../decisiones/0032-sistema-de-componentes.md)) | Interfaz construida el 2026-11-29; propuestas autorizadas, pruebas del servidor y de navegador en verde e icono de pestaña construido el 2026-11-30; recorrido hecho por el agente, trazabilidad y revisiones independientes hechas y sus hallazgos decididos el 2026-11-30, recorrido aceptado; faltan decidir los nueve hallazgos de la segunda revisión (su tarea 8.6) y la firma |
| 0-2-6 | `c0-2-6-campos-obligatorios` | Los campos obligatorios llevan asterisco rojo y un obligatorio vacío no deja avanzar ni guardar, en todo el sistema ([decisión 0033](../../decisiones/0033-campos-obligatorios.md)) | Terminado, firmado y archivado el 2026-12-01; la comprobación manual la corrió el agente y la aceptó un desarrollador, sin lector de pantalla ni celular físico |
| 0-3-1 | `c0-3-1-el-ticket-se-atiende` | Editar con aviso de edición simultánea, asignar, cambiar estado y cerrar con solución; bitácora de cambios con historial y exportación a Excel y CSV | Terminado, firmado y archivado el 2026-12-01 ([decisión 0039](../../decisiones/0039-edicion-bitacora-y-estados.md)); la comprobación manual la corrió el agente y la aceptó un desarrollador, sin WebKit ni Safari, sin celular físico, sin lector de pantalla y sin abrir el Excel en una hoja de cálculo |
| 0-3-3 | `c0-3-3-el-ticket-se-conversa` | Comentar, notas internas y adjuntar, como piezas del núcleo para cualquier documento | Sale del `0-3-1` el 2026-12-01; detallado el mismo día (design, specs y tareas), con todo decidido y las propuestas de construcción autorizadas. Servidor, interfaz, pruebas de navegador y documentos hechos el 2026-12-02 ([decisión 0041](../../decisiones/0041-comentarios-y-adjuntos.md)); comprobaciones a la vista, trazabilidad (170 escenarios) y tres revisiones independientes hechas ese día; **cierre firmado por David De Leon (DataDave-Dev) el 2026-12-02**. Archivado el 2026-12-02 |
| 0-3-2 | `c0-3-2-la-prioridad-se-configura` | Mecanismo de catálogos configurables ([decisión 0022](../../decisiones/0022-catalogos-configurables.md)): campo de referencia, desactivar, valores de fábrica; la prioridad del ticket pasa a catálogo | Decidido el 2026-11-28; detallado el 2026-12-04 (design, specs y tareas), con todo decidido y las propuestas de construcción autorizadas. Construido, revisado por agentes distintos (cuatro pasadas, sin críticos ni altos), decisión 0042 aprobada, recorridos aceptados y cierre firmado por David De Leon el 2026-12-04 |
| 0-4-1 | `c0-4-1-dos-idiomas-y-celular` | Todo en español e inglés; interfaz adaptable a celular | Construido el 2026-12-11 (`design`, `specs`, `tasks`, servidor, diccionarios, interfaz y pruebas) y fusionado en `main` ese día sin cerrar. Terminado, firmado por David De Leon (DataDave-Dev) y archivado el 2026-12-26 ([decisión 0043](../../decisiones/0043-traducciones-y-celular.md)): 115 escenarios trazados y dos vueltas de revisión independiente con todo decidido; la comprobación manual la corrió el agente y la aceptó un desarrollador, sin celular físico, sin Safari, sin lector de pantalla y sin abrir los archivos exportados en una hoja de cálculo |
| 0-5-1 | `c0-5-1-se-instala-con-doble-clic` | Instalador de Windows ([decisión 0044](../../decisiones/0044-la-0-1-solo-instala.md): instalar paquetes desde archivo salió a la entrega 0.7) | Detallado el 2026-12-26 (design, specs y tareas), con todo decidido y las propuestas de construcción autorizadas. Servidor e instalador construidos el 2026-12-28, con la prueba en Windows que corre en cada pull request; revisión independiente hecha ese día, y prueba en un Windows 11, otra PC y un iPhone el 2026-12-29; **cierre firmado por David De Leon (DataDave-Dev) el 2026-12-29**, sin comprobar la pregunta de permiso de administrador ni la búsqueda del nombre de la máquina en una red de oficina. Archivado el 2026-12-29 |

Los changes 0-2-1 a 0-5-1 se detallan (design, specs, tasks) al acercarse su sprint, con lo aprendido en los anteriores.

## Pendientes llevados de las revisiones

Cada pendiente abierto que no es una debilidad de seguridad tiene su issue en GitHub, para que no se olvide y para que quien quiera pueda tomarlo (David De Leon, DataDave-Dev, 2026-12-01). Los de seguridad se quedan solo aquí, como pide `SECURITY.md`.

Los decidió llevar aquí David De Leon (DataDave-Dev) el 2026-11-30, al cerrar el change `0-2-1` (su decisión 30). No impiden cerrarlo.

- **El límite de entrada cuenta por la dirección de la conexión.** Detrás de un proxy inverso o un NAT todos comparten dirección, y uno solo con 10 intentos por minuto deja a los demás fuera. Hoy el servidor se sirve directo. **Decidido el 2026-12-26** (David De Leon, `design.md` del `0-5-1`, decisión 14): la 0.1 no se ofrece detrás de un proxy; se retoma al abrir OSME a internet.
- **El hash de la contraseña se calcula con la conexión y la transacción ya tomadas.** Quien espera turno retiene una conexión a la base; el tope de 24 peticiones en curso (decisión 31 del `0-2-1`) acota el daño. Sacar el cálculo de la transacción cambia el flujo de entrada, de cambio de contraseña y de alta de cuenta, y pide su propia revisión. Sin change asignado.

- **Con muchas direcciones se pueden mantener llenos los 24 lugares de la entrada.** Unas 1 100 direcciones o prefijos IPv6 públicos, mandando sin parar, dejan a todos sin entrar ni cambiar contraseña; no toca datos ni sesiones abiertas. Decidido como límite conocido el 2026-11-30 (decisión 32 del `0-2-1`). **Se decide cuando el servidor se exponga fuera de la red local**, junto con lo del proxy.
- **Los rechazos por demasiados intentos (429) no dejan nada en el registro del servidor.** Un ataque así sería invisible para quien administra. Registrarlos pide decidir cada cuánto se escribe, para no llenar el registro justo durante el ataque (decisión 32 del `0-2-1`). Sin change asignado. Issue [#29](https://github.com/DataDave-Dev/osme/issues/29).

- **Los cuerpos a medias de peticiones sin sesión ocupan memoria sin tope.** 300 conexiones con casi 1 MB cada una suben el servidor de 89 MB a unos 570 MB, y pueden aguantar cerca de una hora. Decidido como límite conocido el 2026-11-30 (decisión 32 del `0-2-1`); las salidas que se vieron: un tope de cuerpo chico para peticiones sin sesión, o un máximo de conexiones. **Se decide con los otros límites de exposición.**
- **Un cuerpo cortado o lento se escribe en el registro como error no controlado, con traza.** Alguien sin sesión puede llenar el registro (decisión 32 del `0-2-1`). Sin change asignado.
- **La prueba `Sign_ins_whose_body_never_arrives_take_no_place_from_the_ones_that_do` espera medio segundo fijo** a que las peticiones lentas estén dentro; en una máquina muy lenta pasaría sin probar nada. Nunca falla en falso (decisión 32 del `0-2-1`). Sin change asignado. Issue [#30](https://github.com/DataDave-Dev/osme/issues/30).

- **La pestaña del navegador no tiene icono.** La decisión 27 del `0-2-1` dice que lleva uno de OSME, hecho del logo de `brand/osme/` y servido por la instalación, y que se muestra antes de darlo por bueno. No se construyó; el `0-2-1` cerró sin él (su decisión 33). **Construido en el `0-2-5`** el 2026-11-30 (su tarea 5.6 y su decisión 11).

- **La contraseña temporal de `system` no caduca.** En una instalación actualizada, si nadie entra con ella, queda válida en el registro del servidor y en sus respaldos. Decidido como límite conocido el 2026-11-30 (decisión 32 del `0-2-2`); las salidas que se vieron: un aviso en cada arranque mientras siga la temporal, o que caduque pasado un plazo. **Se decide con los otros límites de exposición.**
- **En Windows, la contraseña temporal de `system` podría quedar en el Visor de eventos.** El registro de .NET escribe ahí además de la consola, y lo leen usuarios que no administran el equipo. Sin confirmar: lo señaló una revisión leyendo el código (decisión 43 del `0-2-2`). **Decidido el 2026-12-26** (David De Leon, `design.md` del `0-5-1`, decisión 6): como servicio de Windows no se escribe; la enseñan el instalador y un acceso del menú Inicio. **Construido en el `0-5-1`** el 2026-12-28: la prueba en Windows la busca en el Visor de eventos y en los archivos, y no aparece.
- **En el alta inicial, lo que rechazó el servidor sigue marcado hasta el siguiente envío**, aunque el dato ya se haya corregido, y "Hay datos por corregir." se ve en todos los pasos. Así se comportan los demás formularios. Decidido como límite conocido el 2026-11-30 (decisión 10 del `0-2-3`). Sin change asignado. Issue [#31](https://github.com/DataDave-Dev/osme/issues/31).
- **Una petición que nunca responde deja el formulario sin salida.** Las peticiones de la interfaz no tienen tiempo límite; en el alta inicial, Anterior y "Crear empresa y entrar" quedan desactivados y solo recargar saca de ahí, perdiendo lo escrito. Poner un tiempo límite pide decidir el valor y toca todos los formularios (decisión 11 del `0-2-3`). Sin change asignado. Issue [#32](https://github.com/DataDave-Dev/osme/issues/32). **Corregido el 2026-12-26**, sin change: David De Leon decidió 30 segundos, 5 minutos al subir un archivo, y un aviso que dice que puede que sí se haya guardado.
- **En pantalla angosta, el alta inicial no dice al lector de pantalla qué pasos están hechos**: la lista de pasos se oculta y la barra de avance no se lee; solo se oye "Paso n de 4" (decisión 11 del `0-2-3`). **Corregido en el `0-4-1`**: un texto que solo oye el lector dice el paso actual y los completados. El issue [#33](https://github.com/DataDave-Dev/osme/issues/33) se cierra con el change.
- **El alta de cuenta de Usuarios marca sus pasos hechos solo con estilo**; el alta inicial ya dice "Hecho" al lector de pantalla (decisión 11 del `0-2-3`). Sin change asignado. Issue [#34](https://github.com/DataDave-Dev/osme/issues/34).
- **Las pruebas de navegador quedan a una entrada del freno del servidor.** El servidor deja pasar diez entradas por minuto desde una dirección y la suite hace nueve en medio minuto; la próxima prueba que agregue dos fallará de forma intermitente. Compartir la sesión entre pruebas lo resuelve y toca `support.ts` y `ticket.spec.ts` (decisión 13 del `0-2-4`). Sin change asignado. Issue [#35](https://github.com/DataDave-Dev/osme/issues/35). **Pasó en el `0-3-3`** el 2026-12-02: su recorrido agregó entradas y tres pruebas fallaron. Desde entonces `ticket.spec.ts` entra una sola vez para todo el archivo y el recorrido nuevo usa un navegador por cuenta; la suite hace diez entradas en total. `access.spec.ts` sigue entrando siete veces: la próxima prueba que agregue una entrada vuelve a chocar. El issue sigue abierto. Desde el `0-4-1` la sesión del administrador es una sola para todos los archivos que parten de ella, y la suite sigue en diez entradas; pero cuando una prueba falla, Playwright reinicia el navegador, vuelve a entrar y hace fallar por el freno a las que siguen.
- **Quien envía un formulario con Enter desde un control que se desactiva al enviar pierde el cursor**; si el envío se rechaza sin señalar un campo, hay que tabular desde el inicio de la página. Pasa con el botón Entrar y con la casilla "Recordar mi usuario", y con cualquier botón que se desactiva al enviar. Razonado sobre el código en la segunda revisión del `0-2-4`, sin ver en navegador (decisión 14 del `0-2-4`). Sin change asignado. Issue [#36](https://github.com/DataDave-Dev/osme/issues/36). **Corregido el 2026-12-26**, sin change: se vio en Chromium y en Firefox, y ahora ningún control desde el que se envía se deshabilita.
- **El menú de cuenta no se recorre con las flechas del teclado**: se recorre con Tab y se cierra con Escape. Autorizado así por David De Leon el 2026-11-30 (propuesta 9 de la decisión 0032; decisión 10 del `0-2-5`), con las flechas como pendiente. Sin change asignado. Issue [#37](https://github.com/DataDave-Dev/osme/issues/37).
- **El menú de cuenta no se cierra cuando el cursor sale de él con Tab** y queda abierto sobre el contenido. La spec pide Escape y clic fuera. De la revisión de código del `0-2-5` (su decisión 13). Sin change asignado. Issue [#38](https://github.com/DataDave-Dev/osme/issues/38). **Corregido el 2026-12-26**, sin change, por decisión de David De Leon, y también en el menú "Más" de la lista de Usuarios.
- **La validación de identificadores acepta un salto de línea al final** (`Identifier()` en `DocumentModelBuilder`, anterior al `0-2-5`): en .NET `$` casa antes de un salto final. En el icono se corrigió con `\z` (decisión 13 del `0-2-5`); aquí falta confirmarlo con una prueba y corregirlo. La segunda revisión del `0-2-5` lo volvió a señalar y se mantuvo aquí (su decisión 15). Sin change asignado. Issue [#39](https://github.com/DataDave-Dev/osme/issues/39).
- **Lógica repetida en la interfaz:** `access.tsx` dibuja a mano candado, ojo, palomita y flechas que Lucide ya trae, y el cierre de menú con Escape y clic fuera está escrito dos veces (`shell.tsx` y `users.tsx`). De la revisión de código del `0-2-5` (su decisión 13). Sin change asignado. Issue [#40](https://github.com/DataDave-Dev/osme/issues/40).
- **Dentro de la aplicación, a 390 px la pantalla desborda a lo ancho.** Visto el 2026-11-30 en el recorrido del `0-2-3`, sin investigar. Iba en `c0-4-1-dos-idiomas-y-celular`. **Corregido en el `0-3-1`** el 2026-12-01 por decisión de David De Leon (su decisión 17, punto 11): la barra superior se pliega y un texto oculto ya no ensancha la página; medido a 320, 390, 760 y 1440 px. El issue [#41](https://github.com/DataDave-Dev/osme/issues/41) sigue abierto en GitHub hasta que alguien lo cierre. El resto del diseño para celular sigue en el `0-4-1`.
- **Falta recorrer el primer arranque desde otro equipo o celular** (tarea 7.2 del `0-2-2`): sobre una base vacía, entrar como `system` con la contraseña del registro, cambiarla, completar el alta inicial y entrar con la cuenta personal. El `0-2-2` se cerró sin ella porque no había segundo equipo (su decisión 48). **Se hace en cuanto lo haya**, y se anota en el `tasks.md` de ese change con quién y fecha. Issue [#42](https://github.com/DataDave-Dev/osme/issues/42).

Llevado aquí por David De Leon (DataDave-Dev) el 2026-12-01, al decidir la segunda revisión del change `0-2-6` (su decisión 8.13). No impide cerrarlo.

- **Al llegar al alta inicial el cursor no está en ningún campo.** En el paso Empresa hay que hacer clic o Tab para escribir; la spec de `primer-arranque` pide el cursor en el primer campo al cambiar de paso, no al llegar. Visto en el recorrido del `0-2-6` (su decisión 8.15). Sin change asignado. Issue [#43](https://github.com/DataDave-Dev/osme/issues/43).
- **Desactivar salta la limpieza de la contraseña temporal.** En el detalle de una cuenta, pulsar Desactivar con el formulario de contraseña temporal abierto lo oculta sin borrar lo escrito ni su aviso: al cancelar y reabrirlo, la contraseña reaparece a la vista. Nunca se envió. Cancelar sí limpia (`users.tsx`, `cancelPassword`). Sin change asignado. Issue [#44](https://github.com/DataDave-Dev/osme/issues/44).

Llevados aquí por David De Leon (DataDave-Dev) el 2026-12-01, al decidir las revisiones del change `0-3-1` (su decisión 16). No impiden cerrarlo. Los dos de seguridad no llevan issue, como pide `SECURITY.md`.

- **Un campo obligatorio se cumple con un carácter invisible** (un espacio de ancho cero): el título de un ticket, o la solución al resolverlo. No da acceso a nada. Toca la validación de todos los formularios, en el servidor y en la interfaz (decisión 16, punto 6). Sin change asignado.
- **No hay límite a cuántas exportaciones de la Bitácora corren a la vez por cuenta.** Cada descarga ocupa una conexión a la base mientras dura; solo exporta quien tiene ese permiso. Pide decidir el límite (decisión 16, punto 5). **Se decide con los otros límites de exposición.**
- **Funciones largas y montaje de pruebas copiado:** `DocumentsApi.MapRoutes`, `Detail` (`record.tsx`), `ChangeLogScreen` y `DocumentForm` pasan de cincuenta líneas, y el montaje del servidor de prueba está copiado en `ChangeLogApiTests`, `DocumentUpdateTests`, `DocumentFlowTests` y `TicketAttentionTests` (decisión 16, punto 15). Sin change asignado; sin issue todavía.

Llevado aquí por David De Leon (DataDave-Dev) el 2026-12-01, al detallar el change `0-3-1` (su decisión 9).

- **Los cambios de cuentas, roles y ajustes de acceso no están en la bitácora de cambios.** Siguen en el registro del servidor, donde los dejó la decisión 11 del `0-2-1` "hasta que exista la bitácora". Llevarlos toca Usuarios, Roles y Ajustes y pide su propia revisión. Sin change asignado; sin issue todavía.

Llevados aquí al construir el change `0-3-3`, por lo decidido en su `design.md` (David De Leon, DataDave-Dev, 2026-12-01 y 2026-12-02). No impiden cerrarlo. Los de sus revisiones independientes se agregan cuando un desarrollador los decida.

- **No hay tope de espacio ni de subidas simultáneas para los adjuntos**, por cuenta ni por instalación. Caben 20 archivos de 10 MB por registro: quien puede levantar tickets puede ocupar 200 MB por cada uno y llenar el disco del servidor. Fijar un tope pide un valor (decisión 21, punto 13, del `0-3-3`; [decisión 0041](../../decisiones/0041-comentarios-y-adjuntos.md)). Es de seguridad: sin issue. **Se decide con los otros límites de exposición.**
- **La conversación se corta a los 200 comentarios más recientes**, y los anteriores no se pueden ver en pantalla: la pantalla solo dice que hay más (decisión 16 del `0-3-3`). Espera a la paginación. Sin change asignado; sin issue todavía.
- **Quien puede comentar en un registro puede agotar sus 100 archivos** subiendo y quitando 100 veces: desde ahí nadie puede adjuntarle nada (decisión 29, punto 5, del `0-3-3`). Queda en la bitácora quién lo hizo. Sin change asignado; sin issue todavía.
- **El nombre de un archivo con comillas subido desde un navegador queda con `%22`** en lugar de las comillas (decisión 22, punto 8, del `0-3-3`). Sin change asignado; sin issue todavía.

Lo que las revisiones del `0-3-2` dejaron como límite conocido (David De Leon, DataDave-Dev, 2026-12-04; `design.md` del change, decisión 21). Sin change asignado; sin issue todavía.

- **Un valor de fábrica omitido porque el cliente ya usa su nombre se reintenta en cada arranque.** El aviso se repite en el registro del servidor, y el valor aparece, al final del orden, si el cliente renombra el suyo.
- **Que dos nombres de un catálogo sean el mismo sin distinguir mayúsculas depende de la configuración regional de la base** (`lower()` de PostgreSQL): con `lc_ctype=C`, "CRÍTICA" y "Crítica" podrían convivir.
- **El nombre de un valor no admite ZWJ, ZWNJ ni selectores de variación**, que el persa, lenguas índicas, los emoji compuestos y emoji como ❤️ o ⚠️ usan: se rechazan con todo lo invisible, para que dos nombres que se ven iguales no convivan.
- **Un arranque que cambia la estructura, con un servidor anterior todavía atendiendo sobre la misma base, puede interbloquearse con una petición**; PostgreSQL corta a uno de los dos. Sin nada que cambiar, el arranque no toma ninguna tabla, salvo el catálogo que tenga un valor de fábrica omitido por nombre repetido: la siembra lo toma en cada arranque.
- **En el nombre de un valor siguen pasando caracteres de uso privado y no asignados**, que pintan un recuadro o nada.
- **Un catálogo de miles de valores se entrega entero**, sin paginación ni buscador, hasta la entrega 0.4.

Lo que el cierre del `0-3-3` dejó sin comprobar, llevado aquí a pedido de David De Leon (DataDave-Dev) el 2026-12-02, al firmarlo. Sin change asignado; sin issue todavía.

- **Safari (WebKit) no se probó.** Las pruebas de navegador pasan en Chromium y en Firefox; el WebKit de Playwright no arranca en el equipo donde se construyó, por bibliotecas del sistema que faltan. Falta correrlas en WebKit o ver las pantallas en un Safari real.
- **Ningún aviso se oyó con un lector de pantalla.** Que la región `status` anuncie "Comentario publicado." y "Adjunto quitado.", también dos veces seguidas, está razonado y probado en el árbol de la página, no oído (decisión 28, punto 2, del `0-3-3`). Lo mismo vale para el cursor tras "Quitar" y los botones con `aria-disabled`.
- **El vaciado a disco de una subida no tiene prueba propia.** Un disco que deja crear el archivo y no escribirlo debe responder como error del servidor (decisión 29, punto 1); solo está probado el fallo al crearlo.
- **Las correcciones de la decisión 29 del `0-3-3` no pasaron por una revisión independiente:** los caracteres que se suman a los rechazados en un nombre, el docx con algo añadido al final, el candado de la carpeta de datos, los botones con `aria-disabled` y el vaciado a disco.
- **El recorrido a la vista del `0-3-3` es anterior a las correcciones de sus decisiones 27 a 29.** Lo que cambió después en pantalla está cubierto por pruebas, no por un recorrido nuevo.
- **El candado de la carpeta de datos es el del sistema de archivos:** en una carpeta de red que no lo respete, dos servidores podrían arrancar sobre la misma (decisión 29, punto 8).

Llevado aquí el 2026-12-26 por la revisión independiente de los arreglos de los issues #32, #36 y #38. No impide cerrarlos.

- **Reintentar una edición que sí se guardó dice que la cambió otra persona.** Si el servidor tarda más de 30 segundos pero guarda, el segundo intento lleva la versión anterior y el aviso dice "Otra persona cambió este registro… Nada se guardó", que en ese caso es falso. No se pierde nada: al recargar se ve lo guardado. Leído en el código, sin verlo en pantalla. Sin change asignado; sin issue todavía.
- **Enter mantenido en un botón que no envía un formulario repite la acción.** En la lista de Usuarios, dejar oprimido Enter sobre "Sí, desactivar" vuelve a enviar tras cada rechazo hasta soltar la tecla; en "Desbloquear" sale un solo envío, pero el menú "Más" se abre y se cierra solo. No duplica ni bloquea nada. Contarlo como una pulsación en todos los botones quitaría la repetición de "Subir" y "Bajar" de los catálogos y del calendario, donde puede servir. Sin change asignado; sin issue todavía.
- **"Desactivar cuenta" deja el cursor en ninguna parte.** Al elegirla en el menú "Más" con el teclado, aparece la confirmación pero el cursor no pasa a ella. Es anterior a estos arreglos. Sin change asignado; sin issue todavía.

Llevado aquí el 2026-12-28 por la revisión independiente del change `0-5-1`. No impide cerrarlo.

- **Actualizar puede pedir que se reinicie el equipo una y otra vez** si OSME se desinstaló con su base de datos mal cerrada, y después se abre un instalador más nuevo. Salida: instalar primero la misma versión que había, y luego la nueva. Sin change asignado; sin issue todavía.

Llevado aquí el 2026-12-28 por la prueba en una PC real del change `0-5-1`. No impide cerrarlo.

- **En Edge salen dos ojos en el campo de la contraseña:** el del navegador y el de OSME. Los dos sirven y hacen lo mismo. Sin change asignado; sin issue todavía.

Encontrado el 2026-12-29 al preparar el release, en la instalación de prueba del change `0-5-1`.

- **Un reloj adelantado que se corrige con OSME encendido dejaba a la gente fuera y fechaba en el futuro.** Pasa en máquinas virtuales y en equipos con Windows y Linux, que encienden con horas de más. Las entradas hechas antes de la corrección seguían contando durante horas, y al sumar diez desde una dirección nadie más entraba desde ella; los tickets, comentarios y archivos llevaban la hora adelantada hasta reiniciar OSME o hasta que la hora real la alcanzara. **Corregido el 2026-12-29**, sin change: David De Leon (DataDave-Dev) decidió corregirlo antes de publicar, y que los registros sigan la hora real cuando el reloj retrocede más de un minuto; con menos se conserva el orden. Lo escrito antes de la corrección conserva su hora y puede verse fuera de orden.
- **Con ese mismo reloj, una cuenta bloqueada por contraseñas falladas seguía bloqueada las horas de más**, y a `system` ni un administrador la podía desbloquear. De la revisión independiente de la corrección anterior. **Corregido el 2026-12-29**, sin change, por decisión de David De Leon (DataDave-Dev): un bloqueo que termina más allá de lo que dura uno, con un minuto de margen, no cuenta. **Límite conocido**, aceptado por él ese día: si nadie usa la cuenta después de corregir el reloj, ese bloqueo vuelve a contar una vez, 16 minutos como mucho, cuando la hora real se le acerca.
- **Una sesión abierta con el reloj adelantado dura de más esas mismas horas.** Comprobado en la misma revisión: siguió válida 17 horas, cuando el límite sin uso es de 12. Sin change asignado; sin issue todavía.
- **La lista de un documento se corta a los 100 registros más recientes, y no lo decía.** Un ticket viejo que sigue abierto deja de verse; se llega a él desde la Bitácora, con una cuenta que tenga permiso de verla. **Desde el 2026-12-29 la lista lo dice**, sin change, por decisión de David De Leon (DataDave-Dev). La búsqueda y los filtros quedan sin change asignado; sin issue todavía.

## Para las notas del release 0.1

Lo que quien actualiza o instala tiene que saber y no se ve en pantalla. Se junta aquí hasta que se prepare el release (David De Leon, DataDave-Dev, 2026-12-02); el release se lanza como dice [proceso/releases.md](../../proceso/releases.md).

- **Los roles de fábrica ya creados no reciben los permisos nuevos.** En una instalación que ya existía, "Modificar" y "Ver historial" (change `0-3-1`, [decisión 0039](../../decisiones/0039-edicion-bitacora-y-estados.md)) y "Comentar" (change `0-3-3`, [decisión 0041](../../decisiones/0041-comentarios-y-adjuntos.md)) los concede el administrador editando cada rol. Hasta entonces solo el administrador modifica, ve el historial y comenta.
- **La carpeta de adjuntos no entra en ningún respaldo.** Los archivos subidos viven en la carpeta de datos de la instalación, en `attachments`, fuera de la base de datos: respaldar la base no los respalda. Hay que copiarla aparte hasta la entrega 0.7.
- **Restaurar un respaldo anterior de la base borra adjuntos al arrancar.** El servidor borra de esa carpeta lo que la base no nombra: lo subido después del respaldo se pierde sin vuelta atrás. Antes de arrancar contra una base restaurada hay que copiar la carpeta `attachments` (change `0-3-3`, decisión 27, punto 2).
- **La carpeta de datos es de un solo servidor a la vez.** El servidor toma el archivo `osme.lock` en ella al arrancar; un segundo servidor sobre la misma carpeta no arranca y lo dice (change `0-3-3`, decisión 29, punto 8).
- **El campo `priority` del ticket desaparece de la API; en su lugar va `priority_id`.** Quien use la API a mano envía el identificador del valor del catálogo Prioridad; enviar `priority` (`low`, `normal`, `high`) se rechaza como campo desconocido (change `0-3-2`).
- **La prioridad "Normal" pasa a llamarse "Media".** Los tickets anteriores conservan la suya: baja pasa a Baja, normal a Media y alta a Alta. Hay una cuarta de fábrica, Crítica (change `0-3-2`).
- **Esta actualización elimina una columna de la base: hay que respaldar antes.** Al arrancar, el servidor migra `itdesk.ticket.priority` a `priority_id` y elimina la columna vieja. El servidor anterior no sirve contra una base ya migrada; la vuelta atrás es restaurar el respaldo (change `0-3-2`).
- **Los roles de fábrica no traen permisos sobre el catálogo Prioridad.** Solo el administrador lo ve y lo cambia hasta que se concedan en un rol; elegir una prioridad al levantar o editar un ticket no los pide (change `0-3-2`).
- **El idioma se elige en cada navegador, no en la cuenta.** La primera vez se toma el del navegador, y español si no es ninguno de los dos. Al cambiar de equipo se vuelve a elegir (change `0-4-1`, [decisión 0043](../../decisiones/0043-traducciones-y-celular.md)).
- **Los nombres de fábrica se traducen mientras nadie los cambie.** Un rol o una prioridad de fábrica se ve en el idioma de quien mira; en cuanto el cliente lo renombra, su nombre se ve igual en los dos. Lo que ya estaba renombrado antes de actualizar se respeta: el servidor lo reconoce al arrancar, con la columna nueva `core.role.is_renamed` (change `0-4-1`).
- **La Bitácora se exporta en el idioma y la zona horaria de quien la exporta**, ya no en UTC; el archivo se llama `bitacora` o `change-log` según el idioma (change `0-4-1`).
- **Un registro admite 100 archivos en toda su vida, contando los quitados.** Al llegar a ellos no recibe más (change `0-3-3`, decisión 28, punto 8).

## Estimación

Sin estimar todavía. El change 0-1-1 tiene 26 tareas. La velocidad real se conoce al cerrar el primer sprint; con ese dato se estiman los demás. Capacidad: una persona a tiempo parcial.

## Riesgos de la entrega

- **Primer contacto con .NET.** El SDK no está instalado y es lenguaje nuevo para DataDave-Dev. El change 1 absorbe esa curva.
- **Carga de paquetes en contextos separados.** Supuesto sin verificar; es de lo primero que prueba el change 1.
- **El instalador se prueba en Windows** y el entorno de desarrollo es Linux. Hace falta una máquina o máquina virtual de Windows limpia para el change 5.
- **Tres changes tocan seguridad** (acceso, archivos subidos, instalar código): cada uno pide revisión de seguridad antes de archivarse.

## Comandos

```bash
openspec list                                   # changes activos
openspec show c0-1-1-un-ticket-de-punta-a-punta        # ver un change
openspec validate c0-1-1-un-ticket-de-punta-a-punta    # validar
openspec status --change <nombre>               # qué artefactos faltan
```
