## MODIFIED Requirements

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

#### Scenario: Un valor de fábrica renombrado sobrevive al reinicio y se ve igual en todo idioma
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
