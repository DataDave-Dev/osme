# 0028 — Proceso de calidad: un change se cierra con criterios, revisión independiente y firma

Fecha: 2026-11-28 · Estado: decidido, reemplazado en parte por [0045](0045-cierres-mas-ligeros.md) (punto 3, solo los hallazgos bajos) · Decidió: DataDave-Dev · Relacionado: [proceso de calidad](../proceso/calidad.md), [Scrum](../proceso/scrum.md), [OpenSpec](../proceso/openspec.md), change `0-2-1`

## Decisión

Al ver el informe de seguridad del change `0-2-1`, DataDave-Dev pidió que todo sprint o implementación pase por un proceso de calidad antes de darse por correcto. Se decide, con opciones a la vista:

1. **El proceso vive en `documents/proceso/calidad.md`**, respaldado por esta decisión, y `AGENTS.md` obliga a todo agente a cumplirlo.
2. **Criterios obligatorios para cerrar un change**: compilar sin advertencias, todas las pruebas y el lint, y además:
   - trazabilidad de cada escenario de las specs a la prueba que lo cubre;
   - ningún pendiente de autorizar ni pregunta abierta;
   - comprobación manual en un equipo real;
   - reglas de arquitectura verificadas una por una;
   - revisión de seguridad y revisión de código.
3. **En seguridad, los hallazgos críticos y altos impiden cerrar.** Los medios y bajos quedan anotados y un desarrollador decide cada uno: corregir ya, llevar al backlog o aceptar el riesgo por escrito.
4. **Valida un agente independiente y firma un desarrollador.** Quien construyó corre los criterios y anota la evidencia; otro agente, sin el contexto del primero, revisa código y seguridad; un desarrollador firma el cierre con nombre y fecha.

## Por qué

- Hasta hoy cada change inventaba sus propias tareas de cierre. La revisión de seguridad del `0-2-1` se hizo porque una tarea la pedía, no porque hubiera una regla.
- Quien escribió el código tiende a no ver sus propios errores; por eso revisa alguien sin su contexto.
- El umbral de crítico y alto es el que ya usó la tarea 10.4 del change `0-2-1`.

## Consecuencias

- El change `0-2-1` no se cierra hasta cumplir los criterios: hoy tiene nueve puntos pendientes de autorizar en su `design.md`, y tres hallazgos medios y cinco bajos de seguridad sin decidir.
- Los criterios para marcar una tarea y para cerrar un sprint o una entrega quedan como propuesta sin autorizar en `calidad.md`.
- Cerrar un change cuesta más: una revisión independiente y una comprobación manual por cada uno.

## Alternativas descartadas

- **Lugar**: solo una sección en `AGENTS.md`; una plantilla de tareas de cierre copiada en cada change.
- **Seguridad**: que también los hallazgos medios impidan cerrar; que ninguna gravedad impida cerrar por regla.
- **Quién valida**: el mismo agente que construyó, con firma del desarrollador; solo el desarrollador.
