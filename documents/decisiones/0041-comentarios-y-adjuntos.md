# 0041 — Comentarios, notas internas y adjuntos como piezas del núcleo

Fecha: 2026-12-02 · Estado: decidido · Decidió: David De Leon (DataDave-Dev) · Complementa a: [0003 documentos declarados](0003-documentos-declarados.md), [0020 roles editables](0020-roles-editables.md), [0034 alcance de TI interno](0034-alcance-de-ti-interno-tras-el-catalogo.md), [0039 edición, bitácora y estados](0039-edicion-bitacora-y-estados.md) · Relacionado: [convenciones de base de datos](../arquitectura/base-de-datos.md), [guía de interfaz](../arquitectura/interfaz.md), change `0-3-3`

No reemplaza ninguna decisión anterior. Recoge, de lo decidido en el change `0-3-3`, lo que vale para todos los módulos porque lo aplica el núcleo. Las respuestas las dio David De Leon el 2026-12-01 y el 2026-12-02, respondiendo preguntas con opciones; el detalle y lo que solo vale para el ticket están en el `design.md` de ese change. Escribirla se decidió ahí (su decisión 21, punto 14).

## Decisión

1. **Un documento declara si admite comentarios y si admite adjuntos; el núcleo hace lo demás.** Son dos banderas independientes. El núcleo guarda, entrega y dibuja la conversación de cualquier documento que lo declare. El paquete no escribe tablas, rutas ni pantallas para eso.
2. **Un comentario publicado no se edita ni se borra.** Para corregir se escribe otro. La base lo hace cumplir, también al propio servidor.
3. **Una nota interna la ve y la escribe quien ve todos los registros del documento.** Para quien ve solo los propios no existe: ni en pantalla, ni en la API, ni en el historial, ni por la dirección de su adjunto. Sin permiso nuevo para ellas.
4. **Comentar es un permiso propio por documento**, que el motor genera donde el documento admite comentarios o adjuntos. No lleva alcance: vale sobre los registros que la cuenta puede ver, y cubre comentar, adjuntar y quitar lo propio. Un rol no lo guarda sin "ver".
5. **Conversación e historial van en una sola línea de tiempo.** Quien no puede ver el historial ve solo los comentarios que le tocan.
6. **Guardar un alta abre el detalle del registro creado**, en todo documento. Ahí se comenta y se adjunta; el formulario de alta no lleva archivos.
7. **En un registro en estado final no se comenta, no se adjunta y no se quita nada.**
8. **Comentar o adjuntar no cuenta como edición del registro:** no toca su versión ni su fecha de modificación.
9. **La bitácora guarda el hecho, sin el texto:** un renglón por comentario, por adjunto y por adjunto quitado, con quién, cuándo, si fue nota interna y, del adjunto, nombre y tamaño. El historial de un registro no entrega lo de una nota interna a quien no las ve; la vista Bitácora sigue mostrando todo a quien la tiene.
10. **Los adjuntos se guardan en disco**, en la carpeta de datos de la instalación, con nombre generado por el servidor y nada del nombre original; la base guarda nombre, tipo, tamaño y huella SHA-256.
11. **Qué archivos se aceptan:** hasta 10 MB; jpg, jpeg, png, gif, webp, pdf, txt, csv, log, docx, xlsx y zip; se comprueban la extensión y el contenido; nombre de hasta 255 caracteres, sin ruta, sin caracteres de control y sin los que engañan (controles de dirección, invisibles sin uso ortográfico, separadores de línea y de párrafo, caracteres "tag", media pareja suelta); los que una escritura necesita (U+200C, U+200D, U+00AD, U+200E, U+200F) se aceptan; nunca vacíos. De un docx o xlsx se recorre el índice, hasta 2 000 entradas, sin abrir nada.
12. **Una descarga es siempre un archivo genérico para guardar**, con su nombre original y con la política de contenido `sandbox`: nada de lo subido se muestra dentro de una pantalla del sistema.
13. **Topes:** un comentario admite hasta 10 000 caracteres de texto plano, y puede ir sin texto si lleva al menos un adjunto; caben 5 adjuntos por comentario y 20 por registro, contando los de notas internas y los que esperan su comentario; un registro admite 100 archivos en toda su vida, contando los quitados (no los descartados antes de publicarse ni los caducados); el detalle entrega los 200 comentarios más recientes.
14. **Un adjunto se puede quitar:** quien lo subió, mientras conserve el permiso de comentar, o quien puede modificar el registro. El archivo se borra del disco; queda quién lo quitó y cuándo, y su nombre en la bitácora.
15. **Los adjuntos de un comentario se suben antes de publicarlo y quedan en espera**, a la vista solo de quien los subió, que los recupera al volver a abrir el registro. Lo que no se publica en 24 horas se borra.
16. **La subida va por una ruta propia, un archivo por petición.** Solo esa ruta acepta más de 1 MB.

