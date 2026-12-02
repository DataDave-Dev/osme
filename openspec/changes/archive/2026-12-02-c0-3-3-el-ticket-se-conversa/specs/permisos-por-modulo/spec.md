## MODIFIED Requirements

### Requirement: Las vistas que se pueden conceder salen de los paquetes cargados

Cada documento declarado por un paquete SHALL tener, sin que el paquete lo escriba, un permiso por cada acción que la API de documentos ofrece: ver, dar de alta, modificar y ver historial; y además el de comentar, solo en los documentos que admiten comentarios o adjuntos. El permiso de comentar cubre publicar comentarios, adjuntar archivos y quitar los propios.

El núcleo SHALL aportar además cuatro vistas propias, cada una concedible con una sola casilla que da a la vez consultar y modificar: Usuarios, Roles, Ajustes de acceso y Bitácora; y el permiso Exportar bitácora, concedible con su propia casilla.

El sistema SHALL ofrecer, a quien tiene la vista Roles, el catálogo de permisos concedibles, agrupado por paquete y documento, con las etiquetas de cada uno, formado solo por las vistas y permisos del núcleo y los documentos de los paquetes cargados.

#### Scenario: Catálogo con un módulo cargado
- **WHEN** el servidor carga el paquete de TI interno y alguien con la vista Roles abre la edición de un rol
- **THEN** se ofrece el ticket con las acciones ver, dar de alta, modificar, ver historial y comentar
- **AND** se ofrecen Usuarios, Roles, Ajustes de acceso, Bitácora y Exportar bitácora, con una casilla cada una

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

### Requirement: Un permiso que depende de otro no se guarda solo

El sistema NO SHALL guardar en un rol el permiso de modificar un documento, ni el de ver su historial, ni el de comentarlo, sin el de verlo, al menos los propios.

El sistema NO SHALL guardar en un rol el permiso Exportar bitácora sin la vista Bitácora.

Los permisos de modificar, ver historial, comentar, Bitácora y Exportar bitácora NO SHALL llevar alcance a los propios: valen sobre los registros que la cuenta puede ver.

#### Scenario: Modificar sin ver
- **WHEN** se guarda un rol por la API con el permiso de modificar un documento y sin el de verlo
- **THEN** el cambio se rechaza nombrando ese documento
- **AND** en pantalla, marcar modificar, ver historial o comentar marca también ver los propios

#### Scenario: Comentar sin ver
- **WHEN** se guarda un rol por la API con el permiso de comentar un documento y sin el de verlo
- **THEN** el cambio se rechaza nombrando ese documento
- **AND** el rol queda como estaba

#### Scenario: Comentar con alcance a los propios
- **WHEN** se guarda un rol por la API con el permiso de comentar y alcance a los propios
- **THEN** el cambio se rechaza nombrando ese permiso

#### Scenario: Exportar sin la vista
- **WHEN** se guarda un rol por la API con Exportar bitácora y sin la vista Bitácora
- **THEN** el cambio se rechaza
- **AND** el rol queda como estaba

#### Scenario: Modificar con alcance a los propios
- **WHEN** se guarda un rol por la API con el permiso de modificar y alcance a los propios
- **THEN** el cambio se rechaza nombrando ese permiso

## ADDED Requirements

### Requirement: Comentar exige su propio permiso

El sistema SHALL exigir el permiso de comentar de un documento para publicar un comentario, adjuntar un archivo o quitar un adjunto propio en sus registros. Ver los comentarios y descargar los adjuntos NO SHALL exigirlo: basta poder ver el registro.

El permiso de modificar un documento NO SHALL dar por sí solo el de comentarlo, ni el de comentar el de modificarlo.

#### Scenario: Ver sin comentar
- **WHEN** una cuenta con un rol que concede ver un documento, sin comentar, abre un registro con comentarios
- **THEN** lee los comentarios y descarga sus adjuntos
- **AND** publicar un comentario o subir un archivo por la API se rechaza por falta de permiso

#### Scenario: Modificar sin comentar
- **WHEN** una cuenta con un rol que concede ver y modificar un documento, sin comentar, publica un comentario
- **THEN** la respuesta indica falta de permiso
- **AND** no se guarda nada

#### Scenario: Comentar sin modificar
- **WHEN** una cuenta con un rol que concede ver y comentar un documento, sin modificar, publica un comentario y después intenta editar el registro
- **THEN** el comentario se guarda
- **AND** la edición se rechaza por falta de permiso
