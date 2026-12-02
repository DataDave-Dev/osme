## MODIFIED Requirements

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

## ADDED Requirements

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
