# pantallas-genericas Specification

## Purpose
TBD - created by archiving change c0-1-1-un-ticket-de-punta-a-punta. Update Purpose after archive.
## Requirements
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

### Requirement: El formulario de alta se dibuja a partir de la descripción

La interfaz SHALL mostrar, para cualquier documento, un formulario de alta con un control por cada campo que se puede capturar, elegido según el tipo del campo, con su etiqueta y con los obligatorios señalados.

La interfaz SHALL señalar cada campo obligatorio con un asterisco rojo junto a su etiqueta, y SHALL decir a los lectores de pantalla que el campo es obligatorio. La interfaz NO SHALL rotular un campo obligatorio con la palabra "obligatorio".

Los campos de solo lectura NO SHALL aparecer como capturables en el alta, ni los que la descripción dice que no se capturan al dar de alta; estos últimos tampoco SHALL enviarse.

Cada control SHALL poder usarse solo con teclado y SHALL tener su etiqueta asociada.

#### Scenario: Formulario de un documento
- **WHEN** se abre el alta de un documento
- **THEN** aparece un control por cada campo capturable, del tipo que corresponde
- **AND** cada campo obligatorio lleva un asterisco junto a su etiqueta y ninguno el texto "(obligatorio)"

#### Scenario: Campo que puede quedar vacío
- **WHEN** se abre el alta de un documento que tiene un campo no obligatorio
- **THEN** ese campo no lleva asterisco

#### Scenario: Un campo nuevo aparece sin tocar la interfaz
- **WHEN** a la declaración de un documento se le agrega un campo y se recarga la pantalla
- **THEN** el formulario y la lista muestran el campo nuevo
- **AND** no se modificó ningún archivo de la interfaz

#### Scenario: Campo que no se captura al dar de alta
- **WHEN** se abre el alta de un documento que tiene un campo que solo exige un estado posterior y un campo de cuenta
- **THEN** el formulario no muestra ninguno de los dos
- **AND** al guardar no se envían

### Requirement: Guardar muestra el resultado, sea éxito o rechazo

Al guardar un alta, la interfaz SHALL abrir el detalle del registro recién creado cuando el servidor acepte, con la forma de volver a la lista a la vista, y SHALL mostrar junto a cada campo el motivo del rechazo cuando el servidor rechace, conservando lo ya capturado.

La interfaz NO SHALL enviar un formulario al que le falte un campo obligatorio: SHALL marcar cada obligatorio vacío con el motivo, SHALL poner el cursor en el primero y SHALL conservar lo capturado. El botón de guardar SHALL seguir activo.

La interfaz NO SHALL permitir un segundo envío mientras el primero no haya terminado.

#### Scenario: Alta aceptada
- **WHEN** se llena el formulario correctamente y se guarda
- **THEN** se muestra el detalle del registro recién creado, con sus datos
- **AND** al volver a la lista el registro nuevo aparece arriba

#### Scenario: Falta un campo obligatorio
- **WHEN** se guarda el formulario sin un campo obligatorio
- **THEN** el campo faltante queda señalado con "Este dato es obligatorio." y el cursor queda en él
- **AND** no se envía nada al servidor
- **AND** lo capturado en los demás campos no se pierde

#### Scenario: Alta rechazada
- **WHEN** se guarda el formulario con todos los obligatorios y el servidor rechaza un campo
- **THEN** el campo rechazado queda señalado con el motivo
- **AND** lo capturado en los demás campos no se pierde

#### Scenario: Doble clic en guardar
- **WHEN** se oprime guardar dos veces seguidas
- **THEN** se crea un solo registro

### Requirement: La navegación es una barra lateral con las opciones agrupadas por módulo

La interfaz SHALL ofrecer, a quien tiene sesión iniciada, una barra lateral con las pantallas a las que su cuenta puede entrar, agrupadas por el módulo que las aporta y con el nombre visible de ese módulo como título del grupo.

Dentro del grupo de un módulo, la barra SHALL mostrar primero sus documentos de trabajo y después, bajo el título "Catálogos", sus catálogos. El título "Catálogos" NO SHALL aparecer cuando la cuenta no puede ver ningún catálogo de ese módulo.

La barra NO SHALL mostrar una pantalla que la cuenta no puede ver, ni un grupo que se quedó sin ninguna.

La interfaz SHALL formar esos grupos con lo que el servidor entrega, sin una lista de módulos ni de catálogos escrita en la interfaz.

#### Scenario: Cuenta que ve documentos de un módulo y vistas del núcleo
- **WHEN** entra una cuenta que puede ver tickets y tiene la vista Usuarios
- **THEN** la barra muestra el grupo del módulo de TI interno con Tickets y el grupo de acceso con Usuarios
- **AND** no muestra Roles ni Ajustes de acceso

#### Scenario: Un módulo nuevo aparece sin tocar la interfaz
- **WHEN** el servidor carga un paquete nuevo con un documento que la cuenta puede ver
- **THEN** la barra muestra un grupo con el nombre de ese paquete y su documento
- **AND** no se modificó ningún archivo de la interfaz

#### Scenario: Grupo sin nada que mostrar
- **WHEN** una cuenta no puede ver ningún documento de un módulo cargado
- **THEN** la barra no muestra el grupo de ese módulo

#### Scenario: Cuenta que ve un catálogo
- **WHEN** entra una cuenta que puede ver tickets y el catálogo Prioridad
- **THEN** el grupo de TI interno muestra Tickets y, debajo, el título "Catálogos" con Prioridades

#### Scenario: Cuenta que no ve ningún catálogo
- **WHEN** entra una cuenta que puede ver tickets y ningún catálogo
- **THEN** el grupo de TI interno muestra Tickets
- **AND** no muestra el título "Catálogos" ni ningún catálogo

