# Forma de trabajo: calidad y definición de terminado

Fecha: 2026-11-28 · Estado: **decidido** lo marcado **[D]**; lo marcado **[P]** es propuesta sin autorizar · Decidió: DataDave-Dev · Relacionado: [decisión 0028](../decisiones/0028-proceso-de-calidad.md), [decisión 0045](../decisiones/0045-cierres-mas-ligeros.md), [Scrum](scrum.md), [OpenSpec](openspec.md)

Nada se da por terminado porque "ya funciona". Un change se cierra cuando cumple los criterios de este documento, cada uno con su evidencia, y un desarrollador lo firma.

## 1. Quién valida **[D]**

Tres pasos, en este orden:

1. **Quien construyó** corre todos los criterios y anota la evidencia.
2. **Un agente distinto, sin el contexto del primero,** revisa el código y la seguridad. Recibe el código y las specs, no las conclusiones de quien construyó. Es una sola vuelta completa; después, una comprobación corta mira solo las correcciones.
3. **Un desarrollador** lee el informe y firma el cierre con su nombre y la fecha.

Quien construyó no se aprueba a sí mismo, y un agente no firma el cierre.

## 2. Criterios para cerrar un change **[D]**

Un change no se cierra, ni pasa a pull request como terminado, si falta alguno.

| # | Criterio | Evidencia |
|---|---|---|
| 1 | **Compila sin advertencias** | `dotnet build` y `pnpm --dir src/web build` terminan sin advertencias ni errores |
| 2 | **Todas las pruebas pasan** | `dotnet test`, `pnpm --dir src/web test` y `pnpm --dir src/web e2e`, con el número de casos anotado |
| 3 | **Lint limpio** | `pnpm --dir src/web lint` termina con cero errores y cero advertencias |
| 4 | **Trazabilidad de spec a prueba** | Cada escenario de las specs del change nombra la prueba que lo cubre. Un escenario sin prueba impide cerrar, y uno cubierto a medias (parcial) también |
| 5 | **Sin pendientes de autorizar** | "Open Questions" del `design.md` vacía, y nada escrito por un agente sin decisión de un desarrollador. Cada punto se autoriza, se cambia o se retira |
| 6 | **Comprobación manual en equipo real** | Lo que la persona ve se recorre a mano en un navegador real, y en celular cuando aplique, anotado con fecha y con quién lo hizo |
| 7 | **Reglas de arquitectura verificadas** | La lista de la sección 3, punto por punto |
| 8 | **Revisión de seguridad** | Informe del agente independiente, según la sección 4 |
| 9 | **Revisión de código** | Informe del agente independiente, según la sección 4 |

Los criterios 3 y 4 quedaron precisados por David De Leon (DataDave-Dev) el 2026-11-30, al cerrar el change `0-2-1` (su decisión 29): lint limpio no admite advertencias conocidas, y un escenario parcial no se acepta como deuda.

La evidencia se anota en el `tasks.md` del change, con fecha. Una prueba que falla por el entorno y no por el código también cuenta como falla hasta que vuelva a pasar.

## 3. Reglas de arquitectura que se verifican **[D]**

Las reglas son las de `AGENTS.md` y `documents/arquitectura/`; aquí solo se listan para revisarlas una por una en cada change.

- **Frontera entre paquetes.** Ningún módulo usa tablas ni código interno de otro; solo servicios públicos y eventos.
- **Convenciones de base de datos.** Toda tabla nueva sigue [base-de-datos.md](../arquitectura/base-de-datos.md).
- **Documentos declarados.** Nada hecho a mano que el motor de documentos ya genera.
- **Textos fuera del código.** Ningún texto visible a la persona está fijo en el código.
- **Aviso de licencia.** Cada archivo de código nuevo lleva `LGPL-3.0-or-later`.
- **Nada de un país en el núcleo** ni en módulos genéricos.
- **Seguridad básica.** Sin secretos en el código, SQL con parámetros, y validado todo lo que entra por la API.

## 4. Revisión de seguridad y de código **[D]**

Cada hallazgo lleva gravedad, si es de seguridad o de pérdida de datos, archivo y línea, un caso concreto (en seguridad, el ataque) y la corrección mínima.

| Gravedad | Qué pasa |
|---|---|
| **Crítico** y **alto** | Impiden cerrar el change. Se corrigen antes |
| **Medio**, y **bajo** de seguridad o de pérdida de datos | No impiden cerrar. Quedan anotados y un desarrollador decide cada uno: corregir ya, llevar al backlog o aceptar el riesgo por escrito |
| **Bajo**, los demás | Van directo al backlog |

Ningún hallazgo queda sin decisión: "anotado" no es "resuelto".

## 5. Criterios para marcar una tarea **[P]**

Propuesta del agente, sin autorizar:

- La prueba se escribió antes que el código y pasa.
- La tarea queda anotada en `tasks.md` con fecha y con lo que se comprobó.

## 6. Criterios para cerrar un sprint o una entrega **[P]**

Propuesta del agente, sin autorizar:

- La integración continua pasa en la rama.
- Una instalación en limpio, siguiendo solo el README, llega a funcionar.
- Las specs del change quedan pasadas a `openspec/specs/` y el change archivado.
- El backlog de la entrega queda actualizado.
