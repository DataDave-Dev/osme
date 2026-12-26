# OSME — guía de interfaz

Fecha: 2026-11-29 · Estado: **decidido** · Relacionado: [arquitectura](arquitectura.md), [decisión 0024](../decisiones/0024-lenguaje-visual.md), [decisión 0025](../decisiones/0025-esquinas-redondeadas.md), [decisión 0026](../decisiones/0026-aprovechar-el-ancho.md), [decisión 0027](../decisiones/0027-entrada-con-logo-de-modulo.md), [decisión 0030](../decisiones/0030-alta-inicial-por-pasos.md), [decisión 0031](../decisiones/0031-mitad-petroleo-de-las-pantallas-sin-sesion.md), [decisión 0032](../decisiones/0032-sistema-de-componentes.md), [decisión 0033](../decisiones/0033-campos-obligatorios.md), [decisión 0041](../decisiones/0041-comentarios-y-adjuntos.md)

Esta guía vale para el núcleo, los módulos oficiales, las localizaciones y las extensiones. Casi ninguna pantalla se escribe a mano: las dibuja la interfaz a partir de la declaración de cada documento, y es la interfaz quien aplica esta guía. Una pantalla propia del núcleo (entrada, usuarios, roles) la sigue igual.

La interfaz se arma con un **sistema de componentes** ([decisión 0032](../decisiones/0032-sistema-de-componentes.md), David De Leon, 2026-11-29), que reemplazó al lenguaje "Institucional" de la decisión 0024 en color, forma y estructura. Los valores exactos de color y los detalles que el agente eligió al construir los autorizó David De Leon el 2026-11-30 (decisión 0032, "Propuestas del agente, autorizadas").

## 1. Principios **[D]**

- **Lo importante se ve de un vistazo.** Cada pieza dice qué es, en qué estado está y qué hay que hacer.
- **Moderna y robusta.** Densidad media, jerarquía clara, una acción principal por pantalla.
- **La marca identifica; el estado informa.** Petróleo y turquesa son la marca. Verde, ámbar, rojo y azul significan siempre lo mismo y no se usan para adornar.
- **El color nunca va solo.** Todo estado lleva su palabra y una marca o un icono.
- **Registros y edición no comparten pantalla.** La lista lleva a otra pantalla para crear o editar; nunca se edita junto a la lista.
- **Las altas con varias decisiones van por pasos**, con una revisión antes de crear.
- **El módulo no diseña.** Un módulo declara sus documentos y lo que significan (nombre, plural, para qué sirven, icono, tono de cada opción); la navegación, los colores y los componentes son los mismos para todos.
- **Nada de terceros.** La interfaz no pide tipografías, iconos ni scripts a otro servidor: todo viaja con la aplicación.

## 2. Color

**Marca y neutros.** Los valores de marca y los neutros son **[D]**.

| Uso | Valor |
|---|---|
| Petróleo (marca): botón principal, opción actual, cuadro del icono de pantalla, enlaces | `#074D63` |
| Petróleo oscuro: barra superior, títulos | `#04323f` |
| Turquesa (marca): contorno de foco, iniciales de la cuenta, pasos hechos | `#1DA6A5` |
| Turquesa oscuro: rótulos pequeños sobre claro | `#0b6463` |
| Tinte turquesa: cuadro del icono de la lista vacía | `#e3f4f4` |
| Texto | `#10262e` |
| Texto secundario | `#33505a` |
| Texto de apoyo y rótulos | `#5b727b` |
| Borde de campo | `#7d939c` |
| Línea de tarjeta | `#dfe6e9` |
| Línea entre renglones | `#e6ecee` |
| Fondo de página y encabezado de tabla | `#f3f6f7` |
| Superficie | `#ffffff` |
| Texto secundario sobre petróleo | `#d3e6eb` |

**Estado.** Los cuatro significados y sus valores son **[D]**.

