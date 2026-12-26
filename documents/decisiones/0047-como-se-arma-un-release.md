# 0047 — Cómo se arma un release: una sola versión, borrador automático y CHANGELOG con el primero

Fecha: 2026-12-26 · Estado: decidido · Decidió: David De Leon (DataDave-Dev) · Completa a: [0037 releases](0037-releases.md) (sus "Pendientes") · Relacionado: [proceso de releases](../proceso/releases.md), [0018 firma del instalador](0018-firma-del-instalador.md), change `0-5-1`

## Decisión

1. **La versión vive en un solo sitio**, `Directory.Build.props`, y de ahí la toman el servidor y el instalador. La cambia un PR normal antes de cada release, que un agente puede preparar y un desarrollador fusiona.
2. **Al empujar la etiqueta `vX.Y.Z`**, GitHub compila el instalador, lo prueba y deja un release **en borrador** con el `.exe` y su huella SHA-256. Si la etiqueta no coincide con la versión del código, falla.
3. **Un desarrollador empuja la etiqueta, revisa el borrador y lo publica.** Ningún paso automático publica.
4. **`CHANGELOG.md` nace con el primer release**, con el mismo texto de sus notas.
5. **La instalación limpia la hace David De Leon** en una PC con Windows, además de la que corre sola en GitHub Actions.

## Por qué

- El `.exe` sale siempre del código del repositorio, que es lo que pide SignPath para firmar gratis.
- El instalador compara versiones para actualizar encima: necesita una sola y confiable.

## Alternativas descartadas

- **Tomar la versión de la etiqueta de git:** una compilación sin etiqueta no tendría versión propia.
- **Armar el release a mano:** depende de no equivocarse de archivo.
- **Un `CHANGELOG.md` desde ahora**, con una sección sin publicar.
