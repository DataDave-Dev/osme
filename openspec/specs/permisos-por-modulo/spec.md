# permisos-por-modulo Specification

## Purpose
TBD - created by archiving change c0-2-1-entrar-al-sistema. Update Purpose after archive.
## Requirements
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

### Requirement: Quien tiene la vista Roles crea y edita roles y decide qué vistas ve cada uno

El sistema SHALL permitir, a quien tiene la vista Roles, crear un rol con un nombre de hasta 100 caracteres, cambiarle el nombre, y marcar para ese rol cualquier combinación de permisos del catálogo, de uno o de varios paquetes.

El sistema SHALL aplicar el cambio de un rol a todas las cuentas que lo tienen desde su siguiente petición, sin reiniciar el servidor ni pedirles entrar de nuevo.

El sistema NO SHALL permitir dos roles con el mismo nombre, estén activos o no y sin distinguir mayúsculas, ni guardar en un rol un permiso que no esté en el catálogo.

El sistema NO SHALL guardar en un rol el permiso de dar de alta un documento sin el de verlo, al menos los propios.

El sistema NO SHALL permitir a quien no tiene la vista Roles crear, consultar ni modificar roles.

#### Scenario: Crear un rol a la medida
- **WHEN** alguien con la vista Roles crea un rol, le marca ver un documento, y ese rol se asigna a una cuenta
- **THEN** esa cuenta ve ese documento
- **AND** no se le ofrece darlo de alta

#### Scenario: Rol que mezcla módulos
- **WHEN** se crea un rol con vistas de dos paquetes distintos y la vista Usuarios
- **THEN** el rol se guarda
- **AND** una cuenta con ese rol ve los documentos de ambos paquetes y la pantalla de usuarios

#### Scenario: Nombre con salto de línea o carácter de control
- **WHEN** alguien crea o renombra un rol con un nombre que trae un salto de línea, un separador de línea o cualquier carácter de control
- **THEN** se rechaza como formato inválido señalando el nombre

#### Scenario: Editar un rol en uso
- **WHEN** alguien con la vista Roles le quita a un rol el permiso de ver un documento
- **THEN** en su siguiente petición, las cuentas que solo lo veían por ese rol reciben la misma respuesta que para un documento que no existe

#### Scenario: Nombre repetido
- **WHEN** se crea un rol con el nombre de otro que está desactivado, aunque cambie mayúsculas
- **THEN** el alta se rechaza señalando el nombre

#### Scenario: Dar de alta sin ver
- **WHEN** se guarda un rol por la API con el permiso de dar de alta un documento y sin el de verlo
- **THEN** el cambio se rechaza nombrando ese documento
- **AND** en pantalla, marcar dar de alta marca también ver los propios

#### Scenario: Permiso que no existe
- **WHEN** se guarda un rol por la API con un permiso que no está en el catálogo
- **THEN** el cambio se rechaza nombrando ese permiso
- **AND** el rol queda como estaba

#### Scenario: Quien no tiene la vista intenta editar un rol
- **WHEN** una cuenta sin la vista Roles envía un cambio a un rol
- **THEN** la petición se rechaza
- **AND** el rol queda como estaba
- **AND** no recibe los permisos de ningún rol

### Requirement: Un rol se desactiva, no se borra

El sistema SHALL permitir, a quien tiene la vista Roles, desactivar y reactivar un rol. Un rol desactivado NO SHALL conceder ningún permiso ni ofrecerse para asignar.

El sistema NO SHALL ofrecer borrar un rol.

Las asignaciones de un rol desactivado SHALL conservarse, de modo que al reactivarlo vuelva a valer para las mismas cuentas.

#### Scenario: Desactivar un rol asignado
- **WHEN** alguien con la vista Roles desactiva un rol que tiene una cuenta
- **THEN** en su siguiente petición esa cuenta ya no tiene los permisos de ese rol
- **AND** el rol no aparece al asignar roles a una cuenta

#### Scenario: Reactivar
- **WHEN** se reactiva ese rol
- **THEN** la cuenta recupera sus permisos sin que nadie se lo reasigne

### Requirement: Un paquete trae roles de fábrica, y el cliente los edita

El sistema SHALL permitir que un paquete declare, junto a sus documentos, roles de fábrica: cada uno con un nombre único dentro del paquete, una etiqueta y los permisos que concede sobre los documentos de ese mismo paquete.

El sistema SHALL crear esos roles la primera vez que carga el paquete, y desde entonces SHALL tratarlos como cualquier otro rol: se editan y se desactivan. El sistema NO SHALL ofrecer devolverlos a como venían.

