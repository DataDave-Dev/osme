# catalogos Specification

## Purpose
TBD - created by archiving change c0-3-2-la-prioridad-se-configura. Update Purpose after archive.
## Requirements
### Requirement: Un documento se declara catálogo y sus valores se administran como cualquier registro

El sistema SHALL permitir que un paquete declare un documento como catálogo. Un catálogo SHALL tener, sin que el paquete lo declare, un nombre obligatorio por valor, además de los campos propios que el paquete le declare.

Los valores de un catálogo SHALL darse de alta, consultarse y modificarse por la misma API y las mismas pantallas que cualquier documento, con sus permisos, su control de edición simultánea y su bitácora.

Un valor nuevo SHALL nacer activo, al final del orden y sin ser el predeterminado, envíe lo que envíe quien lo da de alta.

El sistema NO SHALL cargar un paquete cuyo catálogo declare estados, comentarios o adjuntos, y SHALL dejar registrado el motivo.

#### Scenario: Agregar un valor
- **WHEN** una cuenta que puede dar de alta en un catálogo crea un valor con un nombre nuevo
- **THEN** el valor queda activo y al final del orden
- **AND** la bitácora registra el alta, con quién y cuándo

#### Scenario: Quien da de alta intenta nacer predeterminado
- **WHEN** se da de alta un valor por la API enviándolo como predeterminado, inactivo o en una posición elegida
- **THEN** se rechaza señalando cada uno de esos datos como campo desconocido
- **AND** no se guarda nada

#### Scenario: Valor sin nombre
- **WHEN** se da de alta un valor sin nombre
- **THEN** se rechaza señalando el nombre
- **AND** no se guarda nada

#### Scenario: Cuenta sin permiso sobre el catálogo
- **WHEN** una cuenta sin ningún permiso sobre un catálogo pide su lista, uno de sus valores o su descripción
- **THEN** la respuesta indica que no se encontró, igual que para un documento que no existe
- **AND** no recibe ningún valor

#### Scenario: Catálogo que declara estados
- **WHEN** el servidor arranca con un paquete cuyo catálogo declara estados, comentarios o adjuntos
- **THEN** ese paquete no se carga
- **AND** el registro del servidor nombra el paquete, el catálogo y el motivo

#### Scenario: Documento con registros que pasa a declararse catálogo
- **WHEN** arranca el servidor con un paquete que declara catálogo a un documento cuya tabla ya existía sin serlo y tiene registros
- **THEN** el paquete no se carga y el servidor arranca
- **AND** el registro del servidor nombra el paquete y el documento, y dice que ya tiene registros

#### Scenario: Catálogo de más de cien valores
- **WHEN** se pide la lista de un catálogo que tiene más de cien valores, o los valores que un campo ofrece para elegir
- **THEN** se entregan todos, en el orden del catálogo

### Requirement: El nombre de un valor no se repite nunca dentro de su catálogo

El sistema SHALL rechazar, señalando el nombre, el alta o el cambio de nombre de un valor cuando otro valor del mismo catálogo ya lleva ese nombre, esté activo o desactivado. La comparación SHALL ignorar mayúsculas y minúsculas, los espacios al inicio y al final y los espacios repetidos entre palabras.

El sistema SHALL guardar el nombre sin espacios al inicio ni al final y con un solo espacio entre palabras.

El nombre SHALL admitir como máximo la longitud que declara su catálogo.

#### Scenario: Nombre repetido
- **WHEN** se da de alta un valor con el nombre de otro valor activo del mismo catálogo
- **THEN** se rechaza señalando el nombre y diciendo que ya existe
- **AND** no se guarda nada

#### Scenario: Mayúsculas y espacios
- **WHEN** existe el valor "Alta" y se da de alta "  ALTA " o se renombra otro valor a "alta"
- **THEN** se rechaza señalando el nombre

#### Scenario: Nombre de un valor desactivado
- **WHEN** se da de alta un valor con el nombre de un valor desactivado
- **THEN** se rechaza señalando el nombre
- **AND** el valor desactivado sigue desactivado

