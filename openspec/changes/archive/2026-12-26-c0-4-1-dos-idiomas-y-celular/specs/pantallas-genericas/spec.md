## MODIFIED Requirements

### Requirement: La lista de un documento se dibuja a partir de su descripción

La interfaz SHALL mostrar, para cualquier documento, una lista de sus registros cuyas columnas o campos visibles salen de la descripción que publica el servidor en el idioma activo, sin código de pantalla propio de ese documento. En pantallas de 768 px de ancho o más los registros SHALL verse en filas y columnas de tabla; en pantallas de menos de 768 px de ancho SHALL verse como tarjetas apiladas con sus rótulos.

Mientras los datos cargan, la interfaz SHALL indicarlo. Cuando no haya registros, SHALL decirlo y ofrecer crear el primero. Cuando el servidor no responda, SHALL decirlo y ofrecer reintentar.

#### Scenario: Lista con registros
- **WHEN** se abre la lista de un documento que tiene registros en pantalla de 768 px o más
- **THEN** se ven en filas, los más recientes primero, con las columnas de su descripción en el idioma activo

#### Scenario: Lista con registros en celular
- **WHEN** se abre la lista de un documento que tiene registros en pantalla de menos de 768 px
- **THEN** se ven como tarjetas apiladas, los más recientes primero, con los campos y rótulos de su descripción en el idioma activo y sin desplazamiento horizontal

#### Scenario: Lista vacía
- **WHEN** se abre la lista de un documento sin registros
- **THEN** la pantalla dice que no hay ninguno y ofrece crear el primero en el idioma activo

#### Scenario: El servidor no responde
- **WHEN** se abre la lista y el servidor no contesta
- **THEN** la pantalla lo dice con un mensaje comprensible en el idioma activo y ofrece reintentar
- **AND** no queda en blanco ni cargando sin fin

### Requirement: Las pantallas sin sesión dicen a qué se entra

Las pantallas sin sesión (entrada, alta inicial y cambio obligatorio de contraseña) SHALL mostrar, en la mitad de la marca, el logo del módulo TI interno y la licencia "OSME · LGPL-3.0-or-later"; cuando la instalación ya tiene empresa, SHALL mostrar además su nombre bajo el rótulo de empresa en el idioma activo. Si el módulo no está cargado o no trae logo, SHALL mostrar el logo de OSME.

Las tres pantallas sin sesión SHALL ofrecer además un selector visible para elegir entre español e inglés en ese navegador, sin perder lo ya escrito en la pantalla.

La pantalla de entrada SHALL mostrar además el texto de bienvenida del módulo en el idioma activo, su formulario dentro de un panel con el rótulo del módulo en el idioma activo, y un control que muestra y vuelve a ocultar la contraseña escrita. Ese control NO SHALL aparecer en los demás campos de contraseña.

El servidor SHALL entregar sin sesión el nombre de la empresa, en el estado de quien no ha entrado, y los logos de los paquetes cargados, también antes del alta inicial. NO SHALL entregar sin sesión la lista de paquetes ni ningún otro dato de la instalación.

En pantalla de menos de 820 px de ancho, la mitad de la marca SHALL pasar arriba y mostrar solo el logo y el nombre de la empresa, manteniendo accesible el selector de idioma.

#### Scenario: Entrada con empresa
- **WHEN** alguien sin sesión abre el sistema en una instalación con empresa
- **THEN** ve el logo de TI interno, el nombre de la empresa, el texto de bienvenida en el idioma activo, el selector de idioma y la licencia
- **AND** ve el formulario de entrada dentro de un panel

#### Scenario: Cambiar el idioma en la pantalla de entrada
- **WHEN** alguien sin sesión cambia a inglés en la pantalla de entrada
- **THEN** el rótulo del módulo, el texto de bienvenida, las etiquetas de los campos y el botón de entrar pasan a inglés
- **AND** el nombre de la empresa se conserva tal como fue registrado

#### Scenario: Módulo sin logo
- **WHEN** la imagen del logo del módulo no se puede cargar
- **THEN** la pantalla muestra el logo de OSME en su lugar

