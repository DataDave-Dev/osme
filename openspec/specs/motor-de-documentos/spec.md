# motor-de-documentos Specification

## Purpose
TBD - created by archiving change c0-1-1-un-ticket-de-punta-a-punta. Update Purpose after archive.
## Requirements
### Requirement: Declarar un documento basta para poder guardarlo

El sistema SHALL, a partir de la declaración de un documento hecha por un paquete, dejar lista su tabla al cargar el paquete, sin que el paquete escriba instrucciones de base de datos.

Cuando la declaración gane un campo nuevo, el sistema SHALL agregarlo a la tabla existente en el siguiente arranque, conservando los registros ya guardados.

El sistema NO SHALL borrar ni alterar columnas existentes como resultado de un cambio en la declaración. La única excepción SHALL ser el campo de opción que un campo de referencia declara que reemplaza, que se elimina después de pasar sus datos a la referencia.

#### Scenario: Primer arranque con un documento declarado
- **WHEN** el servidor arranca por primera vez con un paquete que declara un documento
- **THEN** se puede guardar y leer un registro de ese documento

#### Scenario: La declaración gana un campo
- **WHEN** a un documento con registros guardados se le agrega un campo en su declaración y el servidor vuelve a arrancar
- **THEN** los registros anteriores siguen leyéndose, con el campo nuevo vacío
- **AND** los registros nuevos pueden guardar ese campo

#### Scenario: La declaración pierde un campo
- **WHEN** a un documento con registros guardados se le quita un campo de su declaración, sin que otro campo declare reemplazarlo, y el servidor vuelve a arrancar
- **THEN** la columna de ese campo y sus datos siguen en la base

### Requirement: El servidor publica la descripción de cada documento

El sistema SHALL ofrecer, para cada documento de cada paquete cargado, una descripción con su nombre, su etiqueta, su plural y línea de propósito cuando los declare, y la lista de sus campos, estados y transiciones; y para cada campo, su nombre, etiqueta, tipo, si es obligatorio, si es de solo lectura y, cuando aplique, sus opciones con sus etiquetas.

Todas las etiquetas y líneas descriptivas de esa descripción, incluidas las de los campos que agrega el motor, SHALL entregarse en el idioma pedido en la petición, usando el respaldo de idiomas cuando el paquete no traiga el idioma pedido.

#### Scenario: Pedir la descripción de un documento existente
- **WHEN** se pide la descripción del ticket de TI interno en español
- **THEN** la respuesta lista sus campos, estados y transiciones con sus etiquetas en español, su tipo y si son obligatorios

#### Scenario: Pedir la descripción de un documento en inglés
- **WHEN** se pide la descripción del ticket de TI interno indicando inglés como idioma
- **THEN** la respuesta trae la etiqueta, el plural, la línea de propósito y las etiquetas de todos sus campos (incluidos estado y fecha de alta), estados y transiciones en inglés
- **AND** los nombres internos del documento, campos y estados siguen siendo los mismos identificadores

#### Scenario: Pedir la descripción de un documento que no existe
- **WHEN** se pide la descripción de un documento que ningún paquete cargado declara
- **THEN** la respuesta indica que no se encontró
- **AND** no revela qué documentos sí existen

### Requirement: Todo documento declarado se puede dar de alta y consultar por la misma API

El sistema SHALL ofrecer para cualquier documento declarado, con las mismas rutas y la misma forma de respuesta: alta de un registro, consulta de un registro por su identificador y consulta de la lista.

El identificador y la fecha de creación SHALL asignarlos el servidor. El sistema NO SHALL aceptar valores enviados por quien llama para esos dos datos, ni para ningún campo de solo lectura.

La lista SHALL devolver primero los registros más recientes.

#### Scenario: Alta válida
- **WHEN** se da de alta un registro con todos sus campos obligatorios
- **THEN** la respuesta trae el registro con su identificador y su fecha de creación
- **AND** el registro aparece al consultar la lista

#### Scenario: Quien llama intenta fijar el identificador
- **WHEN** se da de alta un registro enviando un identificador o una fecha de creación
- **THEN** el registro se guarda con los valores que asigna el servidor, no con los enviados

#### Scenario: Consulta de un identificador que no existe
- **WHEN** se consulta un registro con un identificador que no corresponde a ninguno
- **THEN** la respuesta indica que no se encontró

### Requirement: Lo que no cumple la declaración no se guarda

