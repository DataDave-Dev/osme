# OSME — convenciones de base de datos

Fecha: 2026-11-27 · Estado: **decidido**, todas las reglas autorizadas el 2026-11-27 · Relacionado: [arquitectura](arquitectura.md), [decisión 0019](../decisiones/0019-convenciones-de-base-de-datos.md)

Todo lo aquí escrito está decidido por DataDave-Dev. La marca **[D]** señala una decisión explícita; ya no quedan propuestas pendientes (autorizadas el 2026-11-27).

Estas reglas valen para el núcleo, los módulos oficiales, las localizaciones y las extensiones. Casi ninguna tabla se escribe a mano: el motor de documentos las crea a partir de la declaración, y es el motor quien aplica estas reglas. Un paquete que necesite una tabla propia fuera del motor las sigue igual.

## 1. Esquemas

Cada paquete tiene su propio esquema de PostgreSQL. **El esquema es el prefijo**: las tablas no repiten el nombre del módulo. **[D]**

| Tipo de paquete | Esquema | Ejemplos |
|---|---|---|
| Núcleo | `core` | `core.company` |
| Módulo oficial | nombre del módulo | `itdesk`, `inventory`, `sales`, `accounting` |
| Localización | `l10n_` + código de país ISO en minúsculas | `l10n_mx` |
| Extensión | `x_` + autor + `_` + nombre | `x_acme_whatsapp` |

- El prefijo `x_` impide que una extensión ocupe el nombre de un módulo oficial futuro o choque con otra extensión. **[D]**
- El esquema `public` no se usa. **[D]**
- El nombre del esquema se fija al crear el paquete y no cambia nunca. **[D]**

## 2. Nombres

- Inglés, minúsculas, palabras separadas por guion bajo (`snake_case`). **[D]**
- Tablas en **singular**, igual que el documento declarado: `Ticket` → `ticket`. **[D]**
- Máximo 63 caracteres (límite de PostgreSQL). **[D]**
- Sin palabras reservadas de SQL: `user_account`, no `user`; `sales_order`, no `order`. **[D]**
- Sin abreviaturas, salvo las de uso universal (`id`, `url`, `sku`). **[D]**
- Tabla hija de un documento: `<padre>_<hijo>`: `sales_order_line`. **[D]** (Hasta el change 0-3-3 el ejemplo era también `ticket_comment`; los comentarios son del núcleo, `core.comment`: David De Leon, 2026-12-02.)
- Tabla de relación muchos a muchos: `<a>_<b>` en orden alfabético: `asset_license`. **[D]**

```
core.company            itdesk.ticket             inventory.warehouse
core.branch             sales.sales_order_line    inventory.stock_move
core.user_account       itdesk.asset              l10n_mx.cfdi
```

## 3. Identificadores

- Toda tabla tiene una llave primaria `id` de tipo `uuid`, generada por el servidor como **UUID versión 7** (ordenable por fecha). **[D]**
- El identificador nunca se muestra al usuario como número de documento; para eso está el folio (sección 8). **[D]**
- Quien llama a la API no puede fijar el `id`. **[D]**

## 4. Columnas fijas

Toda tabla de documento lleva estas columnas, las declare o no el módulo. Las pone el motor. **[D]**

| Columna | Tipo | Para qué |
|---|---|---|
| `id` | `uuid` | Llave primaria |
| `company_id` | `uuid`, opcional | Empresa dueña del registro. Vacío en catálogos compartidos entre empresas |
| `created_at` | `timestamptz` | Cuándo se creó |
| `created_by` | `uuid` | Qué usuario lo creó |
| `updated_at` | `timestamptz` | Última modificación |
| `updated_by` | `uuid` | Qué usuario lo modificó |
| `version` | `integer` | Sube en cada edición; detecta dos ediciones simultáneas |
| `custom` | `jsonb` | Campos personalizados del cliente |

Columnas que el motor agrega solo si el documento las declara **[D]**:

| Columna | Cuándo |
|---|---|
| `is_active` | Catálogos que se desactivan en vez de borrarse |
| `status` | Documentos con estados |
| `doc_number` | Documentos con folio |

Columnas que el motor pone a todo documento declarado catálogo (change 0-3-2, [decisión 0022](../decisiones/0022-catalogos-configurables.md)). Ningún campo declarado de un catálogo puede llevar estos nombres; `name` lo pone el motor, como el campo "Nombre" del catálogo (`is_active` está además reservado en todo documento):

