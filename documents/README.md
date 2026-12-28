# OSME — documentación

**OSME** (Open Source Modular Enterprise): ERP de código abierto, completo y modular. Cada módulo se instala por separado y el sistema se adapta a la empresa, no al revés.

## Por dónde empezar

1. [Arquitectura](arquitectura/arquitectura.md) — cómo está armado el sistema. Aprobada.
2. [Hoja de ruta](hoja-de-ruta/hoja-de-ruta.md) — en qué orden se construye.
3. [Decisiones](decisiones/README.md) — por qué se eligió cada cosa y qué se descartó.

## Carpetas

| Carpeta | Contenido |
|---|---|
| [arquitectura/](arquitectura/arquitectura.md) | Diseño general del sistema, [convenciones de base de datos](arquitectura/base-de-datos.md) y [guía de interfaz](arquitectura/interfaz.md) |
| [decisiones/](decisiones/README.md) | Una decisión por archivo, numeradas |
| [hoja-de-ruta/](hoja-de-ruta/hoja-de-ruta.md) | Fases y su orden |
| [fases/](fases/) | Diseño detallado de cada fase, una carpeta por fase |
| [proceso/](proceso/scrum.md) | Forma de trabajo: [Scrum](proceso/scrum.md), [OpenSpec con la clave de los changes](proceso/openspec.md), [calidad y definición de terminado](proceso/calidad.md) y [releases](proceso/releases.md) |
| [guias/](guias/primer-arranque.md) | Instrucciones de uso: [instalar en Windows](guias/instalar-en-windows.md) y [primer arranque y cuenta de sistema](guias/primer-arranque.md) |
| `../openspec/` | Backlog: un change por rebanada, con historias y criterios de aceptación |

## Fases

| Fase | Documento | Estado |
|---|---|---|
| 0 — Base + TI interno + instalador | [diseño](fases/fase-00-base-ti-interno/diseno.md) | Aprobado |
| 0 · entrega 0.1 | [backlog](fases/fase-00-base-ti-interno/backlog-0.1.md) | Change 1 listo para sprint |
| 16 — TI interno, segunda vuelta | [alcance](fases/fase-16-ti-interno-segunda-vuelta/diseno.md) | Alcance decidido; sin cortar en entregas |

## Convenciones

- En los documentos de diseño, **[D]** marca una decisión de DataDave-Dev. Una propuesta nueva todavía sin autorizar se marca **[P]** hasta que se confirme. Hoy quedan pendientes las secciones 5 y 6 de [calidad](proceso/calidad.md).
- La documentación se escribe primero en español; la versión en inglés está pendiente. Cuando un documento se traduce, el inglés toma el nombre sin sufijo y el español pasa a `.es.md` ([decisión 0038](decisiones/0038-ingles-primero-en-github.md)).
- El código irá en inglés.
