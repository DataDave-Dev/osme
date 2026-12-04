## Context

Hoy la prioridad del ticket es un campo de opción declarado en `src/Modules/ItDesk/Ticket.cs` (`low`, `normal`, `high`, por omisión `normal`), guardado como `text NOT NULL DEFAULT 'normal'` con la restricción `ck_ticket__priority`. La [decisión 0022](../../../documents/decisiones/0022-catalogos-configurables.md) dice que esas listas son catálogos: cada uno un documento declarado del paquete que lo usa, con valores de fábrica editables, y que la prioridad es el primero.

Lo que ya existe y se reutiliza:

- El motor crea tabla, API, pantallas, permisos y bitácora de cualquier documento declarado (changes `0-1-1` a `0-3-1`).
- Un campo que apunta a una cuenta (`0-3-1`, [decisión 0039](../../../documents/decisiones/0039-edicion-bitacora-y-estados.md), punto 8): columna `uuid` con llave foránea, lista de valores aceptados entregada a quien puede modificar, y el nombre acompañando al registro. El campo de referencia sigue ese mismo patrón.
- Los roles de fábrica (`0-2-1`, [decisión 0020](../../../documents/decisiones/0020-roles-editables.md)): se crean una vez por su origen y no se vuelven a escribir. Los valores de fábrica siguen la misma regla.
- `is_active` y la regla "desactivar" están descritas en `documents/arquitectura/base-de-datos.md`, secciones 4 y 7, y nadie las ha construido.

**Verificado leyendo el código, no ejecutándolo:** la declaración actual del ticket, los atributos de `src/Core/Contracts/`, que `Roles.SeedAsync` busca por `origin` y usa un candado de aviso, y que `DocumentStore` solo emite `CREATE … IF NOT EXISTS` y `ADD COLUMN IF NOT EXISTS`. **Supuesto, sin verificar:** que quitar una columna y su restricción en la misma transacción que llena la nueva no estorba a un servidor que arranca a la vez (riesgo abajo).

## Goals / Non-Goals

**Goals:**

- Que un paquete declare un catálogo y sus valores de fábrica sin escribir tablas, rutas ni pantallas.
- Que el cliente administre las prioridades desde pantalla: agregar, renombrar, cambiar tono, ordenar, desactivar, reactivar y elegir la predeterminada.
- Que el ticket apunte a una prioridad con llave foránea real y que los tickets existentes conserven la suya.
- Que nada de esto nombre a TI interno dentro del núcleo.

**Non-Goals** (a dónde va cada uno: `proposal.md`, "Fuera de alcance"):

- Orden alfabético, tipo base, referencia entre paquetes, campo dependiente, exclusivo por empresa.
- Buscador que filtra al escribir.
- Mostrar valores de fábrica en otro idioma.
- Permiso propio para desactivar.

## Decisions

Las decisiones 1 a 15 las tomó David De Leon (DataDave-Dev) el 2026-12-04, en cuatro rondas de preguntas con opciones, después de que el agente leyó `documents/` y antes de escribir este documento. Eligió lo recomendado en todas menos en la 2.

### 1. El change se llama `c0-3-2-la-prioridad-se-configura`

Dice lo que alguien puede hacer al terminar. **Descartado:** `los-catalogos-se-configuran` (solo existe un catálogo) y `la-prioridad-es-un-catalogo` (describe la capa técnica).

### 2. Valores de fábrica: Baja, Media, Alta, Crítica

Cuatro niveles. "Normal" deja de existir como nombre: los tickets que la tenían pasan a Media. **Descartado:** conservar Baja, Normal, Alta (era lo recomendado), y Baja, Normal, Alta, Urgente.

### 3. Migración: columna nueva, se llena y se quita la vieja

`priority_id` se crea, se llena desde el texto (`low` → Baja, `normal` → Media, `high` → Alta) y después se eliminan la columna `priority` y `ck_ticket__priority`. Es la **primera excepción** a "el motor solo crea lo que falta y nunca borra ni renombra" (`base-de-datos.md`, sección 11) y queda escrita como excepción de este change. Cierra la primera pregunta abierta de la 0022. **Descartado:** dejar la columna vieja sin uso para siempre, y no migrar por no haber instalaciones publicadas.

