# bitacora-de-cambios Specification

## Purpose
TBD - created by archiving change c0-3-1-el-ticket-se-atiende. Update Purpose after archive.
## Requirements
### Requirement: Cada alta y cada edición de un documento queda en la bitácora

El sistema SHALL registrar en la bitácora de cambios, para todo documento declarado y sin que el paquete escriba nada, cada alta y cada edición de un registro: qué cuenta la hizo, cuándo, sobre qué documento y qué registro, y por cada campo que cambió, su valor anterior y su valor nuevo.

El registro del cambio y su renglón en la bitácora SHALL guardarse juntos o ninguno.

El sistema NO SHALL registrar una edición que no cambia ningún valor, ni un intento rechazado.

La cuenta y la fecha SHALL asignarlas el servidor; el sistema NO SHALL aceptar valores enviados por quien llama para esos datos.

#### Scenario: Alta de un registro
- **WHEN** una cuenta da de alta un registro
- **THEN** la bitácora gana un renglón de alta con esa cuenta, la fecha, el documento, el registro y los valores con que nació

#### Scenario: Edición de dos campos
- **WHEN** una cuenta cambia dos campos de un registro en una sola edición
- **THEN** la bitácora gana un renglón de edición con el valor anterior y el nuevo de esos dos campos
- **AND** no nombra los campos que no cambiaron

#### Scenario: Edición rechazada
- **WHEN** una edición se rechaza por validación, por permiso o por versión
- **THEN** la bitácora no cambia

#### Scenario: Edición que no cambia nada
- **WHEN** una cuenta guarda un registro con los mismos valores que ya tenía
- **THEN** la bitácora no gana ningún renglón

#### Scenario: Un documento nuevo queda en la bitácora sin escribir nada
- **WHEN** un paquete declara un documento nuevo, sin código de bitácora, y se da de alta un registro
- **THEN** la bitácora tiene el renglón de esa alta

### Requirement: La bitácora solo admite inserciones

El sistema NO SHALL ofrecer ninguna operación que edite o borre un renglón de la bitácora, ni por la API ni por la interfaz.

La base de datos SHALL rechazar toda instrucción que modifique, borre o vacíe la bitácora, también cuando la envía el propio servidor.

#### Scenario: El servidor intenta corregir un renglón
- **WHEN** se envía a la base una instrucción que modifica un renglón de la bitácora con el usuario del servidor
- **THEN** la base la rechaza
- **AND** el renglón queda como estaba

#### Scenario: El servidor intenta borrar o vaciar
- **WHEN** se envía a la base una instrucción que borra un renglón o vacía la bitácora con el usuario del servidor
- **THEN** la base la rechaza
- **AND** la bitácora conserva todos sus renglones

#### Scenario: La API no ofrece modificar
- **WHEN** se envía a las rutas de la bitácora una petición de modificar o borrar
- **THEN** el servidor no la atiende
- **AND** la bitácora no cambia

### Requirement: El historial de un registro se consulta con permiso propio

El sistema SHALL entregar el historial de un registro, del cambio más reciente al más antiguo y hasta los 200 más recientes, con quién, cuándo y qué cambió, a las cuentas que pueden ver ese registro y tienen el permiso de ver el historial de su documento.

A una cuenta que puede ver el registro pero no tiene ese permiso, el sistema SHALL rechazar la consulta indicando falta de permiso y NO SHALL entregar ningún cambio.

A una cuenta que no puede ver el registro, el sistema SHALL responder igual que si el registro no existiera.

El historial SHALL nombrar a quien hizo cada cambio por su nombre, y NO SHALL entregar su usuario, sus roles ni ningún otro dato de la cuenta.

#### Scenario: Historial con permiso
- **WHEN** una cuenta con permiso de ver historial pide el de un registro que fue dado de alta y editado una vez
- **THEN** recibe dos movimientos, cada uno con quién, cuándo y qué cambió

#### Scenario: Puede ver el registro pero no su historial
- **WHEN** una cuenta que ve el registro, sin permiso de ver historial, pide su historial
- **THEN** la respuesta indica falta de permiso
- **AND** no trae ningún cambio

#### Scenario: Historial de un registro ajeno
- **WHEN** una cuenta con alcance a los propios y permiso de ver historial pide el historial de un registro que creó otra cuenta
- **THEN** la respuesta indica que no se encontró, igual que para un registro que no existe
- **AND** no trae ningún cambio

#### Scenario: Datos de la cuenta que cambió
- **WHEN** se entrega un historial
- **THEN** cada movimiento trae el nombre de quien lo hizo
- **AND** no trae su usuario ni sus roles

#### Scenario: Registro con más de 200 movimientos
- **WHEN** se pide el historial de un registro con más de 200 movimientos
- **THEN** la respuesta trae los 200 más recientes

### Requirement: La vista Bitácora muestra los cambios de todos los documentos