#### Scenario: Dos altas a la vez con el mismo nombre
- **WHEN** llegan a la vez dos altas con el mismo nombre
- **THEN** una se guarda y la otra se rechaza señalando el nombre

#### Scenario: El nombre se guarda limpio
- **WHEN** se da de alta un valor llamado "  Muy   alta "
- **THEN** queda guardado como "Muy alta"

#### Scenario: Nombre sobre el máximo
- **WHEN** se da de alta un valor cuyo nombre pasa del máximo que declara su catálogo
- **THEN** se rechaza señalando el nombre y su máximo

#### Scenario: Nombre con caracteres que no se ven
- **WHEN** se agrega un valor cuyo nombre lleva un carácter que no se ve: de control, de formato (entre ellos ZWJ y ZWNJ), un selector de variación o un relleno, dentro o fuera del plano básico
- **THEN** se rechaza señalando el nombre
- **AND** no se guarda nada

#### Scenario: El mismo nombre escrito con marcas combinadas
- **WHEN** existe "Crítica" y se agrega el mismo nombre con la tilde escrita como marca combinada
- **THEN** se rechaza señalando que el nombre ya existe

### Requirement: Un valor no se borra: se desactiva y se reactiva

El sistema NO SHALL ofrecer borrar un valor de catálogo, ni por la API ni en pantalla.

Quien puede modificar un catálogo SHALL poder desactivar un valor activo y reactivar uno desactivado. Un valor desactivado SHALL dejar de ofrecerse para elegir, SHALL conservarse con su nombre y sus datos, y los registros que lo usan SHALL seguir mostrándolo.

Desactivar y reactivar SHALL decir qué versión del valor se leyó, como toda edición, y SHALL quedar en la bitácora de cambios.

#### Scenario: Desactivar un valor en uso
- **WHEN** se desactiva un valor que usan registros
- **THEN** el valor queda desactivado
- **AND** esos registros lo siguen mostrando por su nombre
- **AND** ya no se ofrece al elegir

#### Scenario: Reactivar
- **WHEN** se reactiva un valor desactivado
- **THEN** vuelve a ofrecerse para elegir, en el lugar que tenía en el orden

#### Scenario: Borrar por la API
- **WHEN** se pide por la API borrar un valor de catálogo
- **THEN** la petición se rechaza
- **AND** el valor sigue ahí

#### Scenario: Ver sin modificar
- **WHEN** una cuenta que ve un catálogo y no puede modificarlo pide desactivar un valor
- **THEN** la respuesta indica falta de permiso
- **AND** el valor sigue activo

#### Scenario: Desactivar sobre una versión vieja
- **WHEN** alguien pide desactivar un valor con una versión que ya no es la vigente
- **THEN** se rechaza diciendo que el valor cambió
- **AND** el valor sigue como estaba

#### Scenario: Queda en la bitácora
- **WHEN** se desactiva y después se reactiva un valor
- **THEN** su historial muestra los dos cambios, con quién y cuándo

### Requirement: Todo catálogo tiene exactamente un valor predeterminado, que no se desactiva

Un catálogo SHALL tener en todo momento exactamente un valor predeterminado, y ese valor SHALL estar activo.

Quien puede modificar el catálogo SHALL poder marcar como predeterminado otro valor activo; el anterior SHALL dejar de serlo en la misma operación.

El sistema NO SHALL permitir desactivar el valor predeterminado ni marcar como predeterminado un valor desactivado, y SHALL decir por qué. Ningún valor concreto SHALL estar protegido por ser de fábrica.

#### Scenario: Cambiar el predeterminado
- **WHEN** se marca como predeterminado un valor activo que no lo era
- **THEN** ese valor queda como predeterminado y el anterior deja de serlo
- **AND** la bitácora registra el cambio de los dos

#### Scenario: Desactivar el predeterminado
- **WHEN** se pide desactivar el valor predeterminado
- **THEN** se rechaza diciendo que primero hay que marcar otro como predeterminado
- **AND** el valor sigue activo y predeterminado

