# adjuntos Specification

## Purpose
TBD - created by archiving change c0-3-3-el-ticket-se-conversa. Update Purpose after archive.
## Requirements
### Requirement: Un documento puede declarar que admite adjuntos

El sistema SHALL permitir que la declaración de un documento diga que sus registros admiten adjuntos, con independencia de que admita comentarios, y SHALL publicarlo en la descripción del documento. Adjuntar en un comentario SHALL pedir que el documento admita las dos cosas.

El sistema NO SHALL aceptar ni entregar adjuntos en los registros de un documento que no lo declara.

#### Scenario: Documento que admite adjuntos
- **WHEN** un módulo declara un documento que admite adjuntos
- **THEN** la descripción del documento dice que los admite
- **AND** a sus registros se les puede adjuntar sin que el módulo escriba tablas ni rutas

#### Scenario: Documento que no los admite
- **WHEN** alguien con todos los permisos intenta adjuntar a un registro de un documento que no declara adjuntos
- **THEN** la petición se rechaza
- **AND** no se guarda ningún archivo

#### Scenario: Comentarios sin adjuntos
- **WHEN** un documento admite comentarios y no adjuntos, y se publica un comentario con un adjunto
- **THEN** se rechaza
- **AND** no se guarda nada

### Requirement: Quien tiene permiso de comentar adjunta archivos a los registros que puede ver

El sistema SHALL permitir adjuntar un archivo a un registro, uno por petición, a las cuentas que pueden ver ese registro y tienen el permiso de comentar su documento. De cada adjunto SHALL guardar su nombre original, su tipo, su tamaño, una huella de su contenido, quién lo subió y cuándo.

A una cuenta que puede ver el registro pero no tiene el permiso de comentar, el sistema SHALL rechazar la subida indicando falta de permiso. A una cuenta que no puede ver el registro, SHALL responder igual que si el registro no existiera. A quien no tiene sesión, SHALL rechazarlo sin leer el archivo.

El sistema SHALL rechazar la subida a un registro en estado final, con el mismo motivo con que rechaza modificarlo.

Adjuntar NO SHALL cambiar la versión ni la fecha de modificación del registro.

#### Scenario: Adjuntar un archivo
- **WHEN** una cuenta con permiso de comentar sube una imagen a un registro que puede ver
- **THEN** el adjunto queda en el registro con su nombre, su tamaño, quién lo subió y cuándo
- **AND** la versión y la fecha de modificación del registro quedan como estaban

#### Scenario: Ve el registro pero no puede comentar
- **WHEN** una cuenta que ve el registro, sin permiso de comentar, sube un archivo
- **THEN** la respuesta indica falta de permiso
- **AND** no se guarda ningún archivo

#### Scenario: Adjuntar a un registro ajeno
- **WHEN** una cuenta con alcance a los propios y permiso de comentar sube un archivo a un registro que creó otra cuenta
- **THEN** la respuesta indica que no se encontró, igual que para un registro que no existe
- **AND** no se guarda ningún archivo

#### Scenario: Adjuntar sin sesión
- **WHEN** alguien sin sesión envía un archivo de 10 MB a la subida
- **THEN** se rechaza por falta de sesión
- **AND** no se guarda ningún archivo

#### Scenario: Adjuntar a un registro en estado final
- **WHEN** una cuenta con permiso de comentar sube un archivo a un registro en estado final
- **THEN** se rechaza diciendo que el registro ya no admite cambios
- **AND** no se guarda ningún archivo

#### Scenario: El estado final se responde sin leer el archivo
- **WHEN** llega un archivo para un registro en estado final
- **THEN** se rechaza por estado final antes de leerlo, sea del tamaño que sea
- **AND** no queda ningún archivo guardado

#### Scenario: El disco no recibe el archivo
- **WHEN** el archivo de una subida no se puede escribir en el disco del servidor
- **THEN** se responde como error del servidor, no como cuerpo inválido
- **AND** el fallo queda en el registro del servidor

#### Scenario: Formulario roto después del archivo
- **WHEN** el archivo llega entero y lo que viene después en el formulario no termina
- **THEN** se rechaza como cuerpo inválido
- **AND** no queda ningún archivo guardado, tampoco temporal

#### Scenario: Decir si espera con otra cosa que sí o no
- **WHEN** la subida dice si el archivo queda en espera con un valor que no es `true` ni `false`
- **THEN** se rechaza señalando ese parámetro
- **AND** el archivo no queda en el registro ni en espera

### Requirement: Solo se aceptan archivos de hasta 10 MB y de los tipos permitidos

El sistema SHALL aceptar solo archivos de entre 1 byte y 10 MB cuya extensión sea una de las permitidas, sin distinguir mayúsculas: jpg, jpeg, png, gif, webp, pdf, txt, csv, log, docx, xlsx y zip.

