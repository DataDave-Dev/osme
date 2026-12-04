## MODIFIED Requirements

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

## ADDED Requirements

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
