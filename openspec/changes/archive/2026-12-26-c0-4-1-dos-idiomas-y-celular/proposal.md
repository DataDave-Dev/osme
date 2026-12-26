> **Clave 0-4-1** · fase 0 · sprint 4 · change 1

## Why

`documents/decisiones/0011-comunidad-e-idiomas.md` pide español e inglés desde la primera versión, y `documents/decisiones/0004-stack-dotnet-react.md` que la misma interfaz se adapte a celular. Hacerlo ahora, con pocas pantallas, cuesta poco; hacerlo después de diez módulos significa cazar textos fijos por todo el código.

Cuarto change de la entrega 0.1 (`documents/fases/fase-00-base-ti-interno/diseno.md`, sección 6).

## What Changes

- **Todo texto visible pasa por traducción**: etiquetas de documentos y campos, opciones, mensajes de error y textos de la interfaz.
- **Cada paquete trae sus propias traducciones**, junto a sus documentos.
- **Español e inglés completos** para el núcleo y TI interno.
- **Cada persona elige su idioma en su navegador** (español o inglés), también antes de iniciar sesión; fechas y números se muestran según ese idioma y la zona horaria del navegador.
- **Una verificación automática falla** si falta una clave en español o inglés o si aparece un texto visible fijo fuera del sistema de traducciones.
- **La interfaz se adapta a pantalla de celular** desde 320 px de ancho: navegación en cajón superpuesto, barra superior compacta, listas en tarjetas apiladas, detalle, formularios y pantallas sin sesión.

## Historias

1. Como usuario, quiero elegir español o inglés y ver todo el sistema en ese idioma, incluidos los mensajes de error.
2. Como usuario, quiero ver fechas y números con el formato de mi idioma.
3. Como autor de un módulo, quiero entregar las traducciones de mi módulo dentro de mi paquete, para no depender del núcleo.
4. Como mantenedor, quiero que la compilación falle si alguien agrega un texto sin traducir, para que no se acumulen.
5. Como técnico que anda por la oficina, quiero atender un ticket desde el celular, para no regresar a mi escritorio.

## Fuera de alcance

| Qué | A dónde va |
|---|---|
| Más idiomas que español e inglés | cuando la comunidad los aporte |
| Traducir desde pantalla (el cliente cambia etiquetas) | entrega 0.5, con los campos personalizados |
| Traducir el contenido capturado por usuarios | fuera de la fase 0 |
| Zonas horarias por sucursal | entrega 0.2, con sucursales |
| App nativa | fuera de alcance del proyecto por ahora |

## Preguntas abiertas

Ninguna de producto. Las dos que traía esta propuesta quedaron decididas el 2026-12-10 (`design.md`, decisiones 1 y 3):

- **Idioma inicial y sin sesión:** el del navegador (`es` o `en`, con español como respaldo) y un selector visible en las pantallas sin sesión, recordado en ese navegador.
- **Zona horaria:** en pantalla se usa la zona horaria del navegador; al exportar desde el servidor se usa la que envía el cliente o la local del servidor, sin configuración adicional en Ajustes en este change.

## Llevado desde otros changes

- **Textos visibles que hoy viven en el servidor** y tienen que pasar por traducción (autorizado como deuda el 2026-12-01; change `0-3-1`, decisión 16, punto 9, y change `0-3-2`, decisiones 13, 16.24 y 18): las etiquetas de paquetes, documentos, campos, opciones, estados, transiciones, roles de fábrica y valores de fábrica de catálogos no renombrados; las etiquetas de sistema "Fecha de alta", "Estado", "Nombre", "Activo", "Predeterminado" y "Lugar" del núcleo; y, de la Bitácora y su exportación, las acciones, encabezados, textos de filtro y nombre del archivo.
- **Lector de pantalla en el alta inicial en pantalla angosta** ([backlog-0.1.md](../../../documents/fases/fase-00-base-ti-interno/backlog-0.1.md), issue #33; change `0-2-3`, decisión 11): la lista visual de pasos sigue oculta en pantalla angosta (`documents/arquitectura/interfaz.md`, sección 5), y un resumen accesible informa qué pasos están hechos y cuál es el actual.

## Capabilities

### New Capabilities

- `traducciones`: cómo un paquete aporta sus textos, cómo se elige el idioma en el navegador, qué formato toman fechas y números, cómo pasa la verificación automática y qué ocurre cuando falta una traducción.
- `interfaz-adaptable`: qué debe poder hacerse desde una pantalla de celular desde 320 px de ancho, cómo se comportan el cajón lateral, la barra superior y las tarjetas apiladas, y tamaños mínimos de interacción.

### Modified Capabilities

- `motor-de-documentos`: la descripción de un documento y los valores activos de un campo de referencia se entregan en el idioma pedido en la petición.
- `pantallas-genericas`: textos traducidos, selector de idioma en pantallas sin sesión y en el menú de cuenta, buscador de opciones dentro del cajón en celular y listas como tarjetas apiladas en pantalla angosta.
- `catalogos`: los valores de fábrica cuyo nombre no ha cambiado el cliente se entregan en el idioma pedido; los renombrados conservan el nombre del cliente.
- `permisos-por-modulo`: el catálogo de permisos y los roles de fábrica cuyo nombre no ha cambiado el cliente se entregan en el idioma pedido.
- `bitacora-de-cambios`: las etiquetas mostradas y los archivos exportados (CSV y Excel) salen en el idioma y la zona horaria pedidos.
- `primer-arranque`: en pantalla angosta, un lector de pantalla conoce qué pasos del alta inicial ya están hechos y cuál se está llenando.

## Impact

- Toca todos los textos escritos hasta ahora en núcleo, TI interno e interfaz (`src/Core`, `src/Host`, `src/Modules/ItDesk` y `src/web`).
- Agrega `is_renamed` a `core.role` para distinguir roles de fábrica intactos de los renombrados por el cliente (`documents/arquitectura/base-de-datos.md`).
- Agrega verificaciones automáticas de paridad de idiomas y de ausencia de textos fijos visibles al flujo de pruebas e integración continua.
- Pruebas en anchos de celular (320 y 390 px), tableta (768 px) y escritorio (1440 px).