El sistema SHALL guardar, de cada rol de fábrica, si el cliente le cambió el nombre. Mientras el cliente no le haya cambiado el nombre (y siempre en el rol de administrador del sistema), el sistema SHALL entregar y mostrar el rol con su nombre traducido al idioma pedido en la petición, NO SHALL marcarlo como renombrado cuando se editen solo sus permisos o estado enviando su nombre en cualquiera de los idiomas del paquete, y SHALL rechazar que otro rol tome cualquiera de sus nombres de fábrica traducidos, incluidos los del rol de administrador. En cuanto el cliente le cambie el nombre, aunque solo cambie mayúsculas y minúsculas, el sistema SHALL mostrar ese nombre del cliente en todos los idiomas.

Cuando alguno de los nombres de un rol de fábrica nuevo, en cualquiera de los idiomas de su paquete, ya lo use otro rol, el sistema SHALL crearlo con el nombre de su paquete entre paréntesis y SHALL dejarlo dicho en el registro del servidor.

El sistema SHALL entregar los roles en el orden alfabético del nombre que se muestra.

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

#### Scenario: Nadie más se llama como el rol de administrador
- **WHEN** alguien con la vista Roles intenta crear un rol llamado "Administrador" o "Administrator"
- **THEN** el alta se rechaza señalando el nombre como repetido

#### Scenario: Rol del cliente que ya se llamaba como la traducción de uno de fábrica
- **WHEN** el cliente ya tenía un rol propio con el nombre que un rol de fábrica lleva en otro idioma, y alguien le cambia los permisos sin tocar el nombre
- **THEN** los permisos se guardan y el nombre queda como estaba

#### Scenario: Rol de fábrica nuevo con un nombre ya usado en otro idioma
- **WHEN** el cliente tiene un rol con el nombre en inglés de un rol de fábrica que todavía no se ha creado, y el servidor carga ese paquete
- **THEN** el rol de fábrica se crea con el nombre de su paquete entre paréntesis
- **AND** el registro del servidor lo dice

#### Scenario: Instalación anterior con un rol de fábrica renombrado
- **WHEN** arranca por primera vez este servidor sobre una base donde el cliente ya había renombrado un rol de fábrica
- **THEN** ese rol conserva el nombre del cliente en todos los idiomas y los demás se traducen
- **AND** si después el paquete corrige la etiqueta de un rol intacto, ese rol sigue contando como no renombrado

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

### Requirement: Lo que ningún rol concede está negado

El sistema SHALL permitir una acción sobre un documento solo a las cuentas que tengan algún rol activo que conceda ese permiso.

Un documento cuyo permiso no concede ningún rol SHALL quedar disponible solo para el administrador.

Los permisos de una cuenta SHALL ser la suma de los de todos sus roles activos.

#### Scenario: Cuenta sin ningún rol
- **WHEN** una cuenta sin roles entra al sistema
- **THEN** no se le ofrece ningún documento
- **AND** cualquier consulta a un documento responde como si no existiera

#### Scenario: Cuenta con dos roles
- **WHEN** una cuenta tiene un rol que concede ver un documento y otro que concede darlo de alta
- **THEN** puede verlo y darlo de alta

#### Scenario: Documento que ningún rol concede
- **WHEN** un paquete declara un documento y ningún rol tiene permiso sobre él
- **THEN** el administrador puede usarlo
- **AND** a ninguna otra cuenta se le ofrece

### Requirement: El núcleo aplica los permisos, no cada módulo

El sistema SHALL comprobar el permiso de toda operación sobre un documento en el núcleo, de la misma forma para todos los documentos de todos los paquetes, sin que el paquete escriba comprobación alguna.

#### Scenario: Un documento nuevo queda protegido sin escribir nada
- **WHEN** un paquete declara un documento nuevo, sin código de acceso, y una cuenta sin permiso lo consulta
- **THEN** la consulta responde como si el documento no existiera
- **AND** no devuelve ningún registro

### Requirement: Un permiso de ver alcanza todos los registros o solo los propios

El sistema SHALL permitir que un rol conceda ver un documento con alcance a todos los registros o solo a los que creó la propia cuenta, a elección de quien edita el rol.

Con alcance a los propios, el sistema NO SHALL devolver registros creados por otra cuenta, ni en la lista ni al pedirlos por su identificador.

Cuando una cuenta tenga roles con alcances distintos sobre el mismo documento, SHALL valer el más amplio.

#### Scenario: Lista con alcance a los propios
- **WHEN** dos cuentas con alcance a los propios crean registros y una de ellas pide la lista
- **THEN** la lista trae solo los que ella creó

#### Scenario: Pedir por identificador un registro ajeno
- **WHEN** una cuenta con alcance a los propios pide por su identificador un registro que creó otra cuenta
- **THEN** la respuesta indica que no se encontró, igual que para un identificador que no existe
- **AND** no devuelve ningún dato del registro

#### Scenario: Dos roles con alcances distintos
- **WHEN** una cuenta tiene un rol con alcance a los propios y otro con alcance a todos sobre el mismo documento
- **THEN** la lista trae los registros de todas las cuentas

