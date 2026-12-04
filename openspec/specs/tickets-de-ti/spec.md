# tickets-de-ti Specification

## Purpose
TBD - created by archiving change c0-1-1-un-ticket-de-punta-a-punta. Update Purpose after archive.
## Requirements
### Requirement: Se puede levantar un ticket de sistemas

El módulo de TI interno SHALL ofrecer el documento ticket con título, descripción y prioridad.

El título SHALL ser obligatorio y de una longitud máxima definida. La descripción SHALL ser opcional. La prioridad SHALL ser un valor activo del catálogo Prioridad, y SHALL quedar en la prioridad predeterminada de ese catálogo cuando no se indique.

Todo ticket SHALL registrar la fecha y hora en que se levantó, asignada por el servidor.

#### Scenario: Levantar un ticket desde el navegador
- **WHEN** alguien abre el alta de tickets, escribe un título y una descripción y guarda
- **THEN** el ticket queda guardado con la prioridad predeterminada y su fecha de alta
- **AND** aparece en la lista de tickets

#### Scenario: Ticket sin título
- **WHEN** alguien intenta guardar un ticket sin título
- **THEN** el ticket no se guarda
- **AND** la pantalla señala que el título es obligatorio

#### Scenario: Prioridad que no existe
- **WHEN** se da de alta un ticket por la API con una prioridad que no es un valor activo del catálogo
- **THEN** el alta se rechaza señalando la prioridad
- **AND** no se guarda nada

#### Scenario: Prioridad con el campo anterior
- **WHEN** se da de alta un ticket por la API enviando la prioridad como el texto de antes, en el campo de antes
- **THEN** el alta se rechaza nombrando ese campo como desconocido
- **AND** no se guarda nada

### Requirement: Los tickets levantados se pueden consultar

El módulo SHALL mostrar la lista de tickets con su título, prioridad y fecha de alta, los más recientes primero, y SHALL permitir abrir un ticket para ver todos sus datos.

#### Scenario: Consultar la lista
- **WHEN** hay tickets levantados y se abre la lista
- **THEN** se ven con título, prioridad y fecha, los más recientes primero

#### Scenario: Los tickets sobreviven a un reinicio
- **WHEN** se levanta un ticket y el servidor se reinicia
- **THEN** el ticket sigue en la lista con los mismos datos

### Requirement: TI interno trae de fábrica los roles técnico de sistemas y solicitante

El módulo de TI interno SHALL traer dos roles de fábrica:

- **Técnico de sistemas**: levanta tickets, ve todos los tickets, los modifica, ve su historial y los comenta.
- **Solicitante**: levanta tickets, ve solo los que levantó y los comenta. No los modifica ni ve su historial.

Ambos SHALL quedar disponibles para asignar al cargar el módulo por primera vez, y SHALL poder editarse como cualquier otro rol.

Quien no tenga un rol que conceda ver tickets ni sea administrador NO SHALL ver tickets ni que el documento existe.

#### Scenario: Un técnico ve los tickets de todos
- **WHEN** un solicitante levanta un ticket y un técnico de sistemas abre la lista de tickets
- **THEN** el técnico ve ese ticket

#### Scenario: Un técnico modifica y ve el historial
- **WHEN** un técnico de sistemas, en una instalación nueva, abre un ticket que levantó un solicitante
- **THEN** se le ofrece editarlo, cambiar su estado y asignarlo
- **AND** ve su historial

#### Scenario: Un solicitante no modifica su ticket
- **WHEN** un solicitante abre un ticket que levantó
- **THEN** ve sus datos y su estado
- **AND** no se le ofrece editarlo, cambiar su estado ni asignarlo, ni ve su historial
- **AND** enviar un cambio por la API se rechaza por falta de permiso

#### Scenario: Un solicitante comenta y adjunta en su ticket
- **WHEN** un solicitante, en una instalación nueva, abre un ticket que levantó
- **THEN** se le ofrece comentar y adjuntar
- **AND** no se le ofrece marcar el comentario como nota interna

#### Scenario: Un solicitante ve solo los suyos
- **WHEN** dos solicitantes levantan un ticket cada uno y el primero abre la lista de tickets
- **THEN** ve su ticket
- **AND** no ve el del otro solicitante

#### Scenario: Un solicitante abre el ticket de otro por su dirección
- **WHEN** un solicitante abre la dirección del ticket que levantó otra persona
- **THEN** la pantalla dice que no se encontró
- **AND** no muestra ningún dato de ese ticket

#### Scenario: Cuenta sin rol de TI interno
- **WHEN** una cuenta sin ningún rol que conceda ver tickets entra al sistema
- **THEN** no se le ofrece la lista de tickets
- **AND** pedirla por la API responde como si el documento no existiera

