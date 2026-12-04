> **Clave 0-3-2** · fase 0 · sprint 3 · change 2

## Why

La prioridad del ticket es hoy una lista fija escrita en el código (baja, normal, alta), con una restricción en la base: una empresa que trabaja con otros niveles tiene que pedir un cambio de código, que es la anti-meta de `documents/arquitectura/arquitectura.md`, sección 2. `documents/decisiones/0022-catalogos-configurables.md` decidió que esas listas son catálogos que el cliente configura desde pantalla y que la prioridad es su primer uso real, en este change.

Se construye después del `0-3-3`; la clave no marca el orden (`documents/fases/fase-00-base-ti-interno/backlog-0.1.md`, sección "Clave de cada change").

## What Changes

- **Un documento puede declararse catálogo**: sus valores tienen nombre que no se repite, se desactivan en vez de borrarse, se reactivan, llevan orden manual y uno de ellos es el predeterminado.
- **Valores de fábrica**: el paquete trae valores iniciales que el cliente edita, desactiva y amplía; una actualización no reescribe lo que el cliente tocó.
- **Campo de referencia**: un campo de un documento apunta a un valor de un catálogo del mismo paquete, con llave foránea real.
- **La prioridad del ticket pasa a catálogo**, con cuatro valores de fábrica: Baja, Media, Alta y Crítica; Media es la predeterminada. Cada prioridad lleva un tono que el cliente elige.
- **Pantalla del catálogo**: lista en su orden, con Subir y Bajar, desactivar, reactivar y marcar como predeterminado.
- **Navegación**: los catálogos de un módulo van en un grupo "Catálogos" dentro del módulo.
- **Los tickets existentes conservan su prioridad**: baja pasa a Baja, normal a Media y alta a Alta.
- **BREAKING para quien use la API a mano**: el campo `priority` del ticket (texto `low`, `normal`, `high`) desaparece; en su lugar va `priority_id`, el identificador del valor. Enviar `priority` se rechaza como campo desconocido.
- **BREAKING en la base**: la columna `itdesk.ticket.priority` y su restricción se eliminan tras migrar. Es la primera excepción a "el motor nunca borra" de `documents/arquitectura/base-de-datos.md`, sección 11.

## Historias

1. Como administrador, quiero agregar, renombrar y desactivar prioridades desde pantalla, para que el sistema use los niveles de mi empresa.
2. Como administrador, quiero ordenar las prioridades y decidir cuál es la predeterminada, para que los tickets nazcan como mi mesa los atiende.
3. Como solicitante o técnico, quiero elegir la prioridad de un ticket entre las vigentes, y seguir viendo la de un ticket viejo aunque ya esté desactivada.
4. Como autor de un módulo, quiero declarar un catálogo y sus valores de fábrica sin escribir tablas, rutas ni pantallas.

## Decidido

Todo lo decidió David De Leon (DataDave-Dev) el 2026-12-04, respondiendo preguntas con opciones antes de escribir estos artefactos. El detalle, con lo descartado, está en `design.md`.

- El change se llama `c0-3-2-la-prioridad-se-configura`.
- Valores de fábrica de Prioridad: Baja, Media, Alta, Crítica. (Aquí no eligió lo recomendado, que era conservar Baja, Normal, Alta.)
- Migración: columna nueva, se llena desde el texto y se quita la vieja.
- Un valor de fábrica nuevo cuyo nombre ya usa el cliente no se crea, y queda en el registro del servidor. Cierra la segunda pregunta abierta de la 0022.
- Predeterminada de fábrica: Media; el cliente la cambia desde pantalla.
- Cada prioridad lleva un campo "tono" que el cliente elige.
- Elegir una prioridad en el ticket no pide permiso sobre el catálogo; administrarlo, sí. Los roles de fábrica no traen permisos sobre Prioridad.
- Desactivar y reactivar los cubre el permiso de modificar.
- El orden se cambia con botones Subir y Bajar.
- Los catálogos van en un grupo "Catálogos" dentro de su módulo.
- El nombre de una prioridad admite hasta 60 caracteres.
- Del mecanismo de la 0022 se construye solo lo que la prioridad usa.
- Los valores de fábrica nacen en español y se guarda si el cliente los renombró.
- La prioridad se elige en una lista desplegable.
- Enviar el campo viejo `priority` se rechaza.