El sistema SHALL rechazar el alta de un registro al que le falte un campo obligatorio, que traiga un valor fuera de las opciones de un campo de opción, que exceda la longitud máxima de un campo o que traiga un campo que la declaración no tiene.

El rechazo SHALL decir qué campo falló y por qué, y NO SHALL guardar nada.

#### Scenario: Falta un campo obligatorio
- **WHEN** se da de alta un registro sin un campo obligatorio
- **THEN** la respuesta es un rechazo que nombra ese campo
- **AND** la lista no cambia

#### Scenario: Valor fuera de las opciones
- **WHEN** se da de alta un registro con un valor que no está entre las opciones de un campo de opción
- **THEN** la respuesta es un rechazo que nombra ese campo y sus opciones válidas

#### Scenario: Campo desconocido
- **WHEN** se da de alta un registro con un campo que la declaración no tiene
- **THEN** la respuesta es un rechazo que nombra ese campo
- **AND** no se guarda nada

### Requirement: La API de documentos exige sesión y permiso

El sistema NO SHALL atender ninguna operación de la API de documentos, ni entregar descripciones de documentos ni la lista de paquetes, a quien no tenga una sesión iniciada.

El sistema SHALL entregar la lista de documentos disponibles y la descripción de un documento solo para los documentos que la cuenta puede leer.

Ante una cuenta sin permiso de lectura sobre un documento, el sistema SHALL responder a toda operación sobre él igual que si el documento no existiera.

Ante una cuenta que puede leer un documento pero no darlo de alta, el sistema SHALL rechazar el alta indicando falta de permiso y NO SHALL guardar nada.

#### Scenario: Petición sin sesión
- **WHEN** se pide la lista de un documento sin sesión iniciada
- **THEN** la respuesta indica que falta iniciar sesión
- **AND** no devuelve ningún registro ni dice si el documento existe

#### Scenario: Lista de documentos disponibles
- **WHEN** una cuenta con permiso de lectura sobre un solo documento pide la lista de documentos disponibles
- **THEN** la respuesta trae ese documento y ningún otro

#### Scenario: Documento sin permiso de lectura
- **WHEN** una cuenta pide la descripción, la lista o un registro de un documento que no puede leer
- **THEN** la respuesta indica que no se encontró, igual que para un documento que ningún paquete declara
- **AND** no devuelve campos ni registros

#### Scenario: Alta sin permiso de alta
- **WHEN** una cuenta que puede leer un documento pero no darlo de alta envía un registro
- **THEN** la respuesta indica falta de permiso
- **AND** la lista no cambia

### Requirement: Todo registro guarda quién lo creó y de qué empresa es

El sistema SHALL registrar en cada alta la cuenta que la hizo y la empresa de la instalación, asignadas por el servidor.

El sistema NO SHALL aceptar valores enviados por quien llama para esos datos.

#### Scenario: Alta con sesión iniciada
- **WHEN** una cuenta da de alta un registro
- **THEN** el registro queda con esa cuenta como autora y con la empresa de la instalación

#### Scenario: Quien llama intenta fijar al autor
- **WHEN** una cuenta da de alta un registro enviando como autora a otra cuenta
- **THEN** el registro se guarda con la cuenta de la sesión como autora, no con la enviada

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

### Requirement: Un documento puede declarar cómo se le reconoce

El sistema SHALL permitir que la declaración de un documento diga, de forma opcional, su nombre en plural, una línea que diga para qué sirve y el nombre de su icono, y que la declaración de un campo de opciones diga el tono de cada opción: neutro, información, bien, atención o urgente.

El sistema SHALL publicar esos datos en la descripción del documento, y el plural y el icono también en la lista de documentos. Un documento que no los declara SHALL publicarse sin plural, sin línea y sin icono, y sus opciones SHALL tener tono neutro.

#### Scenario: Documento que declara plural, línea, icono y tonos
- **WHEN** un módulo declara un documento con su plural, su línea, su icono y un tono por opción
- **THEN** la descripción del documento trae el plural, la línea y el icono
- **AND** cada opción trae el tono que se le declaró

#### Scenario: Documento que no declara nada de eso
- **WHEN** un módulo declara un documento solo con su nombre y sus campos
- **THEN** la descripción no trae plural, línea ni icono
- **AND** todas sus opciones tienen tono neutro

#### Scenario: La lista de documentos trae lo necesario para la navegación
- **WHEN** una cuenta pide la lista de documentos que puede ver
- **THEN** cada documento trae su plural y su icono, cuando los declara

