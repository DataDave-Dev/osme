# traducciones Specification

## Purpose
TBD - created by archiving change c0-4-1-dos-idiomas-y-celular. Update Purpose after archive.
## Requirements
### Requirement: La persona elige español o inglés antes y después de iniciar sesión

El sistema SHALL ofrecer toda su interfaz, incluidas las pantallas sin sesión, las pantallas del núcleo, las generadas por el motor de documentos y todos los mensajes de rechazo y de aviso, completa en español y en inglés.

Cuando una persona abre el sistema en un navegador donde no ha elegido idioma, el sistema SHALL mostrarlo en español o en inglés según la preferencia del navegador, y en español cuando el navegador prefiera otro idioma.

El sistema SHALL permitir cambiar entre español e inglés tanto en las pantallas sin sesión (entrada, alta inicial y cambio obligatorio de contraseña) como dentro de la aplicación desde el menú de la cuenta, SHALL recordar la elección en ese navegador y SHALL cambiar los textos de inmediato sin cerrar la sesión ni borrar lo que la persona haya escrito en un formulario abierto. Cambiar el idioma NO SHALL devolver a la pantalla un dato anterior a lo ya guardado, ni ocultar que otra persona cambió el mismo registro.

El sistema NO SHALL traducir el contenido capturado por personas (como nombres de empresa, nombres de personas, títulos, descripciones, soluciones, comentarios o nombres personalizados de roles y de valores de catálogo).

#### Scenario: Navegador en inglés la primera vez
- **WHEN** alguien abre el sistema por primera vez desde un navegador configurado en inglés
- **THEN** ve la pantalla sin sesión en inglés

#### Scenario: Navegador en otro idioma cae a español
- **WHEN** alguien abre el sistema por primera vez desde un navegador configurado en francés
- **THEN** ve la pantalla sin sesión en español

#### Scenario: Cambiar de idioma antes de entrar conserva lo escrito
- **WHEN** alguien escribe datos en la entrada o en un paso del alta inicial y cambia el idioma a inglés
- **THEN** los rótulos, botones y avisos pasan a inglés
- **AND** lo que ya había escrito sigue en sus controles

#### Scenario: Cambiar de idioma dentro de la aplicación
- **WHEN** alguien con sesión iniciada cambia el idioma desde el menú de su cuenta y vuelve a abrir más tarde en ese mismo navegador
- **THEN** la navegación, los encabezados, las etiquetas de documentos, campos, opciones, estados y transiciones y los avisos pasan de inmediato al idioma elegido
- **AND** sigue con la misma sesión y ese navegador recuerda el idioma elegido

#### Scenario: Cambiar de idioma con un aviso a la vista
- **WHEN** hay en pantalla un aviso de algo hecho o rechazado y la persona cambia el idioma
- **THEN** ese aviso pasa también al idioma elegido

#### Scenario: Cambiar de idioma con una acción a medias que otra persona ya resolvió
- **WHEN** alguien está llenando lo que pide una acción de un registro, otra persona guarda un cambio en ese registro, y la primera cambia el idioma y envía
- **THEN** el sistema avisa que otra persona lo cambió y no guarda nada encima
- **AND** lo escrito para esa acción se conserva al cambiar el idioma

#### Scenario: Guardar justo después de cambiar de idioma
- **WHEN** alguien cambia el idioma con cambios sin guardar y guarda antes de que lleguen los datos en el idioma nuevo
- **THEN** la pantalla sigue mostrando lo que se guardó cuando esos datos llegan

#### Scenario: Otra persona quita un rol o un permiso mientras la pantalla está abierta
- **WHEN** alguien tiene abierta una cuenta o un rol, otra persona le quita un rol o un permiso, y la primera cambia el idioma y guarda
- **THEN** lo que la otra persona quitó no se vuelve a dar
- **AND** lo que la primera había marcado se conserva y se guarda

#### Scenario: Nombre de fábrica al editarlo en otro idioma
- **WHEN** alguien edita un valor de catálogo de fábrica sin tocar su nombre y cambia el idioma
- **THEN** el campo muestra el nombre en el idioma elegido
- **AND** al guardar otro campo, el nombre no cuenta como cambiado

#### Scenario: Dos pestañas en idiomas distintos
- **WHEN** alguien tiene el sistema abierto en dos pestañas y cambia el idioma en una
- **THEN** la otra sigue entera en el suyo, sin mezclar los dos, hasta que se vuelva a abrir

#### Scenario: El contenido capturado por personas no se traduce
- **WHEN** alguien levanta un ticket con título y comentario en español y otra persona o la misma lo abre con la interfaz en inglés
- **THEN** las etiquetas de los campos, los estados y las acciones se ven en inglés
- **AND** el título y el comentario se ven tal como fueron escritos

#### Scenario: Mensaje de rechazo en el idioma elegido
- **WHEN** una operación se rechaza por validación o por falta de permiso mientras la persona usa el sistema en inglés
- **THEN** el motivo del rechazo se lee en inglés
- **AND** no se muestra ningún código interno ni texto en español

### Requirement: Cada paquete aporta sus propias traducciones y existe respaldo cuando falta una

