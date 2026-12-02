## MODIFIED Requirements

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

## ADDED Requirements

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