#### Scenario: Mostrar la contraseña
- **WHEN** alguien escribe su contraseña en la entrada y activa el control de mostrar
- **THEN** ve lo que escribió
- **AND** al activarlo de nuevo vuelve a quedar oculta

#### Scenario: Alta inicial
- **WHEN** alguien abre el sistema en una instalación sin empresa
- **THEN** ve el logo de TI interno, el selector de idioma y la licencia, sin nombre de empresa ni texto de bienvenida
- **AND** los campos de contraseña no ofrecen el control de mostrar

#### Scenario: Cambio obligatorio de contraseña
- **WHEN** alguien entra con una contraseña temporal
- **THEN** ve el logo de TI interno, el nombre de la empresa, el selector de idioma y la licencia, sin texto de bienvenida

#### Scenario: Logo pedido sin sesión
- **WHEN** se pide el logo de un paquete cargado sin haber entrado
- **THEN** el servidor lo entrega como imagen que no puede ejecutar scripts

#### Scenario: Lista de paquetes sin sesión
- **WHEN** se pide la lista de paquetes sin haber entrado
- **THEN** el servidor responde que falta la sesión y no entrega ningún dato

### Requirement: La cuenta se maneja desde un menú en la barra superior

El sistema SHALL mostrar en la barra superior un botón de la cuenta (con sus iniciales y, cuando el ancho de pantalla lo permite, su nombre) que abre un menú con el nombre completo, el usuario, la elección de idioma entre español e inglés, la opción de cambiar la contraseña y la de salir. El menú SHALL estar cerrado al llegar, SHALL cerrarse con Escape devolviendo el cursor al botón, y SHALL cerrarse al hacer clic fuera de él.

#### Scenario: Abrir el menú de cuenta
- **WHEN** una persona pulsa el botón de su cuenta en la barra superior
- **THEN** ve su nombre completo, su usuario, la opción para elegir español o inglés con el idioma actual señalado, cambiar contraseña y salir

#### Scenario: Cambiar de idioma desde el menú de cuenta
- **WHEN** la persona elige el otro idioma en el menú de cuenta
- **THEN** toda la pantalla pasa de inmediato a ese idioma sin terminar la sesión

#### Scenario: Cerrar con Escape
- **WHEN** el menú está abierto y la persona pulsa Escape
- **THEN** el menú se cierra y el cursor vuelve al botón de la cuenta

#### Scenario: Cerrar al hacer clic fuera
- **WHEN** el menú está abierto y la persona hace clic en otra parte de la pantalla
- **THEN** el menú se cierra

#### Scenario: Salir desde el menú
- **WHEN** la persona elige salir en el menú de cuenta
- **THEN** la sesión termina y ve la pantalla de entrada

### Requirement: El buscador de opciones está en la barra superior

El sistema SHALL ofrecer un buscador que filtra las opciones de la navegación por su nombre en el idioma activo, sin distinguir mayúsculas ni acentos: en pantallas de 768 px de ancho o más SHALL estar en la barra superior, y mientras haya algo escrito SHALL mostrar la navegación aunque la persona la tuviera oculta, sin cambiar lo que el navegador recuerda de ella; en pantallas de menos de 768 px de ancho SHALL estar dentro del cajón de navegación.

#### Scenario: Buscar una opción
- **WHEN** una persona escribe parte del nombre de una opción en el buscador
- **THEN** la navegación muestra solo las opciones que coinciden en el idioma activo

#### Scenario: Buscar con la navegación oculta
- **WHEN** una persona en pantalla de 768 px o más, con la navegación oculta, escribe en el buscador de la barra superior
- **THEN** la navegación aparece con las opciones que coinciden
- **AND** al borrar lo escrito vuelve a estar oculta

#### Scenario: Buscar dentro del cajón en celular
- **WHEN** una persona en pantalla de menos de 768 px abre el cajón de navegación y escribe en su buscador
- **THEN** el cajón filtra las opciones que coinciden en el idioma activo