El sistema SHALL permitir que cada paquete entregue, dentro de sí mismo, las traducciones en español y en inglés de su nombre visible, sus documentos, sus campos, las opciones de sus campos, sus estados, sus transiciones, sus roles de fábrica y los valores de fábrica de sus catálogos, sin modificar el núcleo ni la interfaz.

El servidor SHALL entregar la lista de paquetes instalados y sus textos visibles en el idioma pedido por quien consulta con sesión iniciada, y NO SHALL entregar la lista de paquetes ni sus traducciones a quien no tenga sesión iniciada.

Cuando un paquete cargado no incluya la traducción de un texto en el idioma pedido, el sistema SHALL mostrar en su lugar la traducción en inglés si el paquete la trae, luego la traducción en español si la trae y, solo cuando no traiga ninguna, el texto declarado por el paquete; NO SHALL fallar ni dejar el espacio vacío.

El sistema NO SHALL cargar un paquete cuyo archivo de traducciones no se pueda leer, y SHALL dejar registrado qué archivo es y dónde está el error; los demás paquetes SHALL cargarse igual.

#### Scenario: Un paquete nuevo se ve en inglés sin tocar el núcleo ni la interfaz
- **WHEN** el servidor carga un paquete nuevo que incluye sus traducciones en español e inglés y una cuenta con permiso lo consulta en inglés
- **THEN** el nombre del paquete, su documento, sus campos, sus estados y sus transiciones aparecen en inglés
- **AND** no se modificó el núcleo ni la interfaz

#### Scenario: Paquete de terceros con un solo idioma
- **WHEN** el servidor carga un paquete que solo incluye textos en inglés y una persona usa el sistema en español
- **THEN** los textos de ese paquete se muestran en inglés, sin claves internas ni espacios en blanco
- **AND** el resto del sistema sigue mostrándose en español

#### Scenario: Paquete sin traducciones usa el texto declarado
- **WHEN** el servidor carga un paquete que no incluye traducciones aparte y una persona lo consulta en cualquier idioma
- **THEN** se muestran los textos de su declaración, sin error

#### Scenario: Paquete con un archivo de traducciones ilegible
- **WHEN** el servidor arranca con un paquete cuyo archivo de traducciones no se puede leer
- **THEN** ese paquete no se carga y los demás sí
- **AND** el registro del servidor nombra el paquete y el archivo

#### Scenario: Lista de paquetes en el idioma pedido exige sesión
- **WHEN** alguien sin sesión iniciada pide la lista de paquetes instalados en español o en inglés
- **THEN** la petición se rechaza indicando que falta iniciar sesión
- **AND** no recibe nombres ni etiquetas de ningún paquete

### Requirement: Fechas y números siguen el formato del idioma elegido

La interfaz SHALL mostrar las fechas y horas en la zona horaria del navegador de quien las ve y con el orden y formato propios del idioma activo en ese momento.

La interfaz SHALL mostrar las cifras, conteos y tamaños de archivo con los separadores decimales y de miles propios del idioma activo.

Al cambiar de idioma, las fechas y cifras en pantalla SHALL pasar de inmediato al formato del idioma nuevo.

#### Scenario: Fecha y cifra en español y en inglés
- **WHEN** una persona ve un registro con fecha de alta y un adjunto con tamaño decimal en español y cambia el idioma a inglés
- **THEN** la fecha y el tamaño del adjunto cambian al formato propio del inglés
- **AND** el instante representado en la zona horaria de su navegador sigue siendo el mismo

### Requirement: Una verificación automática impide textos visibles sin traducir

El proyecto SHALL contar con verificaciones automáticas que fallen cuando, en el núcleo, en cualquier módulo oficial o en la interfaz, exista un texto en español sin su par en inglés o en inglés sin su par en español, cuando algún texto traducido esté vacío o pierda sus marcadores variables, cuando un paquete oficial declare un documento, campo, opción, estado, transición, rol de fábrica o valor de fábrica sin traducción a ambos idiomas, o cuando la interfaz contenga un texto visible fijo fuera del sistema de traducciones, escrito entre etiquetas, en un atributo que se lee o se oye, o como alternativa dentro de una expresión.

Un texto guardado antes en una variable, una lista o una función y dibujado después queda fuera de esa verificación automática y SHALL buscarse en la revisión de código.

#### Scenario: Todo traducido en español e inglés
- **WHEN** se ejecutan las verificaciones automáticas sobre el núcleo, TI interno y la interfaz con ambos idiomas completos
- **THEN** las verificaciones pasan

#### Scenario: Falta una traducción en un idioma
- **WHEN** se agrega un texto nuevo o un campo declarado solo en español y no en inglés y se ejecutan las verificaciones
- **THEN** la verificación falla nombrando la clave o declaración faltante

#### Scenario: Texto visible escrito fijo en una pantalla
- **WHEN** una pantalla de la interfaz incluye una palabra o frase visible fuera del sistema de traducciones, entre etiquetas, en un atributo que se lee o como alternativa dentro de una expresión, y se ejecutan las verificaciones
- **THEN** la verificación falla señalando la pantalla y el texto fijo

