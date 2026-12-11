## MODIFIED Requirements

### Requirement: El alta inicial se llena en cuatro pasos

El sistema SHALL pedir los datos del alta inicial en cuatro pasos, uno a la vez y en este orden, con sus títulos y textos en el idioma activo: empresa (nombre de la empresa), cuenta de la persona (nombre, apellido paterno y apellido materno opcional), acceso (usuario, contraseña y repetir contraseña) y revisión.

El sistema SHALL decir en todo momento qué paso se está llenando y cuántos son, SHALL marcar los pasos ya hechos, SHALL anunciar a los lectores de pantalla qué pasos ya están completados y cuál es el actual también en pantallas angostas donde la lista lateral de pasos no se dibuja a la vista, SHALL permitir avanzar y retroceder entre pasos conservando lo escrito, y SHALL dejar el cursor en el primer campo del paso que llega.

El sistema SHALL señalar con un asterisco cada dato obligatorio del paso, y NO SHALL avanzar mientras falte alguno: SHALL marcar cada obligatorio vacío con el motivo en el idioma activo y poner el cursor en el primero. Avanzar NO SHALL juzgar nada más de lo escrito. Retroceder NO SHALL exigir nada.

#### Scenario: Primer paso
- **WHEN** la cuenta de sistema llega al alta inicial
- **THEN** ve el primer paso, que pide solo el nombre de la empresa, y la indicación del paso 1 de 4 en el idioma activo
- **AND** no se le ofrece crear la empresa ni volver a un paso anterior

#### Scenario: Avanzar al paso siguiente
- **WHEN** escribe el nombre de la empresa y avanza
- **THEN** ve el segundo paso y ya no los campos del primero
- **AND** el primer paso queda marcado como hecho, con el nombre que escribió

#### Scenario: Lector de pantalla en pantalla angosta conoce los pasos hechos
- **WHEN** la persona avanza al tercer paso del alta inicial en una pantalla de menos de 820 px de ancho
- **THEN** la lista lateral de pasos no ocupa lugar a la vista
- **AND** un lector de pantalla recibe cuáles pasos ya están completados y cuál es el paso actual en el idioma activo

#### Scenario: Avanzar sin un dato obligatorio
- **WHEN** en el segundo paso deja vacío el primer apellido y avanza
- **THEN** sigue en el segundo paso, con el primer apellido marcado como obligatorio en el idioma activo y el cursor en él
- **AND** no se envía nada al servidor

#### Scenario: El dato opcional no frena
- **WHEN** en el segundo paso deja vacío el segundo apellido y avanza
- **THEN** ve el paso de acceso

#### Scenario: Avanzar no juzga el formato
- **WHEN** en el paso de acceso escribe un usuario de formato inválido, con todo lo obligatorio lleno, y avanza
- **THEN** ve la revisión

#### Scenario: Retroceder conserva lo escrito
- **WHEN** llega a la revisión y retrocede paso por paso hasta el primero
- **THEN** cada paso muestra lo que se había escrito en él

#### Scenario: Retroceder con un obligatorio vacío
- **WHEN** en el paso de acceso, sin haber escrito nada, retrocede
- **THEN** ve el segundo paso, sin ningún dato marcado

#### Scenario: El cursor al cambiar de paso
- **WHEN** la persona avanza o retrocede a un paso que pide datos
- **THEN** el cursor queda en el primer campo de ese paso
