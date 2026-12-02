> **Clave 0-3-3** · fase 0 · sprint 3 · change 3

## Why

Atender un ticket es también conversar: el solicitante explica y muestra el problema, el técnico pregunta y los técnicos se coordinan entre sí. Sin eso la conversación se va al correo o al pasillo y el ticket deja de ser el registro.

Sale del change `0-3-1`, partido en dos el 2026-12-01 por David De Leon (DataDave-Dev). Se construye después del `0-3-1` y **antes** del `0-3-2`; la clave no marca el orden. Alcance en `documents/fases/fase-00-base-ti-interno/diseno.md`, sección 2.1.

## What Changes

- **Comentarios** en cualquier documento que declare admitirlos, como pieza del núcleo, en orden cronológico dentro de la línea de tiempo que estrenó el `0-3-1`.
- **Notas internas**: comentario que solo ve y escribe quien ve todos los registros del documento.
- **Adjuntos** en el registro y en sus comentarios, como pieza del núcleo: subir, descargar, quitar y limitar.
- **Permiso nuevo "Comentar"** por documento, que cubre comentar, adjuntar y quitar lo propio.
- **El ticket** declara que admite comentarios y adjuntos; Técnico de sistemas y Solicitante traen "Comentar" de fábrica.
- **Guardar un alta abre el registro recién creado**, en todo documento, en vez de volver a la lista.
- **La bitácora** registra que se comentó, se adjuntó o se quitó un adjunto, sin el texto del comentario.
- **BREAKING para quien use la API a mano: nada.** Lo que existía no cambia; la subida de un adjunto es la única ruta que acepta más de 1 MB.

## Historias

1. Como técnico o solicitante, quiero comentar en el ticket, para llevar la conversación en un solo lugar.
2. Como técnico, quiero dejar una nota interna en el ticket que el solicitante no vea, para coordinarme con mis compañeros.
3. Como solicitante, quiero adjuntar una foto o un archivo, para mostrar el problema.

## Decidido

Todo lo decidió David De Leon (DataDave-Dev) el 2026-12-01, respondiendo preguntas con opciones; eligió lo recomendado en todas. El detalle, con lo descartado, está en `design.md`.

Al detallar el `0-3-1`:

- Un comentario publicado no se edita ni se borra.
- Las notas internas las ve y las escribe quien ve todos los tickets; sin permiso nuevo para ellas.
- Los adjuntos se guardan en disco, en la carpeta de datos de la instalación.
- Tope de 10 MB por archivo.
- Tipos permitidos: jpg, png, gif, webp, pdf, txt, csv, log, docx, xlsx y zip (y `jpeg`, agregado al autorizar las propuestas); se valida extensión y contenido; todo se descarga.
- Conversación e historial van en una sola línea de tiempo.

Al detallar este change, que cierra las seis preguntas que la propuesta tenía abiertas:

- Los comentarios son una pieza del núcleo, no un documento hijo ni un documento con campo de referencia.
- Comentar y adjuntar piden un permiso propio, "Comentar".
- En un ticket cerrado no se comenta ni se adjunta.
- La bitácora guarda el hecho, sin el texto.
- Un comentario admite hasta 10 000 caracteres y puede ir sin texto si lleva al menos un adjunto.
- Caben 5 adjuntos por comentario y 20 por ticket.
- No se adjunta en el formulario de alta: al guardar se abre el detalle.
- Un adjunto lo quita quien lo subió o quien puede modificar el ticket.
- El adjunto de una nota interna lo descarga solo quien ve notas internas.
- La subida va por una ruta propia, un archivo por petición.
- Comentar o adjuntar no cuenta como edición del ticket.

## Fuera de alcance

| Qué | A dónde va |
|---|---|
| Avisos al comentar | entrega 0.3 |
| Tickets por correo, con sus adjuntos | entrega 0.3 |
| Que el respaldo incluya la carpeta de adjuntos | entrega 0.7 |
| Adjuntar en el formulario de alta | sin change asignado; descartado aquí (`design.md`, decisión 7) |
| Ver los comentarios anteriores a los 200 más recientes | con la paginación de las listas, sin change asignado |
| Vista previa de imágenes o de PDF dentro del sistema | sin change asignado; aquí todo se descarga |
| Formato en el comentario (Markdown, enlaces, menciones) | sin change asignado |
| Que una instalación existente reciba "Comentar" en sus roles de fábrica | no se hace; va en las notas del release 0.1 (`design.md`, decisión 15) |
| Tope de espacio total de adjuntos y de subidas simultáneas | backlog 0.1, sin change asignado (`design.md`, decisión 21, punto 13) |

## Preguntas abiertas

Ninguna. Las dieciséis propuestas de construcción del agente (rutas, columnas, códigos de rechazo y otras) las autorizó David De Leon (DataDave-Dev) el 2026-12-01: `design.md`, decisión 21.

## Capabilities

### New Capabilities

- `comentarios`: publicar y consultar comentarios y notas internas en los registros de un documento que los admite.
- `adjuntos`: subir, descargar, quitar y limitar archivos ligados a un registro o a un comentario.

### Modified Capabilities

- `tickets-de-ti`: el ticket admite comentarios, notas internas y adjuntos; los roles de fábrica traen "Comentar".
- `pantallas-genericas`: la caja de comentar, los comentarios en la línea de tiempo, la sección de adjuntos y a dónde lleva guardar un alta.
- `bitacora-de-cambios`: qué queda de un comentario y de un adjunto, y qué no ve quien no ve notas internas.
- `permisos-por-modulo`: el permiso "Comentar" por documento y de qué depende.
- `motor-de-documentos`: la subida de un adjunto es la única ruta que acepta más de 1 MB.

## Impact

- Núcleo: declaración de documento (dos banderas), catálogo de permisos, dos tablas nuevas (`core.comment`, `core.attachment`), tres acciones nuevas en `core.change_log`, almacén de archivos en la carpeta de datos.
- API: rutas nuevas para comentarios y adjuntos; `GET /api/meta/{key}` dice si el documento admite comentarios y adjuntos.
- Módulo TI interno: declaración del ticket y roles de fábrica.
- Interfaz: detalle de un registro (`record.tsx`, `activity.tsx`), formulario de alta (a dónde lleva), `api.ts`, `messages.ts`, `styles.css`, edición de roles.
- Base de datos: dos tablas del núcleo escritas a mano y la restricción de acciones de la bitácora ampliada; sin migrar datos.
- Disco: una carpeta de adjuntos dentro de la carpeta de datos, que hoy ningún respaldo incluye (entrega 0.7).
- Seguridad: archivos subidos por usuarios y una ruta que acepta cuerpos grandes. **Requiere revisión de seguridad independiente antes de archivar** (`documents/proceso/calidad.md`).
- Pruebas de navegador: las que dan por hecho que el alta vuelve a la lista cambian.
