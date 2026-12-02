# comentarios Specification

## Purpose
TBD - created by archiving change c0-3-3-el-ticket-se-conversa. Update Purpose after archive.
## Requirements
### Requirement: Un documento puede declarar que admite comentarios

El sistema SHALL permitir que la declaración de un documento diga que sus registros admiten comentarios, y SHALL publicarlo en la descripción del documento.

El sistema NO SHALL aceptar ni entregar comentarios en los registros de un documento que no lo declara.

#### Scenario: Documento que admite comentarios
- **WHEN** un módulo declara un documento que admite comentarios
- **THEN** la descripción del documento dice que los admite
- **AND** sus registros se pueden comentar sin que el módulo escriba tablas ni rutas

#### Scenario: Documento que no los admite
- **WHEN** alguien con todos los permisos intenta comentar un registro de un documento que no declara comentarios
- **THEN** la petición se rechaza
- **AND** no se guarda nada

### Requirement: Quien tiene permiso de comentar publica comentarios en los registros que puede ver

El sistema SHALL permitir publicar un comentario en un registro a las cuentas que pueden ver ese registro y tienen el permiso de comentar su documento. El comentario SHALL guardar como autora a la cuenta de la sesión y como fecha la del servidor, sin importar lo que envíe quien llama.

Un comentario SHALL llevar texto plano de hasta 10 000 caracteres, adjuntos, o las dos cosas. El sistema SHALL rechazar un comentario sin texto y sin adjuntos, y uno cuyo texto pase del máximo. Un texto solo de espacios SHALL contar como vacío.

A una cuenta que puede ver el registro pero no tiene el permiso de comentar, el sistema SHALL rechazar la publicación indicando falta de permiso. A una cuenta que no puede ver el registro, el sistema SHALL responder igual que si el registro no existiera.

Publicar un comentario NO SHALL cambiar la versión ni la fecha de modificación del registro.

#### Scenario: Publicar un comentario
- **WHEN** una cuenta con permiso de comentar publica un texto en un registro que puede ver
- **THEN** el comentario queda guardado con esa cuenta como autora y la fecha del servidor
- **AND** quien consulta los comentarios del registro lo recibe

#### Scenario: Comentario vacío
- **WHEN** se publica un comentario sin texto, o solo con espacios, y sin adjuntos
- **THEN** se rechaza
- **AND** no se guarda nada

#### Scenario: Comentario solo con adjuntos
- **WHEN** se publica un comentario sin texto y con un adjunto
- **THEN** el comentario queda guardado con su adjunto

#### Scenario: Texto en el máximo
- **WHEN** se publica un comentario de exactamente 10 000 caracteres
- **THEN** el comentario queda guardado entero

#### Scenario: Texto sobre el máximo
- **WHEN** se publica un comentario de 10 001 caracteres
- **THEN** se rechaza señalando el texto
- **AND** no se guarda nada

#### Scenario: Ve el registro pero no puede comentar
- **WHEN** una cuenta que ve el registro, sin permiso de comentar, publica un comentario
- **THEN** la respuesta indica falta de permiso
- **AND** no se guarda nada

#### Scenario: Comentar un registro ajeno
- **WHEN** una cuenta con alcance a los propios y permiso de comentar publica un comentario en un registro que creó otra cuenta
- **THEN** la respuesta indica que no se encontró, igual que para un registro que no existe
- **AND** no se guarda nada

#### Scenario: Autor o fecha enviados por quien llama
- **WHEN** quien publica envía otra cuenta como autora u otra fecha
- **THEN** el comentario se guarda con la cuenta de la sesión y la fecha del servidor

#### Scenario: Comentar no es editar
- **WHEN** se publica un comentario en un registro
- **THEN** la versión y la fecha de modificación del registro quedan como estaban
- **AND** quien lo estaba editando guarda sin aviso de edición simultánea

### Requirement: Un comentario publicado no se edita ni se borra

El sistema NO SHALL ofrecer ninguna forma de modificar ni de borrar un comentario publicado, ni de cambiar si es nota interna. La base de datos SHALL rechazar todo intento de modificar, borrar o vaciar los comentarios, también del propio servidor.

#### Scenario: La API no ofrece modificar ni borrar
- **WHEN** una cuenta con todos los permisos intenta modificar o borrar un comentario por la API
- **THEN** la petición se rechaza
- **AND** el comentario queda como estaba