| Significado | Para qué | Color | Tinte | Línea |
|---|---|---|---|---|
| Bien | Resuelto, activo, guardado | `#17794a` | `#e5f5ec` | `#a9dcc0` |
| Atención | En espera, por vencer, temporal, no encontrado | `#8a5a00` | `#fff3d1` | `#f1cf78` |
| Urgente | Vencido, error, bloqueado, acción que quita acceso | `#b42318` | `#fde9e7` | `#f3b4ad` |
| Información | Nuevo, aviso, ayuda | `#1b5aa8` | `#e6f0fb` | `#a9c8ee` |

- Un estado se pinta con su color sobre su tinte, con su línea de borde. Lo que no tiene significado va en neutro.
- El texto blanco va sobre petróleo, nunca sobre turquesa: no alcanza el contraste mínimo. Sobre turquesa el texto es petróleo oscuro.
- Los colores de estado no distinguen categorías (módulos, tipos, equipos): solo dicen estado.
- Solo tema claro. La interfaz no sigue el tema oscuro del sistema operativo.

## 3. Tipografía **[D]**

- **Public Sans**, pesos 400 a 800, incluida en el repositorio y servida por el propio servidor, con las fuentes del sistema como respaldo. Su licencia (SIL Open Font License 1.1) se conserva junto a los archivos.
- Tamaños: texto 14 px; ayudas y avisos 13 a 13,5 px; rótulos en mayúsculas 11 a 12 px con peso 700; título de pantalla 24 px en peso 800; título de tarjeta 14 a 15 px en peso 700.
- Las cifras de fechas y cantidades usan números tabulares.

## 4. Forma e iconos **[D]**

- **Tres radios**: 6 px en etiquetas, 8 px en controles (campos, botones, opciones de la barra lateral) y 12 px en tarjetas. Sin píldoras: una etiqueta es un rectángulo.
- **Dos sombras**: una mínima en tarjetas y botones, y una mayor en lo que flota sobre la página (menús, paneles de las pantallas sin sesión). Sin degradados.
- Solo se redondea lo que flota. La barra superior y la barra lateral van de borde a borde y siguen rectas.
- Bordes de 1 px; 2 px solo en un campo con error.
- Controles de formulario y botones de pantalla de al menos 44 px de alto. La barra superior y la barra lateral usan 36 y 40 px; en pantalla de celular (`< 768 px`) también ellas, el selector de idioma y las acciones de un renglón llegan a 44 px (change `0-4-1`).
- **Movimiento** (pedido por David De Leon el 2026-11-29): nada salta. Lo que llega a la pantalla aparece subiendo un poco (la pantalla, cada parte suya cuando llegan sus datos, los avisos, el paso siguiente de un alta); los menús caen desde donde cuelgan; la barra lateral se desliza hacia la izquierda al ocultarse y la pantalla ocupa su lugar; botones, opciones, renglones y campos cambian de color sin golpe. Todo dura menos de un cuarto de segundo. **Quien pidió menos movimiento a su sistema recibe la versión suave, no una pantalla inmóvil** (David De Leon, 2026-11-29): nada viaja, sube ni se desliza; lo que llega aparece con un fundido, la barra lateral está o no está, y la barra de carga no viaja sino que llena su riel y late. Los cambios de color siguen siendo suaves. Duraciones y curvas, **[D]**.
- **Iconos: Lucide** (licencia ISC), empaquetado con la interfaz. De un solo trazo, de 14 a 22 px según dónde van, y siempre ocultos para lectores de pantalla: el texto de al lado dice lo mismo.
- **El hexágono del logo**, dibujado en líneas detrás de la mitad petróleo de las tres pantallas sin sesión ([decisión 0031](../decisiones/0031-mitad-petroleo-de-las-pantallas-sin-sesion.md)), es el único adorno de la interfaz.

## 5. Estructura de una pantalla con sesión **[D]**

