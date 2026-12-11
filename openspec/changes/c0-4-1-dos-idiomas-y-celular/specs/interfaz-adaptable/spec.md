## ADDED Requirements

### Requirement: Toda pantalla del sistema funciona desde 320 px de ancho sin desbordar

La interfaz SHALL poder usarse completa en pantallas desde 320 px de ancho, sin desbordamiento horizontal de la página y sin que ningún control, etiqueta, aviso ni botón quede cortado o fuera del alcance, tanto en las pantallas sin sesión como en todas las pantallas dentro de la aplicación.

Los controles de formulario, las opciones de navegación, las opciones de menú y los botones de acción SHALL ofrecer en pantalla de celular un alto de interacción de al menos 44 px.

#### Scenario: Atender un ticket de principio a fin en pantalla de celular
- **WHEN** un técnico entra al sistema desde una pantalla de 390 px o de 320 px de ancho, levanta un ticket, lo abre, lo toma, lo inicia, publica un comentario, lo resuelve con solución y lo cierra
- **THEN** completa todo el recorrido sin desplazamiento horizontal de la página
- **AND** todos los botones y controles usados son visibles y miden al menos 44 px de alto

#### Scenario: Pantallas de administración y bitácora a 320 px
- **WHEN** un administrador abre Usuarios, Roles, Ajustes, Bitácora y la lista y edición de un catálogo en una pantalla de 320 px de ancho
- **THEN** ninguna de esas pantallas desborda a lo ancho
- **AND** puede filtrar y exportar la bitácora, editar permisos de un rol y reordenar el catálogo

### Requirement: En pantalla de celular la navegación se abre como cajón superpuesto

En pantallas de menos de 768 px de ancho, la interfaz SHALL mantener oculta por omisión la barra de navegación lateral para dejar todo el ancho al contenido, y SHALL ofrecer en la barra superior un control para abrirla como cajón superpuesto sobre la pantalla, junto con el acceso al menú de la cuenta.

Dentro de ese cajón SHALL mostrarse el buscador de opciones y los grupos de navegación que la cuenta puede ver, y NO SHALL mostrarse opciones para las que la cuenta carece de permiso.

El cajón SHALL cerrarse al elegir una opción de navegación, al pulsar la tecla Escape devolviendo el cursor al botón que lo abrió, al usar su control de cierre o al pulsar fuera del cajón. Si quien usa el sistema pidió reducir el movimiento en su dispositivo, el cajón SHALL aparecer y ocultarse sin desplazamiento lateral brusco.

#### Scenario: Abrir la navegación y cambiar de pantalla en celular
- **WHEN** alguien en una pantalla de 390 px de ancho abre la navegación desde la barra superior y elige una opción
- **THEN** el cajón muestra solo las opciones que su cuenta puede ver y el buscador de opciones
- **AND** al elegir la opción, navega a esa pantalla y el cajón se cierra dejando todo el ancho al contenido

#### Scenario: Cerrar el cajón con Escape o tocando fuera
- **WHEN** el cajón de navegación está abierto en pantalla de celular y la persona pulsa Escape
- **THEN** el cajón se cierra y el cursor vuelve al botón de la barra superior que lo abrió

#### Scenario: Cuenta sin permiso en el cajón móvil
- **WHEN** una cuenta que solo puede ver tickets abre el cajón de navegación en celular
- **THEN** ve Tickets
- **AND** no ve Usuarios, Roles, Ajustes, Bitácora ni catálogos sobre los que no tiene permiso

### Requirement: En pantalla de celular las listas se muestran como tarjetas apiladas

En pantallas de menos de 768 px de ancho, la interfaz SHALL mostrar las listas de registros (documentos declarados, catálogos, cuentas de usuario, roles y bitácora de cambios) como tarjetas apiladas verticalmente, una por registro, con el dato o enlace principal destacado, sus etiquetas de estado o tono y el resto de sus columnas acompañadas de su rótulo, sin exigir desplazamiento horizontal para leer una fila ni para usar sus acciones.

En pantallas de 768 px de ancho o más, las listas SHALL seguir mostrándose en filas y columnas de tabla.

#### Scenario: Lista de tickets en celular
- **WHEN** alguien abre la lista de tickets con registros en una pantalla de 390 px de ancho
- **THEN** cada ticket se ve como una tarjeta con su enlace para abrirlo, su estado, su prioridad y su fecha con sus rótulos
- **AND** no hace falta desplazar la lista horizontalmente para leer ningún dato

#### Scenario: Lista de un catálogo en celular
- **WHEN** quien puede modificar un catálogo abre su lista en una pantalla de 320 px de ancho
- **THEN** cada valor se ve en su tarjeta con sus etiquetas y con los botones para subir y bajar que le corresponden, de al menos 44 px de alto
- **AND** al subir o bajar un valor el foco y el anuncio a lector de pantalla se conservan igual que en escritorio

#### Scenario: Pasar a pantalla ancha mantiene la tabla
- **WHEN** la misma lista se abre en una pantalla de 1024 px de ancho
- **THEN** los registros se muestran en filas y columnas de tabla