### 4. Un valor de fábrica nuevo cuyo nombre ya usa el cliente no se crea

Manda el valor del cliente; el servidor lo deja dicho en su registro. Cierra la segunda pregunta abierta de la 0022. **Descartado:** crearlo con el sufijo del paquete, como los roles de fábrica (deja un casi duplicado a la vista), y ligar el valor del cliente al de fábrica.

### 5. Predeterminada de fábrica: Media, y el cliente la cambia

Siempre hay exactamente una. Quien puede modificar el catálogo marca otra, activa, como predeterminada. **Descartado:** fija de fábrica, y sin predeterminada (obligaría a elegir prioridad en cada alta).

### 6. Cada prioridad lleva un tono que el cliente elige

Campo propio del catálogo Prioridad, con los cinco tonos que ya existen. De fábrica: Baja información, Media neutro, Alta atención, Crítica urgente. **Descartado:** tono solo en los de fábrica, y sin color.

### 7. Elegir no pide permiso sobre el catálogo; administrarlo, sí

Quien puede levantar o modificar tickets recibe los valores activos para elegir, sin la vista del catálogo, como las cuentas asignables. Técnico de sistemas y Solicitante no traen permisos sobre Prioridad: la pantalla la ve el administrador o el rol al que él la conceda. **Descartado:** que el Técnico la vea o la administre de fábrica, y que elegir pida "Ver" el catálogo.

### 8. Desactivar y reactivar los cubre "Modificar"

Sin permiso nuevo. **Descartado:** un quinto permiso "Desactivar", que adelanta el permiso por acción de negocio de la entrega 0.5.

### 9. El orden se cambia con Subir y Bajar

Botones en la lista del catálogo; la posición no se ve como número. **Descartado:** arrastrar y soltar (pide además una alternativa de teclado) y un campo numérico (renumerar a mano, con empates).

### 10. Los catálogos van en un grupo "Catálogos" dentro de su módulo

El documento declara que es catálogo y la navegación lo separa. **Descartado:** junto a los demás documentos, y una sección general de la instalación.

### 11. El nombre de una prioridad admite hasta 60 caracteres

Cada catálogo futuro declara el suyo. **Descartado:** 100 y 200.

### 12. Se construye solo lo que la prioridad usa

Campo de referencia dentro del mismo paquete, desactivar, nombre único, valores de fábrica, posición manual y predeterminado. **Descartado:** construir ya el orden alfabético y la referencia entre paquetes, probados solo con paquetes de prueba.

### 13. Los valores de fábrica nacen en español, y se guarda si el cliente los renombró

Mostrarlos en el idioma del usuario es del `0-4-1`; aquí queda el dato que lo permite. **Descartado:** no guardar la marca y deducirla después comparando nombres.

### 14. La prioridad se elige en una lista desplegable

En el orden del catálogo. El buscador de la 0022, punto 1, llega con el primer catálogo largo. **Descartado:** buscador desde ahora, y lista corta con buscador sobre un umbral.

### 15. Enviar el campo viejo `priority` se rechaza

Como cualquier campo desconocido. La 0.1 no se ha publicado. **Descartado:** aceptar el texto viejo un tiempo.

### 16. Las veintiséis propuestas de construcción del agente, autorizadas

Las autorizó David De Leon (DataDave-Dev) el 2026-12-04, todas como se propusieron, en una ronda de cuatro preguntas (propuestas 1 a 9, 10 a 16, 17 a 19 y 20 a 26), después de escribir este documento y antes de escribir código.

