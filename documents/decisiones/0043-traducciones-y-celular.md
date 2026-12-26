# 0043 — Traducciones por paquete, idioma en el navegador e interfaz adaptable a celular

Fecha: 2026-12-11 · Estado: decidido (aprobada por David De Leon el 2026-12-26) · Decidió: David De Leon (DataDave-Dev) · Relacionado: [decisión 0011](0011-comunidad-e-idiomas.md), [decisión 0004](0004-stack-dotnet-react.md), [interfaz](../arquitectura/interfaz.md), change `0-4-1`

## Decisión

1. **Idioma en el navegador:** la preferencia (`es` o `en`) se guarda en `localStorage` (`osme.language`), con detección inicial desde el navegador y español como respaldo; las pantallas sin sesión y el menú de cuenta ofrecen cambiarlo al instante sin cerrar sesión.
2. **Traducciones por paquete:** el núcleo (`Osme.Core`) y cada paquete incluyen `locales/es.json` y `locales/en.json` embebidos; el servidor resuelve las etiquetas según `?lang=` o `Accept-Language` con respaldo `idioma pedido → en → es → texto declarado`.
3. **Nombres de fábrica traducibles:** los roles de fábrica (`core.role.is_renamed`) y valores de catálogo de fábrica se traducen dinámicamente mientras el cliente no los renombre; al renombrarlos prevalece el nombre del cliente en todos los idiomas.
4. **Zona horaria:** la interfaz formatea fechas en la zona horaria del navegador; las exportaciones de la Bitácora aplican `?tz=` o la zona local del servidor.
5. **Celular (`< 768 px`, desde `320 px`):** la barra lateral pasa a cajón superpuesto con el buscador adentro y las tablas pasan a tarjetas apiladas.

## Alternativas descartadas

- Guardar el idioma en `core.user_account` o usar `.resx` en .NET.
- Mantener tablas con desplazamiento horizontal en celular.