El núcleo SHALL ofrecer, a quien tiene la vista Bitácora, una pantalla con los cambios de todos los documentos de la instalación, los más recientes primero, con fecha, cuenta, documento, registro, acción y lo que cambió, presentando las etiquetas de documentos, campos, opciones, estados, propiedades de catálogo y valores de fábrica no renombrados en el idioma pedido en la petición. La pantalla SHALL mostrar los 100 cambios más recientes y SHALL permitir filtrarlos por documento y por rango de fechas.

Quien tiene la vista SHALL ver los cambios de todo documento, pueda leerlo o no.

El sistema NO SHALL ofrecer la pantalla ni entregar ningún cambio a quien no tiene la vista.

#### Scenario: Consultar la bitácora
- **WHEN** una cuenta con la vista Bitácora abre la pantalla después de un alta y una edición
- **THEN** ve los dos cambios, el más reciente arriba, en el idioma activo

#### Scenario: Consultar la bitácora en inglés
- **WHEN** una cuenta con la vista Bitácora consulta los cambios indicando inglés como idioma
- **THEN** recibe las etiquetas del documento, de los campos, de los estados y de los valores de fábrica no renombrados en inglés
- **AND** los textos escritos por usuarios en los registros siguen tal como fueron capturados

#### Scenario: Nombre de un valor de fábrica en la bitácora
- **WHEN** alguien consulta en inglés el alta de un valor de fábrica que nadie ha renombrado
- **THEN** su nombre se lee en inglés
- **AND** en cuanto el cliente lo renombra, la bitácora cuenta el cambio con los nombres guardados, iguales en todos los idiomas

#### Scenario: Filtrar por documento y fechas
- **WHEN** alguien con la vista elige un documento y un rango de fechas
- **THEN** ve solo los cambios de ese documento hechos en ese rango

#### Scenario: Cambios de un documento que la cuenta no puede leer
- **WHEN** una cuenta con la vista Bitácora y sin permiso de ver un documento abre la pantalla
- **THEN** ve también los cambios de ese documento

#### Scenario: Cuenta sin la vista
- **WHEN** una cuenta sin la vista Bitácora entra al sistema y pide la bitácora por la API
- **THEN** la navegación no le ofrece la pantalla
- **AND** la petición se rechaza sin entregar ningún cambio

### Requirement: La bitácora se exporta a Excel y a CSV con permiso propio

El sistema SHALL permitir, a quien tiene la vista Bitácora y además el permiso de exportarla, descargar todos los cambios que cumplen los filtros puestos en la pantalla, sin tope de filas y con una fila por campo cambiado, en dos formas: como libro de Excel (`.xlsx`) con formato, y como archivo CSV que una hoja de cálculo abre con sus acentos.

Los encabezados, los nombres de las acciones, las etiquetas de documentos, campos y opciones, el título y los textos de filtro de la hoja y el nombre del archivo descargado SHALL salir en el idioma pedido en la petición, y las fechas y horas SHALL expresarse en la zona horaria indicada por quien exporta (o en la zona horaria local del servidor cuando no se indique una válida), señalando qué zona horaria se aplicó.

El libro de Excel SHALL llevar, sobre la tabla, una franja con los colores de la marca, el logo de donde se exporta (el de OSME, por ser la Bitácora una pantalla del núcleo), el título, los filtros aplicados y cuándo se generó; los encabezados de la tabla SHALL quedar a la vista al desplazarse y SHALL poder filtrarse; y la fecha de cada cambio SHALL ser una fecha de la hoja de cálculo, no un texto.

El sistema NO SHALL ofrecer ni atender la exportación a quien tiene la vista pero no el permiso de exportar.

Un valor de cualquiera de los dos archivos NO SHALL poder ejecutarse como fórmula al abrirlo en una hoja de cálculo, tampoco cuando la hoja separa las columnas por punto y coma o por tabulador.

#### Scenario: Exportar con permiso
- **WHEN** una cuenta con la vista Bitácora y el permiso de exportar elige exportar en español
- **THEN** descarga un archivo CSV con los cambios, con encabezados, acciones y nombre de archivo en español

#### Scenario: Exportar en inglés y en la zona horaria del navegador
- **WHEN** una cuenta con la vista Bitácora y el permiso de exportar descarga el CSV o el libro de Excel en inglés indicando una zona horaria válida
- **THEN** el nombre del archivo, el título, los filtros, los encabezados y los nombres de acciones salen en inglés
- **AND** los instantes y el encabezado de la fecha corresponden a la zona horaria indicada

#### Scenario: Zona horaria desconocida al exportar usa la del servidor
- **WHEN** se pide la exportación enviando un nombre de zona horaria vacío, inválido o que no es de la lista IANA
- **THEN** la exportación termina sin error expresando los instantes en la zona horaria local del servidor

#### Scenario: Exportar con filtros y más de 100 cambios
- **WHEN** hay más de 100 cambios de un documento y alguien con el permiso exporta filtrando por ese documento
- **THEN** el archivo trae todos los cambios de ese documento y ninguno de otro