1. **Nombres en la declaración.** `Catalog = true` y `NameMaxLength` en `[Document]`; `Reference = "<documento>"` en `[Field]`, en un campo cuyo nombre termina en `_id`; y un atributo de clase `[FactoryValue("<clave>", "<nombre>")]`, repetible, con `Default = true` en uno y los valores de sus campos propios.
2. **Qué pone el motor en un catálogo.** Un campo `name` ("Nombre"), obligatorio, que el paquete no declara; y las columnas `is_active` (`boolean NOT NULL DEFAULT true`), `position` (`integer NOT NULL`), `is_default` (`boolean NOT NULL DEFAULT false`), `origin` (`text`, vacío en los valores del cliente) e `is_renamed` (`boolean NOT NULL DEFAULT false`).
3. **Todo catálogo de este change lleva orden manual y predeterminado.** El motor no ofrece todavía apagar ninguno de los dos; se vuelven opcionales con el primer catálogo que no los quiera (entrega 0.4).
4. **Cómo se compara el nombre.** Se guarda sin espacios al inicio ni al final y con cada corrida de espacios interiores reducida a uno; la unicidad es un índice único `uq_<tabla>__name` sobre `lower(name)`. Los acentos sí distinguen: "Critica" y "Crítica" son dos nombres.
5. **La unicidad es de todo el catálogo, no por empresa**, mientras los catálogos sean compartidos (`0022`, punto 8). Se revisa en la entrega 0.2.
6. **Uno solo predeterminado** lo garantiza un índice único parcial, `uq_<tabla>__is_default … WHERE is_default`.
7. **Origen de un valor de fábrica:** `<paquete>.<documento>.<clave>` (`itdesk.priority.low`). Un valor cuyo origen ya existe no se vuelve a crear ni a escribir, esté como esté.
8. **Claves, orden y tonos de fábrica de Prioridad:** `low` Baja (`info`), `medium` Media (`neutral`, predeterminada), `high` Alta (`warning`), `critical` Crítica (`danger`), en ese orden, de menor a mayor.
9. **El tono lo declara el catálogo.** `Tone = "<campo>"` en `[Document]` nombra el campo de opción cuyo valor es el tono de cada valor; el motor lo entrega junto al nombre donde se muestre la referencia. Prioridad declara un campo `tone` ("Tono"), obligatorio, con los cinco tonos y `neutral` por omisión.
10. **Rutas de la API.**
    - `GET /api/docs/{key}/fields/{field}/values` (los valores que acepta un campo de referencia)
    - `POST /api/docs/{key}/{id}/deactivate`
    - `POST /api/docs/{key}/{id}/activate`
    - `POST /api/docs/{key}/{id}/make-default`
    - `POST /api/docs/{key}/{id}/move` (con la dirección: arriba o abajo)
11. **Las acciones dicen qué versión leyeron**, como toda edición, y suben la versión del valor.
12. **Códigos de rechazo nuevos:** `name_taken`, `is_default` (desactivar el predeterminado), `inactive` (marcar predeterminado un valor inactivo, o apuntar a uno inactivo) y `not_found_reference` (apuntar a un identificador que no es de ese catálogo).
13. **Qué queda en la bitácora.** Desactivar, reactivar, marcar predeterminado y mover son ediciones (`update`) con los campos `is_active`, `is_default` y `position`. Marcar un predeterminado deja dos renglones (el que deja de serlo y el nuevo); mover deja dos (los dos valores que cambian de lugar).
14. **Un valor nuevo nace activo, al final del orden y no predeterminado.** No se captura ni se acepta otra cosa al darlo de alta.
15. **Un registro conserva una referencia a un valor desactivado.** Editar el registro sin tocar ese campo se guarda; cambiarlo a otro valor inactivo se rechaza. El control muestra el valor inactivo marcado como tal, además de los activos.
16. **Un campo de referencia obligatorio que llega vacío queda con el predeterminado**, en el alta y al editar, como hoy un campo con valor por omisión.
17. **`priority_id` es `uuid NOT NULL`**, con `fk_ticket__priority_id` hacia `itdesk.priority (id)` e `ix_ticket__priority_id`. Se vuelve obligatorio después de llenarlo.
18. **Cómo declara el paquete lo que reemplaza.** `Replaces = "<campo viejo>"` en el `[Field]` de referencia y `Replaces = "<valor viejo>"` en cada `[FactoryValue]` (`low`, `normal`, `high`; Crítica no reemplaza a nadie). Un registro cuyo texto viejo no corresponde a ningún valor queda con el predeterminado. El motor solo elimina una columna nombrada así, y solo después de comprobar que ningún registro quedó sin referencia.
19. **La migración corre al arrancar, una vez, en una transacción** y bajo el mismo candado de aviso con que se siembran los roles: crear el catálogo y sus valores, agregar y llenar la columna, hacerla obligatoria, eliminar la vieja. Si algo falla, no queda nada a medias y el servidor no arranca.
20. **La lista de un catálogo** muestra todos los valores, activos e inactivos, en su orden y no por fecha; los inactivos con la etiqueta "Inactivo". El nombre del grupo en la navegación es "Catálogos".
21. **Permisos de un catálogo:** los mismos cuatro de todo documento (ver, dar de alta, modificar, ver historial). "Ver" se ofrece sin el alcance "solo los propios", que en un catálogo no significa nada.
22. **Un catálogo no declara estados, comentarios ni adjuntos**; una declaración que los mezcle no carga.
23. **Decisión de proyecto:** escribir una decisión nueva en `documents/decisiones/` que complemente la 0022 con lo que vale para todos los módulos (las dos preguntas que tenía abiertas, la excepción de la columna reemplazada, que elegir no pide permiso), al cerrar el change. Su número se toma contra `origin/main` en ese momento.