#### Scenario: Cuenta que solo ve catálogos de un módulo
- **WHEN** entra una cuenta que puede ver el catálogo Prioridad y no los tickets
- **THEN** la barra muestra el grupo de TI interno con el título "Catálogos" y Prioridades
- **AND** no muestra Tickets

#### Scenario: El buscador encuentra un catálogo
- **WHEN** esa cuenta escribe "prio" en el buscador de la barra
- **THEN** la barra muestra Prioridades bajo el título de su módulo

### Requirement: Los grupos de la barra se pliegan y un buscador filtra las opciones

La interfaz SHALL permitir plegar y desplegar cada grupo de la barra lateral, con ratón y con teclado.

El grupo que contiene la pantalla que se está viendo SHALL estar desplegado, con su opción señalada como la actual.

La barra SHALL tener un buscador que, mientras se escribe, deje a la vista solo las opciones cuyo nombre contiene lo escrito, sin distinguir mayúsculas ni acentos, junto con el título de su grupo.

#### Scenario: Plegar un grupo
- **WHEN** alguien pliega un grupo
- **THEN** sus opciones dejan de verse y el título del grupo sigue ahí para desplegarlo

#### Scenario: Entrar directo a una pantalla
- **WHEN** alguien abre la dirección de una pantalla
- **THEN** el grupo de esa pantalla está desplegado y la opción señalada como la actual

#### Scenario: Buscar una opción
- **WHEN** alguien escribe "usu" en el buscador
- **THEN** la barra muestra Usuarios bajo el título de su grupo
- **AND** no muestra las demás opciones

#### Scenario: Búsqueda sin resultados
- **WHEN** lo escrito no coincide con ninguna opción
- **THEN** la barra lo dice
- **AND** al borrar el texto vuelven todas las opciones

### Requirement: Los registros y su alta o edición son pantallas distintas

La interfaz NO SHALL mostrar en una misma pantalla la lista de registros junto con el formulario para dar de alta o editar uno. Desde la lista, crear o abrir un registro SHALL llevar a otra pantalla, con una forma visible de volver a la lista.

#### Scenario: Crear desde la lista
- **WHEN** alguien elige crear desde la lista de un documento
- **THEN** ve la pantalla de alta, sin la lista
- **AND** al cancelar vuelve a la lista

#### Scenario: Abrir un registro
- **WHEN** alguien abre un registro desde la lista
- **THEN** ve ese registro en su propia pantalla, sin la lista

### Requirement: La interfaz no depende de servidores externos

La interfaz SHALL funcionar completa, con su tipografía, sus logos y sus iconos, en una instalación sin acceso a internet, y NO SHALL pedir ningún recurso a un servidor distinto del propio.

#### Scenario: Instalación sin internet
- **WHEN** alguien abre el sistema desde una red sin salida a internet
- **THEN** la interfaz se ve con su tipografía y sus logos

#### Scenario: Ninguna petición sale del servidor
- **WHEN** se carga cualquier pantalla
- **THEN** todas las peticiones del navegador van al servidor de la instalación

### Requirement: La espera se muestra con la pantalla de carga

La interfaz SHALL mostrar, mientras arranca y la respuesta del servidor tarda más de 300 ms, una pantalla completa en el color del encabezado con, al centro, el logo del módulo TI interno (el de OSME si el módulo no trae logo), una barra de avance y el texto de carga, y al pie la licencia "OSME · LGPL-3.0-or-later". Dentro de la aplicación, una pantalla que espera sus datos más de 300 ms SHALL mostrar la misma barra en el área de contenido. Si la respuesta llega antes, la interfaz NO SHALL mostrar nada de carga.

#### Scenario: Arranque lento
- **WHEN** alguien abre el sistema y el servidor tarda más de 300 ms en responder
- **THEN** ve la pantalla de carga con el logo y la barra
- **AND** al llegar la respuesta ve la pantalla que le corresponde

#### Scenario: Respuesta rápida
- **WHEN** el servidor responde en menos de 300 ms
- **THEN** no aparece ninguna pantalla ni barra de carga

#### Scenario: Pantalla lenta dentro de la aplicación
- **WHEN** una lista tarda más de 300 ms en llegar
- **THEN** la barra de carga aparece en el área de contenido, con el encabezado y la barra lateral en su sitio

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

### Requirement: Un documento se reconoce por lo que declara

El sistema SHALL mostrar, en la navegación y en la lista de un documento, su nombre en plural cuando lo declara, y su nombre de siempre cuando no. El sistema SHALL mostrar bajo el título de la lista la línea que dice para qué sirve el documento, cuando la declara, y NO SHALL mostrar ninguna línea cuando no.

Cada opción de la navegación SHALL llevar un icono: el que declara el documento, o el icono genérico cuando no declara ninguno o declara uno que no existe. Los iconos NO SHALL anunciarse a un lector de pantalla.

#### Scenario: Documento con plural, línea e icono
- **WHEN** una cuenta abre la lista de un documento que declara plural, línea e icono
- **THEN** la navegación, el título y las migas dicen el plural
- **AND** bajo el título está la línea que dice para qué sirve
- **AND** cada opción de la navegación lleva un icono que no se anuncia

#### Scenario: Documento que no declara nada de eso
- **WHEN** una cuenta abre la lista de un documento que solo declara su nombre
- **THEN** el título y la navegación dicen ese nombre
- **AND** no hay línea bajo el título
- **AND** su opción lleva el icono genérico

### Requirement: Una opción con significado se muestra con su tono

