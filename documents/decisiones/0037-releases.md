# 0037 — Releases: uno por entrega, numerados en 0.x

Fecha: 2026-11-30 · Estado: decidido; de "Notas", el idioma de cada archivo y el orden los reemplaza [0038](0038-ingles-primero-en-github.md) · Decidió: DataDave-Dev · Relacionado: [proceso de releases](../proceso/releases.md), [0028](0028-proceso-de-calidad.md), [0011](0011-comunidad-e-idiomas.md), [0018](0018-firma-del-instalador.md), [Scrum](../proceso/scrum.md)

## Decisión

Todo lo siguiente lo decidió DataDave-Dev el 2026-11-30, respondiendo preguntas con opciones; en todas eligió lo recomendado. Los pasos para lanzar un release están en [proceso/releases.md](../proceso/releases.md).

**Cuándo.** Se lanza un release al terminar cada entrega. Las entregas ya son el corte que se puede instalar y usar (fase 0: 0.1 a 0.7).

**Numeración.** SemVer en `0.x`, corrido: `v0.1.0`, `v0.2.0`… El número no vuelve a empezar al cambiar de fase. La `1.0.0` se declara por decisión expresa, cuando el producto se considere estable.

**La entrega se llama como su versión.** Entrega y versión son el mismo número. Las entregas 0.1 a 0.7 de la fase 0 no cambian; la primera entrega de la fase siguiente es la 0.8. La clave de los changes (FASE-SPRINT-CHANGE) no depende de esto y sigue igual.

**Requisitos.** Un release no se lanza si falta alguno:

1. Todos los changes de la entrega archivados y firmados ([0028](0028-proceso-de-calidad.md)).
2. Integración continua en verde sobre el commit que se etiqueta, en `main`.
3. Instalación limpia de lo que se va a publicar, probada de punta a punta contra la meta de la entrega.
4. Firma de un desarrollador, con nombre y fecha. Un agente no lanza releases ni los firma.

**Evidencia.** Los requisitos, su evidencia y la firma se anotan en el backlog de la entrega (`backlog-0.X.md`), en una sección "Release".

**Agentes.** `AGENTS.md` lleva las reglas de los releases: cuándo se lanza, los requisitos, y que un agente no etiqueta, no publica ni firma.

**Correcciones.** Entre dos entregas solo se lanza un release de corrección (`v0.1.1`) por un fallo grave: una vulnerabilidad, pérdida de datos, o algo que impide instalar o usar lo ya publicado. Lo decide un desarrollador y cumple los mismos requisitos. Lo demás espera a la entrega siguiente.

**Publicación.** Etiqueta `vX.Y.Z` en `main` y un Release de GitHub con las notas y, cuando exista, el instalador adjunto. Mientras la versión sea `0.x` el Release va marcado como pre-release.

**Notas.** `CHANGELOG.md` en la raíz, en español, y `CHANGELOG.en.md`, en inglés, con una sección por versión: qué funciona, qué cambió y límites conocidos. El Release de GitHub lleva ese mismo texto en los dos idiomas.

## Por qué

- Las entregas ya están definidas como instalables y usables: no hace falta inventar otro corte.
- Un release cada pocos sprints prueba pronto el instalador y, más adelante, el actualizador, con gente real.
- `0.x` corrido dice lo que es: un producto que todavía no se declara estable. Con fase.entrega, la `1.x` llegaría con dos módulos, y las fases no se construyen en orden numérico (la 16 va antes que la 2).
- Un solo número para entrega y versión evita una tabla que los relacione.
- Los requisitos repiten para el release lo que la 0028 pide para un change: evidencia y firma de un desarrollador.
- Pre-release mientras sea `0.x`, para que GitHub no lo muestre como versión estable.
- Notas en los dos idiomas, por la [0011](0011-comunidad-e-idiomas.md).

## Alternativas descartadas

- **Un release por fase o módulo**: el primero llegaría hasta acabar las siete entregas de la fase 0.
- **Un solo release al final de todo**: nadie instalaría nada en años.
- **Un release por change archivado**: muchos changes no dejan nada nuevo que usar.
- **Versión = fase.entrega**, y **versión por fecha**.
- **Entregas numeradas fase.n con la versión aparte**, y **decidir el nombre de las entregas al cortar la fase 1**.
- **Correcciones cuando un desarrollador las pida, sin criterio**, y **ninguna corrección mientras sea `0.x`**.
- **Solo la etiqueta de git**, y **Release de GitHub sin la marca de pre-release**.
- **Notas solo en el Release de GitHub**, y **notas generadas por GitHub**.
- **Todo en esta decisión**, sin documento de proceso.
- **Evidencia en un archivo por release**, o **en el propio `CHANGELOG.md`**.
- **Solo un enlace en `AGENTS.md`**, o **no mencionar los releases ahí**.

## Consecuencias

- Los documentos que hablen de entregas de fases posteriores a la 0 las numeran siguiendo la versión. Hoy ninguna está cortada: la fase 16 tiene alcance sin entregas.
- La decisión [0018](0018-firma-del-instalador.md) pide al menos una versión publicada antes de solicitar la firma del instalador: será la `v0.1.0`.
- El aviso de releases del servidor de Discord ([0036](0036-servidor-de-discord.md)) ya está conectado.

## Pendientes

Decididos el 2026-12-26 en la [decisión 0047](0047-como-se-arma-un-release.md). Eran:

- Quién hace la instalación limpia y en qué equipo y sistema.
- Dónde vive el número de versión dentro del código (hoy `src/web/package.json` dice `0.0.0`) y quién lo cambia.
- Si `CHANGELOG.md` nace ahora o con el primer release.
- Si lanzar el release se automatiza al empujar la etiqueta o se hace a mano.
