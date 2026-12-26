## MODIFIED Requirements

### Requirement: La vista Bitácora muestra los cambios de todos los documentos

El núcleo SHALL ofrecer, a quien tiene la vista Bitácora, una pantalla con los cambios de todos los documentos de la instalación, los más recientes primero, con fecha, cuenta, documento, registro, acción y lo que cambió, presentando las etiquetas de documentos, campos, opciones, estados, propiedades de catálogo y valores de fábrica no renombrados en el idioma pedido en la petición. La pantalla SHALL mostrar los 100 cambios más recientes y SHALL permitir filtrarlos por documento y por rango de fechas.

Quien tiene la vista SHALL ver los cambios de todo documento, pueda leerlo o no.

El sistema NO SHALL ofrecer la pantalla ni entregar ningún cambio a quien no tiene la vista.

#### Scenario: Consultar la bitácora
- **WHEN** una cuenta con la vista Bitácora abre la pantalla después de un alta y una edición
- **THEN** ve los dos cambios, el más reciente arriba, en el idioma activo

#### Scenario: Consultar la bitácora en inglés
- **WHEN** una cuenta con la vista Bitácora consulta los cambios indicando inglés como idioma
- **THEN** recibe las etiquetas del documento, de los campos, de los estados y de los valores de fábrica no renombrados en inglés
- **AND** los textos escritos por usuarios en los registros siguen tal como fueron capturados

#### Scenario: Nombre de un valor de fábrica en la bitácora
- **WHEN** alguien consulta en inglés el alta de un valor de fábrica que nadie ha renombrado
- **THEN** su nombre se lee en inglés
- **AND** en cuanto el cliente lo renombra, la bitácora cuenta el cambio con los nombres guardados, iguales en todos los idiomas

#### Scenario: Filtrar por documento y fechas
- **WHEN** alguien con la vista elige un documento y un rango de fechas
- **THEN** ve solo los cambios de ese documento hechos en ese rango

#### Scenario: Cambios de un documento que la cuenta no puede leer
- **WHEN** una cuenta con la vista Bitácora y sin permiso de ver un documento abre la pantalla
- **THEN** ve también los cambios de ese documento

#### Scenario: Cuenta sin la vista
- **WHEN** una cuenta sin la vista Bitácora entra al sistema y pide la bitácora por la API
- **THEN** la navegación no le ofrece la pantalla
- **AND** la petición se rechaza sin entregar ningún cambio

### Requirement: La bitácora se exporta a Excel y a CSV con permiso propio

El sistema SHALL permitir, a quien tiene la vista Bitácora y además el permiso de exportarla, descargar todos los cambios que cumplen los filtros puestos en la pantalla, sin tope de filas y con una fila por campo cambiado, en dos formas: como libro de Excel (`.xlsx`) con formato, y como archivo CSV que una hoja de cálculo abre con sus acentos.

Los encabezados, los nombres de las acciones, las etiquetas de documentos, campos y opciones, el título y los textos de filtro de la hoja y el nombre del archivo descargado SHALL salir en el idioma pedido en la petición, y las fechas y horas SHALL expresarse en la zona horaria indicada por quien exporta (o en la zona horaria local del servidor cuando no se indique una válida), señalando qué zona horaria se aplicó.

El libro de Excel SHALL llevar, sobre la tabla, una franja con los colores de la marca, el logo de donde se exporta (el de OSME, por ser la Bitácora una pantalla del núcleo), el título, los filtros aplicados y cuándo se generó; los encabezados de la tabla SHALL quedar a la vista al desplazarse y SHALL poder filtrarse; y la fecha de cada cambio SHALL ser una fecha de la hoja de cálculo, no un texto.

El sistema NO SHALL ofrecer ni atender la exportación a quien tiene la vista pero no el permiso de exportar.

Un valor de cualquiera de los dos archivos NO SHALL poder ejecutarse como fórmula al abrirlo en una hoja de cálculo, tampoco cuando la hoja separa las columnas por punto y coma o por tabulador.

#### Scenario: Exportar con permiso
- **WHEN** una cuenta con la vista Bitácora y el permiso de exportar elige exportar en español
- **THEN** descarga un archivo CSV con los cambios, con encabezados, acciones y nombre de archivo en español

#### Scenario: Exportar en inglés y en la zona horaria del navegador
- **WHEN** una cuenta con la vista Bitácora y el permiso de exportar descarga el CSV o el libro de Excel en inglés indicando una zona horaria válida
- **THEN** el nombre del archivo, el título, los filtros, los encabezados y los nombres de acciones salen en inglés
- **AND** los instantes y el encabezado de la fecha corresponden a la zona horaria indicada

#### Scenario: Zona horaria desconocida al exportar usa la del servidor
- **WHEN** se pide la exportación enviando un nombre de zona horaria vacío, inválido o que no es de la lista IANA
- **THEN** la exportación termina sin error expresando los instantes en la zona horaria local del servidor

#### Scenario: Exportar con filtros y más de 100 cambios
- **WHEN** hay más de 100 cambios de un documento y alguien con el permiso exporta filtrando por ese documento
- **THEN** el archivo trae todos los cambios de ese documento y ninguno de otro

#### Scenario: Vista sin permiso de exportar
- **WHEN** una cuenta con la vista Bitácora y sin permiso de exportar abre la pantalla y pide la exportación por la API
- **THEN** la pantalla no ofrece exportar
- **AND** la petición se rechaza indicando falta de permiso, sin entregar el archivo

#### Scenario: Valor que parece fórmula
- **WHEN** se exporta un cambio cuyo valor nuevo empieza con el signo igual
- **THEN** en el archivo ese valor queda escrito de modo que la hoja de cálculo lo muestra como texto

#### Scenario: Fórmula escondida detrás de un punto y coma
- **WHEN** se exporta a CSV un cambio cuyo valor lleva un punto y coma, un tabulador o un salto de línea seguido de un signo igual, también con espacios o comillas en medio
- **THEN** ese signo queda escrito de modo que una hoja que separa por punto y coma o por tabulador también lo muestra como texto

#### Scenario: Exportar a Excel
- **WHEN** una cuenta con la vista Bitácora y el permiso de exportar elige exportar a Excel
- **THEN** descarga un libro `.xlsx` con el título, los filtros aplicados, los encabezados y una fila por campo cambiado, el más reciente arriba
- **AND** el libro lleva el logo y la fecha de cada cambio es una fecha de la hoja de cálculo

#### Scenario: Valor que parece fórmula en el libro de Excel
- **WHEN** se exporta a Excel un cambio cuyo valor empieza con el signo igual
- **THEN** la celda es de texto y el libro no contiene ninguna fórmula

#### Scenario: Excel con filtros y más de 100 cambios
- **WHEN** hay más de 100 cambios de un documento y alguien con el permiso exporta a Excel filtrando por ese documento
- **THEN** el libro trae todos los cambios de ese documento y ninguno de otro

#### Scenario: Excel sin permiso de exportar
- **WHEN** una cuenta con la vista Bitácora y sin permiso de exportar pide el libro de Excel por la API
- **THEN** la petición se rechaza indicando falta de permiso, sin entregar el archivo