## Por qué

- Lo que necesita un módulo lo ofrece el núcleo para todos (anti-meta de la fase 0): cualquier documento gana conversación y archivos con dos banderas.
- Las reglas de quién ve una nota interna y de qué archivo se acepta son de seguridad: se escriben y se revisan una vez, no en cada paquete.
- Una conversación que se puede corregir deja de ser el registro de lo que se dijo.

## Consecuencias

- Tablas `core.comment` y `core.attachment`, y tres acciones nuevas en `core.change_log`, descritas en las convenciones de base de datos.
- El catálogo de permisos crece: "Comentar" en cada documento que admite comentarios o adjuntos.
- **Un rol de fábrica ya creado no recibe "Comentar"** (0020): en una instalación existente lo concede el administrador. Va en las notas del release 0.1.
- **La carpeta de datos es de un solo servidor a la vez:** el servidor toma `osme.lock` en ella al arrancar, y un segundo servidor sobre la misma carpeta no arranca.
- **Quien puede comentar en un registro puede agotar sus 100 archivos** subiendo y quitando; desde ahí ese registro no recibe más. Límite conocido; va al backlog 0.1.
- **La carpeta de adjuntos no entra en ningún respaldo** hasta la entrega 0.7. Va en las notas del release 0.1.
- El nombre del permiso queda fijo en el servidor, como deuda hacia el change `0-4-1`.

## Límites conocidos

- **Un módulo no puede agregar campos propios a un comentario.**
- **Sin tope de espacio ni de subidas simultáneas** por cuenta ni por instalación: quien puede levantar registros puede ocupar 200 MB por cada uno. Pendiente en el backlog de la entrega 0.1.
- **El sistema no abre ni analiza lo subido:** un zip, un docx o un PDF pueden traer contenido dañino para quien los abra en su equipo. No hay antivirus.
- **El tope de 20 adjuntos cuenta los que el solicitante no ve**, y podría delatar que existen.
- **La vista Bitácora muestra que hubo notas internas y el nombre de sus archivos**, nunca su texto. De fábrica solo la tiene el administrador.
- **La conversación se corta a 200 comentarios**; ver los anteriores espera a la paginación.
- **Al arrancar, el servidor borra de la carpeta de adjuntos lo que la base no nombra.** Si la base no conoce ningún adjunto solo borra lo que estaba llegando cuando un servidor se detuvo; pero arrancar contra un respaldo anterior borra lo subido después de él, sin vuelta atrás. Va en las notas del release 0.1.
- El dueño de la tabla puede quitar a propósito los disparadores de `core.comment`, igual que los de la bitácora (0039).

## Alternativas descartadas

Que el autor edite o borre su comentario; atar las notas internas al permiso "modificar", o adelantar el permiso por acción de negocio; que comente todo el que ve el registro, o quien modifica más el autor; dos secciones o dos pestañas para conversación e historial; un control de archivos en el formulario de alta; abrir el detalle solo en los documentos que admiten comentarios; comentar o adjuntar en estado final; guardar el texto en la bitácora, o no guardar nada; adjuntos en la base de datos; 5 MB y 25 MB; cualquier tipo salvo ejecutables; exigir UTF-8 al texto; responder la descarga con su tipo real; que un adjunto no se pueda quitar, o solo por quien modifica; notas internas sin adjuntos; subir a 10 MB el tope de toda la API; el comentario como tabla hija del documento (`ticket_comment`) o como documento con campo de referencia; agregar "Comentar" a los roles de fábrica al arrancar; fijar ahora un tope de espacio.