#### Scenario: Predeterminado desactivado
- **WHEN** se pide marcar como predeterminado un valor desactivado
- **THEN** se rechaza
- **AND** el predeterminado sigue siendo el mismo

#### Scenario: Dos cambios de predeterminado a la vez
- **WHEN** llegan a la vez dos peticiones que marcan como predeterminado valores distintos
- **THEN** al terminar hay exactamente un predeterminado

#### Scenario: Un valor de fábrica se desactiva como cualquier otro
- **WHEN** se desactiva un valor de fábrica que no es el predeterminado
- **THEN** queda desactivado

### Requirement: Los valores de un catálogo llevan un orden que el cliente cambia

Los valores de un catálogo SHALL entregarse y mostrarse siempre en el orden del catálogo, no por fecha, tanto en su lista como donde se eligen.

Quien puede modificar el catálogo SHALL poder subir o bajar un valor un lugar. Subir el primero o bajar el último NO SHALL cambiar nada. Los valores desactivados SHALL conservar su lugar.

#### Scenario: Subir un valor
- **WHEN** se sube un lugar el tercer valor de un catálogo
- **THEN** queda segundo y el que era segundo queda tercero
- **AND** los demás no cambian de lugar

#### Scenario: Subir el primero
- **WHEN** se pide subir el primer valor
- **THEN** el orden queda igual

#### Scenario: El orden se respeta al elegir
- **WHEN** se cambia el orden de un catálogo y después se piden los valores para elegir
- **THEN** llegan en el orden nuevo

#### Scenario: Dos movimientos a la vez
- **WHEN** llegan a la vez dos peticiones que mueven valores del mismo catálogo
- **THEN** al terminar ningún par de valores comparte lugar

#### Scenario: Mover sin permiso de modificar
- **WHEN** una cuenta que ve el catálogo y no puede modificarlo pide mover un valor
- **THEN** la respuesta indica falta de permiso
- **AND** el orden queda igual

### Requirement: Un paquete trae valores de fábrica, y el cliente los edita

El sistema SHALL permitir que un paquete declare los valores de fábrica de sus catálogos: cada uno con una clave única dentro del catálogo, su nombre, los valores de sus campos propios y, en uno solo, la marca de predeterminado.

El sistema SHALL crear esos valores la primera vez que carga el catálogo, en el orden en que se declaran, y desde entonces SHALL tratarlos como cualquier otro valor: se renombran, se desactivan, se reordenan.

El sistema NO SHALL volver a crear ni sobrescribir un valor de fábrica que ya creó una vez, aunque el cliente lo haya editado o desactivado, ni al reiniciar ni al actualizar el paquete.

Cuando una versión nueva del paquete trae un valor de fábrica que nunca se creó y cuyo nombre, en cualquiera de los idiomas del paquete, ya usa otro valor del catálogo, el sistema NO SHALL crearlo y SHALL dejarlo dicho en el registro del servidor.

El sistema SHALL guardar, de cada valor de fábrica, si el cliente le cambió el nombre. Mientras el cliente no le haya cambiado el nombre, el sistema SHALL entregar y mostrar ese valor con el nombre traducido al idioma pedido en la petición (tanto en el catálogo como en los registros que apuntan a él, en la lista para elegir y en el historial), NO SHALL marcarlo como renombrado cuando se editen otros datos suyos enviando su nombre en cualquiera de los idiomas del paquete, y SHALL rechazar que otro valor del mismo catálogo tome cualquiera de sus nombres de fábrica traducidos. En cuanto el cliente le cambie el nombre, aunque solo cambie mayúsculas y minúsculas, el sistema SHALL mostrar ese nombre del cliente en todos los idiomas.

El sistema NO SHALL cargar un paquete cuyo catálogo no declare exactamente un valor de fábrica predeterminado, o repita una clave o un nombre entre sus valores de fábrica, y SHALL dejar registrado el motivo.

