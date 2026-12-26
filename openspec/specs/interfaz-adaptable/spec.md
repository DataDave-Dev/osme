# interfaz-adaptable Specification

## Purpose
TBD - created by archiving change c0-4-1-dos-idiomas-y-celular. Update Purpose after archive.
## Requirements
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

El cajón SHALL cerrarse al elegir una opción de navegación, al pulsar la tecla Escape, al usar su control de cierre, al pulsar fuera del cajón o al volver atrás en el navegador, sin cambiar de pantalla en este último caso; al cerrarse, el cursor SHALL volver al botón que lo abrió. Mientras esté abierto, el resto de la pantalla NO SHALL poder alcanzarse con el teclado ni desplazarse. Si quien usa el sistema pidió reducir el movimiento en su dispositivo, el cajón SHALL aparecer y ocultarse sin desplazamiento lateral brusco.

#### Scenario: Abrir la navegación y cambiar de pantalla en celular
- **WHEN** alguien en una pantalla de 390 px de ancho abre la navegación desde la barra superior y elige una opción
- **THEN** el cajón muestra solo las opciones que su cuenta puede ver y el buscador de opciones
- **AND** al elegir la opción, navega a esa pantalla y el cajón se cierra dejando todo el ancho al contenido

#### Scenario: Cerrar el cajón con Escape o tocando fuera
- **WHEN** el cajón de navegación está abierto en pantalla de celular y la persona pulsa Escape
- **THEN** el cajón se cierra y el cursor vuelve al botón de la barra superior que lo abrió

#### Scenario: Volver atrás con el cajón abierto
- **WHEN** el cajón de navegación está abierto en pantalla de celular y la persona vuelve atrás en el navegador
- **THEN** el cajón se cierra y sigue en la misma pantalla

#### Scenario: Recargar la página con el cajón abierto
- **WHEN** la persona recarga la página con el cajón abierto y después vuelve atrás en el navegador
- **THEN** tras recargar el cajón está cerrado
- **AND** volver atrás lleva a la pantalla anterior, sin un paso que no hace nada

#### Scenario: Teclado dentro del cajón
- **WHEN** el cajón de navegación está abierto y la persona recorre los controles con el tabulador
- **THEN** el cursor no llega a ningún control de la pantalla que queda detrás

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

### Requirement: El campo de fecha se usa completo con teclado y en celular
El campo de fecha SHALL aceptar la fecha escrita en el formato del idioma activo y SHALL ofrecer un calendario que se puede recorrer, elegir y cerrar solo con el teclado, anuncia cada día con su fecha completa a un lector de pantalla y no se sale de la ventana en ningún ancho desde 320 px.

Cuando la fecha escrita no exista o quede fuera del rango permitido, el sistema SHALL conservarla a la vista con el motivo en el idioma activo y NO SHALL usarla para filtrar. Limpiar SHALL borrarla también en ese caso.

#### Scenario: Elegir un día con el teclado
- **WHEN** alguien abre el calendario, se mueve con las flechas y pulsa Enter
- **THEN** ese día queda elegido, el calendario se cierra y el cursor vuelve al botón que lo abrió

#### Scenario: Calendario en cualquier ancho
- **WHEN** se abre el calendario de cualquiera de los dos campos de la bitácora entre 320 y 1440 px de ancho
- **THEN** se ve completo dentro de la ventana
- **AND** en pantalla de celular cada día mide al menos 44 px de alto

#### Scenario: Fecha que no existe o no cabe en el rango
- **WHEN** alguien escribe 31/02/2026, o una fecha posterior al fin del rango, y sale del campo
- **THEN** lo escrito sigue ahí con el motivo debajo
- **AND** la lista no se filtra por esa fecha
- **AND** Limpiar, en el calendario, borra lo escrito y el motivo

#### Scenario: Fecha que solo existe en el otro idioma
- **WHEN** alguien escribe 12/31/2026 con la interfaz en español y cambia a inglés
- **THEN** el motivo desaparece y la fecha cuenta como el 31 de diciembre de 2026

