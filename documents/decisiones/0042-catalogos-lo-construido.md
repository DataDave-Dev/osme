# 0042 — Catálogos configurables: lo que se construyó con la prioridad

Fecha: 2026-12-04 · Estado: decidido (aprobada por David De Leon el 2026-12-04) · Decidió: David De Leon (DataDave-Dev) · Complementa a: [0022 catálogos configurables](0022-catalogos-configurables.md), [0003 documentos declarados](0003-documentos-declarados.md), [0020 roles editables](0020-roles-editables.md), [0006 convenciones de base de datos](0006-convenciones-de-base-de-datos.md)

No reemplaza ninguna decisión anterior. Recoge, de lo decidido en el change `0-3-2`, lo que vale para todos los módulos porque lo aplica el núcleo, y cierra las dos preguntas que la 0022 dejó abiertas. Las respuestas las dio David De Leon el 2026-12-04, respondiendo preguntas con opciones; el detalle, lo descartado y lo que solo vale para la prioridad del ticket están en el `design.md` del change.

## Decisión

1. **Un documento se declara catálogo y el núcleo hace lo demás.** Cada valor tiene un nombre que no se repite en su catálogo, sin distinguir mayúsculas; se desactiva en vez de borrarse y se reactiva; lleva un lugar en un orden manual; y uno, activo, es el predeterminado. El paquete no escribe tablas, rutas ni pantallas para eso.
2. **De la 0022 se construye solo lo que la prioridad usa.** Quedan para su entrega el orden alfabético, el tipo base, la referencia a otro paquete, el campo dependiente, el catálogo exclusivo de una empresa y el buscador.
3. **Siempre hay exactamente un predeterminado**, y quien puede modificar el catálogo marca otro. El predeterminado no se desactiva y un valor desactivado no puede serlo.
4. **Un valor nunca se borra.** La API de un catálogo no lo ofrece.
5. **El orden se cambia con "Subir" y "Bajar"**; el lugar no se ve como número.
6. **Valores de fábrica:** el paquete los trae; el cliente los edita, desactiva y amplía, y una actualización no reescribe lo que el cliente tocó. Nacen en español y se guarda si el cliente los renombró.
7. **Un valor de fábrica nuevo cuyo nombre ya usa el cliente no se crea**: manda el del cliente, y el servidor lo deja dicho en su registro. Cierra la segunda pregunta abierta de la 0022.
8. **Los valores de fábrica quedan en la bitácora como altas sin cuenta.**
9. **Campo de referencia:** un campo de un documento apunta a un valor de un catálogo del mismo paquete, con llave foránea real e índice. Guardar acepta un valor activo, o el que el registro ya tenía aunque esté desactivado.
10. **Una columna de opción se puede reemplazar por un campo de referencia.** El motor crea la columna nueva, la llena desde el texto de la vieja, y elimina la vieja con su restricción, todo o nada. Es la única excepción a "el motor nunca borra ni renombra". Cierra la primera pregunta abierta de la 0022.
11. **Elegir un valor no pide permiso sobre el catálogo; administrarlo, sí.** Quien puede dar de alta o modificar un documento recibe los valores activos de sus campos de referencia. Ver y cambiar el catálogo se concede como cualquier documento.
12. **Un catálogo no tiene "solo los propios":** se ve entero o no se ve.
13. **Desactivar, reactivar, mover y marcar el predeterminado los cubre "Modificar".** Sin permiso nuevo.
14. **Los catálogos de un módulo van bajo el título "Catálogos" dentro de su grupo**, en la navegación.
15. **Un campo de referencia se elige en una lista desplegable**, en el orden del catálogo, con el predeterminado elegido en el alta.
16. **Un catálogo puede declarar un tono por valor**; el valor se muestra entonces como etiqueta de ese tono, siempre con su nombre.
17. **Cada catálogo declara el largo máximo del nombre de sus valores.** El nombre se guarda en forma NFC y no admite caracteres de control, de formato (ZWJ y ZWNJ incluidos), selectores de variación, rellenos ni no-caracteres; un separador de línea o de párrafo cuenta como espacio. Siguen pasando los de uso privado y los no asignados, que pintan un recuadro o nada: límite conocido.
18. **La lista de un catálogo y los valores para elegir se entregan completos**, sin el tope de 100 de las demás listas.
19. **Un documento que ya tiene registros no se convierte en catálogo:** su paquete no se carga y el registro del servidor lo dice.
20. **De las malas declaraciones de documentos, solo las de un catálogo o de una referencia dejan fuera a su paquete.** Cualquier otra impide arrancar, como antes. También queda fuera un paquete por el punto 19, por roles de fábrica mal declarados y por depender de un paquete que quedó fuera.
23. **El nombre que el motor da a cada llave foránea (`fk_<documento>__<campo>`) tiene que caber en los 63 caracteres de PostgreSQL.** Si no cabe, el documento está mal declarado: en un catálogo o un campo de referencia su paquete queda fuera; en lo demás, el servidor no arranca.
21. **El historial de un campo reemplazado se lee con la etiqueta del campo de referencia y el nombre de fábrica de cada valor.**
22. **Un alta de valor que envía si es predeterminado, si está activo o su lugar se rechaza** como campo desconocido.

## Por qué

- Una lista fija en el código obliga a pedir un cambio de código para trabajar con otros niveles: es la anti-meta de la arquitectura (sección 2).
- Las reglas del predeterminado, del nombre único y de quién recibe los valores se escriben y se revisan una vez, en el núcleo.
- Construir solo lo que tiene un uso real evita mecanismos probados únicamente con paquetes de prueba.

## Consecuencias

- Columnas nuevas en toda tabla de catálogo (`name`, `is_active`, `position`, `is_default`, `origin`, `is_renamed`) y dos índices únicos, descritos en las convenciones de base de datos.
- Rutas nuevas: las acciones de un valor y los valores que un campo de referencia acepta. Esta última entrega valores a quien no ve el catálogo.
- **Una actualización que reemplaza una columna no tiene vuelta atrás sin respaldo**, y el servidor anterior no sirve contra la base ya migrada. Va en las notas del release 0.1.
- **Los roles de fábrica no traen permisos sobre un catálogo** salvo que el paquete lo declare; el de Prioridad no los trae.
- **Un valor de fábrica omitido por nombre repetido se reintenta en cada arranque:** el aviso se repite, y el valor aparece si el cliente libera el nombre.
- **El nombre único descansa en `lower()` de PostgreSQL**, que depende de la configuración regional de la base. Límite conocido; va al backlog 0.1.
- Los textos de las acciones y de las columnas del catálogo quedan fijos en el servidor y en la interfaz, como deuda hacia el change `0-4-1`.