24. **Textos de la pantalla.** Botones "Subir", "Bajar", "Desactivar", "Reactivar" y "Marcar como predeterminado"; etiquetas "Inactivo" y "Predeterminado"; nombre del documento "Prioridad", plural "Prioridades", línea "Qué tan pronto hay que atender un ticket." e icono `flag`; rechazo "Ya existe un valor con ese nombre."; y en el detalle del predeterminado, "Para desactivarlo, marca antes otro valor como predeterminado.". Viven en el servidor o en `messages.ts` como los demás de hoy, y pasan a traducción en el `0-4-1`.
25. **Desactivar no pide confirmación**, porque se deshace con "Reactivar".
26. **Dónde van las acciones.** Subir y Bajar en cada renglón de la lista; Desactivar, Reactivar y Marcar como predeterminado en el detalle del valor, junto a Editar, como las acciones de estado del `0-3-1`.

### 17. Tres detalles de la forma de la API, autorizados durante la construcción

David De Leon (DataDave-Dev), 2026-12-04, a pregunta del agente al escribir las rutas. Los tres siguen lo que el motor ya hace:

1. **Rechazo de una acción completa.** Desactivar el predeterminado, o marcar como predeterminado un valor inactivo, responde `409` con el código `is_default` o `inactive`, como hoy `final`. Descartado: `422` con lista de campos.
2. **Un campo de referencia viaja en el registro como objeto** `{ id, name, tone }` (`tone` nulo cuando el catálogo no declara tono), como hoy una cuenta va como `{ id, name }`. Al enviar, va solo el identificador, como texto.
3. **`GET /api/docs/{key}/fields/{field}/values`** entrega por valor solo `{ id, name, tone, isDefault }`.

### 18. La siembra queda en la bitácora, y cómo se leen las acciones en el historial

David De Leon (DataDave-Dev), 2026-12-04, a pregunta del agente: el agente había supuesto lo primero al construir y lo sometió a decisión.

1. **Cada valor de fábrica deja su alta en la bitácora al crearse, sin cuenta.** El historial de un valor empieza siempre con su alta, y se ve cuándo lo trajo una actualización. Consecuencia: la bitácora de una instalación nueva abre con los renglones de los valores de fábrica. Descartado: no registrarlos, como los roles de fábrica.
2. **En el historial, las acciones se leen** "Activo", "Predeterminado" y "Lugar"; los dos primeros con "Sí" y "No", el lugar con su número. Los textos viven en el servidor, como las demás etiquetas, hasta el change `0-4-1`. Descartado: dejar el nombre interno del campo y el valor crudo.

### 19. Textos de la interfaz que faltaban, autorizados durante la construcción

David De Leon (DataDave-Dev), 2026-12-04, a pregunta del agente antes de escribir la interfaz. Completan la decisión 16.24.

- Botones de orden, para lector de pantalla: "Subir {nombre}" y "Bajar {nombre}". Encabezado de su columna: "Orden".
- Anuncios: "{nombre} subió al lugar {n}.", "{nombre} bajó al lugar {n}.", "{nombre} se desactivó.", "{nombre} se reactivó.", "{nombre} es ahora el predeterminado."
- Valor desactivado en la lista desplegable: "{nombre} (inactivo)".
- Valores que no cargan: "No se pudieron cargar los valores.", con el "Reintentar" que ya existe.
- Rechazos: `inactive` en un campo, "Ese valor está desactivado. Elige otro."; `not_found_reference`, "Ese valor no existe en el catálogo."; `is_default` al desactivar, "Para desactivarlo, marca antes otro valor como predeterminado."; `inactive` al marcar predeterminado, "Un valor desactivado no puede ser el predeterminado. Reactívalo antes."

