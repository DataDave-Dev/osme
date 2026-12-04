## ADDED Requirements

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

## MODIFIED Requirements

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