#### Scenario: El servidor intenta corregir o borrar un comentario
- **WHEN** el servidor intenta modificar, borrar o vaciar los comentarios en la base
- **THEN** la base lo rechaza
- **AND** los comentarios quedan como estaban

### Requirement: No se comenta en un registro en estado final

El sistema SHALL rechazar la publicación de un comentario en un registro que está en un estado final, con el mismo motivo con que rechaza modificarlo.

#### Scenario: Comentar un registro en estado final
- **WHEN** una cuenta con permiso de comentar publica un comentario en un registro en estado final
- **THEN** se rechaza diciendo que el registro ya no admite cambios
- **AND** no se guarda nada

#### Scenario: Los comentarios anteriores se conservan
- **WHEN** un registro con comentarios pasa a un estado final
- **THEN** sus comentarios se siguen consultando

### Requirement: Los comentarios de un registro se consultan con el permiso de verlo

El sistema SHALL entregar los comentarios de un registro, del más reciente al más antiguo y hasta los 200 más recientes, a las cuentas que pueden ver ese registro, tengan o no el permiso de comentar. Cada comentario SHALL traer quién lo escribió, cuándo, su texto, si es nota interna y sus adjuntos. La respuesta SHALL decir si hay más comentarios que los entregados.

El sistema SHALL nombrar a quien escribió cada comentario por su nombre, y NO SHALL entregar su usuario, sus roles ni ningún otro dato de la cuenta.

A una cuenta que no puede ver el registro, el sistema SHALL responder igual que si el registro no existiera, y NO SHALL entregar ningún comentario.

#### Scenario: Consultar los comentarios
- **WHEN** una cuenta que ve el registro pide sus comentarios, tras publicarse dos
- **THEN** recibe los dos, el más reciente primero, cada uno con quién, cuándo y su texto

#### Scenario: Ve el registro sin permiso de comentar
- **WHEN** una cuenta que ve el registro, sin permiso de comentar, pide sus comentarios
- **THEN** los recibe

#### Scenario: Comentarios de un registro ajeno
- **WHEN** una cuenta con alcance a los propios pide los comentarios de un registro que creó otra cuenta
- **THEN** la respuesta indica que no se encontró, igual que para un registro que no existe
- **AND** no trae ningún comentario

#### Scenario: Datos de quien comentó
- **WHEN** se entregan los comentarios de un registro
- **THEN** cada uno trae el nombre de quien lo escribió
- **AND** no trae su usuario ni sus roles

#### Scenario: Registro con más de 200 comentarios
- **WHEN** se piden los comentarios de un registro con 201
- **THEN** la respuesta trae los 200 más recientes
- **AND** dice que hay más

#### Scenario: Sin sesión
- **WHEN** alguien sin sesión pide los comentarios de un registro
- **THEN** la petición se rechaza
- **AND** no recibe ningún comentario

### Requirement: Una nota interna solo existe para quien ve todos los registros del documento

El sistema SHALL permitir publicar un comentario como nota interna solo a las cuentas cuyo permiso de ver el documento alcanza todos los registros.

A una cuenta cuyo permiso de ver alcanza solo los propios, el sistema NO SHALL entregar las notas internas, ni su texto, ni su autor, ni sus adjuntos, ni cuántas hay, ni contarlas al decir si hay más comentarios; y SHALL rechazar que publique una, indicando falta de permiso.

#### Scenario: Publicar una nota interna
- **WHEN** una cuenta que ve todos los registros publica un comentario marcado como nota interna
- **THEN** otra cuenta que ve todos los registros la recibe, marcada como nota interna

#### Scenario: Quien ve solo los suyos no recibe la nota interna
- **WHEN** en un registro hay un comentario y una nota interna, y la cuenta que lo creó, con alcance a los propios, pide sus comentarios
- **THEN** recibe solo el comentario
- **AND** nada en la respuesta dice que existe otro

#### Scenario: Quien ve solo los suyos intenta publicar una nota interna
- **WHEN** una cuenta con alcance a los propios publica un comentario marcado como nota interna en un registro suyo
- **THEN** la respuesta indica falta de permiso
- **AND** no se guarda nada, ni como nota interna ni como comentario

#### Scenario: El tope no cuenta lo que no se ve
- **WHEN** un registro tiene 200 comentarios y una nota interna, y una cuenta con alcance a los propios pide sus comentarios
- **THEN** recibe los 200 comentarios
- **AND** la respuesta no dice que hay más

