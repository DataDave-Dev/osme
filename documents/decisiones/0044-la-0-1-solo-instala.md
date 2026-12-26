# 0044 — La entrega 0.1 lleva solo el instalador; instalar paquetes desde archivo va después

Fecha: 2026-12-26 · Estado: decidido · Decidió: David De Leon (DataDave-Dev) · Reemplaza en parte a: [diseño de la fase 0](../fases/fase-00-base-ti-interno/diseno.md) (sección 2.4, "Firma de paquetes": desde cuándo existe) · Relacionado: [0018 firma del instalador](0018-firma-del-instalador.md), [0009 tienda de extensiones](0009-tienda-de-extensiones.md), change `0-5-1`

## Decisión

1. **El change `0-5-1` hace solo el instalador de Windows:** programa, base de datos y servicio con doble clic, navegador abierto al terminar, y desinstalar sin perder datos por accidente. TI interno viene incluido.
2. **Instalar paquetes desde un archivo y verificar su firma salen de la 0.1** y van juntos en un change propio de la entrega 0.7, donde llegan WhatsApp y Telegram como extensiones instaladas desde archivo. Nunca uno sin el otro: instalar desde archivo ejecuta código de terceros.
3. **Mientras tanto, la 0.1 solo carga los paquetes que trae el instalador.** No hay pantalla para agregar otros.
4. **El instalador se prueba en dos sitios:** en una máquina Windows de GitHub Actions con cada cambio, y en una PC con Windows real, por David, antes de cerrar.

## Por qué

- El `0-5-1` es lo único que falta para publicar la 0.1. Juntaba dos trabajos grandes e independientes.
- En la 0.1 no hay ningún paquete que instalar aparte: existe un solo módulo y la interfaz pública para extensiones no está hecha.
- La verificación de firma protege una puerta que la 0.1 ya no abre.

## Alternativas descartadas

- **Las dos cosas en el `0-5-1`**, como estaba propuesto: retrasa la primera versión instalable por algo que nadie usaría todavía.
- **Llevarlo a la entrega 0.2 o a la 0.5:** todavía no habría ningún paquete que instalar aparte.
- **Instalar desde archivo sin verificar la firma** y agregarla después.

## Consecuencias

- La línea "la verificación existe desde la 0.1" del diseño de la fase 0 deja de valer. Lo demás de ese punto sigue: los oficiales van firmados por el proyecto, y un administrador puede instalar uno sin firma con advertencia clara.
- El change `0-5-1` conserva su clave y su nombre; su propuesta pierde las historias 3 y 4 y la capacidad `instalar-paquetes-desde-archivo`.