El sistema SHALL comprobar que el contenido corresponde a la extensión: en jpg, jpeg, png, gif, webp, pdf y zip, que empieza con los bytes de su formato; en docx y xlsx, que es un zip que trae la parte principal de su formato; en txt, csv y log, que no trae ningún byte nulo, en cualquier codificación.

El sistema SHALL rechazar un nombre de archivo de más de 255 caracteres, vacío, o que traiga una ruta o caracteres de control.

Todo rechazo SHALL decir su motivo y NO SHALL dejar ningún archivo guardado.

#### Scenario: Archivo de exactamente 10 MB
- **WHEN** se sube un archivo permitido de exactamente 10 MB
- **THEN** se guarda

#### Scenario: Archivo de más de 10 MB
- **WHEN** se sube un archivo permitido de 10 MB más un byte
- **THEN** se rechaza por tamaño
- **AND** no queda ningún archivo guardado

#### Scenario: Extensión no permitida
- **WHEN** se sube un archivo con extensión `exe`, `svg` o `html`
- **THEN** se rechaza por tipo no permitido

#### Scenario: Imagen con extensión jpeg
- **WHEN** se sube una fotografía válida llamada `foto.jpeg`
- **THEN** se guarda

#### Scenario: Extensión en mayúsculas
- **WHEN** se sube una imagen válida llamada `FOTO.PNG`
- **THEN** se guarda con ese nombre

#### Scenario: El contenido no corresponde a la extensión
- **WHEN** se sube un ejecutable renombrado a `foto.png`
- **THEN** se rechaza porque el contenido no corresponde
- **AND** no queda ningún archivo guardado

#### Scenario: Documento de oficina que no lo es
- **WHEN** se sube un zip cualquiera renombrado a `informe.docx`
- **THEN** se rechaza porque el contenido no corresponde

#### Scenario: Texto con byte nulo
- **WHEN** se sube un archivo `registro.log` que trae un byte nulo
- **THEN** se rechaza porque el contenido no corresponde

#### Scenario: Texto en una codificación antigua
- **WHEN** se sube un archivo `registro.log` en la codificación antigua de Windows, sin bytes nulos
- **THEN** se guarda

#### Scenario: Archivo vacío
- **WHEN** se sube un archivo de 0 bytes
- **THEN** se rechaza por vacío

#### Scenario: Nombre demasiado largo
- **WHEN** se sube un archivo con un nombre de 256 caracteres
- **THEN** se rechaza señalando el nombre

#### Scenario: Nombre con ruta
- **WHEN** se sube un archivo cuyo nombre es `../../servidor.png` o trae una barra invertida
- **THEN** se rechaza señalando el nombre
- **AND** no se escribe ningún archivo fuera del lugar de los adjuntos

#### Scenario: Dos archivos con el mismo nombre
- **WHEN** se suben al mismo registro dos archivos distintos llamados `captura.png`
- **THEN** se guardan los dos y cada uno se descarga con su propio contenido

#### Scenario: Nombre con caracteres que engañan
- **WHEN** el nombre trae un control de dirección (U+202A a U+202E, U+2066 a U+2069, U+061C), un invisible sin uso ortográfico (U+200B, U+2060, U+FEFF, U+180E, U+2061 a U+2064, U+FFF9 a U+FFFB, U+115F, U+1160, U+3164), un separador de línea o de párrafo (U+2028, U+2029), un carácter "tag" (U+E0001 a U+E007F) o la mitad suelta de un par
- **THEN** se rechaza por nombre inválido

#### Scenario: Nombre con los invisibles que una escritura necesita
- **WHEN** el nombre trae U+200C, U+200D, U+00AD, U+200E o U+200F, como en persa o en un emoji compuesto
- **THEN** se acepta y se conserva tal como llegó

#### Scenario: Marca de fin de índice dentro del comentario
- **WHEN** un docx válido trae en el comentario de su zip la marca de fin de índice
- **THEN** se acepta: el fin que cuenta es el que cuadra con el final del archivo

#### Scenario: Documento de oficina con algo añadido al final
- **WHEN** un docx válido trae bytes añadidos después de su zip
- **THEN** se acepta: sin una marca que cuadre con el final, vale la última

#### Scenario: Dos servidores sobre la misma carpeta de datos
- **WHEN** un servidor arranca sobre una carpeta de datos que otro servidor en marcha ya tiene
- **THEN** no arranca y dice cuál es la carpeta
- **AND** no escribe ni borra nada en ella

#### Scenario: Documento de oficina con demasiadas entradas
- **WHEN** un docx o un xlsx trae más de 2 000 entradas
- **THEN** se rechaza porque el contenido no corresponde
- **AND** uno con 2 000 exactas que trae su parte principal se acepta