El sistema SHALL mostrar el valor de un campo de opciones como una etiqueta del tono que su opción declara, con el texto de la opción y una marca delante. Una opción de tono neutro, o sin tono, SHALL mostrarse como texto. El tono NO SHALL ser lo único que distingue un valor de otro: el texto siempre está.

#### Scenario: Opción con tono
- **WHEN** se muestra un valor cuya opción declara tono urgente
- **THEN** se ve una etiqueta de ese tono con el texto de la opción y una marca que no se anuncia

#### Scenario: Opción sin tono
- **WHEN** se muestra un valor cuya opción es neutra o no declara tono
- **THEN** se ve el texto de la opción, sin etiqueta

### Requirement: La cuenta se maneja desde un menú en la barra superior

El sistema SHALL mostrar en la barra superior un botón de la cuenta (con sus iniciales y, cuando el ancho de pantalla lo permite, su nombre) que abre un menú con el nombre completo, el usuario, la elección de idioma entre español e inglés, la opción de cambiar la contraseña y la de salir. El menú SHALL estar cerrado al llegar, SHALL cerrarse con Escape devolviendo el cursor al botón, SHALL cerrarse al hacer clic fuera de él, y SHALL cerrarse cuando el cursor pasa con el teclado a otro control de la página, dejándolo ahí.

#### Scenario: Abrir el menú de cuenta
- **WHEN** una persona pulsa el botón de su cuenta en la barra superior
- **THEN** ve su nombre completo, su usuario, la opción para elegir español o inglés con el idioma actual señalado, cambiar contraseña y salir

#### Scenario: Cambiar de idioma desde el menú de cuenta
- **WHEN** la persona elige el otro idioma en el menú de cuenta
- **THEN** toda la pantalla pasa de inmediato a ese idioma sin terminar la sesión

#### Scenario: Cerrar con Escape
- **WHEN** el menú está abierto y la persona pulsa Escape
- **THEN** el menú se cierra y el cursor vuelve al botón de la cuenta

#### Scenario: Cerrar al salir con Tab
- **WHEN** el menú está abierto y la persona sale de él con Tab o con Mayús+Tab
- **THEN** el menú se cierra
- **AND** el cursor queda en el control que seguía, no en el botón de la cuenta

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

### Requirement: Las migas empiezan en el módulo

El sistema SHALL mostrar las migas de pan sobre el título de la pantalla, empezando por el módulo y siguiendo por la opción. Las migas NO SHALL repetir el nombre de la empresa, que está en la barra superior. Dentro de un registro de la opción, la opción SHALL ser un enlace a su lista y NO SHALL marcarse como la página actual.

#### Scenario: Migas de una lista
- **WHEN** una cuenta abre la lista de un documento
- **THEN** las migas dicen el módulo y el documento, y no la empresa
- **AND** la barra superior dice el nombre de la empresa

#### Scenario: Migas dentro de un registro
- **WHEN** una cuenta abre un registro de un documento
- **THEN** la miga del documento es un enlace a su lista
- **AND** ninguna miga se marca como la página actual

### Requirement: El detalle de un registro muestra sus datos, su estado y lo que se puede hacer con él

La interfaz SHALL mostrar, para cualquier documento, la pantalla de un registro con sus datos, y cuando el documento declara estados, su estado actual como etiqueta con su tono. Un estado SHALL mostrarse siempre como etiqueta, en el detalle y en la lista, también el de tono neutro.

A quien puede modificar el documento, el detalle SHALL ofrecer la acción de editar y, cuando el documento declara estados, una acción por cada transición permitida desde el estado actual. Cuando el documento declara un campo de cuenta, SHALL ofrecer además asignarlo a una de las cuentas que el campo acepta, y asignárselo a uno mismo con una sola acción cuando no lo tiene ya.

A quien no puede modificar el documento, el detalle NO SHALL ofrecer ninguna de esas acciones.

Las acciones SHALL salir de la descripción del documento, sin código de pantalla propio de ese documento, y SHALL poder usarse solo con teclado: cuando una acción pide un dato, el cursor SHALL ir a su primer control; al cancelarla o al aceptarse el cambio, el cursor SHALL volver al título del registro; y un cambio aceptado SHALL anunciarse a un lector de pantalla.

Cuando el servidor rechaza una acción que no pidió ningún dato, la interfaz SHALL decir el motivo del rechazo, no solo que no se pudo guardar.

La acción de asignar SHALL mostrar elegida la misma cuenta que enviaría: si la cuenta guardada ya no es una de las que el campo acepta, SHALL mostrar el campo sin elegir.

#### Scenario: Detalle para quien puede modificar
- **WHEN** una cuenta que puede modificar abre un registro de un documento con estados
- **THEN** ve sus datos, su estado como etiqueta, la acción de editar y una acción por cada transición permitida
- **AND** no ve acciones hacia estados a los que no hay transición

#### Scenario: Detalle para quien solo puede ver
- **WHEN** una cuenta que ve el registro y no puede modificarlo lo abre
- **THEN** ve sus datos y su estado
- **AND** no se le ofrece editar, cambiar el estado ni asignar

#### Scenario: Cambiar el estado desde el detalle
- **WHEN** alguien elige una transición en el detalle
- **THEN** el detalle muestra el estado nuevo y las acciones que ahora corresponden

#### Scenario: Transición que exige un campo
- **WHEN** alguien elige una transición a un estado que exige un campo vacío
- **THEN** la pantalla pide ese campo antes de enviar
- **AND** no cambia el estado mientras el campo esté vacío

#### Scenario: Asignárselo a uno mismo
- **WHEN** alguien que puede modificar elige asignarse un registro que no tiene asignado
- **THEN** el detalle lo muestra como asignado a su nombre

