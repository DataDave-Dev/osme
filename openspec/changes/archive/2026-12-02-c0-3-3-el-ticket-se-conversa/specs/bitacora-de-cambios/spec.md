## ADDED Requirements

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