```
+--------------------------------------------------------------------+
| logo  Módulo  [=]  [ Buscar opción ]            Empresa | (AD) Cuenta v |
+----------------------+---------------------------------------------+
| MÓDULO             v | Módulo › Opción                             |
|  [i] Opción actual   | [icono] Título de pantalla   [ Acción principal ] |
|  [i] Otra opción     |         Para qué sirve                      |
| ACCESO             v |                                             |
|  [i] Usuarios        | Contenido: tarjeta con tabla, formulario    |
|  [i] Roles           | o detalle                                   |
|  [i] Ajustes         |                                             |
+----------------------+---------------------------------------------+
```

- **Barra superior.** Petróleo oscuro, a todo lo ancho. De izquierda a derecha: el logo (el del módulo donde se está, o el de OSME), el nombre del módulo actual, el botón que oculta y muestra la barra lateral, el buscador de opciones, el nombre de la empresa y la cuenta. No hay botón para cambiar de módulo mientras solo exista uno. En pantalla angosta (`< 768 px`) oculta el buscador, la empresa y el nombre junto a las iniciales, manteniendo el botón de menú después del logo/módulo y la cuenta a la derecha, en un solo renglón: si no cabe, se recorta el nombre del módulo. El nombre de la cuenta se oculta solo a la vista; el lector de pantalla lo sigue oyendo en su botón.
- **Buscador de opciones.** Filtra las opciones de la barra lateral por nombre mientras se escribe, sin distinguir mayúsculas ni acentos. Mientras hay algo escrito, la barra lateral se muestra aunque esté oculta. En móvil (`< 768 px`) vive dentro del cajón de navegación.
- **Cuenta.** Las iniciales y el nombre abren un menú con el nombre completo, el usuario, el selector de idioma (`Español` / `English`), "Cambiar contraseña" y "Salir". Se cierra con Escape y al elegir idioma, y entonces el cursor vuelve a su botón; también al hacer clic fuera y al salir de él con Tab, y entonces el cursor sigue a donde iba. El menú "Más" de la lista de Usuarios hace lo mismo con Tab.
- **Barra lateral.** Clara, de 244 px. Las opciones se agrupan por módulo; cada grupo lleva el nombre del módulo como rótulo y se pliega y despliega. Cada opción lleva su icono: el que declara el documento, o el de la pantalla del núcleo. La opción actual va rellena en petróleo con texto blanco; es lo único relleno de la barra. Solo aparecen las opciones que la cuenta puede ver; un grupo sin opciones visibles no aparece. En pantalla angosta (`< 768 px`) empieza oculta y abre como cajón lateral desde la izquierda, con fondo atenuado, el buscador arriba y el cursor puesto en él. Mientras está abierto, el teclado y el lector de pantalla no salen de él y la pantalla de atrás no se desplaza. Se cierra al elegir una opción, con su botón de cerrar, al tocar fuera, con Escape y con "atrás" del navegador, que no cambia de pantalla; al cerrarse, el cursor vuelve al control que lo abrió y la búsqueda se borra. Desde 768 px va siempre a la izquierda del contenido, también en una tableta en vertical; una tabla que no cabe se desplaza dentro de su tarjeta y la página no (David De Leon, 2026-12-26).
- **Migas de pan.** Sobre el título, en texto de apoyo: módulo y opción; al crear, también "Nuevo". Dentro de un registro, la opción es un enlace a su lista y ya no se marca como la página actual. No repiten la empresa, que ya está en la barra superior.
- **Encabezado de pantalla.** Igual en todas: un cuadro petróleo con el icono, el título, una línea que dice para qué sirve (cuando el documento la declara) y, a la derecha, las acciones con la principal al final. En la lista de un documento el título es su nombre en plural.
- **Contenido.** Usa todo el ancho disponible, sin ancho máximo ([decisión 0026](../decisiones/0026-aprovechar-el-ancho.md)).
- **Formularios y detalle.** En dos columnas a partir de 720 px de área de contenido, nunca más de dos. En un formulario comparten renglón los campos cortos; textos largos, listas de opciones, avisos, pasos y botones ocupan el ancho completo. En el detalle van dos datos por renglón y un texto largo ocupa el renglón completo.
- **Al enviar.** El control desde el que se envía lleva `aria-disabled` y no `disabled`, que le quitaría el cursor; el segundo envío lo detiene el código. Ninguna petición espera más de 30 segundos, o 5 minutos al subir un archivo; si lo que se cortó era un guardado, el aviso dice que puede que sí se haya guardado (issues #32 y #36, David De Leon, 2026-12-26).

**El detalle de un registro y sus acciones** (change `0-3-1`, [decisión 0039](../decisiones/0039-edicion-bitacora-y-estados.md)). El encabezado lleva, después de "Volver a la lista": "Editar", que abre el formulario en su propia pantalla; "Asignar" y "Tomar" por cada campo que apunta a una cuenta; y un botón por cada transición permitida desde el estado actual, con la primera declarada como acción principal, al final. Solo se ofrecen a quien puede modificar el documento, y ninguna en un registro en estado final. Cuando una acción necesita un dato (el campo que exige el estado al que se pasa, o a quién se asigna) aparece un formulario sobre los datos del registro y las demás acciones esperan. El estado se ve siempre como etiqueta con su tono entre los datos, también el neutro. Lo que una acción pide toma el cursor; al cancelar o al aceptarse el cambio el cursor vuelve al título del registro, y el cambio se anuncia a un lector de pantalla. Si otra persona cambió el registro, un aviso ámbar lo dice y ofrece recargar. Debajo de los datos va el historial, como Actividad, solo para quien tiene el permiso de verlo. Estado y cuenta asignada no son controles del formulario de edición.

**La Bitácora** es una pantalla del núcleo, en el grupo Acceso: filtros por documento y por días (Desde, Hasta) en una tarjeta, la tabla con los 100 cambios más recientes y, para quien tiene el permiso, "Exportar CSV" y "Exportar Excel" (la principal) en el encabezado. El libro de Excel lleva una franja petróleo oscuro con el logo de donde se exporta, el título, los filtros y la fecha; encabezados de tabla en petróleo con letra blanca, filas alternas en el gris de página, y la fecha como fecha.

**Lo que declara un módulo de un documento** para que se reconozca, todo opcional: su nombre en plural, una línea que dice para qué sirve, su icono (por nombre en el juego de iconos) y, de cada campo de opciones, el tono de cada opción: neutro, información, bien, atención o urgente. Sin plural se usa el nombre; sin línea no hay línea; sin icono, o con un nombre que el juego no tiene, va el icono genérico; una opción sin tono se muestra como texto.

Las pantallas sin sesión (entrada, alta inicial, cambio de contraseña obligatorio) no llevan barra lateral ni encabezado: van en dos mitades de 42 % y 58 %, sin franja entre ellas ([decisión 0027](../decisiones/0027-entrada-con-logo-de-modulo.md), DataDave-Dev, 2026-11-28, y [decisión 0031](../decisiones/0031-mitad-petroleo-de-las-pantallas-sin-sesion.md), que quitó la franja turquesa de 4 px y cambió la proporción de 45 % y 55 %).

- **Mitad petróleo, a la izquierda.** De fondo, el hexágono del logo dibujado en líneas. Arriba el logo del módulo, a 280 px (TI interno, fijo por ahora; el de OSME si el módulo no trae logo). Al centro el rótulo "Empresa" y el nombre de la empresa en 32 px, cuando ya existe. Abajo, sobre una línea, "OSME · LGPL-3.0-or-later". Solo la entrada agrega, bajo la empresa, una línea turquesa corta y el texto de bienvenida.
- **Mitad clara, a la derecha.** El formulario centrado en vertical y, abajo, la nota de conexión cifrada (o Salir, en el cambio obligatorio de contraseña). En la entrada el formulario va dentro de un panel de 460 px con el rótulo del módulo, el título, una línea petróleo de 2 px bajo él, el botón a todo el ancho del panel y un control para mostrar la contraseña dentro de su campo. Entre la contraseña y el botón va la casilla "Recordar mi usuario", desmarcada la primera vez: al entrar con ella marcada, ese navegador recuerda el usuario tal como lo conoce el servidor (nunca la contraseña) y la entrada abre con él puesto y el cursor en la contraseña; mientras la entrada viaja la casilla no se puede cambiar (change `0-2-4`, David De Leon, 2026-11-28 y 2026-11-30). El cambio de contraseña no lleva panel. Los paneles de estas pantallas flotan sobre la página, con la sombra de lo que flota.
- **El alta inicial va por pasos** ([decisión 0030](../decisiones/0030-alta-inicial-por-pasos.md)). La mitad petróleo lleva, en lugar de la empresa, el rótulo "Primer arranque", el título "Pon en marcha tu instalación" y la lista de los cuatro pasos (Empresa, Tu cuenta, Acceso, Revisar), con el actual marcado y los ya hechos con una palomita y lo que se escribió. La mitad clara dice "Paso n de 4" con una barra de avance, el título del paso y el formulario en un panel con Anterior y Siguiente al pie; "Crear empresa y entrar" solo está en la revisión. Siguiente no avanza si falta un obligatorio del paso; Anterior no exige nada ([decisión 0033](../decisiones/0033-campos-obligatorios.md)).
- **En pantalla angosta** (en estas pantallas, hasta 820 px) la mitad petróleo pasa arriba como una franja con el logo y el nombre de la empresa, y nada más; no se muestra el hexágono ni, en el alta inicial, la lista de pasos. Junto a "Paso n de 4", un texto que solo oye el lector de pantalla dice el paso actual y los ya completados.
- **Selector de idioma** (change `0-4-1`). Arriba a la derecha de la mitad clara, dos botones, `Español` y `English`, con el activo relleno en petróleo. Cambia los textos en el acto sin borrar lo escrito, y ese navegador recuerda la elección. La primera vez manda el idioma del navegador, y español si no es ninguno de los dos ([decisión 0043](../decisiones/0043-traducciones-y-celular.md)).
- **Forma y piezas: las del sistema** ([decisión 0032](../decisiones/0032-sistema-de-componentes.md)). Estas pantallas conservan su composición y el tamaño de sus títulos (28 px en la entrada, 36 px en el alta inicial), y toman del sistema los radios, la sombra, los campos, los botones, los avisos y los iconos.

## 6. Componentes

Los construidos son **[D]**, en su forma general y en el detalle que lista la decisión 0032. Los marcados *(no construido)* solo están descritos: llegan con la función que los necesite.

| Componente | Cómo es |
|---|---|
| Botón principal | Fondo y borde petróleo, texto blanco, peso 700, con su icono delante cuando crea algo. Uno por pantalla |
| Botón secundario | Fondo blanco, borde gris, texto petróleo, peso 600 |
| Botón de peligro | Fondo blanco, borde y texto rojos, peso 700; al pasar el cursor, tinte rojo |
| Campo | Borde `#7d939c`, fondo blanco, 44 px de alto, etiqueta encima en peso 600; el error va debajo en rojo y marca el campo con borde de 2 px. Si falta un obligatorio al avanzar o guardar, nada se envía: cada vacío queda marcado con "Este dato es obligatorio.", el cursor va al primero y la marca se quita en cuanto el campo tiene algo y, con la última, el aviso del formulario; el botón sigue activo. Solo se exige lo que tiene control, y una lista obligatoria sin valor por omisión arranca con su primera opción ([decisión 0033](../decisiones/0033-campos-obligatorios.md) y sus precisiones) |
| Etiqueta de campo | La etiqueta con su marca: asterisco en el rojo de peligro junto a la del obligatorio, oculto al lector de pantalla, que lo oye en el control; "(opcional)" en gris junto a la del que puede quedar vacío. Sin leyenda y sin la palabra "obligatorio". La entrada frena igual y no lleva asteriscos, pero su control también lo dice al lector. Una sola pieza para los formularios escritos a mano y los del motor de documentos |
| Tarjeta | Fondo blanco, línea `#dfe6e9`, esquina de 12 px, sombra mínima. Su título, cuando lo lleva, va arriba sobre una línea |
| Formulario | En una tarjeta, con sus botones en una franja gris al pie |
| Tabla | En una tarjeta. Encabezado claro con rótulos pequeños en mayúsculas; renglones de 52 px separados por una línea; el primer dato, en peso 600, es el enlace al registro. En pantalla angosta (`< 768 px`) cada renglón pasa a tarjeta apilada: el primer dato arriba sobre una línea, debajo cada valor junto al rótulo de su columna, y al pie, a todo el ancho, las acciones o "Subir" y "Bajar" |
| Campo de fecha | Entrada de texto en el formato del idioma (`dd/mm/aaaa` en español, `mm/dd/aaaa` en inglés), que se enseña en gris mientras está vacía, y botón que abre un calendario flotante traducido al idioma activo (meses, días de la semana, Hoy y Limpiar). Al abrirse, el cursor va al día elegido o a hoy; las flechas mueven por días y semanas, Inicio y Fin a los extremos de la semana, Re Pág y Av Pág por meses, Enter elige y Escape cierra. Cada día se anuncia con su fecha completa. No se sale de la ventana, y en celular mide lo que su campo, con días de 44 px de alto. Una fecha que no existe o que no cabe en el rango se queda escrita, con el motivo debajo, y no filtra; Limpiar también la borra (change `0-4-1`) |
| Etiqueta de estado | Rectángulo de 6 px de esquina con el color de su significado, su tinte y su línea, y delante un punto o un icono. Sin significado, neutra |
| Aviso | Renglón con el icono y el color de su significado: verde para lo hecho, ámbar para lo que no se encuentra o no se puede, rojo para lo que falló o hay que corregir, azul para lo que solo se informa |
| Lista vacía | Tarjeta alta con el icono del documento en un cuadro turquesa claro, lo que falta y el botón para crear el primero |
| Encabezado de pantalla | Cuadro petróleo con icono, título, línea de propósito y acciones (sección 5) |
| Menú | Tarjeta que flota, con la sombra mayor; una acción por renglón de 44 px |
| Iniciales | Círculo turquesa con las dos primeras letras del nombre, en petróleo oscuro |
| Reglas de un campo | Lista fija bajo el campo; se marcan al cumplirse y, al guardar, las que el servidor rechaza quedan en rojo |
| Acción con efecto | Renglón con el nombre y una línea que explica qué pasa, y el botón al lado |
| Pasos | Indicador de flechas que encajan una en la siguiente: la punta de cada paso entra en la muesca del que sigue (David De Leon, 2026-11-29). El paso actual va relleno en petróleo, los ya hechos en tinte turquesa con su número relleno, y los que faltan en gris. Anterior y Siguiente; revisión antes de crear |
| Indicador *(no construido)* | Tarjeta con un rótulo, una cifra grande en peso 800, una línea que la explica y un icono; toma el color de atención o urgente solo cuando lo que cuenta lo pide |
| Actividad | Línea de tiempo, lo más reciente arriba: un círculo turquesa claro con icono por movimiento, quién, qué y cuándo, y debajo cada campo que cambió con su valor de antes y el de ahora. Construida en el change `0-3-1` para el historial de un registro. Desde el `0-3-3` lleva además los comentarios, mezclados por fecha: cada uno en su propio recuadro, con quién, cuándo, su texto tal como se escribió (nunca como formato ni enlace) y sus archivos. El recuadro hace de movimiento: el renglón "Comentario" de la bitácora no se dibuja ahí. La sección se titula "Conversación" donde el documento admite comentarios e "Historial" donde no ([decisión 0041](../decisiones/0041-comentarios-y-adjuntos.md)) |
| Nota interna | El recuadro de un comentario con fondo ámbar tenue y la etiqueta de atención con un candado y las palabras "Nota interna"; el candado no se anuncia al lector de pantalla, las palabras sí. Solo la recibe quien ve todos los registros del documento |
| Caja de comentar | Sobre la línea de tiempo, porque lo más reciente va arriba: área de texto con su nombre, "Adjuntar", la casilla "Nota interna" para quien ve todos los registros, y el botón "Comentar" al final. Sin texto y sin archivos no envía nada, lo dice junto a la caja y deja el cursor en el área; lo que el servidor rechaza se lee ahí mismo y lo escrito se conserva; con un archivo todavía subiendo no envía y dice que se espere; al publicar queda vacía y lo anuncia, y el mismo aviso dos veces seguidas es uno nuevo cada vez. Al abrirse muestra los archivos que la cuenta había dejado en espera. No aparece sin el permiso de comentar ni en un registro en estado final |
| Adjuntos | Tarjeta "Adjuntos" bajo los datos del registro: un renglón por archivo con su nombre, que lo descarga, su tamaño, quién y cuándo, y "Quitar" solo donde el servidor dice que esa cuenta puede. Donde hubo uno que se quitó, "Adjunto quitado", quién y cuándo, sin descarga. "Adjuntar" sube cada archivo al elegirlo: mientras sube lo dice, y uno rechazado queda nombrado con el motivo sin perder los demás; uno de más de 10 MB no se envía. Tras "Quitar", el cursor queda en el renglón "Adjunto quitado". La lista y la conversación conservan lo que muestran mientras llega su recarga, sin aviso de carga ni salto. Los archivos de un comentario van dentro de su recuadro; los elegidos en la caja esperan ahí, con "Quitar", hasta que se publica |
| Grupo "Catálogos" | En la barra lateral, dentro del grupo de un módulo y después de sus documentos de trabajo: un título pequeño "Catálogos" y, debajo, los catálogos que la cuenta puede ver. Sin catálogos a la vista, el título no aparece. Construido en el change `0-3-2` |
| Pantalla de un catálogo | La tabla de siempre, con todos los valores en el orden del catálogo y no por fecha. Junto al nombre, las etiquetas neutras "Predeterminado" e "Inactivo", en palabras. Para quien puede modificarlo, una columna "Orden" con "Subir" y "Bajar" (flecha y palabra), que no se ofrecen en el primero ni en el último; al mover, la lista se reordena sin recargar, el cursor sigue en el botón usado (o pasa a su contrario cuando el usado deja de ofrecerse, al llegar al primero o al último lugar) y el resultado se anuncia. El detalle de un valor ofrece "Desactivar", "Reactivar" y "Marcar como predeterminado" según el caso, nunca borrar; en el predeterminado dice por qué no se desactiva |
| Valor con tono | El valor de un campo de referencia se ve por su nombre: como etiqueta de estado de su tono, con el punto delante, cuando el tono dice algo; como texto cuando es neutro o el catálogo no declara tono. Nunca el identificador. En un formulario se elige en una lista desplegable con los valores activos; el que el registro ya tenía y está desactivado va marcado "(inactivo)" |
| Medidor de tiempo *(no construido)* | Cifra y barra que se llena; en rojo cuando se pasa del plazo |
| Vistas y filtros *(no construido)* | Pestañas con conteo sobre la tabla, y una barra con búsqueda y filtros |
| Paginación *(no construido)* | Pie de tabla con "Mostrando n a m de total" y Anterior / Siguiente |

## 7. Marca **[D]**

- Los logos viven en `brand/` y forman parte de la interfaz. No se deforman ni se recolorean.
- Sobre fondo petróleo se usa una variante con las letras en blanco, que conserva el color de acento.
- Lo que se exporta a Excel lleva el logo de donde se exporta: el del módulo, o el de OSME en las pantallas del núcleo (David De Leon, 2026-12-01). Va como PNG generado del SVG, sin deformarlo, y guardado junto a él en `brand/`.

## 8. Lo que queda para después **[D]**

| Qué | Dónde |
|---|---|
| Indicadores, medidor de tiempo, vistas, filtros y paginación | con la función que los necesite; su forma está en la sección 6 |
| Tema oscuro | sin fecha; se diseña antes de construirlo |

## 9. Lo que se decidió después de la maqueta **[D]**

La maqueta dejó ocho puntos sin decidir. DataDave-Dev respondió siete el 2026-11-27, con opciones a la vista.

- **Logo del encabezado: el del módulo donde se está.** En las pantallas del núcleo (usuarios, roles, ajustes) y cuando el módulo no trae logo, va el de OSME. **Descartado: siempre el de OSME**, que era lo recomendado.
- **Bajo el nombre de la empresa va el nombre visible del módulo actual;** en pantallas del núcleo, nada. *Desde la [decisión 0032](../decisiones/0032-sistema-de-componentes.md) el módulo va junto al logo y la empresa a la derecha de la barra superior.* **Descartado: dejar solo la empresa**, que era lo recomendado.
- **La barra lateral mide 260 px y un botón del encabezado la oculta y la muestra.** *Desde la decisión 0032 mide 244 px (propuesta por autorizar).* **Descartado: siempre visible** y **240 px.**
- **La interfaz recuerda en ese navegador qué grupos quedaron plegados y si la barra está oculta.** No se guarda en el servidor ni viaja a otros equipos. **Descartado: no recordarlo** y **guardarlo con la cuenta.**
- **Cada paquete trae su logo y el servidor lo sirve.** Dos SVG con nombre fijo en la carpeta del paquete, `logo.svg` (fondo claro) y `logo-dark.svg` (fondo oscuro), entregados por `GET /api/packages/{nombre}/logo` y `/logo-dark`, sin pedir sesión desde la [decisión 0027](../decisiones/0027-entrada-con-logo-de-modulo.md) (antes, solo con sesión), como imagen y con una política de contenido que impide scripts. Sin archivo responde no encontrado y la interfaz usa el logo de OSME. Los logos de OSME van compilados con la interfaz. **Descartado: logos de módulos compilados en la interfaz por nombre**, que dejaría sin logo a las extensiones.
- **Las listas van planas en el change `0-2-1`.** Agrupar y filtrar se diseña para todos los documentos en un change propio. **Descartado: agrupar solo usuarios y roles** y **todo como en la maqueta.**
- **Solo entran los textos que vienen de las specs;** las frases de ayuda que redactó quien dibujó la maqueta no. **Descartado: elegirlas una por una** y **usarlas todas.**
- **Las variantes de los logos para fondo oscuro se generan de los SVG de `brand/`**, cambiando el petróleo por blanco y conservando el color de acento, y se guardan junto a los originales. **Descartado: esperar archivos de quien hizo los logos.**

## 10. Referencia visual **[D]**

La maqueta vive en un lienzo privado y sus doce pantallas **no se exportan al repositorio** (DataDave-Dev, 2026-11-28; decisión 27 del `design.md` del change `0-2-1`). La referencia son esta guía y las pantallas construidas. El sistema de componentes se aprobó sobre una hoja y tres pantallas dibujadas en ese mismo lienzo (2026-11-29), que tampoco se exportan. Esta guía no tiene preguntas abiertas: las propuestas de la [decisión 0032](../decisiones/0032-sistema-de-componentes.md) se autorizaron el 2026-11-30.