### Requirement: Un registro y un comentario tienen un tope de adjuntos

El sistema SHALL aceptar como mucho 20 adjuntos por registro, contando los del registro, los de sus comentarios, los de sus notas internas y los que están en espera de publicarse; y como mucho 5 por comentario. Un adjunto quitado NO SHALL contar.

Al llegar al tope el sistema SHALL rechazar la subida diciendo que el tope se alcanzó, y NO SHALL decir cuántos adjuntos hay ni de quién son.

#### Scenario: El adjunto veintiuno
- **WHEN** un registro tiene 20 adjuntos y se sube otro
- **THEN** se rechaza porque el tope se alcanzó
- **AND** no queda ningún archivo guardado

#### Scenario: El sexto adjunto de un comentario
- **WHEN** se publica un comentario con 6 adjuntos
- **THEN** se rechaza
- **AND** el comentario no se publica

#### Scenario: Quitar libera lugar
- **WHEN** un registro tiene 20 adjuntos, se quita uno y se sube otro
- **THEN** el nuevo se guarda

#### Scenario: El tope cuenta lo que no se ve
- **WHEN** un registro tiene 20 adjuntos, 5 de ellos en una nota interna, y la cuenta que lo creó, con alcance a los propios, sube otro
- **THEN** se rechaza porque el tope se alcanzó
- **AND** la respuesta no dice cuántos adjuntos hay ni nombra ninguno

#### Scenario: Cien archivos en la vida del registro
- **WHEN** entre vigentes, en espera y quitados un registro ya suma 100 archivos y llega otro, para el registro o en espera
- **THEN** se rechaza por tope de adjuntos
- **AND** con 99 todavía se acepta
- **AND** quitar uno no se impide ni hace lugar

### Requirement: Los adjuntos de un comentario se suben antes de publicarlo

El sistema SHALL permitir subir un archivo en espera de un comentario. Un adjunto en espera SHALL verlo y usarlo solo la cuenta que lo subió: NO SHALL entregarse ni descargarse por ninguna otra cuenta, ni aparecer entre los adjuntos del registro. Al publicarse el comentario que lo nombra, el adjunto SHALL quedar ligado a él y verse con él.

El sistema SHALL rechazar la publicación de un comentario que nombre un adjunto que no está en espera, que subió otra cuenta o que es de otro registro, y NO SHALL publicar nada.

La cuenta que subió un adjunto en espera SHALL poder descartarlo antes de publicar: el adjunto y su archivo dejan de existir. Ninguna otra cuenta SHALL poder descartarlo.

El sistema SHALL borrar el adjunto en espera, con su archivo, que lleve 24 horas sin publicarse.

#### Scenario: Publicar un comentario con su adjunto
- **WHEN** una cuenta sube un archivo en espera y publica un comentario que lo nombra
- **THEN** el comentario se entrega con ese adjunto
- **AND** el adjunto se descarga como cualquier otro del registro

#### Scenario: Otro no ve lo que está en espera
- **WHEN** una cuenta sube un archivo en espera y otra cuenta que ve el registro pide sus adjuntos, sus comentarios o la dirección de ese archivo
- **THEN** no lo recibe, y la descarga responde como si no existiera

#### Scenario: Publicar con el adjunto de otro
- **WHEN** una cuenta publica un comentario que nombra un adjunto en espera que subió otra cuenta
- **THEN** se rechaza
- **AND** no se publica el comentario ni cambia el adjunto

#### Scenario: Publicar con un adjunto de otro registro
- **WHEN** una cuenta publica en un registro un comentario que nombra un adjunto que ella misma dejó en espera en otro registro
- **THEN** se rechaza
- **AND** no se publica nada

#### Scenario: Descartar lo que está en espera
- **WHEN** la cuenta que subió un archivo en espera lo descarta antes de publicar
- **THEN** el adjunto y su archivo dejan de existir
- **AND** deja de contar para el tope del registro

#### Scenario: Descartar lo que otro dejó en espera
- **WHEN** una cuenta que puede modificar el registro intenta descartar un adjunto en espera que subió otra cuenta
- **THEN** la respuesta indica que no se encontró
- **AND** el adjunto sigue en espera

#### Scenario: Un adjunto en espera caduca
- **WHEN** pasan 24 horas sin que se publique el comentario de un adjunto en espera
- **THEN** el adjunto y su archivo dejan de existir
- **AND** deja de contar para el tope del registro

#### Scenario: Quien dejó archivos en espera los recupera
- **WHEN** una cuenta pide los archivos que dejó en espera en un registro que ve
- **THEN** recibe solo los suyos de ese registro, los más antiguos primero, con la forma de todo adjunto
- **AND** no recibe los de otra cuenta, los de otro registro, los ya publicados ni los descartados