| Columna | Tipo | Para qué |
|---|---|---|
| `name` | `text NOT NULL` | Nombre del valor, en forma NFC y sin caracteres de control, de formato, selectores de variación, rellenos ni no-caracteres. No se repite en el catálogo sin distinguir mayúsculas: índice único `uq_<tabla>__name` sobre `lower(name)` |
| `is_active` | `boolean NOT NULL DEFAULT true` | Falso en un valor desactivado: sigue en los registros que lo usan y deja de ofrecerse |
| `position` | `integer NOT NULL` | Lugar del valor en el orden manual del catálogo |
| `is_default` | `boolean NOT NULL DEFAULT false` | El predeterminado. A lo más uno: índice único parcial `uq_<tabla>__is_default` |
| `origin` | `text`, opcional | En un valor de fábrica, `<paquete>.<documento>.<clave>`. Vacío en los que agregó el cliente |
| `is_renamed` | `boolean NOT NULL DEFAULT false` | Si el cliente cambió el nombre de un valor de fábrica |

El detalle de cada cambio (qué campo, valor anterior y nuevo) no va en estas columnas: va en la bitácora de cambios del núcleo (sección "La bitácora de cambios").

Desde el change 0-3-1 ([decisión 0039](../decisiones/0039-edicion-bitacora-y-estados.md)):

- `version` sube en uno con cada edición que cambia algo, y quien edita dice qué versión leyó: si ya no es la vigente, no se guarda nada.
- `status` lo agrega el motor a todo documento que declara estados, como `text NOT NULL` con el estado inicial como valor por omisión. **No lleva restricción `CHECK`**: los estados serán un catálogo que el cliente amplía (entrega 0.5); las transiciones las hace cumplir el motor. Ningún campo declarado puede llamarse `status`, `is_active` ni `doc_number`.

## 5. Columnas declaradas

| Qué | Regla | |
|---|---|---|
| Llave foránea | `<tabla_destino>_id`: `company_id`, `assignee_id` cuando el nombre de rol aclara | **[D]** |
| Sí/no | Prefijo `is_` o `has_`: `is_active`, `has_warranty` | **[D]** |
| Fecha y hora | Sufijo `_at`, tipo `timestamptz`, siempre en UTC. La zona horaria se aplica al mostrar | **[D]** |
| Solo fecha | Sufijo `_on`, tipo `date`: `due_on`, `warranty_ends_on` | **[D]** |
| Dinero | `numeric(19,4)`, nunca punto flotante, siempre junto a su `currency_code` | **[D]** |
| Cantidades | `numeric(19,6)` | **[D]** |
| Texto | `text`; la longitud máxima la valida el motor según la declaración | **[D]** |
| Opciones y estados | `text` con valores en minúsculas y guion bajo (`in_progress`), no tipos `enum` de PostgreSQL, porque el cliente podrá agregar estados | **[D]** |

## 6. Relaciones

- **Dentro del mismo paquete**: llave foránea real. **[D]**
- **Hacia el núcleo** (`core.company`, `core.user_account`, etc.): llave foránea real. El núcleo está siempre instalado. **[D]**
- **Entre paquetes distintos**: se guarda solo el identificador, **sin llave foránea**. Lo valida el sistema a través del servicio público del otro paquete. Así un módulo se instala y desinstala sin que la base lo impida. **[D]**

Una referencia entre paquetes se declara en el documento indicando a qué documento apunta (`products.item`), para que el motor sepa validarla y la pantalla sepa dibujar el buscador. Si el paquete destino no está instalado, el campo no se ofrece. **[D]**

Toda llave foránea lleva índice. **[D]**

**Campo que apunta a una cuenta** (change 0-3-1, [decisión 0039](../decisiones/0039-edicion-bitacora-y-estados.md)): un documento puede declarar un campo cuyo valor es una cuenta. Su nombre termina en `_id` (`assignee_id`), su columna es `uuid` y lleva llave foránea real e índice hacia `core.user_account`, como toda referencia al núcleo. El motor solo acepta cuentas de persona, activas, que pueden modificar ese documento (nunca la cuenta de sistema); lo ya guardado no se toca si la cuenta deja de cumplirlo. Todo registro nace con el campo vacío.

## 7. Eliminar

Cada documento declara su regla. **[D]**