#### Scenario: Quitar la asignación
- **WHEN** alguien que puede modificar elige dejar sin asignar un registro asignado
- **THEN** el detalle lo muestra sin asignar

#### Scenario: Registro en estado final
- **WHEN** una cuenta que puede modificar abre un registro en un estado final
- **THEN** ve sus datos y su estado
- **AND** no se le ofrece editar, cambiar el estado ni asignar

#### Scenario: Un documento sin estados ni campo de cuenta
- **WHEN** se abre un registro de un documento que no declara estados ni campo de cuenta
- **THEN** el detalle muestra sus datos y, a quien puede modificar, solo la acción de editar

#### Scenario: El cursor sigue a la acción
- **WHEN** alguien elige con el teclado una acción que pide un dato y luego la cancela
- **THEN** el cursor va al primer control de lo que se pide
- **AND** al cancelar vuelve al título del registro

#### Scenario: Un cambio aceptado se anuncia
- **WHEN** alguien cambia el estado desde el detalle
- **THEN** un lector de pantalla oye el estado nuevo
- **AND** el cursor queda en el título del registro

#### Scenario: Acción rechazada por el servidor
- **WHEN** el servidor rechaza una transición elegida en el detalle
- **THEN** la pantalla dice el motivo del rechazo

#### Scenario: El asignado ya no es elegible
- **WHEN** alguien abre la acción de asignar en un registro cuya cuenta guardada ya no está entre las que el campo acepta
- **THEN** el control muestra el campo sin elegir
- **AND** al confirmar se envía eso mismo

### Requirement: La edición de un registro es un formulario en su propia pantalla

La interfaz SHALL mostrar, para cualquier documento y a quien puede modificarlo, un formulario de edición con los valores actuales del registro y un control por cada campo capturable, con las mismas reglas del alta: obligatorios señalados, freno ante un obligatorio vacío, motivo del rechazo junto al campo y un solo envío a la vez.

El estado y los campos de cuenta NO SHALL aparecer como controles de ese formulario.

Al guardar, la interfaz SHALL volver al detalle con los valores nuevos. Al cancelar SHALL volver al detalle sin enviar nada.

#### Scenario: Editar y guardar
- **WHEN** alguien abre la edición de un registro, cambia un campo y guarda
- **THEN** ve el detalle con el valor nuevo

#### Scenario: El formulario abre con lo guardado
- **WHEN** alguien abre la edición de un registro
- **THEN** cada control trae el valor actual del registro
- **AND** no hay control para el estado ni para la cuenta asignada

#### Scenario: Cancelar la edición
- **WHEN** alguien cambia un campo y cancela
- **THEN** vuelve al detalle con los valores de antes
- **AND** no se envió nada al servidor

#### Scenario: Abrir la edición sin permiso
- **WHEN** una cuenta que no puede modificar el documento abre la dirección de edición de un registro
- **THEN** la pantalla dice que no tiene permiso
- **AND** no muestra el formulario

### Requirement: La pantalla avisa cuando otra persona cambió el registro

Cuando el servidor rechaza un cambio porque el registro ya tiene otra versión, la interfaz SHALL decir que otra persona lo cambió, SHALL conservar lo capturado y SHALL ofrecer recargar el registro. La interfaz NO SHALL guardar ni descartar nada hasta que la persona decida.

Vale igual para el formulario de edición y para las acciones del detalle.

#### Scenario: Guardar sobre una versión vieja
- **WHEN** alguien edita un registro que otra persona modificó mientras tanto, y guarda
- **THEN** ve un aviso de que otra persona lo cambió, con la opción de recargar
- **AND** lo que escribió sigue en el formulario

#### Scenario: Recargar tras el aviso
- **WHEN** alguien elige recargar después de ese aviso
- **THEN** ve el registro como quedó tras el cambio de la otra persona

#### Scenario: Acción del detalle sobre una versión vieja
- **WHEN** alguien elige una transición en un detalle que quedó atrás
- **THEN** ve el mismo aviso
- **AND** el estado del registro no cambia

### Requirement: El historial de un registro se ve como línea de tiempo

La interfaz SHALL mostrar en el detalle, a quien tiene permiso de ver el historial del documento, una línea de tiempo, con lo más reciente arriba y hasta los 200 movimientos más recientes, diciendo cuando hay más que los anteriores están en la Bitácora, con un movimiento por cada alta y edición: quién, cuándo y qué cambió, con la etiqueta de cada campo y el texto de cada opción o estado, no sus valores internos.

A quien no tiene ese permiso, el detalle NO SHALL mostrar ningún movimiento del historial ni pedir el historial al servidor. Si el documento admite comentarios, esa cuenta SHALL ver en la línea de tiempo solo los comentarios que le tocan; si no los admite, NO SHALL ver la línea de tiempo.

Los iconos de la línea de tiempo NO SHALL anunciarse a un lector de pantalla; cada movimiento SHALL decir en texto lo mismo.

#### Scenario: Línea de tiempo con permiso
- **WHEN** una cuenta con permiso de ver historial abre un registro que fue dado de alta y cambió de estado
- **THEN** ve dos movimientos con quién y cuándo, el cambio de estado arriba del alta
- **AND** el del cambio de estado nombra el estado anterior y el nuevo por su etiqueta

#### Scenario: Detalle sin permiso de ver historial
- **WHEN** una cuenta que ve el registro, sin permiso de ver historial, lo abre
- **THEN** no ve ningún movimiento del historial: ni el alta, ni los cambios, ni que se adjuntó o se quitó un archivo
- **AND** el navegador no pide el historial al servidor
- **AND** si el documento no admite comentarios, no ve la línea de tiempo