### Requirement: Un adjunto se descarga con el permiso de ver su registro, siempre como archivo

El sistema SHALL entregar el contenido de un adjunto a las cuentas que pueden ver su registro. Toda descarga SHALL responder como un archivo genérico para guardar, con su nombre original y la orden de no adivinar su tipo; el sistema NO SHALL entregar un adjunto de forma que el navegador lo muestre o lo ejecute dentro del sistema.

A una cuenta que no puede ver el registro, y para un adjunto quitado o que no existe, el sistema SHALL responder igual: que no se encontró. A quien no tiene sesión SHALL rechazarlo.

El adjunto de una nota interna SHALL entregarse solo a las cuentas que ven todos los registros del documento; para las demás NO SHALL existir, ni en la lista de adjuntos ni por su dirección.

El sistema NO SHALL entregar el contenido de un adjunto por ninguna otra dirección que su descarga.

#### Scenario: Descargar un adjunto
- **WHEN** una cuenta que ve el registro descarga uno de sus adjuntos
- **THEN** recibe exactamente el contenido que se subió
- **AND** la respuesta lo marca como archivo para guardar, con su nombre original y sin tipo que el navegador pueda abrir

#### Scenario: Una imagen no se muestra dentro del sistema
- **WHEN** se descarga un adjunto que es una imagen o un PDF
- **THEN** la respuesta no declara tipo de imagen ni de PDF

#### Scenario: Descargar el adjunto de un registro ajeno
- **WHEN** una cuenta con alcance a los propios pide la descarga de un adjunto de un registro que creó otra cuenta
- **THEN** la respuesta indica que no se encontró, igual que para un adjunto que no existe
- **AND** no entrega ningún contenido

#### Scenario: Descargar el adjunto de una nota interna
- **WHEN** la cuenta que creó el registro, con alcance a los propios, pide por su dirección el adjunto de una nota interna de ese registro
- **THEN** la respuesta indica que no se encontró
- **AND** ese adjunto no aparece entre los que se le entregan del registro

#### Scenario: Descargar sin sesión
- **WHEN** alguien sin sesión pide la descarga de un adjunto
- **THEN** la petición se rechaza
- **AND** no entrega ningún contenido

#### Scenario: El archivo no se alcanza por otra dirección
- **WHEN** alguien con sesión pide el archivo de un adjunto por una dirección que no es su descarga
- **THEN** no lo recibe

#### Scenario: La descarga no ejecuta nada
- **WHEN** se descarga cualquier adjunto
- **THEN** la respuesta lleva además la política de contenido `sandbox`

### Requirement: Un adjunto se quita y deja rastro

El sistema SHALL permitir quitar un adjunto publicado a la cuenta que lo subió, mientras tenga el permiso de comentar y pueda ver el registro, y a toda cuenta que pueda modificar el registro y ver ese adjunto. El sistema SHALL rechazar a cualquier otra cuenta indicando falta de permiso, y NO SHALL permitir quitar nada en un registro en estado final.

Al quitarse, el contenido del adjunto SHALL dejar de existir y de descargarse; en su lugar SHALL quedar que hubo un adjunto y que se quitó, quién lo hizo y cuándo. Quitar un adjunto NO SHALL cambiar el comentario al que pertenecía, ni la versión ni la fecha de modificación del registro.

#### Scenario: Quien lo subió lo quita
- **WHEN** la cuenta que subió un adjunto lo quita
- **THEN** en su lugar queda que se quitó, quién lo hizo y cuándo
- **AND** su descarga responde que no se encontró

#### Scenario: Quien modifica quita el de otro
- **WHEN** una cuenta que puede modificar el registro quita un adjunto que subió otra cuenta
- **THEN** el adjunto queda quitado

#### Scenario: Quitar el adjunto de otro sin poder modificar
- **WHEN** una cuenta con permiso de comentar, que no puede modificar el registro, quita un adjunto que subió otra cuenta
- **THEN** la respuesta indica falta de permiso
- **AND** el adjunto sigue descargándose

#### Scenario: Quien perdió el permiso de comentar
- **WHEN** a la cuenta que subió un adjunto se le quita el permiso de comentar e intenta quitarlo
- **THEN** la respuesta indica falta de permiso
- **AND** el adjunto sigue descargándose

#### Scenario: Quitar en un registro en estado final
- **WHEN** alguien que puede modificar el registro quita un adjunto de un registro en estado final
- **THEN** se rechaza diciendo que el registro ya no admite cambios
- **AND** el adjunto sigue descargándose

#### Scenario: El comentario no cambia
- **WHEN** se quita el único adjunto de un comentario sin texto
- **THEN** el comentario sigue en la conversación, con la marca de que su adjunto se quitó