### Requirement: Una declaración mal hecha no carga

El sistema SHALL rechazar la declaración de un documento cuyo plural o cuya línea estén en blanco, la de un documento cuyo icono no sea un nombre en minúsculas con guiones, y la de un campo cuyos tonos no sean uno por opción, tomados de los cinco que existen. El sistema NO SHALL aceptar tonos en un campo que no tiene opciones.

#### Scenario: Icono con formato inválido
- **WHEN** un documento declara un icono con mayúsculas o espacios
- **THEN** la declaración se rechaza diciendo que el icono no es válido

#### Scenario: Tono que no existe
- **WHEN** un campo declara para una opción un tono que no es uno de los cinco
- **THEN** la declaración se rechaza diciendo que el tono no es válido

#### Scenario: Menos tonos que opciones
- **WHEN** un campo con dos opciones declara un solo tono
- **THEN** la declaración se rechaza

#### Scenario: Tonos sin opciones
- **WHEN** un campo que no es de opciones declara tonos
- **THEN** la declaración se rechaza

#### Scenario: Plural o línea en blanco
- **WHEN** un documento declara un plural o una línea vacíos o solo con espacios
- **THEN** la declaración se rechaza diciendo cuál está en blanco

### Requirement: Todo documento declarado se puede modificar por la misma API

El sistema SHALL ofrecer para cualquier documento declarado, con la misma ruta y la misma forma de respuesta, la modificación de un registro: cambia los campos enviados y deja los demás como estaban.

El sistema SHALL aplicar a lo enviado las mismas reglas que al alta: rechazar, señalando el campo y sin guardar nada, un obligatorio que quede vacío, un valor fuera de las opciones, uno que exceda la longitud máxima y un campo que la declaración no tiene. Como en el alta, un campo con valor por omisión que llega vacío SHALL quedar con ese valor, no vacío.

El sistema NO SHALL aceptar valores enviados por quien llama para el identificador, la fecha y la cuenta de creación, la empresa ni ningún campo de solo lectura.

Cada modificación SHALL registrar la cuenta que la hizo y la fecha, asignadas por el servidor, y SHALL subir en uno la versión del registro.

#### Scenario: Modificar un campo
- **WHEN** una cuenta que puede modificar el documento cambia un campo de un registro
- **THEN** la respuesta trae el registro con el valor nuevo, los demás campos iguales y la versión siguiente
- **AND** el instante de la modificación es el del reloj del servidor al hacerla
- **AND** el registro queda con esa cuenta y esa fecha como última modificación

#### Scenario: Dejar vacío un obligatorio
- **WHEN** se modifica un registro dejando vacío un campo obligatorio
- **THEN** la respuesta es un rechazo que nombra ese campo
- **AND** el registro queda como estaba

#### Scenario: Dejar vacío un campo con valor por omisión
- **WHEN** se modifica un registro enviando vacío un campo de opción que tiene valor por omisión
- **THEN** el registro queda con el valor por omisión en ese campo

#### Scenario: Valor fuera de las opciones al modificar
- **WHEN** se modifica un registro con un valor que no está entre las opciones de un campo
- **THEN** la respuesta es un rechazo que nombra ese campo y sus opciones válidas

#### Scenario: Quien llama intenta cambiar al autor
- **WHEN** se modifica un registro enviando otra cuenta como creadora u otra fecha de creación
- **THEN** el registro conserva su autor y su fecha de creación

#### Scenario: Modificar un registro que no existe
- **WHEN** se modifica un identificador que no corresponde a ningún registro
- **THEN** la respuesta indica que no se encontró

### Requirement: Modificar exige su propio permiso

El sistema SHALL permitir modificar un registro solo a las cuentas con el permiso de modificar ese documento, y solo sobre los registros que la cuenta puede ver.

Ante una cuenta que puede ver el registro pero no modificar el documento, el sistema SHALL rechazar indicando falta de permiso. Ante una cuenta que no puede ver el registro, SHALL responder igual que si no existiera. En ningún caso SHALL guardar nada.

La descripción de un documento SHALL decir si la cuenta que la pide puede modificarlo.

#### Scenario: Ver sin modificar
- **WHEN** una cuenta que ve un documento y no tiene permiso de modificarlo envía un cambio a un registro
- **THEN** la respuesta indica falta de permiso
- **AND** el registro queda como estaba