#### Scenario: Primera carga
- **WHEN** el servidor carga por primera vez un paquete con un catálogo y sus valores de fábrica
- **THEN** el catálogo tiene esos valores, activos, en el orden declarado, y uno de ellos predeterminado

#### Scenario: Valor de fábrica intacto pedido en español y en inglés
- **WHEN** una cuenta consulta en inglés el catálogo de prioridades, los valores para elegir o un ticket cuya prioridad es un valor de fábrica que nadie ha renombrado
- **THEN** recibe el nombre del valor en inglés
- **AND** al consultarlo en español recibe el nombre en español

#### Scenario: Editar el tono en inglés no marca el valor como renombrado
- **WHEN** quien modifica el catálogo abre en inglés un valor de fábrica no renombrado y guarda cambiando solo su tono, enviando el nombre en inglés que mostraba el formulario
- **THEN** el tono cambia y el valor sigue sin marcarse como renombrado
- **AND** quien lo consulta en español sigue viéndolo en español

#### Scenario: Un valor de fábrica renombrado sobrevive al reinicio
- **WHEN** se renombra un valor de fábrica a un nombre propio del cliente y el servidor se reinicia
- **THEN** el valor conserva el nombre nuevo tanto al consultarlo en español como en inglés
- **AND** no aparece otro valor con el nombre original
- **AND** queda guardado que el cliente lo renombró

#### Scenario: Nombre de fábrica en otro idioma no puede repetirse mientras siga intacto
- **WHEN** un catálogo tiene un valor de fábrica no renombrado llamado "Alta" en español y "High" en inglés, y alguien intenta crear otro valor llamado "High"
- **THEN** se rechaza señalando el nombre como repetido
- **AND** no se guarda nada

#### Scenario: Un valor de fábrica desactivado no regresa
- **WHEN** se desactiva un valor de fábrica y el servidor se reinicia
- **THEN** el valor sigue desactivado

#### Scenario: Un valor de fábrica intacto
- **WHEN** a un valor de fábrica se le cambia el tono o el lugar, sin tocar su nombre
- **THEN** queda guardado que su nombre no se ha cambiado

#### Scenario: Valor de fábrica nuevo con un nombre que el cliente ya usa
- **WHEN** el cliente creó un valor "Urgente" y una versión nueva del paquete trae un valor de fábrica "Urgente"
- **THEN** el catálogo sigue con un solo "Urgente", el del cliente
- **AND** el registro del servidor dice qué valor de fábrica no se creó y por qué

#### Scenario: Valor de fábrica nuevo con un nombre ya usado en otro idioma
- **WHEN** el cliente tiene un valor propio con el nombre en inglés de un valor de fábrica que nunca se creó, y el servidor carga ese paquete
- **THEN** el valor de fábrica no se crea y el del cliente queda como estaba
- **AND** el registro del servidor dice qué valor de fábrica no se creó y por qué

#### Scenario: Valor de fábrica nuevo sin choque
- **WHEN** una versión nueva del paquete trae un valor de fábrica que nunca se creó y cuyo nombre nadie usa
- **THEN** el valor se crea, activo y al final del orden
- **AND** el predeterminado no cambia

#### Scenario: Dos servidores arrancan a la vez
- **WHEN** dos servidores cargan por primera vez el mismo catálogo al mismo tiempo
- **THEN** cada valor de fábrica queda creado una sola vez

#### Scenario: Catálogo sin predeterminado de fábrica
- **WHEN** el servidor arranca con un paquete cuyo catálogo declara ninguno o más de un valor de fábrica predeterminado
- **THEN** ese paquete no se carga
- **AND** el registro del servidor nombra el paquete y el catálogo

#### Scenario: Cuenta sin permiso no recibe valores traducidos del catálogo
- **WHEN** una cuenta sin permiso sobre el catálogo ni permiso de alta o modificación sobre un documento que lo referencie pide el catálogo en cualquier idioma
- **THEN** la respuesta indica que no se encontró
- **AND** no recibe ningún valor ni traducción del catálogo

