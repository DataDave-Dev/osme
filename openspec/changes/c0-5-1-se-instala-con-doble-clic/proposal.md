> **Clave 0-5-1** · fase 0 · sprint 5 · change 1

## Why

La instalación sencilla es el primer diferenciador de OSME (`documents/arquitectura/arquitectura.md`, sección 2) y `documents/hoja-de-ruta/hoja-de-ruta.md` pide una versión mínima del instalador desde la fase 0, para no descubrir tarde que algo no se deja empaquetar. Hasta este change, OSME solo corre en la máquina de quien lo desarrolla.

Quinto y último change de la entrega 0.1 (`documents/fases/fase-00-base-ti-interno/diseno.md`, secciones 2.5 y 6). Al archivarlo, la entrega 0.1 está completa: instalar, crear empresa, entrar y atender un ticket.

## What Changes

- **Instalador de Windows de doble clic** que deja funcionando el servidor, su base de datos y el servicio que lo arranca con la máquina.
- **Al terminar abre el navegador** en el primer arranque, listo para crear la empresa.
- **TI interno viene incluido.** Los paquetes son los que trae el instalador.
- **Desinstalar** quita el programa y conserva los datos, diciendo dónde quedaron.
- **Abrir un instalador más nuevo actualiza encima**, con una copia previa de los datos.
- **La contraseña temporal de `system`** la enseña el instalador al terminar, y un acceso del menú Inicio genera otra.
- **La compilación del instalador es automática** desde el repositorio.
- **Sin firma de código por ahora** (`documents/decisiones/0018-firma-del-instalador.md`): la página de descarga y el README explican el aviso de Windows con captura.

## Historias

1. Como dueño de una empresa sin área de sistemas, quiero instalar OSME con doble clic y que al terminar se abra listo para usar, sin instalar nada más por separado.
2. Como usuario de la oficina, quiero que OSME siga disponible después de reiniciar la máquina donde se instaló.
3. Como administrador, quiero desinstalar OSME sin perder mis datos por accidente.
4. Como quien descarga el instalador, quiero entender el aviso de Windows y saber cómo continuar.

## Fuera de alcance

| Qué | A dónde va |
|---|---|
| Instalar paquetes desde archivo, con verificación de firma | entrega 0.7 ([decisión 0044](../../../documents/decisiones/0044-la-0-1-solo-instala.md)) |
| Actualizador con un clic | entrega 0.7 |
| Respaldos automáticos y restauración | entrega 0.7 |
| Paquetes de servidor para Linux y Mac | entrega 0.7 |
| Tienda de extensiones | fase 15 |
| Firma de código del instalador | se retoma al terminar la 0.1 (`decisiones/0018`) |

Aunque el actualizador llega después, este change instala de forma que actualizar no pierda datos: programa y datos en carpetas separadas.

## Preguntas abiertas

Ninguna de producto. Las respondió David De Leon (DataDave-Dev) el 2026-12-26; están en `design.md` con lo descartado.

## Capabilities

### New Capabilities

- `instalacion-en-windows`: qué deja funcionando el instalador, qué pregunta, y qué pasa al desinstalar.

### Modified Capabilities

- `sesion-y-cuentas`: cómo se entrega la contraseña temporal de `system` cuando OSME corre como servicio de Windows, y una orden que da una nueva sin detener el servidor.

## Impact

- Nuevo proyecto de instalador y nuevo flujo de compilación.
- Pruebas en Windows, que hoy no existen en el entorno de desarrollo (Linux): una máquina de GitHub Actions con cada cambio, y una PC real antes de cerrar.