#### Scenario: La línea de tiempo se actualiza tras una acción
- **WHEN** alguien con permiso de ver historial cambia el estado desde el detalle
- **THEN** la línea de tiempo muestra el movimiento nuevo sin recargar la página

#### Scenario: Historial en su tope
- **WHEN** se abre un registro cuyo historial trae 200 movimientos
- **THEN** la línea de tiempo dice que se muestran los 200 más recientes y que los anteriores están en la Bitácora

### Requirement: La conversación de un registro va en su línea de tiempo

En el detalle de un registro de un documento que admite comentarios, la interfaz SHALL mostrar cada comentario en su propio recuadro dentro de la línea de tiempo, mezclado por fecha con los movimientos del historial y con lo más reciente arriba: quién lo escribió, cuándo, su texto respetando los saltos de línea, y sus adjuntos. El texto SHALL mostrarse como texto: nada de lo escrito SHALL interpretarse como formato, enlace ni marcado.

La interfaz SHALL mostrar hasta los 200 comentarios más recientes y SHALL decir cuando hay más.

Una nota interna SHALL distinguirse con la etiqueta de atención, un candado y las palabras "Nota interna"; el candado NO SHALL anunciarse a un lector de pantalla, y las palabras SHALL decirlo.

#### Scenario: Comentarios e historial en una sola línea
- **WHEN** una cuenta con permiso de ver historial abre un registro que se dio de alta, se comentó y después cambió de estado
- **THEN** ve en una sola línea de tiempo, de arriba abajo, el cambio de estado, el comentario y el alta

#### Scenario: Solo comentarios
- **WHEN** una cuenta que ve el registro, sin permiso de ver historial, lo abre
- **THEN** ve en la línea de tiempo los comentarios que le tocan
- **AND** no ve el alta ni los cambios

#### Scenario: Una nota interna se distingue
- **WHEN** una cuenta que ve todos los registros abre uno con una nota interna
- **THEN** el recuadro de la nota lleva la etiqueta "Nota interna" con su candado
- **AND** un lector de pantalla oye "Nota interna" y no el candado

#### Scenario: Texto con marcado
- **WHEN** un comentario trae etiquetas de HTML o una dirección de internet
- **THEN** se ve escrito tal cual, sin dibujarse como formato ni volverse enlace

#### Scenario: Conversación en su tope
- **WHEN** se abre un registro del que se entregan 200 comentarios y hay más
- **THEN** la línea de tiempo dice que se muestran los 200 más recientes

#### Scenario: Documento sin comentarios
- **WHEN** se abre un registro de un documento que no admite comentarios
- **THEN** el detalle no muestra recuadros de comentario ni la caja de comentar

### Requirement: Se comenta desde una caja sobre la línea de tiempo

La interfaz SHALL mostrar, a quien puede comentar el documento y sobre la línea de tiempo, una caja con un área de texto con su nombre, la acción "Adjuntar" cuando el documento admite adjuntos y la acción "Comentar". A quien ve todos los registros del documento SHALL ofrecerle además la casilla "Nota interna"; a quien ve solo los propios NO SHALL mostrársela.

La interfaz NO SHALL mostrar la caja a quien no puede comentar, ni en un registro en estado final.

Al publicar, el comentario SHALL aparecer arriba de la línea de tiempo sin recargar la página, la caja SHALL quedar vacía y el cambio SHALL anunciarse a un lector de pantalla. Si el servidor rechaza, la interfaz SHALL decir el motivo junto a la caja y SHALL conservar lo escrito y lo adjuntado. La interfaz NO SHALL permitir un segundo envío mientras el primero no haya terminado.

La interfaz NO SHALL enviar un comentario sin texto y sin adjuntos: SHALL decirlo junto a la caja y dejar el cursor en el área de texto.

#### Scenario: Publicar un comentario
- **WHEN** alguien que puede comentar escribe un texto y elige "Comentar"
- **THEN** el comentario aparece arriba de la línea de tiempo sin recargar la página
- **AND** la caja queda vacía y el cambio se anuncia

#### Scenario: La casilla de nota interna
- **WHEN** una cuenta que ve todos los registros abre uno, y después lo abre la cuenta que lo creó, con alcance a los propios
- **THEN** la primera ve la casilla "Nota interna" y la segunda no

#### Scenario: Sin permiso de comentar
- **WHEN** una cuenta que ve el registro, sin permiso de comentar, lo abre
- **THEN** lee la conversación
- **AND** no ve la caja de comentar ni la acción "Adjuntar"

#### Scenario: Registro en estado final
- **WHEN** alguien que puede comentar abre un registro en estado final
- **THEN** no ve la caja de comentar
- **AND** sigue viendo la conversación y descargando sus adjuntos

#### Scenario: Comentario vacío
- **WHEN** se elige "Comentar" sin texto y sin adjuntos
- **THEN** la caja dice que falta escribir o adjuntar algo y el cursor queda en el área de texto
- **AND** no se envía nada al servidor

#### Scenario: El servidor rechaza
- **WHEN** se publica un comentario y el servidor lo rechaza
- **THEN** el motivo se lee junto a la caja
- **AND** lo escrito y lo adjuntado no se pierden

#### Scenario: Doble clic en comentar
- **WHEN** se oprime "Comentar" dos veces seguidas
- **THEN** se publica un solo comentario

#### Scenario: Comentar con una subida en curso
- **WHEN** la persona pulsa comentar mientras un archivo elegido en la caja sigue subiendo
- **THEN** no se envía nada y junto a la caja se lee que espere a que terminen de subir
- **AND** lo escrito se conserva y el área de texto no se marca como inválida
- **AND** el aviso se retira cuando termina la última subida

