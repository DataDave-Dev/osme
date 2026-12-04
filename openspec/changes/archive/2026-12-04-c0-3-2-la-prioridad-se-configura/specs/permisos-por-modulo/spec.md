## ADDED Requirements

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