| Regla | Qué pasa | Para qué |
|---|---|---|
| Desactivar | `is_active` pasa a falso; el registro sigue y deja de ofrecerse | Catálogos: artículos, clientes, categorías |
| Cancelar | El estado pasa a cancelado; el registro nunca se borra | Documentos con valor legal o contable: facturas, pólizas |
| Borrar | Se elimina el renglón | Borradores y datos sin consecuencia |

Desde el change 0-3-2, "desactivar" está construida para los catálogos: un valor desactivado se reactiva, el predeterminado no se desactiva, y la API de un catálogo no ofrece borrar. "Cancelar" y "borrar" siguen sin construir.

En los tres casos la bitácora guarda quién y cuándo. Si un documento no declara regla, vale la más segura: desactivar. **[D]**

## 8. Folios

El número visible de un documento (`142`, `A-1057`) lo da un **servicio de folios del núcleo**, no cada módulo. **[D]**

- Series configurables por empresa y sucursal: prefijo, consecutivo, reinicio anual.
- El documento declara que usa folio; la empresa configura su serie.
- Consecutivos sin huecos donde la ley lo pida.
- Se guarda en la columna `doc_number`.

El servicio se construye en el primer change que lo necesite. **[D]**

## 9. Restricciones e índices **[D]**

| Qué | Nombre |
|---|---|
| Llave primaria | `pk_<tabla>` |
| Llave foránea | `fk_<tabla>__<columna>` |
| Único | `uq_<tabla>__<columnas>` |
| Comprobación | `ck_<tabla>__<regla>` |
| Índice | `ix_<tabla>__<columnas>` |
| Disparador | `tg_<tabla>__<regla>` |

- El prefijo `tg_` nació con el primer disparador del proyecto, en el change 0-3-1; lo autorizó David De Leon (DataDave-Dev) el 2026-12-01.
- En tablas por empresa, `company_id` va primero en los índices de búsqueda.
- La unicidad de un dato de negocio (un folio, un código) se define **por empresa**, no global.

## 10. Empresa **[D]**

Cada documento declara su alcance (ver [decisión 0008](../decisiones/0008-multi-empresa.md)):

- **Por empresa**: `company_id` obligatorio. El motor lo filtra en toda consulta; ningún módulo escribe ese filtro.
- **Compartido**: `company_id` vacío; visible para todas las empresas de la instalación.

## 11. Cambios de estructura **[D]**

- Cada paquete trae sus migraciones, numeradas, y solo tocan su propio esquema.
- El núcleo registra cuáles se aplicaron a cada paquete.
- Mientras no existan migraciones versionadas (ver change 0-1-1), el motor solo crea lo que falta y nunca borra ni renombra.
- **Única excepción** (change 0-3-2): un campo de referencia puede declarar que reemplaza a una columna de opción anterior. El motor no comprueba que esa columna fuera de opción: reemplaza la que tenga ese nombre, siempre que no sea una de las suyas. Al arrancar, y en una sola transacción, el motor crea la columna nueva, la llena desde el texto de la vieja según lo que cada valor de fábrica dice reemplazar, la hace obligatoria si el campo lo es y elimina la columna vieja con su restricción. Un registro cuyo texto no corresponde a ningún valor de fábrica queda con el predeterminado del catálogo. Si aun así un registro queda sin valor, no se cambia nada y el servidor no arranca. Una columna fija, reservada o de catálogo no puede ser la reemplazada. No hay vuelta atrás sin un respaldo.
- Desinstalar un paquete elimina su esquema completo, previa confirmación y respaldo.

## 12. Ejemplo

Lo que el motor crea para el ticket y para su catálogo de prioridades en una base nueva (change 0-3-2), con las llaves foráneas hacia el núcleo del change 0-2-1 y la solución, la cuenta asignada y el estado del change 0-3-1. Las columnas van en el orden en que el motor las crea:

```sql
CREATE SCHEMA IF NOT EXISTS itdesk;

CREATE TABLE itdesk.priority (
    id          uuid        NOT NULL,
    company_id  uuid,
    created_at  timestamptz NOT NULL,
    created_by  uuid,
    updated_at  timestamptz NOT NULL,
    updated_by  uuid,
    version     integer     NOT NULL DEFAULT 1,
    custom      jsonb       NOT NULL DEFAULT '{}',
    name        text        NOT NULL,
    tone        text        NOT NULL DEFAULT 'neutral',
    is_active   boolean     NOT NULL DEFAULT true,
    position    integer     NOT NULL,
    is_default  boolean     NOT NULL DEFAULT false,
    origin      text,
    is_renamed  boolean     NOT NULL DEFAULT false,
    CONSTRAINT pk_priority PRIMARY KEY (id),
    CONSTRAINT ck_priority__tone CHECK (tone IN ('neutral', 'info', 'success', 'warning', 'danger')),
    CONSTRAINT fk_priority__company_id FOREIGN KEY (company_id) REFERENCES core.company (id),
    CONSTRAINT fk_priority__created_by FOREIGN KEY (created_by) REFERENCES core.user_account (id),
    CONSTRAINT fk_priority__updated_by FOREIGN KEY (updated_by) REFERENCES core.user_account (id)
);

CREATE INDEX ix_priority__company_id ON itdesk.priority (company_id);
CREATE INDEX ix_priority__created_by ON itdesk.priority (created_by);
CREATE INDEX ix_priority__updated_by ON itdesk.priority (updated_by);
CREATE UNIQUE INDEX uq_priority__name ON itdesk.priority (lower(name));
CREATE UNIQUE INDEX uq_priority__is_default ON itdesk.priority (is_default) WHERE is_default;

CREATE TABLE itdesk.ticket (
    id          uuid        NOT NULL,
    company_id  uuid,
    created_at  timestamptz NOT NULL,
    created_by  uuid,
    updated_at  timestamptz NOT NULL,
    updated_by  uuid,
    version     integer     NOT NULL DEFAULT 1,
    custom      jsonb       NOT NULL DEFAULT '{}',
    title       text        NOT NULL,
    description text,
    priority_id uuid        NOT NULL,
    solution    text,
    assignee_id uuid,
    status      text        NOT NULL DEFAULT 'open',
    CONSTRAINT pk_ticket PRIMARY KEY (id),
    CONSTRAINT fk_ticket__company_id FOREIGN KEY (company_id) REFERENCES core.company (id),
    CONSTRAINT fk_ticket__created_by FOREIGN KEY (created_by) REFERENCES core.user_account (id),
    CONSTRAINT fk_ticket__updated_by FOREIGN KEY (updated_by) REFERENCES core.user_account (id),
    CONSTRAINT fk_ticket__assignee_id FOREIGN KEY (assignee_id) REFERENCES core.user_account (id),
    CONSTRAINT fk_ticket__priority_id FOREIGN KEY (priority_id) REFERENCES itdesk.priority (id)
);

CREATE INDEX ix_ticket__company_id ON itdesk.ticket (company_id);
CREATE INDEX ix_ticket__created_by ON itdesk.ticket (created_by);
CREATE INDEX ix_ticket__updated_by ON itdesk.ticket (updated_by);
CREATE INDEX ix_ticket__assignee_id ON itdesk.ticket (assignee_id);
CREATE INDEX ix_ticket__priority_id ON itdesk.ticket (priority_id);
```

En una base anterior al change 0-3-2, el ticket tenía `priority text NOT NULL DEFAULT 'normal'` con `ck_ticket__priority`: al arrancar, el motor agrega `priority_id`, la llena desde ese texto, la hace obligatoria y elimina la columna vieja con su restricción (sección 11).

Desde el change 0-2-1, `company_id`, `created_by` y `updated_by` llevan llave foránea hacia `core.company` y `core.user_account`, cada una con su índice, y el motor los llena en cada alta con la empresa y la cuenta de la sesión. Una tabla creada antes las gana al arrancar. Las tres columnas siguen sin ser obligatorias: los registros que dejó el change 0-1-1 no tienen autor ni empresa y se conservan así.

## La cuenta de sistema en `core.user_account`

Desde el change 0-2-2 ([decisión 0029](../decisiones/0029-cuenta-de-sistema.md)):

- `is_system`, booleano, falso de fábrica, marca la cuenta de sistema. Hay una sola, con el usuario `system`, y la crea el servidor al arrancar. Que sea una sola lo garantiza el índice único parcial `uq_user_account__is_system` (`ON core.user_account (is_system) WHERE is_system`).
- `given_name` y `first_surname` dejan de ser obligatorios en la columna: la cuenta de sistema no guarda nombre de persona. Para las cuentas de persona los sigue exigiendo la restricción `ck_user_account__person_name`: `CHECK (is_system OR (given_name IS NOT NULL AND first_surname IS NOT NULL))`.
- La cuenta de sistema nace con `created_by` y `updated_by` vacíos: nadie la creó. La empresa y la cuenta personal que crea el alta inicial la llevan a ella en esas dos columnas.
- `core.user_account` sigue sin `company_id`: es de la instalación, no de una empresa.
- Una base creada por el change 0-2-1 gana la columna, la restricción y el índice al arrancar.