#### Scenario: Un rol a la medida da acceso a tickets
- **WHEN** un administrador crea un rol que concede ver todos los tickets pero no levantarlos, y lo asigna a una cuenta
- **THEN** esa cuenta ve la lista de tickets
- **AND** no se le ofrece levantar uno

### Requirement: Cada ticket registra quién lo levantó

Todo ticket SHALL registrar la cuenta que lo levantó, asignada por el servidor a partir de la sesión.

#### Scenario: Levantar un ticket con sesión iniciada
- **WHEN** un solicitante levanta un ticket
- **THEN** el ticket queda con ese solicitante como quien lo levantó
- **AND** aparece en su lista de tickets

#### Scenario: Levantar un ticket a nombre de otro
- **WHEN** se da de alta un ticket por la API enviando a otra cuenta como quien lo levanta
- **THEN** el ticket queda a nombre de la cuenta de la sesión

### Requirement: La descripción de un ticket tiene un máximo

La descripción de un ticket SHALL admitir hasta 10 000 caracteres.

#### Scenario: Descripción en el máximo
- **WHEN** alguien levanta un ticket con una descripción de 10 000 caracteres
- **THEN** el ticket se guarda

#### Scenario: Descripción sobre el máximo
- **WHEN** alguien levanta un ticket con una descripción de 10 001 caracteres
- **THEN** se rechaza señalando la descripción y su máximo
- **AND** no se guarda nada

### Requirement: Un ticket pasa por abierto, en proceso, resuelto y cerrado

Todo ticket SHALL tener uno de cuatro estados: abierto, en proceso, resuelto o cerrado, y SHALL nacer abierto.

El módulo SHALL permitir solo estas transiciones: de abierto a en proceso, de en proceso a resuelto, de resuelto a cerrado y de resuelto a en proceso. Cerrado SHALL ser un estado final: un ticket cerrado NO SHALL cambiar de estado ni admitir ninguna otra modificación, tampoco de a quién está asignado.

Los tickets levantados antes de que existieran los estados SHALL quedar abiertos.

#### Scenario: Recorrido completo
- **WHEN** un técnico pasa un ticket abierto a en proceso, lo resuelve con su solución y lo cierra
- **THEN** el ticket queda cerrado
- **AND** su historial muestra los tres cambios de estado, con quién y cuándo

#### Scenario: Reabrir un ticket resuelto
- **WHEN** un técnico pasa un ticket resuelto a en proceso
- **THEN** el ticket queda en proceso

#### Scenario: Saltar pasos
- **WHEN** se pide por la API pasar un ticket abierto a resuelto o a cerrado
- **THEN** el cambio se rechaza diciendo que desde abierto solo se pasa a en proceso
- **AND** el ticket sigue abierto

#### Scenario: Reabrir un ticket cerrado
- **WHEN** se pide por la API pasar un ticket cerrado a cualquier otro estado
- **THEN** el cambio se rechaza
- **AND** el ticket sigue cerrado

#### Scenario: Editar o reasignar un ticket cerrado
- **WHEN** se pide por la API cambiar el título o la cuenta asignada de un ticket cerrado
- **THEN** el cambio se rechaza
- **AND** el detalle de un ticket cerrado no ofrece ninguna acción

#### Scenario: Tickets anteriores
- **WHEN** el servidor arranca con tickets levantados antes de este change
- **THEN** esos tickets aparecen abiertos y sin asignar, con sus demás datos iguales

### Requirement: Un ticket no se resuelve sin decir la solución

El ticket SHALL tener un campo de solución, de texto largo y hasta 10 000 caracteres, que puede quedar vacío mientras el ticket no esté resuelto.

El módulo NO SHALL permitir pasar un ticket a resuelto con la solución vacía, ni dejarla vacía mientras esté resuelto. La solución SHALL poder corregirse mientras el ticket no esté cerrado, y SHALL conservarse cuando un ticket resuelto vuelve a en proceso.

La solución SHALL verla todo el que puede ver el ticket.

#### Scenario: Resolver sin solución
- **WHEN** un técnico intenta pasar a resuelto un ticket en proceso sin escribir la solución
- **THEN** el ticket no cambia de estado
- **AND** la pantalla señala la solución como obligatoria

#### Scenario: Resolver con solución
- **WHEN** un técnico escribe la solución y pasa el ticket a resuelto
- **THEN** el ticket queda resuelto con esa solución a la vista en su detalle

#### Scenario: Borrar la solución de un ticket resuelto
- **WHEN** un técnico edita un ticket resuelto y deja la solución vacía
- **THEN** el cambio se rechaza señalando la solución
- **AND** el ticket conserva su solución