#### Scenario: Un archivo llega mientras viaja el comentario
- **WHEN** un archivo termina de subir después de enviado el comentario y antes de su respuesta
- **THEN** al publicarse el comentario ese archivo sigue en la caja, para el siguiente

#### Scenario: Archivos en espera al volver a abrir
- **WHEN** la persona abre un registro donde había dejado archivos en espera
- **THEN** la caja los muestra, para enviarlos o quitarlos

#### Scenario: Descartar un archivo que ya no está
- **WHEN** la persona quita de la caja un archivo en espera que el servidor ya no tiene
- **THEN** sale de la caja sin aviso de error
- **AND** el cursor queda en "Adjuntar" de la caja

#### Scenario: Dos envíos en el mismo instante
- **WHEN** el formulario de la caja se envía dos veces antes de que la pantalla se actualice
- **THEN** se publica un solo comentario

### Requirement: Los adjuntos se suben, se descargan y se quitan desde el detalle

En el detalle de un registro de un documento que admite adjuntos, la interfaz SHALL mostrar bajo los datos una sección "Adjuntos" con cada adjunto del registro: su nombre, su tamaño, quién lo subió y cuándo, y la forma de descargarlo. Los adjuntos de un comentario SHALL verse dentro de su recuadro. Descargar SHALL guardar el archivo; la interfaz NO SHALL mostrar el contenido de un adjunto dentro de una pantalla del sistema.

A quien puede comentar, y mientras el registro no esté en estado final, la interfaz SHALL ofrecer "Adjuntar" en la sección y en la caja de comentar, y "Quitar" en cada adjunto que esa cuenta puede quitar. Mientras un archivo sube SHALL decirlo; si el servidor lo rechaza SHALL decir el motivo junto al archivo, y los demás archivos y lo escrito NO SHALL perderse. En la caja de comentar, un archivo ya elegido SHALL poder descartarse antes de publicar.

Donde hubo un adjunto que se quitó, la interfaz SHALL decir "Adjunto quitado", sin ofrecer descarga.

#### Scenario: Adjuntar al registro
- **WHEN** alguien que puede comentar elige "Adjuntar" en la sección y escoge una imagen permitida
- **THEN** la imagen aparece en la sección con su nombre y su tamaño, sin recargar la página

#### Scenario: Archivo rechazado
- **WHEN** se escoge un archivo de un tipo no permitido o de más de 10 MB
- **THEN** la pantalla dice el motivo junto a ese archivo
- **AND** los archivos ya subidos y lo escrito en la caja no se pierden

#### Scenario: Adjunto dentro de un comentario
- **WHEN** se publica un comentario con dos archivos
- **THEN** los dos se ven dentro del recuadro de ese comentario y cada uno se descarga

#### Scenario: Quitar
- **WHEN** quien subió un adjunto elige "Quitar" en él
- **THEN** en su lugar se lee "Adjunto quitado" y ya no se ofrece descargarlo

#### Scenario: Quitar no se ofrece a quien no puede
- **WHEN** una cuenta que no puede modificar el registro ve un adjunto que subió otra cuenta
- **THEN** no se le ofrece "Quitar" en él

#### Scenario: Sin permiso de comentar
- **WHEN** una cuenta que ve el registro, sin permiso de comentar, lo abre
- **THEN** ve la sección "Adjuntos" y descarga lo que hay
- **AND** no se le ofrece "Adjuntar" ni "Quitar"

#### Scenario: Documento sin adjuntos
- **WHEN** se abre un registro de un documento que no admite adjuntos
- **THEN** el detalle no muestra la sección "Adjuntos" ni la acción "Adjuntar"

#### Scenario: Archivo de más de 10 MB
- **WHEN** la persona elige un archivo de más de 10 MB
- **THEN** no se envía y queda nombrado con el motivo
- **AND** el aviso va dentro de un elemento de la lista, que sigue siéndolo

#### Scenario: El cursor tras quitar
- **WHEN** la persona quita un adjunto con el teclado
- **THEN** el cursor queda en el renglón "Adjunto quitado" que toma su lugar

#### Scenario: Recargar no borra lo que se ve
- **WHEN** un cambio pide de nuevo los adjuntos y la conversación
- **THEN** lo que se mostraba sigue a la vista hasta que llega la respuesta, sin aviso de carga

#### Scenario: El mismo aviso dos veces
- **WHEN** dos cambios seguidos anuncian el mismo texto
- **THEN** el segundo se anuncia como uno nuevo
- **AND** la región que anuncia es la misma de antes; lo nuevo es su contenido

#### Scenario: Quitar dos veces el mismo adjunto
- **WHEN** la persona pulsa quitar sobre un adjunto que el servidor ya no tiene
- **THEN** queda como quitado y no se dice que falló

#### Scenario: Lista de archivos en espera que llega tarde
- **WHEN** la lista de archivos en espera llega después de publicado un comentario y trae un archivo que viajó con él
- **THEN** ese archivo no vuelve a la caja

#### Scenario: Descartar mientras nada más puede enviarse
- **WHEN** un archivo de la caja se está descartando
- **THEN** comentar y los demás quitar de la caja se muestran desactivados y no hacen nada hasta que termina
- **AND** el botón que tenía el cursor lo conserva

#### Scenario: Quitar de la caja mientras viaja un comentario
- **WHEN** la persona pulsa quitar sobre un archivo de la caja mientras su comentario viaja
- **THEN** no se envía nada y el botón conserva el cursor

#### Scenario: Lista tardía con un archivo descartado
- **WHEN** la lista de archivos en espera llega después de descartado uno y todavía lo trae
- **THEN** ese archivo no vuelve a la caja