## Nombres de fábrica en `core.role`

Desde el change 0-4-1 ([decisión 0043](../decisiones/0043-traducciones-y-celular.md)):

- `is_renamed`, `boolean NOT NULL DEFAULT false`, dice si el cliente cambió el nombre de un rol de fábrica. Es la misma columna que el motor pone a los valores de un catálogo.
- La base guarda en `name` el texto en español con que nació el rol. Mientras `is_renamed` sea falso, el servidor entrega el nombre traducido según `origin`; cuando es verdadero, entrega `name` tal cual en todos los idiomas.
- Un rol sin `origin` es del cliente: su `is_renamed` se queda en falso y su nombre nunca se traduce.
- Una base anterior gana la columna al arrancar, después de cargar los paquetes. En ese momento, y una sola vez, queda en verdadero la de los roles de fábrica cuyo nombre ya era distinto del que declara su paquete, y la de los roles de un paquete que no está cargado.

## La bitácora de cambios

Desde el change 0-3-1 ([decisión 0039](../decisiones/0039-edicion-bitacora-y-estados.md); [decisión 0034](../decisiones/0034-alcance-de-ti-interno-tras-el-catalogo.md), punto 19). Es una tabla del núcleo escrita a mano, no un documento declarado: nadie la edita por la API.

```sql
CREATE TABLE core.change_log (
    id              uuid        NOT NULL,
    occurred_at     timestamptz NOT NULL,
    user_account_id uuid,
    company_id      uuid,
    document_key    text        NOT NULL,
    record_id       uuid        NOT NULL,
    action          text        NOT NULL,
    changes         jsonb       NOT NULL,
    CONSTRAINT pk_change_log PRIMARY KEY (id),
    CONSTRAINT ck_change_log__action CHECK (action IN ('create', 'update', 'comment', 'attach', 'detach')),
    CONSTRAINT fk_change_log__user_account_id FOREIGN KEY (user_account_id) REFERENCES core.user_account (id),
    CONSTRAINT fk_change_log__company_id FOREIGN KEY (company_id) REFERENCES core.company (id)
);

CREATE INDEX ix_change_log__document_key_record_id ON core.change_log (document_key, record_id);
CREATE INDEX ix_change_log__occurred_at ON core.change_log (occurred_at);
CREATE INDEX ix_change_log__user_account_id ON core.change_log (user_account_id);
CREATE INDEX ix_change_log__company_id ON core.change_log (company_id);
```

- **Un renglón por alta o edición**, guardado en la misma transacción que el registro. `changes` es una lista de `{"field", "old", "new"}` con solo los campos que cambiaron y sus valores completos.
- **Desde el change 0-3-3, también un renglón por comentario (`comment`), por adjunto (`attach`) y por adjunto quitado (`detach`)** ([decisión 0041](../decisiones/0041-comentarios-y-adjuntos.md)). Guardan el hecho, nunca el texto. `changes` lleva un solo elemento: para `comment`, el campo `comment` y como valor nuevo `internal` o `public`; para `attach`, el campo `attachment` con el nombre del archivo en `new` y su tamaño en `size`; para `detach`, el nombre en `old`. El elemento del archivo de una nota interna lleva además `"internal": true`. Una instalación anterior gana la restricción nueva al arrancar.
- `document_key` es el documento de algún paquete (`itdesk.ticket`) y `record_id` su registro: van sin llave foránea, como toda referencia entre paquetes.
- No lleva las columnas fijas de la sección 4: no es un documento, y un renglón no se edita nunca.
- **Solo admite inserciones.** Dos disparadores, `tg_change_log__no_update_delete` y `tg_change_log__no_truncate`, hacen fallar todo `UPDATE`, `DELETE` y `TRUNCATE`, también del usuario con que se conecta el servidor. Límite conocido: el dueño de la tabla puede quitarlos a propósito.
- Sus índices no llevan `company_id` al frente: la bitácora se consulta de toda la instalación, no por empresa (David De Leon, 2026-12-01). Se revisa en la entrega 0.2, con varias empresas.
- Sin retención: la tabla solo crece. Se mide en la entrega 0.5.

