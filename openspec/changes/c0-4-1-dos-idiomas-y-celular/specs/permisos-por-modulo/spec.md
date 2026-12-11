## MODIFIED Requirements

### Requirement: Las vistas que se pueden conceder salen de los paquetes cargados

Cada documento declarado por un paquete SHALL tener, sin que el paquete lo escriba, un permiso por cada acción que la API de documentos ofrece: ver, dar de alta, modificar y ver historial; y además el de comentar, solo en los documentos que admiten comentarios o adjuntos. El permiso de comentar cubre publicar comentarios, adjuntar archivos y quitar los propios.

El núcleo SHALL aportar además cuatro vistas propias, cada una concedible con una sola casilla que da a la vez consultar y modificar: Usuarios, Roles, Ajustes de acceso y Bitácora; y el permiso Exportar bitácora, concedible con su propia casilla.

El sistema SHALL ofrecer, a quien tiene la vista Roles, el catálogo de permisos concedibles, agrupado por paquete y documento, con las etiquetas de cada uno en el idioma pedido en la petición, formado solo por las vistas y permisos del núcleo y los documentos de los paquetes cargados.

#### Scenario: Catálogo con un módulo cargado
- **WHEN** el servidor carga el paquete de TI interno y alguien con la vista Roles abre la edición de un rol
- **THEN** se ofrece el ticket con las acciones ver, dar de alta, modificar, ver historial y comentar en el idioma activo
- **AND** se ofrecen Usuarios, Roles, Ajustes de acceso, Bitácora y Exportar bitácora, con una casilla cada una

#### Scenario: Catálogo de permisos pedido en inglés
- **WHEN** alguien con la vista Roles pide el catálogo de permisos indicando inglés como idioma
- **THEN** recibe las etiquetas del paquete de TI interno y de sus documentos en inglés

#### Scenario: Documento que no admite comentarios ni adjuntos
- **WHEN** un paquete declara un documento que no admite comentarios ni adjuntos y alguien con la vista Roles abre la edición de un rol
- **THEN** ese documento se ofrece con ver, dar de alta, modificar y ver historial
- **AND** no se ofrece comentar en él, y guardar un rol con ese permiso por la API se rechaza

#### Scenario: Un documento nuevo aparece sin tocar la interfaz
- **WHEN** un paquete declara un documento nuevo y el servidor vuelve a arrancar
- **THEN** ese documento aparece en la edición de roles con sus acciones
- **AND** no se modificó ningún archivo de la interfaz

#### Scenario: Quien no tiene la vista pide el catálogo
- **WHEN** una cuenta sin la vista Roles pide el catálogo de permisos
- **THEN** la petición se rechaza
- **AND** no recibe ningún documento ni permiso

### Requirement: Un paquete trae roles de fábrica, y el cliente los edita

El sistema SHALL permitir que un paquete declare, junto a sus documentos, roles de fábrica: cada uno con un nombre único dentro del paquete, una etiqueta y los permisos que concede sobre los documentos de ese mismo paquete.

El sistema SHALL crear esos roles la primera vez que carga el paquete, y desde entonces SHALL tratarlos como cualquier otro rol: se editan y se desactivan. El sistema NO SHALL ofrecer devolverlos a como venían.

El sistema SHALL guardar, de cada rol de fábrica, si el cliente le cambió el nombre. Mientras el cliente no le haya cambiado el nombre (y siempre en el rol de administrador del sistema), el sistema SHALL entregar y mostrar el rol con su nombre traducido al idioma pedido en la petición, NO SHALL marcarlo como renombrado cuando se editen solo sus permisos o estado enviando su nombre en cualquiera de los idiomas del paquete, y SHALL rechazar que otro rol tome cualquiera de sus nombres de fábrica traducidos. En cuanto el cliente le cambie el nombre, el sistema SHALL mostrar ese nombre del cliente en todos los idiomas.

El sistema NO SHALL volver a crear ni sobrescribir un rol de fábrica que ya creó una vez, aunque el cliente lo haya editado o desactivado, ni al reiniciar ni al actualizar el paquete.

El sistema NO SHALL cargar un paquete que declare un rol de fábrica sobre un documento que no es suyo o que no existe, y SHALL dejar registrado el motivo.

#### Scenario: Primera carga de un módulo
- **WHEN** el servidor carga por primera vez el paquete de TI interno
- **THEN** sus roles de fábrica aparecen en la lista de roles, listos para asignar

#### Scenario: Roles de fábrica intactos pedidos en español y en inglés
- **WHEN** alguien con permiso consulta la lista de roles o su sesión en inglés sin haber renombrado los roles de fábrica
- **THEN** recibe los nombres del rol de administrador y de los roles de TI interno en inglés
- **AND** al consultarlos en español los recibe en español

#### Scenario: Editar permisos en inglés no marca el rol como renombrado
- **WHEN** alguien con la vista Roles edita en inglés los permisos de un rol de fábrica no renombrado enviando el nombre en inglés que mostraba la pantalla
- **THEN** los permisos cambian y el rol sigue mostrándose en español cuando alguien lo consulta en español

#### Scenario: Un rol de fábrica renombrado conserva el nombre del cliente en todo idioma
- **WHEN** alguien con la vista Roles cambia el nombre de un rol de fábrica a un nombre propio
- **THEN** ese rol muestra el nombre nuevo tanto en español como en inglés
- **AND** no puede crearse otro rol con ese nombre

#### Scenario: Nombre de fábrica en otro idioma no puede repetirse mientras siga intacto
- **WHEN** un rol de fábrica no renombrado se llama "Solicitante" en español y "Requester" en inglés, y alguien intenta crear otro rol llamado "Requester"
- **THEN** el alta se rechaza señalando el nombre como repetido

#### Scenario: Un rol de fábrica editado sobrevive al reinicio
- **WHEN** a un rol de fábrica se le quita un permiso y el servidor se reinicia
- **THEN** el rol sigue sin ese permiso
- **AND** no aparece un segundo rol con el nombre original

#### Scenario: Un rol de fábrica desactivado no regresa
- **WHEN** se desactiva un rol de fábrica y el servidor se reinicia
- **THEN** el rol sigue desactivado

#### Scenario: Rol de fábrica sobre un documento ajeno
- **WHEN** el servidor arranca con un paquete que declara un rol de fábrica con permiso sobre un documento de otro paquete
- **THEN** ese paquete no se carga
- **AND** el registro del servidor nombra el paquete, el rol y el documento
