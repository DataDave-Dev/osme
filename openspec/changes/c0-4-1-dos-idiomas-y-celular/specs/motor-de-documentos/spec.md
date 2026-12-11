## MODIFIED Requirements

### Requirement: El servidor publica la descripción de cada documento

El sistema SHALL ofrecer, para cada documento de cada paquete cargado, una descripción con su nombre, su etiqueta, su plural y línea de propósito cuando los declare, y la lista de sus campos, estados y transiciones; y para cada campo, su nombre, etiqueta, tipo, si es obligatorio, si es de solo lectura y, cuando aplique, sus opciones con sus etiquetas.

Todas las etiquetas y líneas descriptivas de esa descripción, incluidas las de los campos que agrega el motor, SHALL entregarse en el idioma pedido en la petición, usando el respaldo de idiomas cuando el paquete no traiga el idioma pedido.

#### Scenario: Pedir la descripción de un documento existente
- **WHEN** se pide la descripción del ticket de TI interno en español
- **THEN** la respuesta lista sus campos, estados y transiciones con sus etiquetas en español, su tipo y si son obligatorios

#### Scenario: Pedir la descripción de un documento en inglés
- **WHEN** se pide la descripción del ticket de TI interno indicando inglés como idioma
- **THEN** la respuesta trae la etiqueta, el plural, la línea de propósito y las etiquetas de todos sus campos (incluidos estado y fecha de alta), estados y transiciones en inglés
- **AND** los nombres internos del documento, campos y estados siguen siendo los mismos identificadores

#### Scenario: Pedir la descripción de un documento que no existe
- **WHEN** se pide la descripción de un documento que ningún paquete cargado declara
- **THEN** la respuesta indica que no se encontró
- **AND** no revela qué documentos sí existen