#### Scenario: La solución al reabrir
- **WHEN** un técnico pasa un ticket resuelto a en proceso
- **THEN** el ticket conserva la solución que tenía y se puede corregir

#### Scenario: Solución sobre el máximo
- **WHEN** se envía una solución de 10 001 caracteres
- **THEN** se rechaza señalando la solución y su máximo

#### Scenario: El solicitante ve la solución
- **WHEN** un solicitante abre un ticket suyo ya resuelto
- **THEN** ve la solución

### Requirement: Un ticket se asigna a quien lo atiende

El ticket SHALL poder asignarse a una cuenta de persona, activa, que puede modificar tickets, y SHALL nacer sin asignar y sin solución, aunque quien lo levanta envíe otra cosa. La cuenta de sistema NO SHALL ser asignable.

Quien puede modificar tickets SHALL poder asignar un ticket a cualquiera de esas cuentas, y tomarlo para sí con una sola acción.

Asignar o tomar un ticket NO SHALL cambiar su estado. Un ticket asignado SHALL poder volver a quedar sin asignar.

La lista de tickets SHALL mostrar el estado y a quién está asignado cada uno.

El detalle del ticket SHALL mostrar a quién está asignado, por su nombre, a todo el que puede ver el ticket.

#### Scenario: Tomar un ticket
- **WHEN** un técnico toma un ticket abierto sin asignar
- **THEN** el ticket queda asignado a ese técnico
- **AND** sigue abierto

#### Scenario: Asignar a un compañero
- **WHEN** un técnico asigna un ticket a otro técnico
- **THEN** el ticket queda asignado a ese otro técnico
- **AND** el historial muestra quién lo asignó, cuándo y a quién

#### Scenario: Quitar la asignación
- **WHEN** un técnico deja sin asignar un ticket asignado
- **THEN** el ticket queda sin asignar y en el mismo estado

#### Scenario: La lista muestra estado y asignado
- **WHEN** alguien abre la lista de tickets
- **THEN** cada ticket muestra su estado como etiqueta y el nombre de quien lo atiende, o nada si no está asignado

#### Scenario: Asignar a un solicitante
- **WHEN** se pide por la API asignar un ticket a una cuenta que solo tiene el rol Solicitante
- **THEN** el cambio se rechaza señalando la cuenta asignada
- **AND** el ticket sigue como estaba

#### Scenario: Levantar un ticket ya asignado y resuelto
- **WHEN** un solicitante levanta un ticket por la API enviando una cuenta asignada, una solución y el estado resuelto
- **THEN** el ticket queda abierto, sin asignar y sin solución

#### Scenario: El solicitante ve quién atiende su ticket
- **WHEN** un solicitante abre un ticket suyo que un técnico tomó
- **THEN** ve el nombre del técnico asignado
- **AND** no ve su usuario ni ningún otro dato de esa cuenta

#### Scenario: Lista de asignables para un solicitante
- **WHEN** un solicitante pide por la API la lista de cuentas a las que se puede asignar un ticket
- **THEN** la petición se rechaza
- **AND** no recibe ninguna cuenta

### Requirement: Un ticket se conversa

El ticket SHALL admitir comentarios y adjuntos. Quien puede comentar tickets SHALL poder comentar y adjuntar en los que ve mientras no estén cerrados, y un ticket cerrado NO SHALL admitir comentarios ni adjuntos, ni que se quite ninguno.

Comentar, adjuntar o quitar un adjunto NO SHALL cambiar el estado del ticket, su cuenta asignada ni su solución.

#### Scenario: El solicitante explica y muestra el problema
- **WHEN** un solicitante levanta un ticket, escribe un comentario y adjunta una foto
- **THEN** un técnico de sistemas que abre el ticket lee el comentario y descarga la foto

#### Scenario: El técnico responde
- **WHEN** un técnico de sistemas comenta en el ticket de un solicitante
- **THEN** el solicitante lee el comentario al abrir su ticket

#### Scenario: Comentar no mueve el ticket
- **WHEN** un técnico de sistemas comenta en un ticket abierto y sin asignar
- **THEN** el ticket sigue abierto y sin asignar

#### Scenario: Ticket cerrado
- **WHEN** un ticket está cerrado
- **THEN** no se ofrece comentar, adjuntar ni quitar adjuntos
- **AND** enviar un comentario o un archivo por la API se rechaza
- **AND** su conversación y sus adjuntos se siguen viendo y descargando

#### Scenario: Ticket reabierto
- **WHEN** un ticket resuelto se reabre
- **THEN** se puede volver a comentar y adjuntar en él

### Requirement: Los técnicos se coordinan con notas internas que el solicitante no ve