#### Scenario: Modificar un registro ajeno con alcance a los propios
- **WHEN** una cuenta con permiso de modificar y alcance a los propios envía un cambio a un registro que creó otra cuenta
- **THEN** la respuesta indica que no se encontró, igual que para un registro que no existe
- **AND** el registro queda como estaba

#### Scenario: Modificar sin sesión
- **WHEN** se envía un cambio sin sesión iniciada
- **THEN** la respuesta indica que falta iniciar sesión
- **AND** no dice si el registro existe

### Requirement: Dos ediciones simultáneas no se pisan

Quien modifica un registro SHALL decir qué versión leyó. El sistema SHALL guardar el cambio solo si esa es la versión vigente del registro.

Cuando la versión enviada no es la vigente, el sistema SHALL rechazar el cambio diciendo que el registro cambió, y NO SHALL guardar nada. Un cambio sin versión SHALL rechazarse.

#### Scenario: El segundo guarda sobre una versión vieja
- **WHEN** dos cuentas leen el mismo registro, la primera lo modifica y la segunda envía su cambio con la versión que leyó
- **THEN** el cambio de la segunda se rechaza diciendo que el registro cambió
- **AND** el registro conserva lo que guardó la primera

#### Scenario: Dos cambios al mismo tiempo
- **WHEN** llegan a la vez dos cambios con la misma versión
- **THEN** uno se guarda y el otro se rechaza

#### Scenario: Cambio sin versión
- **WHEN** se envía un cambio que no dice qué versión leyó
- **THEN** se rechaza señalando que falta la versión
- **AND** el registro queda como estaba

### Requirement: Un campo puede apuntar a una cuenta

El sistema SHALL permitir que un documento declare un campo cuyo valor es una cuenta de la instalación.

El sistema SHALL aceptar en ese campo solo una cuenta de persona, activa, que puede modificar ese documento, y SHALL rechazar cualquier otro valor señalando el campo. La cuenta de sistema NO SHALL aceptarse ni ofrecerse, aunque sea administradora.

Todo registro SHALL nacer con el campo vacío: el sistema NO SHALL aceptar un valor enviado para él por quien da de alta, y la descripción del documento SHALL decir que el campo no se captura al dar de alta.

La comprobación de la cuenta SHALL hacerse dentro de la misma operación que guarda el cambio, de modo que muchas asignaciones a la vez no se estorben entre sí. Un campo de cuenta que no es obligatorio SHALL poder volver a quedar vacío.

El sistema NO SHALL cambiar el valor ya guardado cuando esa cuenta se desactiva o deja de poder modificar el documento: el registro la sigue mostrando y la cuenta deja de estar en la lista de las que el campo acepta.

El sistema SHALL entregar, a quien puede modificar el documento, la lista de cuentas que el campo acepta, cada una solo con su identificador y su nombre. NO SHALL entregar esa lista a quien no puede modificar el documento, ni incluir en ella el usuario, los roles ni ningún otro dato de las cuentas.

Al entregar un registro, el sistema SHALL acompañar el campo con el nombre de la cuenta, para quien puede ver el registro.

#### Scenario: Apuntar a una cuenta que puede modificar
- **WHEN** se guarda en el campo una cuenta activa que puede modificar el documento
- **THEN** el registro queda con esa cuenta
- **AND** al consultarlo trae su nombre

#### Scenario: Apuntar a una cuenta que no puede modificar
- **WHEN** se guarda en el campo una cuenta que no puede modificar el documento, una desactivada o un identificador que no es de ninguna cuenta
- **THEN** el cambio se rechaza señalando el campo
- **AND** el registro queda como estaba

#### Scenario: Vaciar el campo
- **WHEN** se modifica un registro dejando vacío un campo de cuenta que no es obligatorio
- **THEN** el registro queda sin cuenta en ese campo

#### Scenario: Quien da de alta intenta fijar la cuenta
- **WHEN** una cuenta da de alta un registro enviando una cuenta en el campo, sea válida o no
- **THEN** el registro se guarda con el campo vacío

#### Scenario: Apuntar a la cuenta de sistema
- **WHEN** se guarda en el campo la cuenta de sistema
- **THEN** el cambio se rechaza señalando el campo
- **AND** la cuenta de sistema no está en la lista de las que el campo acepta

#### Scenario: Muchas asignaciones a la vez
- **WHEN** llegan a la vez más asignaciones que conexiones tiene el servidor con la base
- **THEN** todas se guardan