## Comentarios y adjuntos

Desde el change 0-3-3 ([decisión 0041](../decisiones/0041-comentarios-y-adjuntos.md)). Son dos tablas del núcleo escritas a mano, como la bitácora: guardan la conversación de un registro de cualquier documento que declare que la admite.

```sql
CREATE TABLE core.comment (
    id           uuid        NOT NULL,
    document_key text        NOT NULL,
    record_id    uuid        NOT NULL,
    company_id   uuid,
    body         text,
    is_internal  boolean     NOT NULL DEFAULT false,
    created_at   timestamptz NOT NULL,
    created_by   uuid        NOT NULL,
    CONSTRAINT pk_comment PRIMARY KEY (id),
    CONSTRAINT fk_comment__company_id FOREIGN KEY (company_id) REFERENCES core.company (id),
    CONSTRAINT fk_comment__created_by FOREIGN KEY (created_by) REFERENCES core.user_account (id)
);

CREATE INDEX ix_comment__document_key_record_id ON core.comment (document_key, record_id);
CREATE INDEX ix_comment__company_id ON core.comment (company_id);
CREATE INDEX ix_comment__created_by ON core.comment (created_by);

CREATE TABLE core.attachment (
    id            uuid        NOT NULL,
    document_key  text        NOT NULL,
    record_id     uuid        NOT NULL,
    comment_id    uuid,
    company_id    uuid,
    original_name text        NOT NULL,
    content_type  text        NOT NULL,
    size_bytes    bigint      NOT NULL,
    sha256        text        NOT NULL,
    is_pending    boolean     NOT NULL DEFAULT false,
    created_at    timestamptz NOT NULL,
    created_by    uuid        NOT NULL,
    removed_at    timestamptz,
    removed_by    uuid,
    CONSTRAINT pk_attachment PRIMARY KEY (id),
    CONSTRAINT fk_attachment__comment_id FOREIGN KEY (comment_id) REFERENCES core.comment (id),
    CONSTRAINT fk_attachment__company_id FOREIGN KEY (company_id) REFERENCES core.company (id),
    CONSTRAINT fk_attachment__created_by FOREIGN KEY (created_by) REFERENCES core.user_account (id),
    CONSTRAINT fk_attachment__removed_by FOREIGN KEY (removed_by) REFERENCES core.user_account (id)
);

CREATE INDEX ix_attachment__document_key_record_id ON core.attachment (document_key, record_id);
CREATE INDEX ix_attachment__comment_id ON core.attachment (comment_id);
CREATE INDEX ix_attachment__company_id ON core.attachment (company_id);
CREATE INDEX ix_attachment__created_by ON core.attachment (created_by);
CREATE INDEX ix_attachment__removed_by ON core.attachment (removed_by);
```

- `document_key` y `record_id` apuntan al registro de algún paquete, sin llave foránea, como en la bitácora.
- No llevan las columnas fijas de la sección 4: no son documentos. Un comentario no se edita; de un adjunto solo cambia que deja de esperar o que se quita.
- **`core.comment` solo admite inserciones.** Dos disparadores, `tg_comment__no_update_delete` y `tg_comment__no_truncate`, hacen fallar todo `UPDATE`, `DELETE` y `TRUNCATE`, también del servidor. Mismo límite conocido que la bitácora.
- `body` va vacío en un comentario que solo lleva adjuntos.
- `comment_id` va vacío en un archivo del registro mismo, y mientras el archivo espera su comentario (`is_pending`). Lo que espera más de 24 horas se borra, renglón y archivo.
- **El archivo no está en la base:** está en `<carpeta de datos>/attachments/<id del adjunto>`, sin extensión. `original_name` es como lo llamó quien lo subió; `content_type`, el que corresponde a su extensión; `sha256`, la huella de su contenido.
- **El renglón de un adjunto quitado se conserva**, con `removed_at` y `removed_by`; su archivo se borra del disco. Un registro admite 100 renglones en total, quitados incluidos: al llegar a ellos no recibe más archivos.
- **Al arrancar, el servidor borra de esa carpeta lo que ningún renglón vigente nombra**, salvo que la tabla esté vacía: una base que no conoce ningún adjunto no es la de esa carpeta, o es nueva. Lo que estaba llegando cuando un servidor se detuvo (`incoming-*`) se borra siempre.
- Sus índices no llevan `company_id` al frente, como los de la bitácora. Se revisa en la entrega 0.2.

