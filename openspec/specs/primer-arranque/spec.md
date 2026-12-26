# primer-arranque Specification

## Purpose
TBD - created by archiving change c0-2-1-entrar-al-sistema. Update Purpose after archive.
## Requirements
### Requirement: Una instalación vacía pide crear la empresa y su administrador

El sistema SHALL, mientras no exista ninguna empresa, ofrecer a la cuenta de sistema con sesión iniciada y contraseña propia, como única pantalla, el alta inicial, que pide el nombre de la empresa y el nombre, apellido paterno, apellido materno (opcional), usuario y contraseña de la cuenta de administrador. De la empresa NO SHALL pedir ningún otro dato. El nombre de la empresa SHALL tener como máximo 200 caracteres y cada parte del nombre de la persona 100.

Al completarla, el sistema SHALL crear la empresa y la cuenta de administrador juntas o ninguna. La cuenta de sistema SHALL seguir con su sesión, y la cuenta de administrador SHALL poder entrar con el usuario y la contraseña escritos en el alta.

La contraseña del administrador SHALL cumplir las mismas reglas que cualquier otra.

#### Scenario: Primer arranque
- **WHEN** alguien abre el sistema recién instalado
- **THEN** ve la pantalla de entrada y ninguna otra

#### Scenario: La cuenta de sistema llega al alta inicial
- **WHEN** la cuenta de sistema entra con la contraseña temporal del registro y la cambia por una propia, en una instalación sin empresa
- **THEN** ve la pantalla de alta inicial y ninguna otra

#### Scenario: Alta inicial completa
- **WHEN** la cuenta de sistema llena el nombre de la empresa y los datos del administrador con una contraseña válida y guarda
- **THEN** la empresa y la cuenta quedan creadas
- **AND** la cuenta de sistema queda dentro de la aplicación con la misma sesión
- **AND** la persona administradora puede entrar con el usuario y la contraseña escritos en el alta

#### Scenario: Contraseña que no cumple las reglas
- **WHEN** intenta completar el alta inicial con una contraseña que no cumple las reglas
- **THEN** el alta se rechaza señalando la contraseña
- **AND** no se crea ni la empresa ni la cuenta

#### Scenario: Usuario reservado para el administrador
- **WHEN** intenta completar el alta inicial dando a la cuenta de administrador el usuario de la cuenta de sistema
- **THEN** el alta se rechaza señalando el usuario
- **AND** no se crea ni la empresa ni la cuenta

### Requirement: Nada más funciona hasta completar el alta inicial

El sistema NO SHALL atender, mientras no exista empresa, ninguna operación distinta de consultar el estado de la instalación, entrar, salir, cambiar la contraseña propia y completar el alta inicial.

El sistema NO SHALL tener ninguna contraseña de fábrica. Mientras no exista empresa, la única cuenta SHALL ser la de sistema.

#### Scenario: Consultar documentos antes del alta inicial
- **WHEN** la cuenta de sistema, con sesión, pide la lista de cualquier documento en una instalación sin empresa
- **THEN** la respuesta indica que falta el alta inicial
- **AND** no devuelve ningún dato ni la lista de documentos disponibles

#### Scenario: Entrar antes del alta inicial con la cuenta de sistema
- **WHEN** se inicia sesión con la cuenta de sistema y su contraseña en una instalación sin empresa
- **THEN** la entrada se acepta

#### Scenario: Intentar entrar antes del alta inicial
- **WHEN** se intenta iniciar sesión con cualquier otro usuario en una instalación sin empresa
- **THEN** la entrada se rechaza igual que una contraseña equivocada

#### Scenario: Estado sin sesión antes del alta inicial
- **WHEN** alguien sin sesión consulta el estado de una instalación sin empresa
- **THEN** la respuesta dice que no hay sesión
- **AND** no trae ninguna contraseña ni dato de la cuenta de sistema

### Requirement: El alta inicial ocurre una sola vez

El sistema SHALL aceptar el alta inicial solo de la cuenta de sistema, con sesión iniciada y contraseña propia, venga de la máquina que venga. El sistema SHALL rechazarla cuando ya exista una empresa, y NO SHALL modificar la empresa ni las cuentas existentes.

#### Scenario: Segundo intento de alta inicial
- **WHEN** se envía el alta inicial a una instalación que ya tiene empresa
- **THEN** la petición se rechaza
- **AND** la empresa y las cuentas existentes no cambian

#### Scenario: Dos altas iniciales al mismo tiempo
- **WHEN** llegan dos altas iniciales simultáneas de la cuenta de sistema a una instalación sin empresa
- **THEN** una se acepta y la otra se rechaza
- **AND** queda una sola empresa y una sola cuenta de administrador personal

#### Scenario: Alta inicial sin sesión
- **WHEN** alguien sin sesión envía el alta inicial a una instalación sin empresa, desde la máquina del servidor o desde otra
- **THEN** la petición se rechaza por falta de sesión
- **AND** no se crea ni la empresa ni la cuenta

#### Scenario: Alta inicial con la contraseña temporal sin cambiar
- **WHEN** la cuenta de sistema entra con la contraseña temporal y envía el alta inicial sin haberla cambiado
- **THEN** la petición se rechaza indicando que debe cambiar la contraseña
- **AND** no se crea ni la empresa ni la cuenta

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

### Requirement: Nada se crea antes de confirmar la revisión

El sistema SHALL mostrar en el paso Revisar el nombre de la empresa, el nombre completo de la persona y su usuario, y SHALL crear la empresa y la cuenta de administrador solo cuando la persona lo confirma en ese paso. La revisión NO SHALL mostrar la contraseña.

#### Scenario: Revisión de lo escrito
- **WHEN** la persona llena los tres primeros pasos y avanza
- **THEN** ve el nombre de la empresa, su nombre completo y su usuario
- **AND** la revisión no muestra la contraseña

#### Scenario: Nada se envía antes de confirmar
- **WHEN** la persona recorre los pasos hasta la revisión sin confirmar
- **THEN** no se ha creado ninguna empresa ni cuenta

#### Scenario: Confirmar la revisión
- **WHEN** la persona confirma la revisión con datos válidos
- **THEN** la empresa y la cuenta quedan creadas con lo escrito en los pasos
- **AND** queda dentro de la aplicación

### Requirement: Un dato rechazado devuelve al paso donde se pidió

El sistema SHALL, cuando el alta inicial se rechaza por uno o más datos, llevar a la persona al primer paso que tenga un dato rechazado, marcar cada dato rechazado con su motivo, poner el cursor en el primero de ese paso y conservar todo lo escrito.

El sistema SHALL, cuando las dos contraseñas escritas no coinciden, detener el alta antes de enviarla y llevar a la persona al paso Acceso.

#### Scenario: Rechazo de un dato del paso Acceso
- **WHEN** la persona confirma la revisión con un usuario de formato inválido y una contraseña que no cumple las reglas
- **THEN** vuelve al paso Acceso, con el usuario marcado, las reglas incumplidas marcadas y el cursor en el usuario
- **AND** lo escrito sigue ahí

#### Scenario: Rechazo de un dato de un paso anterior
- **WHEN** la persona confirma la revisión y el servidor rechaza el nombre de la empresa y la contraseña
- **THEN** vuelve al paso Empresa, con el nombre de la empresa marcado y el cursor en él

#### Scenario: Contraseñas que no coinciden
- **WHEN** la persona confirma la revisión habiendo escrito dos contraseñas distintas
- **THEN** vuelve al paso Acceso, con la repetición marcada como distinta
- **AND** no se envía nada al servidor

