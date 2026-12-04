## MODIFIED Requirements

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

## ADDED Requirements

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