## Fuera de alcance

| Qué | A dónde va |
|---|---|
| Orden alfabético de un catálogo | entrega 0.4, con marca y modelo |
| Catálogos con tipo base (estados del ticket) | entrega 0.5 (`0022`, punto 6; `0034`, punto 2) |
| Campo de referencia a un documento de otro paquete | con el primer caso real; sin change asignado |
| Campo dependiente (marca → modelo) | entrega 0.4 (`0022`, consecuencias) |
| Catálogo exclusivo de una empresa | entrega 0.2 (`0022`, consecuencias) |
| Buscador que filtra al escribir en el campo de referencia | entrega 0.4, con el primer catálogo largo |
| Mostrar un valor de fábrica intacto en el idioma del usuario | change `0-4-1`; aquí solo se guarda si se renombró |
| Plazos por prioridad | entrega 0.5 |
| Categoría, tipo de falla y los demás catálogos | la entrega que ya tienen en `diseno.md`, sección 2.2.1 |
| Permiso propio para desactivar | entrega 0.5, con el permiso por acción de negocio (`0034`, punto 5) |
| Que una instalación existente reciba permisos nuevos en sus roles de fábrica | no aplica: los roles de fábrica no traen permisos sobre Prioridad |

## Preguntas abiertas

Ninguna. Las veintiséis propuestas de construcción del agente (nombres en la declaración, columnas, rutas, códigos de rechazo, forma de la migración, textos de pantalla y otras) las autorizó David De Leon (DataDave-Dev) el 2026-12-04, todas como se propusieron: `design.md`, decisión 16.

## Capabilities

### New Capabilities

- `catalogos`: declarar un catálogo, sus valores de fábrica, el nombre único, desactivar y reactivar, el predeterminado y el orden manual.

### Modified Capabilities

- `motor-de-documentos`: un campo puede apuntar a un valor de catálogo; y la excepción por la que una columna reemplazada se elimina.
- `tickets-de-ti`: la prioridad del ticket es un catálogo con cuatro valores de fábrica; qué pasa con los tickets anteriores.
- `pantallas-genericas`: el grupo "Catálogos" en la navegación, la pantalla de un catálogo, el control del campo de referencia y cómo se muestra un valor con tono.
- `permisos-por-modulo`: un catálogo se concede como cualquier documento, y elegir un valor no pide permiso sobre el catálogo.

## Impact

- Núcleo: declaración de documento y de campo, constructor del modelo, almacén de documentos (columnas de catálogo, índice único de nombre, siembra de valores de fábrica, migración de una columna de opción a referencia), validador, catálogo de permisos.
- API: rutas nuevas para las acciones de un valor de catálogo y para los valores que un campo de referencia acepta; `GET /api/meta` y `GET /api/meta/{key}` dicen qué documento es catálogo y a qué apunta cada campo de referencia.
- Módulo TI interno: documento nuevo `Priority` con sus valores de fábrica; el ticket cambia `Priority` por `PriorityId`.
- Interfaz: navegación, lista y detalle de un catálogo, control de referencia en alta y edición, etiqueta con tono, `api.ts`, `messages.ts`, `styles.css`.
- Base de datos: tabla nueva `itdesk.priority`; `itdesk.ticket` gana `priority_id` con llave foránea e índice y **pierde** `priority` y `ck_ticket__priority`, tras migrar los datos. Sin vuelta atrás una vez arrancado.
- Documentos: `documents/arquitectura/base-de-datos.md` (secciones 4, 7, 11 y 12), una decisión nueva que complementa la 0022, `backlog-0.1.md` y las notas del release 0.1 (el cambio de la API y de los nombres de prioridad).
- Pruebas: todas las que levantan un ticket con `priority` cambian.
- Seguridad: una ruta nueva que entrega valores a quien no ve el catálogo, y una migración que borra una columna. Requiere revisión de seguridad independiente antes de archivar (`documents/proceso/calidad.md`).