#### Scenario: Vista sin permiso de exportar
- **WHEN** una cuenta con la vista Bitácora y sin permiso de exportar abre la pantalla y pide la exportación por la API
- **THEN** la pantalla no ofrece exportar
- **AND** la petición se rechaza indicando falta de permiso, sin entregar el archivo

#### Scenario: Valor que parece fórmula
- **WHEN** se exporta un cambio cuyo valor nuevo empieza con el signo igual
- **THEN** en el archivo ese valor queda escrito de modo que la hoja de cálculo lo muestra como texto

#### Scenario: Fórmula escondida detrás de un punto y coma
- **WHEN** se exporta a CSV un cambio cuyo valor lleva un punto y coma, un tabulador o un salto de línea seguido de un signo igual, también con espacios o comillas en medio
- **THEN** ese signo queda escrito de modo que una hoja que separa por punto y coma o por tabulador también lo muestra como texto

#### Scenario: Exportar a Excel
- **WHEN** una cuenta con la vista Bitácora y el permiso de exportar elige exportar a Excel
- **THEN** descarga un libro `.xlsx` con el título, los filtros aplicados, los encabezados y una fila por campo cambiado, el más reciente arriba
- **AND** el libro lleva el logo y la fecha de cada cambio es una fecha de la hoja de cálculo

#### Scenario: Valor que parece fórmula en el libro de Excel
- **WHEN** se exporta a Excel un cambio cuyo valor empieza con el signo igual
- **THEN** la celda es de texto y el libro no contiene ninguna fórmula

#### Scenario: Excel con filtros y más de 100 cambios
- **WHEN** hay más de 100 cambios de un documento y alguien con el permiso exporta a Excel filtrando por ese documento
- **THEN** el libro trae todos los cambios de ese documento y ninguno de otro

#### Scenario: Excel sin permiso de exportar
- **WHEN** una cuenta con la vista Bitácora y sin permiso de exportar pide el libro de Excel por la API
- **THEN** la petición se rechaza indicando falta de permiso, sin entregar el archivo

### Requirement: Comentar, adjuntar y quitar un adjunto quedan en la bitácora, sin el texto

El sistema SHALL escribir en la bitácora un movimiento por cada comentario publicado, por cada adjunto que queda en un registro o en un comentario publicado, y por cada adjunto quitado, en la misma operación que lo guarda: quién, cuándo, de qué registro, y una acción propia que lo distingue de un alta y de una edición. Del comentario SHALL guardar solo si fue nota interna; del adjunto, su nombre y su tamaño.

La bitácora NO SHALL guardar el texto de ningún comentario ni el contenido de ningún adjunto.

Un comentario o una subida que se rechaza NO SHALL dejar ningún movimiento. Un adjunto en espera NO SHALL dejar movimiento hasta que su comentario se publique, ni al caducar, ni al descartarse.

#### Scenario: Comentario en la bitácora
- **WHEN** se publica un comentario en un registro
- **THEN** la bitácora gana un movimiento que dice quién comentó, cuándo y en qué registro
- **AND** ese movimiento no trae el texto del comentario

#### Scenario: Adjunto en la bitácora
- **WHEN** se adjunta un archivo a un registro
- **THEN** la bitácora gana un movimiento con el nombre y el tamaño del archivo

#### Scenario: Adjunto quitado en la bitácora
- **WHEN** se quita un adjunto
- **THEN** la bitácora gana un movimiento que dice quién lo quitó, cuándo y el nombre del archivo
- **AND** el movimiento de cuando se adjuntó sigue en la bitácora

#### Scenario: Comentario rechazado
- **WHEN** se rechaza un comentario o una subida, por permiso, por tope, por tipo o por estado final
- **THEN** la bitácora queda como estaba

#### Scenario: Adjunto en espera que caduca o se descarta
- **WHEN** un adjunto en espera caduca, o quien lo subió lo descarta, sin que su comentario se publique
- **THEN** la bitácora no gana ningún movimiento, ni al subirse ni al desaparecer

#### Scenario: La vista Bitácora y su exportación
- **WHEN** una cuenta con la vista Bitácora la consulta o la exporta tras publicarse una nota interna con un archivo
- **THEN** ve que hubo una nota interna y el nombre de su archivo
- **AND** ni la pantalla ni el archivo exportado traen el texto de la nota

### Requirement: El historial no entrega lo de una nota interna a quien no la ve

Al entregar el historial de un registro, el sistema NO SHALL entregar a una cuenta cuyo permiso de ver alcanza solo los propios los movimientos de una nota interna ni los de sus adjuntos, ni contarlos al aplicar el tope del historial.

#### Scenario: Historial con alcance a los propios
- **WHEN** una cuenta con alcance a los propios y permiso de ver historial pide el historial de un registro suyo que tiene un comentario y una nota interna con un archivo
- **THEN** recibe el movimiento del comentario
- **AND** no recibe el de la nota interna ni el de su archivo

#### Scenario: Historial de quien ve todo
- **WHEN** una cuenta que ve todos los registros, con permiso de ver historial, pide el historial de ese registro
- **THEN** recibe también los movimientos de la nota interna y de su archivo, marcados como internos