### 20. La prueba de navegador y la pista del editor de roles

David De Leon (DataDave-Dev), 2026-12-04, respondiendo preguntas con opciones durante la construcción.

- **En la prueba de navegador, el ticket con la prioridad nueva lo levanta el administrador**, con la sesión de `ticket.spec.ts`, sin entradas nuevas (issue #35). Que un solicitante sin permiso sobre el catálogo puede elegir el valor lo cubren las pruebas del servidor. Descartado: comprobarlo en `ticket-conversation.spec.ts` (corre antes y no ve la prioridad nueva) y una entrada más de sesión (acerca el e2e al límite de diez entradas por minuto).
- **En el editor de roles, un catálogo no lleva pista bajo sus acciones.** La pista de los demás documentos habla de "los propios", que en un catálogo no existen; marcar una acción marca ver "Todos". Descartado: tres textos nuevos ("… exige poder ver.").

### 21. Los hallazgos de las revisiones independientes

David De Leon (DataDave-Dev), 2026-12-04, uno por uno, respondiendo preguntas con opciones. La lista completa, con lo decidido de cada hallazgo, está en `tasks.md`, "Hallazgos de las revisiones". Lo que cambia algo decidido antes o fija una regla nueva:

- **Un alta de valor que envía `is_default`, `position` o `is_active` se rechaza** como campo desconocido y no guarda nada (H3). Así se lee la decisión 16.14; el escenario de `specs/catalogos` que decía que se guardaba queda corregido. Descartado: ignorarlos y guardar.
- **El historial de un campo retirado se lee con lo que el paquete declara** (H5): la etiqueta del campo de referencia que lo reemplaza y, para cada texto viejo, el nombre de fábrica del valor que lo reemplaza. Descartado: dejarlo crudo y decirlo en las notas del release.
- **Sin predeterminado a la vista, un campo de referencia obligatorio sin valor se rechaza con `required`**, tras reintentar una vez (H2). *(El "reintentar una vez" quedó superado el mismo día por la decisión 22, R7: se espera a quien esté cambiando el predeterminado.)*
- **El nombre de un valor se guarda en NFC y no admite caracteres de control ni de formato** (H10), como el nombre de un rol.
- **La lista de un catálogo y los valores para elegir se entregan sin tope** (H17). Descartado: un tope propio y dejar el de 100.
- **Un documento que ya tiene registros no se convierte en catálogo**: su paquete no se carga y el registro del servidor lo dice (H18). Descartado: convertirlos por fecha de alta.
- **Un documento mal declarado que no es catálogo ni lleva referencias vuelve a impedir el arranque** (H23), como antes de este change.
- **El formulario no se guarda mientras un campo de referencia, también el opcional, no pudo cargar sus valores** (H14).
- **`GET /api/meta/{key}` no entrega `replaces`; `reference` se queda** (H8). Al aplicarlo chocó con `specs/motor-de-documentos` ("la descripción SHALL decir de cada campo de referencia a qué catálogo apunta"); David De Leon decidió el mismo día que manda la spec.
- **Un valor de fábrica omitido por nombre repetido se reintenta en cada arranque** (H13, aceptado): aparece si el cliente libera el nombre. Descartado: ligar el origen al valor del cliente (reabre la decisión 4) y una tabla del núcleo con los omitidos.

### 22. Lo decidido tras la revisión de las correcciones

David De Leon (DataDave-Dev), 2026-12-04, respondiendo uno por uno los doce hallazgos (R1 a R12 en `tasks.md`). Todos se corrigen. Lo que cambia una regla:

- **El arranque pide a la base solo lo que falta** (R1): sin nada que cambiar no toma ninguna tabla. Salvo el catálogo con un valor de fábrica omitido por nombre repetido (H13), que la siembra toma en cada arranque.
- **Un paquete que depende de uno que la instalación deja fuera tampoco se carga** (R2).
- **El nombre de un valor no admite lo que no se ve** (R3): control, formato, selectores de variación, rellenos y no-caracteres (un separador de línea o de párrafo cuenta como espacio; siguen pasando uso privado y no asignados), **incluidos ZWJ y ZWNJ**. Se descartó permitir esos dos: dos nombres que se ven iguales nunca conviven. Un nombre en persa con ZWNJ, un emoji compuesto o un emoji escrito con selector de variación (❤️, ⚠️, ✔️) no se acepta; sin selector (😀, ⭐) sí. Límite conocido, en el backlog 0.1 (lo del selector lo decidió el mismo día, hallazgo A3).
- **Un alta sin valor en una referencia obligatoria espera a quien esté cambiando el predeterminado** (R7), en vez de reintentar. Se descartó reintentar varias veces.
- **Una referencia que deja de ser obligatoria deja de serlo también en la base** (R8).
- **Lo que un arranque dice que hizo se escribe después de confirmar** (R12).
- **El candado de la siembra se queda, solo cuando hay un valor que crear** (R6): la R1 lo volvió necesario. Lo propuso el agente al aplicar R1 y R6 juntas; David De Leon lo confirmó el mismo día.

### 23. Lo decidido tras la cuarta revisión

David De Leon (DataDave-Dev), 2026-12-04, sobre los hallazgos B1 a B6 y P1 a P8 de `tasks.md`. Todos se corrigen.

- **El nombre de cada llave foránea tiene que caber en 63 caracteres** (B1), y se valida en la declaración. Se descartó buscar la restricción por su columna y dejar que la base corte el nombre.
- **Enviar un formulario mientras cargan los valores de una referencia dice "Cargando valores…"** (B5), además de marcar ocupado el botón.
- **Los documentos dicen lo que el código hace** (P1 a P8): se corrigieron los textos, sin cambiar código.

## Risks / Trade-offs

- **[La migración borra una columna y no tiene vuelta atrás]** → corre en una sola transacción; solo elimina tras comprobar que todo registro tiene referencia; se prueba contra Postgres real con una base creada por el código anterior; va en las notas del release 0.1 que antes de actualizar se respalda la base.
- **[Dos servidores arrancan a la vez durante la migración]** → mismo candado de aviso que los roles de fábrica. Supuesto, sin verificar hasta la prueba de la tarea 5.
- **[Renombrar "Normal" a "Media" sorprende a quien ya usa una instalación de desarrollo]** → decidido así (decisión 2); va en las notas del release.
- **[Renombrar un valor cambia cómo se ven los tickets históricos]** → aceptado en la 0022, consecuencias; la bitácora guarda el identificador, no el texto.
- **[La ruta de valores entrega datos del catálogo a quien no lo ve]** → entrega solo identificador, nombre, tono y si es el predeterminado (decisión 17) de los valores activos, y solo a quien puede dar de alta o modificar el documento que los usa; escenarios negativos en las specs y revisión de seguridad independiente.
- **[El motor aprende a eliminar columnas]** → solo la que una declaración nombra como reemplazada; ningún otro cambio de declaración borra nada. Queda como excepción escrita en `base-de-datos.md`.
- **[La prioridad pierde su valor por omisión en la base]** → la pone el motor en cada alta; un `INSERT` hecho a mano sin prioridad falla, que es lo correcto con una columna obligatoria.
- **[Las pruebas de navegador están a una entrada del freno del servidor]** (issue #35) → el recorrido nuevo reutiliza la sesión de `ticket.spec.ts`; no agrega entradas.

## Migration Plan

1. Respaldar la base (a mano; el respaldo automático es de la entrega 0.7).
2. Arrancar el servidor nuevo: crea `itdesk.priority` con sus cuatro valores, agrega y llena `itdesk.ticket.priority_id`, la hace obligatoria y elimina `priority` con su restricción. Todo o nada.
3. **Vuelta atrás:** restaurar el respaldo y arrancar el servidor anterior. El servidor anterior no sirve contra una base ya migrada. **Supuesto, sin verificar:** volvería a crear la columna `priority` con su valor por omisión, porque el motor agrega lo que falta, y fallaría al levantar un ticket por no llenar `priority_id`, que es obligatoria.
4. Quien use la API a mano cambia `priority` por `priority_id`.

## Propuestas del agente, por autorizar

Ninguna. Las veintiséis quedaron autorizadas el 2026-12-04 (decisión 16).

## Open Questions

Ninguna.
