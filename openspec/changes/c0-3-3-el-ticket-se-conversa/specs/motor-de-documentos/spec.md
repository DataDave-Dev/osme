## MODIFIED Requirements

### Requirement: La API rechaza lo que no puede leer ni guardar antes de procesarlo

El sistema SHALL rechazar toda petición de la API cuyo cuerpo pase de 1 MB, diga su tamaño o no. La única excepción SHALL ser la subida de un adjunto, que admite un cuerpo de hasta 11 MB: los 10 MB del archivo más 1 MB para el formulario que lo envuelve. Ninguna otra ruta SHALL aceptar más de 1 MB, tampoco las de comentarios y adjuntos que no reciben un archivo.

El sistema SHALL rechazar, señalando el campo, todo texto que traiga el carácter nulo o la mitad de un par sustituto, en cualquier ruta de la API que reciba un cuerpo, y NO SHALL responder con un error interno por ello.

#### Scenario: Cuerpo de más de 1 MB
- **WHEN** llega a la API un cuerpo de más de 1 MB, declare su tamaño o no
- **THEN** se rechaza por cuerpo demasiado grande

#### Scenario: Cuerpo de exactamente 1 MB
- **WHEN** llega un cuerpo de exactamente 1 MB
- **THEN** se lee y se juzga por su contenido

#### Scenario: La subida de un adjunto pasa de 1 MB
- **WHEN** llega a la subida de un adjunto una petición de 5 MB con un archivo permitido
- **THEN** se lee y se juzga por su contenido

#### Scenario: La subida de un adjunto pasa de su tope
- **WHEN** llega a la subida de un adjunto un cuerpo de más de 11 MB, declare su tamaño o no
- **THEN** se rechaza por cuerpo demasiado grande, sin leer lo que falta
- **AND** no queda ningún archivo guardado

#### Scenario: Publicar un comentario no pasa de 1 MB
- **WHEN** llega a la publicación de un comentario un cuerpo de más de 1 MB
- **THEN** se rechaza por cuerpo demasiado grande

#### Scenario: Texto que la base no puede guardar
- **WHEN** un campo de texto trae el carácter nulo o la mitad de un par sustituto, en un documento, un rol, una cuenta, la entrada o el alta inicial
- **THEN** se rechaza como formato inválido señalando ese campo
- **AND** no se guarda nada

#### Scenario: Marca de orden de bytes antes del cuerpo
- **WHEN** el mismo cuerpo llega precedido de una marca de orden de bytes
- **THEN** se rechaza igual

#### Scenario: Nombre de campo que no se puede escribir
- **WHEN** el nombre de un campo es uno de esos textos
- **THEN** el cuerpo entero se rechaza como inválido
