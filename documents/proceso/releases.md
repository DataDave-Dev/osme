# Forma de trabajo: releases

Fecha: 2026-11-30 · Estado: decidido · Decidió: DataDave-Dev · Relacionado: [decisión 0037](../decisiones/0037-releases.md), [calidad](calidad.md), [Scrum](scrum.md)

Un release es una versión publicada de OSME. El porqué de cada regla y lo descartado están en la [decisión 0037](../decisiones/0037-releases.md).

## 1. Cuándo se lanza

- **Al terminar cada entrega.** La entrega se llama como su versión: la entrega 0.1 se publica como `v0.1.0`.
- **Corrección entre entregas** (`v0.1.1`): solo por una vulnerabilidad, pérdida de datos, o algo que impide instalar o usar lo ya publicado. Lo decide un desarrollador.

No se lanza un release por change, ni por fase, ni al final de todo.

## 2. Numeración

SemVer en `0.x`, corrido entre fases.

| Parte | Cuándo sube |
|---|---|
| `0.Y.0` | Una entrega nueva |
| `0.Y.Z` | Una corrección de la entrega `0.Y` |
| `1.0.0` | Por decisión expresa, escrita en `documents/decisiones/` |

## 3. Requisitos

Un release no se lanza si falta alguno. La evidencia y la firma se anotan con fecha en el backlog de la entrega (`backlog-0.X.md`), en una sección "Release".

| # | Requisito | Evidencia |
|---|---|---|
| 1 | **Todos los changes de la entrega archivados y firmados** | Ninguno queda en `openspec/changes/`; cada uno está en `openspec/changes/archive/` con su firma |
| 2 | **Integración continua en verde** sobre el commit de `main` que se etiqueta | Enlace a la corrida |
| 3 | **Instalación limpia probada de punta a punta** | Quién instaló, en qué equipo y sistema, y que se cumplió la meta de la entrega |
| 4 | **Firma de un desarrollador** | Nombre y fecha |

Un agente prepara el release; no lo lanza ni lo firma. Si un requisito no se pudo comprobar, se dice así; no se marca como cumplido.

## 4. Pasos

1. Comprobar los requisitos 1 a 3 y anotar la evidencia.
2. Escribir la sección de la versión en `CHANGELOG.md` (inglés) y en `CHANGELOG.es.md` (español): qué funciona, qué cambió y límites conocidos.
3. Un desarrollador firma.
4. Etiquetar `vX.Y.Z` en `main`.
5. Publicar el Release de GitHub con ese mismo texto en inglés y español, inglés primero ([decisión 0038](../decisiones/0038-ingles-primero-en-github.md)) y, cuando exista, el instalador adjunto. Mientras la versión sea `0.x`, marcado como pre-release.

## 5. Versión, borrador y CHANGELOG

Decidido por David De Leon (DataDave-Dev) el 2026-12-26 ([decisión 0047](../decisiones/0047-como-se-arma-un-release.md)): la versión vive solo en `Directory.Build.props`; al empujar la etiqueta, GitHub deja un release en borrador con el instalador y su huella, que un desarrollador revisa y publica (`.github/workflows/installer.yml`; el borrador nace solo con la huella, y las notas las pone quien lo publica); `CHANGELOG.md` nace con el primer release; la instalación limpia la hace David en una PC con Windows. Se construye en el change `0-5-1`.