#### Scenario: La cuenta guardada se desactiva
- **WHEN** se desactiva una cuenta que está guardada en el campo de un registro
- **THEN** el registro sigue mostrando esa cuenta por su nombre
- **AND** la cuenta ya no está en la lista de las que el campo acepta

#### Scenario: Lista de cuentas para quien puede modificar
- **WHEN** una cuenta que puede modificar el documento, sin la vista Usuarios, pide las cuentas que el campo acepta
- **THEN** recibe las cuentas activas que pueden modificar el documento, con identificador y nombre
- **AND** no recibe usuarios ni roles

#### Scenario: Lista de cuentas para quien no puede modificar
- **WHEN** una cuenta que ve el documento y no puede modificarlo pide esa lista
- **THEN** la petición se rechaza
- **AND** no recibe ninguna cuenta

### Requirement: Un campo puede apuntar a un valor de un catálogo

El sistema SHALL permitir que un documento declare un campo cuyo valor es un valor de un catálogo de su mismo paquete.

El sistema SHALL aceptar en ese campo solo el identificador de un valor activo de ese catálogo, y SHALL rechazar cualquier otro señalando el campo. La comprobación SHALL hacerse dentro de la misma operación que guarda el registro.

Un campo de referencia obligatorio que llega vacío, al dar de alta o al modificar, SHALL quedar con el valor predeterminado del catálogo.

El sistema NO SHALL cambiar lo ya guardado cuando el valor se desactiva: el registro lo sigue mostrando. Modificar ese registro sin cambiar el campo SHALL guardarse; cambiar el campo a otro valor desactivado SHALL rechazarse.

Al entregar un registro, el sistema SHALL acompañar el campo con el nombre del valor y con su tono cuando el catálogo declara uno, para quien puede ver el registro, pueda o no ver el catálogo.

El sistema SHALL entregar, a quien puede dar de alta o modificar el documento, los valores activos que el campo acepta, en el orden del catálogo, cada uno solo con su identificador, su nombre, su tono y si es el predeterminado. NO SHALL entregar esa lista a quien no puede dar de alta ni modificar el documento, ni incluir en ella valores desactivados ni ningún otro dato del catálogo.

La descripción del documento SHALL decir de cada campo de referencia a qué catálogo apunta.

El sistema NO SHALL cargar un paquete con un campo de referencia que apunte a un documento que no existe, que no es catálogo o que es de otro paquete, y SHALL dejar registrado el motivo.

#### Scenario: Apuntar a un valor activo
- **WHEN** se guarda en el campo el identificador de un valor activo del catálogo
- **THEN** el registro queda con ese valor
- **AND** al consultarlo trae su nombre y su tono

#### Scenario: Apuntar a algo que no es un valor del catálogo
- **WHEN** se guarda en el campo un identificador que no es de ningún valor de ese catálogo, o un texto que no es un identificador
- **THEN** se rechaza señalando el campo
- **AND** no se guarda nada

#### Scenario: Apuntar a un valor desactivado
- **WHEN** se guarda en el campo un valor desactivado
- **THEN** se rechaza señalando el campo
- **AND** no se guarda nada

#### Scenario: Campo obligatorio que llega vacío
- **WHEN** se da de alta un registro sin enviar un campo de referencia obligatorio
- **THEN** el registro queda con el valor predeterminado del catálogo

#### Scenario: Campo obligatorio vacío sin predeterminado a la vista
- **WHEN** se guarda un registro sin valor en un campo de referencia obligatorio y el catálogo no entrega un predeterminado
- **THEN** se rechaza señalando el campo como obligatorio
- **AND** no se guarda nada

#### Scenario: El valor guardado se desactiva
- **WHEN** se desactiva un valor que un registro tiene guardado y después se modifica otro campo de ese registro
- **THEN** el cambio se guarda
- **AND** el registro sigue mostrando el valor desactivado por su nombre

#### Scenario: El valor guardado se renombra
- **WHEN** se renombra un valor que un registro tiene guardado
- **THEN** el registro muestra el nombre nuevo

#### Scenario: Valores para quien puede dar de alta
- **WHEN** una cuenta que puede dar de alta el documento, sin ningún permiso sobre el catálogo, pide los valores que el campo acepta
- **THEN** recibe los valores activos en el orden del catálogo, con identificador, nombre, tono y cuál es el predeterminado
- **AND** no recibe los desactivados, ni quién creó cada valor, ni ningún otro dato

#### Scenario: Valores para quien solo ve
- **WHEN** una cuenta que ve el documento y no puede darlo de alta ni modificarlo pide esos valores
- **THEN** la petición se rechaza
- **AND** no recibe ningún valor

