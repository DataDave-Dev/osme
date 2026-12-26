# 0045 — Cierres más ligeros: una vuelta de revisión y los hallazgos bajos al backlog

Fecha: 2026-12-26 · Estado: decidido · Decidió: David De Leon (DataDave-Dev) · Reemplaza en parte a: [0028 proceso de calidad](0028-proceso-de-calidad.md) (punto 3, solo los hallazgos bajos) · Relacionado: [proceso de calidad](../proceso/calidad.md)

## Decisión

1. **Una sola vuelta completa de revisión** independiente de código y de seguridad por change. Después, una comprobación corta que mira solo las correcciones: si cada hallazgo quedó cerrado y si la corrección rompió algo.
2. **Críticos y altos** se corrigen antes de cerrar, como hasta ahora.
3. **Medios:** un desarrollador decide cada uno.
4. **Bajos:** van directo al backlog, sin preguntar. La excepción son los de seguridad o de pérdida de datos, que también decide un desarrollador.
5. **Vale para código y para seguridad**, con la misma tabla.

Los demás criterios para cerrar un change no cambian: pruebas, lint, trazabilidad, comprobación manual y firma de un desarrollador.

## Por qué

- Cerrar el `0-4-1` tomó dos vueltas completas y decidir más de veinte hallazgos medios y bajos; ninguno fue crítico y solo uno fue alto.
- La segunda vuelta encuentra sobre todo detalles de las correcciones de la primera; para eso basta una comprobación corta.

## Alternativas descartadas

- **Seguir igual**, con cada medio y bajo decidido uno por uno.
- **Quitar la revisión independiente.**

## Consecuencias

- El backlog crece más rápido. Un hallazgo bajo puede quedarse ahí mucho tiempo, a sabiendas.
- Quien revisa tiene que decir de cada hallazgo si es de seguridad o de pérdida de datos: de eso depende quién decide.