### Requirement: El administrador puede todo y su rol no se toca

El núcleo SHALL traer el rol de administrador, que concede todas las acciones sobre todos los documentos de todos los paquetes cargados, las vistas Usuarios, Roles, Ajustes de acceso y Bitácora, y el permiso Exportar bitácora.

El sistema NO SHALL permitir editar ni desactivar el rol de administrador.

#### Scenario: Administrador ante un módulo recién cargado
- **WHEN** el servidor carga un paquete nuevo y el administrador entra
- **THEN** se le ofrecen todos los documentos de ese paquete sin tocar ningún rol

#### Scenario: Administrador ante los permisos nuevos
- **WHEN** el administrador entra a una instalación que ya existía antes de este change
- **THEN** puede modificar registros, ver su historial, abrir la Bitácora y exportarla, sin que nadie edite su rol

#### Scenario: Intentar editar el rol de administrador
- **WHEN** alguien con la vista Roles intenta quitarle un permiso al rol de administrador, renombrarlo o desactivarlo
- **THEN** el cambio se rechaza
- **AND** el rol sigue concediendo todo

### Requirement: Un permiso de un paquete que ya no está cargado no concede nada

El sistema NO SHALL conceder permisos sobre documentos de un paquete que no esté cargado, ni mostrarlos al editar un rol.

Lo guardado en el rol SHALL conservarse, de modo que vuelva a valer si el paquete se carga otra vez.

#### Scenario: El paquete deja de estar presente
- **WHEN** una cuenta tiene un rol con permisos sobre un paquete y el servidor arranca sin ese paquete
- **THEN** la cuenta puede entrar
- **AND** no se le ofrece ningún documento de ese paquete

#### Scenario: El paquete vuelve
- **WHEN** el servidor arranca otra vez con ese paquete
- **THEN** la cuenta recupera esos permisos sin que nadie edite el rol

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

### Requirement: Un catálogo se concede a un rol como cualquier otro documento

El sistema SHALL ofrecer, por cada catálogo de cada paquete cargado, los permisos de ver, dar de alta, modificar y ver historial, para concederlos a un rol. NO SHALL existir un permiso único que administre todos los catálogos de un módulo.

El permiso de ver un catálogo NO SHALL ofrecer el alcance a solo los propios.

Desactivar, reactivar, marcar como predeterminado y cambiar de lugar un valor SHALL exigir el permiso de modificar ese catálogo, y ninguno más.

#### Scenario: Conceder un catálogo a un rol
- **WHEN** quien tiene la vista Roles edita un rol
- **THEN** se le ofrecen los permisos de cada catálogo, uno por uno, junto a los de los demás documentos de su módulo
- **AND** ver un catálogo no ofrece el alcance a solo los propios

#### Scenario: Un rol a la medida administra un catálogo
- **WHEN** un administrador crea un rol que concede ver, dar de alta y modificar un catálogo y lo asigna a una cuenta
- **THEN** esa cuenta agrega, renombra, reordena y desactiva valores de ese catálogo
- **AND** no puede hacerlo en otro catálogo que el rol no concede

#### Scenario: Ver un catálogo sin modificarlo
- **WHEN** una cuenta con un rol que concede solo ver un catálogo abre su pantalla
- **THEN** ve sus valores
- **AND** desactivar, reactivar, marcar como predeterminado o mover un valor por la API se rechaza por falta de permiso

#### Scenario: Dar de alta sin modificar
- **WHEN** una cuenta con un rol que concede ver y dar de alta en un catálogo, sin modificar, agrega un valor y después intenta desactivarlo
- **THEN** el valor se guarda
- **AND** desactivarlo se rechaza por falta de permiso

### Requirement: Elegir un valor de catálogo no pide permiso sobre el catálogo

El sistema SHALL entregar los valores que un campo de referencia acepta a toda cuenta que puede dar de alta o modificar el documento que tiene ese campo, tenga o no permisos sobre el catálogo.

Poder elegir un valor NO SHALL dar acceso a la pantalla del catálogo, a su lista por la API, a sus valores desactivados ni a su historial.

#### Scenario: Elegir sin ver el catálogo
- **WHEN** una cuenta que puede dar de alta un documento, sin ningún permiso sobre el catálogo al que apunta uno de sus campos, abre el alta
- **THEN** puede elegir entre los valores activos de ese catálogo

#### Scenario: Elegir no abre el catálogo
- **WHEN** esa misma cuenta pide por la API la lista del catálogo, uno de sus valores o su historial
- **THEN** la respuesta indica que no se encontró, igual que para un documento que no existe
- **AND** la navegación no le ofrece el catálogo

#### Scenario: Quien no puede dar de alta ni modificar
- **WHEN** una cuenta que solo ve el documento pide los valores que el campo acepta
- **THEN** la petición se rechaza
- **AND** no recibe ningún valor