#### Scenario: Valores sin sesión
- **WHEN** se piden esos valores sin sesión iniciada
- **THEN** la respuesta indica que falta iniciar sesión
- **AND** no dice si el documento o el campo existen

#### Scenario: Quien ve el registro sin ver el catálogo
- **WHEN** una cuenta que ve un registro y no tiene ningún permiso sobre el catálogo lo consulta
- **THEN** recibe el nombre y el tono del valor guardado
- **AND** pedir la lista del catálogo le responde que no se encontró

#### Scenario: Muchas altas a la vez
- **WHEN** llegan a la vez más altas con campo de referencia que conexiones tiene el servidor con la base
- **THEN** todas se guardan

#### Scenario: Referencia a un documento que no es catálogo
- **WHEN** el servidor arranca con un paquete cuyo campo de referencia apunta a un documento inexistente, que no es catálogo o de otro paquete
- **THEN** ese paquete no se carga
- **AND** el registro del servidor nombra el paquete, el documento y el campo

#### Scenario: Documento mal declarado que no es catálogo ni referencia
- **WHEN** se carga un paquete con un documento mal declarado por algo que no toca a un catálogo ni a un campo de referencia
- **THEN** el servidor no arranca, como antes de este change

#### Scenario: Nombres que no caben en la base
- **WHEN** se carga un paquete con un campo de referencia cuyo nombre, junto con el de su documento, no deja caber en 63 caracteres el nombre de su llave foránea
- **THEN** el paquete no se carga y el servidor arranca

### Requirement: Un campo de opción se reemplaza por una referencia conservando los datos

El sistema SHALL permitir que un campo de referencia declare que reemplaza a un campo de opción anterior del mismo documento, y que cada valor de fábrica del catálogo declare a qué opción anterior corresponde.

Al arrancar sobre una base que todavía tiene el campo anterior, el sistema SHALL dejar cada registro apuntando al valor de fábrica que corresponde a su opción, y con el predeterminado del catálogo los registros cuya opción no corresponde a ninguno. Después SHALL eliminar de la base el campo anterior.

El paso SHALL ser todo o nada: si falla, la base queda como estaba y el servidor no arranca, diciendo por qué. El sistema NO SHALL eliminar el campo anterior mientras algún registro esté sin referencia.

En los arranques siguientes el sistema NO SHALL repetir el paso ni cambiar ninguna referencia.

#### Scenario: Base con registros anteriores
- **WHEN** el servidor arranca sobre una base cuyos registros tienen el campo de opción anterior
- **THEN** cada registro apunta al valor de fábrica que corresponde a su opción
- **AND** sus demás datos, su versión y su fecha de modificación no cambian
- **AND** el campo anterior ya no existe en la base

#### Scenario: Opción anterior sin correspondencia
- **WHEN** un registro tiene en el campo anterior una opción a la que ningún valor de fábrica corresponde
- **THEN** queda apuntando al valor predeterminado del catálogo

#### Scenario: El registro del servidor dice cuántos quedaron con el predeterminado
- **WHEN** el paso deja con el predeterminado registros cuya opción anterior no corresponde a ningún valor de fábrica
- **THEN** el registro del servidor dice cuántos fueron, de qué documento y de qué campo

#### Scenario: El historial anterior al paso
- **WHEN** se ve el historial de un registro con cambios del campo anterior, hechos antes del paso
- **THEN** cada cambio se muestra con la etiqueta del campo de referencia y con el nombre de fábrica del valor que reemplaza a cada opción
- **AND** una opción a la que ningún valor de fábrica corresponde se muestra como se guardó

#### Scenario: Segundo arranque
- **WHEN** el servidor vuelve a arrancar después de haber hecho el paso, y entre tanto se cambió la referencia de un registro
- **THEN** ese registro conserva la referencia que se le puso

#### Scenario: Base nueva
- **WHEN** el servidor arranca sobre una base vacía
- **THEN** el documento se crea solo con el campo de referencia

#### Scenario: El paso falla a la mitad
- **WHEN** el paso no puede terminar
- **THEN** el campo anterior y sus datos siguen en la base
- **AND** el servidor no arranca y su registro dice el motivo

#### Scenario: Dos servidores arrancan a la vez
- **WHEN** dos servidores arrancan a la vez sobre una base con el campo anterior
- **THEN** el paso se hace una sola vez y los dos terminan de arrancar