#### Scenario: Descartar un archivo de la caja falla
- **WHEN** descartar un archivo de la caja no se puede
- **THEN** se dice junto a la caja y el archivo se queda
- **AND** el área de texto no se marca como inválida

#### Scenario: El cursor no vuelve al renglón quitado
- **WHEN** tras quitar un adjunto la lista se vuelve a pedir por otra cosa
- **THEN** el cursor se queda donde la persona lo puso

### Requirement: La pantalla de un catálogo muestra sus valores en orden y lo que se puede hacer con cada uno

La interfaz SHALL mostrar la lista de un catálogo con todos sus valores, activos y desactivados, en el orden del catálogo y no por fecha, con las columnas de su descripción. Un valor desactivado SHALL llevar la etiqueta "Inactivo" y el predeterminado la etiqueta "Predeterminado"; ninguna de las dos SHALL distinguirse solo por el color.

A quien puede modificar el catálogo, la lista SHALL ofrecer en cada valor "Subir" y "Bajar", y el detalle del valor SHALL ofrecer "Desactivar" en un valor activo que no es el predeterminado, "Reactivar" en uno desactivado y "Marcar como predeterminado" en uno activo que no lo es. A quien no puede modificarlo NO SHALL ofrecerle ninguna de esas acciones.

"Subir" NO SHALL ofrecerse en el primer valor ni "Bajar" en el último. Cada botón SHALL decir a un lector de pantalla a qué valor se refiere, SHALL poder usarse con teclado, y después de mover un valor el cursor SHALL quedar en el botón que se usó, o en su contrario cuando ese ya no se ofrece. El resultado de cada acción SHALL anunciarse.

La interfaz NO SHALL ofrecer borrar un valor.

En el detalle del predeterminado, la interfaz SHALL decir por qué no se puede desactivar.

#### Scenario: Lista de un catálogo
- **WHEN** quien puede ver un catálogo abre su lista
- **THEN** ve todos sus valores en el orden del catálogo
- **AND** el desactivado lleva "Inactivo" y el predeterminado "Predeterminado"

#### Scenario: Subir un valor desde la lista
- **WHEN** quien puede modificar el catálogo usa "Subir" en el tercer valor
- **THEN** el valor pasa al segundo lugar sin recargar la pantalla
- **AND** el cursor sigue en el "Subir" de ese valor
- **AND** se anuncia que el valor se movió

#### Scenario: Primero y último
- **WHEN** se ve la lista de un catálogo con varios valores
- **THEN** el primero no ofrece "Subir" y el último no ofrece "Bajar"

#### Scenario: Desactivar desde el detalle
- **WHEN** quien puede modificar el catálogo abre un valor activo que no es el predeterminado y usa "Desactivar"
- **THEN** el valor queda con la etiqueta "Inactivo" y ofrece "Reactivar"
- **AND** se anuncia que el valor se desactivó

#### Scenario: Detalle del predeterminado
- **WHEN** quien puede modificar el catálogo abre el valor predeterminado
- **THEN** no se le ofrece "Desactivar" ni "Marcar como predeterminado"
- **AND** la pantalla dice que para desactivarlo hay que marcar otro como predeterminado

#### Scenario: Quien solo ve el catálogo
- **WHEN** una cuenta que ve el catálogo y no puede modificarlo abre su lista y un valor
- **THEN** ve los valores y sus datos
- **AND** no se le ofrece subir, bajar, editar, desactivar, reactivar ni marcar como predeterminado

#### Scenario: Otra persona cambió el valor
- **WHEN** alguien usa "Desactivar" en un valor que otra persona cambió después de que se abrió
- **THEN** la pantalla avisa que el valor cambió y ofrece recargar
- **AND** el valor no se desactiva

#### Scenario: Un movimiento que falla no pierde el cursor
- **WHEN** quien usa "Subir" recibe que otra persona cambió el valor
- **THEN** el cursor sigue en ese botón, que nunca queda deshabilitado mientras se envía

#### Scenario: Nombre repetido al agregar
- **WHEN** se agrega un valor con un nombre que ya existe en el catálogo
- **THEN** el nombre queda señalado diciendo que ya existe un valor con ese nombre
- **AND** lo capturado no se pierde

#### Scenario: Pantalla angosta
- **WHEN** se abre la lista de un catálogo a 320 px de ancho
- **THEN** "Subir" y "Bajar" se ven y se alcanzan, y la página no desborda a lo ancho

### Requirement: Un campo de referencia se elige en una lista desplegable

La interfaz SHALL mostrar, en el alta y en la edición de un documento, cada campo de referencia como una lista desplegable con los valores activos de su catálogo, en el orden del catálogo, con su etiqueta asociada y usable con teclado.

En el alta, la lista SHALL abrir con el valor predeterminado elegido. En la edición, SHALL abrir con el valor que el registro tiene; cuando ese valor está desactivado, la lista SHALL incluirlo marcado como inactivo, además de los activos.

Cuando los valores no se pueden cargar, la interfaz SHALL decirlo y ofrecer reintentar, y NO SHALL dejar guardar el formulario con el campo en blanco.

#### Scenario: Alta con el predeterminado
- **WHEN** se abre el alta de un documento con un campo de referencia
- **THEN** la lista del campo trae los valores activos en el orden del catálogo
- **AND** el predeterminado está elegido

#### Scenario: Editar un registro con un valor desactivado
- **WHEN** se abre la edición de un registro cuyo valor guardado está desactivado
- **THEN** la lista lo muestra elegido y marcado como inactivo, junto con los activos
- **AND** guardar sin tocar el campo se acepta