Quien ve todos los tickets SHALL poder dejar notas internas en cualquiera de ellos, con o sin adjuntos. Quien ve solo los tickets que levantó NO SHALL ver las notas internas de sus tickets, ni sus adjuntos, ni señal alguna de que existen.

#### Scenario: Nota interna entre técnicos
- **WHEN** un técnico de sistemas deja una nota interna con una captura en el ticket de un solicitante
- **THEN** otro técnico de sistemas la lee y descarga la captura
- **AND** el solicitante no la ve en su ticket, ni recibe su texto ni su captura por la API

#### Scenario: El solicitante no puede dejar una nota interna
- **WHEN** un solicitante envía por la API un comentario marcado como nota interna en su ticket
- **THEN** se rechaza por falta de permiso
- **AND** no se guarda nada

#### Scenario: Un rol a la medida que ve todo sin modificar
- **WHEN** un administrador crea un rol que concede ver todos los tickets y comentarlos, sin modificarlos, y lo asigna a una cuenta
- **THEN** esa cuenta lee y deja notas internas
- **AND** no se le ofrece editar el ticket, cambiar su estado ni asignarlo

### Requirement: La prioridad del ticket es un catálogo que la empresa configura

El módulo de TI interno SHALL ofrecer el catálogo Prioridad, con nombre de hasta 60 caracteres y un tono por valor, elegido entre neutro, información, bien, atención y urgente, neutro cuando no se indique.

El catálogo SHALL traer de fábrica, en este orden: Baja, de tono información; Media, de tono neutro y predeterminada; Alta, de tono atención; y Crítica, de tono urgente.

Quien puede levantar o modificar tickets SHALL poder elegir entre las prioridades activas, en el orden del catálogo, sin necesitar ningún permiso sobre el catálogo. Un ticket SHALL seguir mostrando su prioridad aunque se desactive.

La lista y el detalle del ticket SHALL mostrar la prioridad por su nombre, con su tono, a todo el que puede ver el ticket.

Los roles de fábrica Técnico de sistemas y Solicitante NO SHALL traer ningún permiso sobre el catálogo Prioridad.

#### Scenario: Instalación nueva
- **WHEN** el servidor carga TI interno por primera vez
- **THEN** el catálogo Prioridad tiene Baja, Media, Alta y Crítica, en ese orden
- **AND** Media es la predeterminada

#### Scenario: La empresa agrega una prioridad
- **WHEN** un administrador agrega la prioridad "Puede esperar" y un solicitante abre el alta de tickets
- **THEN** el solicitante puede elegir "Puede esperar"

#### Scenario: La empresa cambia la predeterminada
- **WHEN** un administrador marca Baja como predeterminada y un solicitante levanta un ticket sin tocar la prioridad
- **THEN** el ticket queda con prioridad Baja

#### Scenario: La empresa desactiva una prioridad en uso
- **WHEN** un administrador desactiva Crítica habiendo tickets con ella
- **THEN** esos tickets siguen mostrando Crítica
- **AND** Crítica ya no se ofrece al levantar ni al editar otro ticket

#### Scenario: La empresa renombra una prioridad
- **WHEN** un administrador renombra Alta a "Urgente"
- **THEN** los tickets que la tenían muestran "Urgente"

#### Scenario: Un solicitante elige prioridad sin ver el catálogo
- **WHEN** un solicitante, en una instalación nueva, levanta un ticket eligiendo Alta
- **THEN** el ticket queda con prioridad Alta
- **AND** al solicitante no se le ofrece la pantalla del catálogo Prioridad
- **AND** pedir por la API la lista del catálogo le responde que no se encontró

#### Scenario: Un técnico no administra las prioridades
- **WHEN** un técnico de sistemas, en una instalación nueva, entra al sistema
- **THEN** no se le ofrece la pantalla del catálogo Prioridad
- **AND** dar de alta o desactivar una prioridad por la API se le rechaza

#### Scenario: El solicitante ve la prioridad de su ticket
- **WHEN** un solicitante abre un ticket suyo
- **THEN** ve su prioridad por su nombre, con su tono

### Requirement: Los tickets anteriores conservan su prioridad

Los tickets levantados cuando la prioridad era una lista fija SHALL conservar su prioridad al actualizar: los de baja SHALL quedar en Baja, los de normal en Media y los de alta en Alta. Nada más de esos tickets SHALL cambiar.

#### Scenario: Actualizar una instalación con tickets
- **WHEN** el servidor arranca sobre una base con tickets de prioridad baja, normal y alta
- **THEN** esos tickets muestran Baja, Media y Alta, en ese orden
- **AND** su título, su estado, su cuenta asignada, su solución y su conversación son los mismos
- **AND** su historial no gana ningún movimiento