#### Scenario: Un valor nuevo aparece sin tocar la interfaz
- **WHEN** se agrega un valor al catálogo y se abre de nuevo el alta
- **THEN** la lista ofrece el valor nuevo
- **AND** no se modificó ningún archivo de la interfaz

#### Scenario: Los valores no cargan
- **WHEN** se abre el alta y el servidor no entrega los valores del campo
- **THEN** la pantalla lo dice y ofrece reintentar
- **AND** no queda cargando sin fin

#### Scenario: Los valores de un campo opcional no cargan
- **WHEN** no cargan los valores de un campo de referencia que puede quedar vacío y se usa "Guardar"
- **THEN** no se envía nada y el cursor va a "Reintentar"

#### Scenario: Los valores siguen cargando
- **WHEN** se usa "Guardar" mientras los valores de un campo de referencia siguen cargando
- **THEN** no se envía nada, el botón se marca ocupado y la pantalla dice que los valores están cargando

### Requirement: Un valor de catálogo con tono se muestra como etiqueta

La interfaz SHALL mostrar el valor de un campo de referencia, en la lista y en el detalle de un registro, por el nombre del valor, como una etiqueta de su tono con una marca delante. Un valor de tono neutro, o de un catálogo sin tono, SHALL mostrarse como texto. El tono NO SHALL ser lo único que distingue un valor de otro: el nombre siempre está.

La interfaz NO SHALL mostrar nunca el identificador del valor.

En la lista y el detalle de un catálogo que declara tono, cada valor SHALL mostrarse con su propio tono.

#### Scenario: Valor con tono
- **WHEN** se muestra un registro cuyo valor de catálogo tiene tono urgente
- **THEN** se ve una etiqueta de ese tono con el nombre del valor y una marca que no se anuncia

#### Scenario: Valor de tono neutro
- **WHEN** se muestra un registro cuyo valor de catálogo es de tono neutro
- **THEN** se ve el nombre del valor, sin etiqueta

#### Scenario: Cambia el tono de un valor
- **WHEN** se cambia el tono de un valor y se abre la lista de un documento que lo usa
- **THEN** los registros con ese valor lo muestran con el tono nuevo

#### Scenario: Valor desactivado en un registro
- **WHEN** se muestra un registro cuyo valor de catálogo está desactivado
- **THEN** se ve el nombre del valor con su tono, como antes de desactivarlo

### Requirement: Ninguna petición espera sin fin

La interfaz SHALL dejar de esperar la respuesta del servidor a los 30 segundos, o a los 5 minutos cuando sube un archivo. Al dejar de esperar SHALL conservar lo escrito y SHALL permitir intentarlo de nuevo.

Cuando lo que se cortó es un guardado, la interfaz NO SHALL afirmar que no se guardó: SHALL decir que el servidor tardó demasiado, que puede que sí se haya guardado y que se revise antes de volver a intentarlo. Al cargar una pantalla y al entrar SHALL decir que no se pudo hablar con el servidor.

#### Scenario: Un guardado sin respuesta
- **WHEN** se guarda un formulario y el servidor no contesta en 30 segundos
- **THEN** la pantalla dice "El servidor tardó demasiado en responder. Puede que sí se haya guardado: revísalo antes de volver a intentarlo.", en el idioma activo
- **AND** lo escrito sigue ahí y se puede volver a enviar

#### Scenario: Una pantalla sin respuesta
- **WHEN** se abre una pantalla y el servidor no contesta en 30 segundos
- **THEN** la pantalla dice que no se pudo hablar con el servidor y ofrece reintentar

#### Scenario: Una entrada sin respuesta
- **WHEN** una persona envía la entrada y el servidor no contesta en 30 segundos
- **THEN** la entrada dice que no se pudo hablar con el servidor, sin hablar de guardar
- **AND** el usuario y la contraseña escritos siguen ahí

#### Scenario: Un comentario sin respuesta
- **WHEN** se publica un comentario y el servidor no contesta en 30 segundos
- **THEN** la caja dice que puede que sí se haya guardado y conserva lo escrito

#### Scenario: Un archivo que tarda en subir
- **WHEN** la subida de un archivo lleva más de 30 segundos y menos de 5 minutos
- **THEN** la interfaz la sigue esperando

### Requirement: Enviar no quita el cursor

Mientras viaja un envío, el control desde el que se hizo SHALL conservar el cursor, SHALL decir a un lector de pantalla que no está disponible y NO SHALL enviar otra vez. Si el servidor rechaza el envío sin señalar un campo, el cursor SHALL seguir en ese control o, si era una opción de un menú, en el botón que lo abre.

Mantener Enter oprimido en un formulario SHALL enviarlo una sola vez.

#### Scenario: Enter mantenido
- **WHEN** una persona deja oprimido Enter en la entrada con una contraseña equivocada
- **THEN** la entrada se envía una sola vez

#### Scenario: Una acción de la lista de usuarios
- **WHEN** se confirma desactivar una cuenta, o se elige desbloquearla o reactivarla en su menú, y el servidor lo rechaza
- **THEN** la pantalla dice el motivo y el cursor queda en la confirmación, o en el botón que abre el menú

#### Scenario: Un rechazo que no señala ningún campo
- **WHEN** una persona envía la entrada con Enter desde el botón o desde la casilla de recordar el usuario, y el servidor la rechaza
- **THEN** la pantalla dice el motivo y el cursor sigue en el control desde el que se envió

#### Scenario: Una pantalla con sesión
- **WHEN** se guardan los ajustes de acceso desde el teclado y el servidor los rechaza
- **THEN** la pantalla dice el motivo y el cursor sigue en el botón de guardar
