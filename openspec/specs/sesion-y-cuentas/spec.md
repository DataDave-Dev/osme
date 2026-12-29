# sesion-y-cuentas Specification

## Purpose
TBD - created by archiving change c0-2-1-entrar-al-sistema. Update Purpose after archive.
## Requirements
### Requirement: Se entra con usuario y contraseña

El sistema SHALL iniciar una sesión cuando se presenten el usuario y la contraseña de una cuenta activa, sin distinguir mayúsculas de minúsculas en el usuario.

El sistema SHALL responder de la misma forma ante un usuario que no existe, una contraseña equivocada, una cuenta desactivada y una cuenta bloqueada, sin decir cuál fue el caso.

La respuesta a una entrada correcta SHALL traer el nombre de la cuenta, sus roles y sus permisos, y NO SHALL traer la contraseña ni ningún dato derivado de ella.

#### Scenario: Entrada correcta
- **WHEN** alguien escribe su usuario y su contraseña y entra
- **THEN** ve la aplicación con su nombre
- **AND** las opciones que se le ofrecen corresponden a sus roles

#### Scenario: Contraseña equivocada
- **WHEN** alguien escribe un usuario que existe con una contraseña equivocada
- **THEN** la entrada se rechaza con un mensaje que no dice si el usuario existe

#### Scenario: Usuario que no existe
- **WHEN** alguien escribe un usuario que no existe
- **THEN** recibe exactamente el mismo rechazo que con una contraseña equivocada

#### Scenario: Cuenta desactivada
- **WHEN** alguien escribe el usuario y la contraseña correctos de una cuenta desactivada
- **THEN** recibe el mismo rechazo que con una contraseña equivocada
- **AND** no se inicia ninguna sesión

### Requirement: Los intentos fallidos repetidos frenan la cuenta

El sistema SHALL, tras cinco entradas fallidas seguidas sobre una misma cuenta, rechazar toda entrada a esa cuenta durante quince minutos, aunque la contraseña sea correcta.

El sistema SHALL permitir, a quien tiene la vista Usuarios, desbloquear una cuenta antes de que pasen los quince minutos.

Una entrada correcta SHALL reiniciar la cuenta de intentos fallidos.

#### Scenario: Quinto intento fallido
- **WHEN** se falla la contraseña de una cuenta cinco veces seguidas y enseguida se escribe la correcta
- **THEN** la entrada se rechaza

#### Scenario: Pasado el tiempo de espera
- **WHEN** pasan quince minutos desde el quinto intento fallido y se escribe la contraseña correcta
- **THEN** la entrada se acepta

#### Scenario: Desbloqueo desde la pantalla de usuarios
- **WHEN** una cuenta está bloqueada y alguien con la vista Usuarios la desbloquea
- **THEN** esa cuenta puede entrar de inmediato con su contraseña correcta

#### Scenario: Intentos fallidos sin llegar a cinco
- **WHEN** se falla la contraseña cuatro veces y luego se escribe la correcta
- **THEN** la entrada se acepta
- **AND** un fallo posterior cuenta de nuevo desde uno

### Requirement: Se puede salir, y la sesión caduca sola

El sistema SHALL terminar la sesión cuando su dueño salga, y desde ese momento NO SHALL aceptar esa sesión para ninguna operación.

El sistema SHALL dar por terminada una sesión a las doce horas sin uso y, en cualquier caso, a los siete días de iniciada.

Salir SHALL terminar solo la sesión del equipo desde el que se sale.

#### Scenario: Salir
- **WHEN** alguien con sesión iniciada sale
- **THEN** ve la pantalla de entrada
- **AND** una petición hecha con la sesión anterior se rechaza por falta de sesión

#### Scenario: Sesión sin uso
- **WHEN** una sesión pasa doce horas sin ninguna petición y luego se usa
- **THEN** la petición se rechaza por falta de sesión
- **AND** la interfaz muestra la pantalla de entrada

### Requirement: La instalación decide si una cuenta puede tener varias sesiones a la vez

El sistema SHALL tener un ajuste único de la instalación, que vale para todas las cuentas en todos los módulos, y que dice si una cuenta puede tener sesión abierta en varios equipos a la vez. El cambio SHALL aplicar sin reiniciar el servidor. De fábrica SHALL estar permitido.

El sistema SHALL permitir cambiar ese ajuste solo a quien tiene la vista Ajustes de acceso.

Cuando no esté permitido, entrar en un equipo SHALL terminar las demás sesiones de esa cuenta.

#### Scenario: De fábrica, dos equipos a la vez
- **WHEN** alguien entra en su computadora y luego en su celular, sin haber cambiado el ajuste
- **THEN** las dos sesiones siguen valiendo

#### Scenario: Una sola sesión
- **WHEN** el ajuste no permite varias sesiones y alguien entra en un segundo equipo
- **THEN** la siguiente petición del primer equipo se rechaza por falta de sesión

#### Scenario: Quien no tiene la vista intenta cambiar el ajuste
- **WHEN** una cuenta sin la vista Ajustes de acceso envía un cambio al ajuste
- **THEN** la petición se rechaza
- **AND** el ajuste queda como estaba

### Requirement: La lista de usuarios ofrece las acciones de cada cuenta
La interfaz SHALL ofrecer en cada renglón de la lista de usuarios, salvo en el de la cuenta propia y en el de la cuenta de sistema, editar la cuenta y un menú con poner contraseña temporal, desbloquear cuando la cuenta está bloqueada, y desactivar o reactivar según su estado. Desbloquear y reactivar SHALL actuar desde la lista; desactivar SHALL pedir confirmación en el mismo renglón; editar y poner contraseña temporal SHALL llevar a la pantalla de la cuenta. El menú SHALL cerrarse cuando el cursor pasa con el teclado a otro control de la página, dejándolo ahí. La lista NO SHALL mostrar ningún formulario.

#### Scenario: Desactivar desde la lista
- **WHEN** elige desactivar una cuenta en el menú de su renglón y confirma
- **THEN** la cuenta queda inactiva y el renglón lo muestra, sin salir de la lista

#### Scenario: Cancelar la confirmación
- **WHEN** elige desactivar y cancela
- **THEN** la cuenta no cambia

#### Scenario: Salir del menú de un renglón con Tab
- **WHEN** el menú de un renglón está abierto y la persona sale de él con Tab
- **THEN** el menú se cierra y el cursor queda en el control que seguía

#### Scenario: Contraseña temporal desde la lista
- **WHEN** elige poner contraseña temporal en el menú de un renglón
- **THEN** ve la pantalla de esa cuenta con el campo de contraseña temporal abierto

#### Scenario: Cuenta propia
- **WHEN** mira el renglón de su propia cuenta
- **THEN** no hay acciones, solo la leyenda de que es su cuenta

#### Scenario: Cuenta de sistema
- **WHEN** una persona administradora mira el renglón de la cuenta de sistema
- **THEN** no hay acciones, solo la leyenda de que es la cuenta de sistema

### Requirement: La contraseña se evalúa mientras se escribe
La interfaz SHALL marcar cada regla de contraseña como cumplida en cuanto lo escrito la cumple, sin enviar nada al servidor, y SHALL señalar una regla como incumplida solo si el servidor la rechazó al guardar y hasta que lo escrito la cumpla. Donde la contraseña se escribe dos veces, SHALL decir si la repetición coincide en cuanto ese campo tiene algo. La interfaz y el servidor SHALL juzgar igual una misma contraseña, y el servidor SHALL decidir al guardar.

#### Scenario: Regla que se cumple al escribir
- **WHEN** escribe una contraseña y agrega un número
- **THEN** la regla del número queda marcada como cumplida sin haber guardado

#### Scenario: Regla rechazada que se corrige
- **WHEN** el servidor rechazó la contraseña por no tener mayúscula y escribe una mayúscula
- **THEN** la regla de la mayúscula deja de estar señalada y queda como cumplida

#### Scenario: Repetición que no coincide
- **WHEN** escribe en "repetir contraseña" algo distinto de la contraseña
- **THEN** el campo dice que no coincide, sin haber guardado

### Requirement: Las contraseñas cumplen reglas mínimas y no se pueden leer

El sistema SHALL aceptar como contraseña solo un texto de entre 8 y 128 caracteres que tenga al menos una mayúscula, una minúscula, un número y un símbolo, y SHALL rechazar las demás diciendo qué regla falló.

El sistema NO SHALL guardar la contraseña de forma que pueda recuperarse, y NO SHALL devolverla ni escribirla en sus registros.

#### Scenario: Contraseña sin símbolo
- **WHEN** se propone una contraseña de diez caracteres con mayúscula, minúscula y número pero sin símbolo
- **THEN** se rechaza indicando que falta un símbolo

#### Scenario: Contraseña demasiado corta
- **WHEN** se propone una contraseña de siete caracteres
- **THEN** se rechaza indicando la longitud mínima

#### Scenario: La contraseña no aparece en ninguna respuesta
- **WHEN** alguien con la vista Usuarios consulta la lista de cuentas o una cuenta
- **THEN** la respuesta no trae la contraseña ni ningún dato derivado de ella

### Requirement: Quien tiene la vista Usuarios crea cuentas y les asigna roles

El sistema SHALL permitir, a quien tiene la vista Usuarios, crear una cuenta con nombre, apellido paterno, apellido materno, usuario, contraseña temporal y roles, consultar la lista de cuentas y cambiar los roles de otra cuenta. Una cuenta NO SHALL tener más datos que esos.

El nombre de la persona SHALL guardarse en tres partes: nombre, apellido paterno y apellido materno. El nombre y el apellido paterno SHALL ser obligatorios y el apellido materno opcional. Cada parte SHALL tener como máximo 100 caracteres. Donde se muestra el nombre completo, SHALL ir en el orden nombre, apellido paterno, apellido materno.

El usuario SHALL tener entre 3 y 50 caracteres, solo letras sin acento, números, punto, guion y guion bajo, y SHALL guardarse en minúsculas.

Quien tiene la vista Usuarios SHALL poder asignar y quitar cualquier rol activo, incluido el de administrador.

Una cuenta SHALL poder existir sin ningún rol: entra y ve un aviso de que no tiene nada asignado.

El sistema SHALL ofrecer para asignar los roles activos de la instalación, y ningún otro.

El sistema NO SHALL permitir dos cuentas con el mismo usuario.

El sistema NO SHALL permitir a nadie cambiar sus propios roles.

El sistema NO SHALL permitir a quien no tiene la vista Usuarios crear, consultar ni modificar cuentas.

#### Scenario: Crear una cuenta
- **WHEN** alguien con la vista Usuarios crea una cuenta con el rol de técnico de sistemas
- **THEN** la cuenta aparece en la lista de cuentas con ese rol
- **AND** esa persona puede entrar con la contraseña temporal

#### Scenario: Usuario repetido
- **WHEN** se crea una cuenta con un usuario que ya existe, aunque cambie mayúsculas
- **THEN** el alta se rechaza señalando el usuario

#### Scenario: Usuario con caracteres no permitidos
- **WHEN** se crea una cuenta con un usuario que tiene espacios, acentos o menos de tres caracteres
- **THEN** el alta se rechaza señalando el usuario y la regla

#### Scenario: Cambiar roles
- **WHEN** alguien con la vista Usuarios quita un rol a otra cuenta
- **THEN** en la siguiente petición de esa cuenta ya no vale ese rol

#### Scenario: Cambiar los roles propios
- **WHEN** alguien con la vista Usuarios intenta darse o quitarse un rol a sí mismo
- **THEN** el cambio se rechaza
- **AND** sus roles quedan como estaban

#### Scenario: Cuenta sin roles
- **WHEN** entra una cuenta que no tiene ningún rol
- **THEN** ve un aviso de que no tiene nada asignado y de que hable con su administrador
- **AND** no se le ofrece ningún documento

#### Scenario: Quien no tiene la vista pide la lista de cuentas
- **WHEN** una cuenta sin la vista Usuarios pide la lista de cuentas
- **THEN** la petición se rechaza
- **AND** no recibe ningún nombre ni usuario

#### Scenario: Sin sesión
- **WHEN** se pide la lista de cuentas sin sesión iniciada
- **THEN** la petición se rechaza por falta de sesión
- **AND** no recibe ningún dato

### Requirement: La cuenta se da de alta por pasos

La interfaz SHALL pedir los datos de una cuenta nueva en cuatro pasos, en este orden: datos (nombre, apellido paterno, apellido materno y usuario), roles, contraseña temporal y revisión. La interfaz SHALL mostrar en qué paso se está y cuáles ya se hicieron, y SHALL permitir volver a un paso anterior sin perder lo escrito.

La cuenta NO SHALL crearse antes de confirmar en el paso de revisión.

La contraseña temporal SHALL escribirse una sola vez, en un campo que la muestra.

#### Scenario: Recorrer los pasos y crear
- **WHEN** alguien con la vista Usuarios llena los tres primeros pasos y confirma en la revisión
- **THEN** la cuenta queda creada con esos datos y esos roles
- **AND** la pantalla recuerda dictarle a la persona su usuario y su contraseña temporal

#### Scenario: Cuenta sin apellido materno
- **WHEN** crea una cuenta con nombre "John" y apellido paterno "Smith", sin apellido materno
- **THEN** la cuenta se crea y se muestra como "John Smith"

#### Scenario: Cuenta sin apellido paterno
- **WHEN** intenta crear una cuenta sin apellido paterno
- **THEN** el alta se rechaza señalando el apellido paterno y no se crea nada

#### Scenario: Volver a un paso anterior
- **WHEN** en el paso de roles vuelve al de datos y avanza otra vez
- **THEN** el nombre, el usuario y los roles que había puesto siguen ahí

#### Scenario: Abandonar a la mitad
- **WHEN** cancela en cualquier paso antes de confirmar
- **THEN** vuelve a la lista de cuentas
- **AND** no se creó ninguna cuenta

#### Scenario: El servidor rechaza al confirmar
- **WHEN** confirma y el servidor rechaza un dato, por ejemplo un usuario repetido
- **THEN** la cuenta no se crea
- **AND** la interfaz vuelve al paso de ese dato y lo señala con el motivo

### Requirement: La contraseña que pone otra persona es temporal

El sistema SHALL exigir, a quien entra con una contraseña puesta desde la pantalla de usuarios, que la cambie por una propia antes de hacer cualquier otra cosa.

El sistema SHALL permitir, a quien tiene la vista Usuarios, poner una contraseña temporal nueva a una cuenta, y al hacerlo SHALL terminar todas las sesiones de esa cuenta.

El sistema SHALL permitir a cualquier cuenta cambiar su propia contraseña presentando la actual, y al hacerlo SHALL terminar sus sesiones en otros equipos.

#### Scenario: Primera entrada con contraseña temporal
- **WHEN** alguien entra por primera vez con la contraseña temporal
- **THEN** la única pantalla que ve es la de cambiar contraseña
- **AND** cualquier otra operación se rechaza hasta que la cambie

#### Scenario: Cambio hecho
- **WHEN** escribe la contraseña temporal y una nueva que cumple las reglas
- **THEN** entra a la aplicación
- **AND** la contraseña temporal deja de servir

#### Scenario: Restablecer una contraseña
- **WHEN** alguien con la vista Usuarios pone una contraseña temporal a una cuenta que tiene una sesión abierta
- **THEN** esa sesión deja de valer
- **AND** la contraseña anterior deja de servir

#### Scenario: Cambiar la contraseña propia sin saber la actual
- **WHEN** alguien con sesión iniciada pide cambiar su contraseña con una contraseña actual equivocada
- **THEN** el cambio se rechaza y la contraseña sigue siendo la misma

### Requirement: Desactivar una cuenta le quita el acceso a todo de inmediato

El sistema SHALL permitir, a quien tiene la vista Usuarios, desactivar y reactivar otra cuenta que no sea la de sistema. Al desactivarla, el sistema SHALL terminar todas sus sesiones y NO SHALL aceptar entradas a esa cuenta.

La cuenta desactivada SHALL conservarse, con sus roles y con lo que haya creado.

El sistema NO SHALL permitir a nadie desactivar su propia cuenta.

El sistema SHALL permitir desactivar o quitar el rol de administrador a cualquier cuenta de persona, aunque sea la única persona administradora activa: la cuenta de sistema sigue como administrador.

#### Scenario: Desactivar a quien tiene sesión abierta
- **WHEN** alguien con la vista Usuarios desactiva una cuenta que tiene una sesión abierta
- **THEN** la siguiente petición de esa sesión se rechaza por falta de sesión
- **AND** no recibe ningún dato

#### Scenario: Lo creado por la cuenta se conserva
- **WHEN** se desactiva una cuenta que había levantado tickets
- **THEN** esos tickets siguen en la lista de quien puede verlos

#### Scenario: Reactivar
- **WHEN** alguien con la vista Usuarios reactiva una cuenta
- **THEN** esa persona puede entrar otra vez con sus mismos roles

#### Scenario: Desactivarse a sí mismo
- **WHEN** alguien con la vista Usuarios intenta desactivar su propia cuenta, aunque haya otros administradores
- **THEN** el cambio se rechaza
- **AND** su cuenta sigue activa

#### Scenario: Último administrador
- **WHEN** alguien con la vista Usuarios desactiva o le quita el rol de administrador a la única cuenta de persona que es administradora
- **THEN** el cambio se acepta
- **AND** la cuenta de sistema sigue activa y como administrador

### Requirement: El servidor atiende a la red local solo por conexión cifrada

El sistema SHALL atender a las máquinas de la red local, y SHALL hacerlo únicamente por conexión cifrada.

El sistema SHALL generar por sí mismo lo necesario para cifrar la conexión, sin pedir al usuario instalar ni configurar nada, SHALL conservarlo entre reinicios y SHALL renovarlo solo antes de que venza, cada dos años.

El sistema NO SHALL entregar la sesión por una conexión sin cifrar.

#### Scenario: Entrar desde otra máquina
- **WHEN** alguien abre la dirección del servidor desde otra máquina de la red, por conexión cifrada
- **THEN** ve la pantalla de entrada y puede iniciar sesión

#### Scenario: Conexión sin cifrar
- **WHEN** otra máquina intenta cualquier ruta del servidor por conexión sin cifrar
- **THEN** no recibe ningún dato

#### Scenario: Reinicio del servidor
- **WHEN** el servidor se reinicia
- **THEN** un navegador que ya había aceptado la conexión cifrada no vuelve a ver la advertencia

### Requirement: La entrada tiene un tope de intentos por dirección y de trabajo a la vez

El sistema SHALL aceptar como máximo 10 intentos de entrada por minuto desde una misma dirección de red, acierten o no, y SHALL rechazar los siguientes sin leer usuario ni contraseña hasta que el más antiguo cumpla un minuto. Un intento rechazado por este tope NO SHALL contar.

Las direcciones IPv6 públicas SHALL contarse por su prefijo /64. Las de red local (de enlace local y privadas) SHALL contarse una por una, igual que las IPv4, para que una máquina no deje fuera a las demás de su red. Una dirección IPv4 escrita dentro de una IPv6 SHALL contarse con la IPv4.

El sistema SHALL calcular como máximo 4 comprobaciones de contraseña a la vez y SHALL admitir como máximo 24 peticiones de entrada o de cambio de contraseña propia en curso a la vez (las 4 que calculan y 20 en espera); la siguiente SHALL rechazarse sin esperar, y ese rechazo NO SHALL contar como intento de su dirección. Una petición SHALL ocupar su lugar solo cuando ha llegado completa.

Una entrada rechazada SHALL esperar a quedar guardada exista la cuenta o no.

Una contraseña de más de 128 caracteres SHALL rechazarse sin calcular nada, con la misma respuesta que una contraseña equivocada, y SHALL contar como intento fallido.

#### Scenario: Undécimo intento en un minuto
- **WHEN** desde una dirección se intenta entrar 11 veces en un minuto, la última con el usuario y la contraseña correctos
- **THEN** el undécimo intento se rechaza por demasiados intentos
- **AND** desde otra dirección se puede entrar

#### Scenario: Pasado el minuto
- **WHEN** pasa un minuto desde el primero de esos intentos
- **THEN** desde esa dirección se puede entrar otra vez

#### Scenario: Muchas direcciones IPv6 públicas de una misma red
- **WHEN** los intentos llegan desde direcciones IPv6 públicas distintas del mismo prefijo /64
- **THEN** cuentan como una sola dirección
- **AND** una dirección de otro /64 no se ve afectada

#### Scenario: Vecinos de una red local por IPv6
- **WHEN** una máquina agota sus intentos desde una dirección IPv6 de red local
- **THEN** otra máquina de la misma red, con otra dirección, puede entrar

#### Scenario: Espera llena
- **WHEN** hay 24 entradas en curso, 4 calculando y 20 esperando
- **THEN** otra entrada y un cambio de contraseña propia se rechazan de inmediato por demasiados intentos
- **AND** lo que no comprueba contraseñas sigue respondiendo
- **AND** la dirección rechazada conserva sus 10 intentos del minuto

#### Scenario: Peticiones que no terminan de llegar
- **WHEN** llegan 24 entradas cuyo cuerpo no termina de llegar
- **THEN** no ocupan lugar: otra entrada y un cambio de contraseña propia se atienden como siempre

#### Scenario: El rechazo termina igual exista la cuenta o no
- **WHEN** se rechaza una entrada de un usuario que no existe, con una contraseña cualquiera o una de más de 128 caracteres
- **THEN** la respuesta espera a que el rechazo quede guardado, igual que el de una cuenta que existe

#### Scenario: Contraseña de más de 128 caracteres al entrar
- **WHEN** alguien intenta entrar con una contraseña de más de 128 caracteres
- **THEN** recibe la misma respuesta que con una contraseña equivocada
- **AND** el intento cuenta para el freno de la cuenta

#### Scenario: Contraseña actual de más de 128 caracteres
- **WHEN** alguien con sesión da como contraseña actual una de más de 128 caracteres
- **THEN** se rechaza como contraseña actual incorrecta y cuenta como intento fallido

#### Scenario: La pantalla de entrada dice que hay que esperar
- **WHEN** la entrada se rechaza por demasiados intentos
- **THEN** la pantalla dice que hubo demasiados intentos y que hay que esperar un minuto
- **AND** conserva el usuario escrito y deja intentar de nuevo

#### Scenario: El cambio de contraseña dice que hay que esperar
- **WHEN** el cambio de contraseña propia se rechaza por demasiados intentos
- **THEN** la pantalla dice lo mismo y conserva lo escrito

### Requirement: Las respuestas dicen al navegador qué puede cargar y qué no guardar

El sistema SHALL servir la interfaz con una política de contenido que solo permita cargar archivos de la propia instalación y hacer peticiones a ella, sin código en línea y sin poder mostrarse dentro de otra página; SHALL indicar que el tipo de cada archivo no se adivine, y que no se diga a otros sitios de dónde viene un enlace.

Ninguna respuesta de la API SHALL poder guardarse en el navegador.

#### Scenario: La interfaz lleva sus cabeceras
- **WHEN** un navegador pide la interfaz o cualquiera de sus archivos, exista o no
- **THEN** la respuesta lleva la política de contenido, `nosniff` y `Referrer-Policy: no-referrer`

#### Scenario: La API no se guarda
- **WHEN** se pide cualquier ruta de la API, con sesión o sin ella, exista o no
- **THEN** la respuesta lleva `Cache-Control: no-store`

### Requirement: La instalación siempre tiene una cuenta de sistema

El sistema SHALL tener siempre una cuenta de sistema, con el usuario `system` y el rol de administrador. Si al arrancar no existe, el servidor SHALL crearla, tenga o no empresa la instalación. La cuenta de sistema NO SHALL guardar nombre de persona: donde se muestra una cuenta, la interfaz SHALL nombrarla con un texto propio, traducible.

#### Scenario: Instalación nueva
- **WHEN** el servidor arranca por primera vez sobre una base vacía
- **THEN** existe la cuenta `system` con el rol de administrador y ninguna otra

#### Scenario: Instalación que ya tenía empresa
- **WHEN** el servidor arranca sobre una instalación con empresa y cuentas, creada antes de existir la cuenta de sistema
- **THEN** la cuenta `system` queda creada con el rol de administrador
- **AND** la empresa y las demás cuentas no cambian

#### Scenario: Segundo arranque
- **WHEN** el servidor se reinicia y la cuenta de sistema ya existe
- **THEN** sigue habiendo una sola, con la misma contraseña

#### Scenario: Cómo se muestra
- **WHEN** la cuenta de sistema entra a la aplicación
- **THEN** donde iría su nombre se lee el texto de la cuenta de sistema, en el idioma de la interfaz

### Requirement: La contraseña de la cuenta de sistema nace generada y temporal

Al crear la cuenta de sistema, el servidor SHALL generar al azar su contraseña: veinte caracteres en grupos separados por guion, sin los que se confunden entre sí, que cumple las reglas de contraseña. SHALL escribirla una sola vez, en la consola y el registro del servidor, y NO SHALL entregarla por ninguna otra vía, salvo a quien ejecuta la orden de contraseña nueva. La contraseña SHALL ser temporal: quien entra con ella solo puede cambiarla.

Cuando corre como servicio de Windows, el servidor NO SHALL escribirla en ningún registro: SHALL dejar dicho que la cuenta existe y cómo pedir una contraseña temporal.

#### Scenario: Entrar con la contraseña del registro
- **WHEN** alguien entra con el usuario `system` y la contraseña que aparece en el registro del servidor
- **THEN** la única pantalla que ve es la de cambiar contraseña

#### Scenario: La contraseña no sale por la API
- **WHEN** alguien, con sesión o sin ella, consulta el estado, la lista de cuentas o cualquier otra ruta
- **THEN** ninguna respuesta trae la contraseña de la cuenta de sistema ni ningún dato derivado de ella

#### Scenario: No se vuelve a escribir
- **WHEN** el servidor se reinicia con la cuenta de sistema ya creada
- **THEN** el registro de ese arranque no trae ninguna contraseña

#### Scenario: Como servicio de Windows
- **WHEN** el servidor crea la cuenta de sistema corriendo como servicio de Windows
- **THEN** el registro dice que la cuenta existe y cómo pedir una contraseña temporal, y no trae ninguna contraseña

### Requirement: La contraseña de la cuenta de sistema se restablece desde el servidor

El servidor SHALL, cuando se arranca con el argumento de restablecimiento, generar una contraseña temporal nueva para la cuenta de sistema con la misma forma que la inicial, escribirla en la consola y el registro, terminar todas las sesiones de esa cuenta y seguir arrancando. Sin ese argumento, un arranque NO SHALL cambiar la contraseña de la cuenta de sistema.

El servidor SHALL ofrecer además una orden que hace lo mismo, entrega la contraseña solo a quien la ejecuta y termina, sin atender peticiones ni escribirla en ningún registro. SHALL funcionar con otro servidor en marcha sobre la misma base, sin interrumpirlo, y SHALL crear la cuenta de sistema si todavía no existe.

#### Scenario: Restablecer
- **WHEN** quien tiene acceso al servidor lo arranca con el argumento de restablecimiento
- **THEN** el registro muestra una contraseña temporal nueva para `system`
- **AND** la contraseña anterior deja de servir
- **AND** una sesión de `system` que estaba abierta deja de valer

#### Scenario: Arranque normal
- **WHEN** el servidor se arranca sin el argumento
- **THEN** la contraseña de `system` sigue siendo la misma

#### Scenario: Entrar tras restablecer
- **WHEN** alguien entra con `system` y la contraseña temporal nueva
- **THEN** la única pantalla que ve es la de cambiar contraseña
- **AND** la empresa, las cuentas y los roles siguen como estaban

#### Scenario: Con el servidor en marcha
- **WHEN** se ejecuta la orden mientras un servidor atiende sobre la misma base
- **THEN** entrega una contraseña temporal nueva y termina
- **AND** la sesión de otra persona en ese servidor sigue valiendo, y la de `system` no

#### Scenario: En una base recién creada
- **WHEN** se ejecuta la orden sobre una base vacía
- **THEN** la cuenta de sistema queda creada, y el servidor que arranca después no cambia su contraseña

### Requirement: La cuenta de sistema no se modifica desde Usuarios

El sistema SHALL mostrar la cuenta de sistema en la lista de usuarios, señalada como cuenta de sistema. El sistema NO SHALL permitir a ninguna cuenta cambiarle los roles, desactivarla, ponerle contraseña temporal ni desbloquearla. El freno por intentos fallidos SHALL aplicarle igual que a las demás cuentas. La cuenta de sistema SHALL poder cambiar su propia contraseña presentando la actual.

#### Scenario: Renglón de la cuenta de sistema
- **WHEN** alguien con la vista Usuarios mira la lista de cuentas
- **THEN** ve la cuenta de sistema señalada como tal y sin ninguna acción

#### Scenario: Intentar desactivarla
- **WHEN** una cuenta administradora envía desactivar la cuenta de sistema
- **THEN** el cambio se rechaza
- **AND** la cuenta de sistema sigue activa y como administrador

#### Scenario: Intentar ponerle contraseña temporal o quitarle el rol
- **WHEN** una cuenta administradora envía una contraseña temporal o un cambio de roles para la cuenta de sistema
- **THEN** el cambio se rechaza
- **AND** su contraseña y sus roles quedan como estaban

#### Scenario: Cinco fallos sobre la cuenta de sistema
- **WHEN** se falla cinco veces seguidas la contraseña de `system` y enseguida se escribe la correcta
- **THEN** la entrada se rechaza
- **AND** pasados quince minutos la contraseña correcta entra

#### Scenario: Intentar desbloquearla
- **WHEN** la cuenta de sistema está bloqueada y una cuenta administradora envía desbloquearla
- **THEN** el cambio se rechaza y sigue bloqueada

#### Scenario: Quien no tiene la vista Usuarios
- **WHEN** una cuenta sin la vista Usuarios pide la lista de cuentas
- **THEN** la petición se rechaza
- **AND** no recibe ningún dato de la cuenta de sistema

### Requirement: El usuario de la cuenta de sistema está reservado

El sistema NO SHALL permitir crear una cuenta de persona con el usuario `system`, sin distinguir mayúsculas. Si al arrancar existe una cuenta de persona con ese usuario, el servidor NO SHALL arrancar, SHALL decir el motivo en la consola y el registro, y NO SHALL modificar esa cuenta.

#### Scenario: Crear una cuenta con el usuario reservado
- **WHEN** alguien con la vista Usuarios crea una cuenta con el usuario `System`
- **THEN** el alta se rechaza señalando el usuario
- **AND** no se crea ninguna cuenta

#### Scenario: Instalación con una persona llamada system
- **WHEN** el servidor arranca sobre una instalación anterior que tiene una cuenta de persona con el usuario `system`
- **THEN** el servidor se detiene y el registro nombra el choque
- **AND** esa cuenta queda igual y no se crea ninguna otra

### Requirement: La entrada puede recordar el usuario en el navegador

El sistema SHALL ofrecer en la pantalla de entrada la opción de recordar el usuario en ese navegador, sin elegir la primera vez. Al entrar con éxito con la opción elegida, el sistema SHALL recordar el usuario tal como el sistema lo conoce, no como se tecleó; al entrar con éxito sin ella, SHALL olvidar el que tuviera recordado. Una entrada rechazada NO SHALL recordar ni olvidar nada.

Con un usuario recordado, la pantalla de entrada SHALL abrir con ese usuario escrito, la opción elegida y el cursor en la contraseña. Lo guardado que no tenga forma de usuario SHALL contar como que no hay ninguno recordado. Mientras la entrada viaja al servidor, la opción NO SHALL poder cambiarse. El sistema NO SHALL guardar la contraseña en el navegador en ningún caso.

#### Scenario: Primera vez en un navegador
- **WHEN** alguien abre la pantalla de entrada en un navegador que no recuerda ningún usuario
- **THEN** el usuario está vacío y la opción de recordarlo sin elegir

#### Scenario: Entrar eligiendo recordar el usuario
- **WHEN** una persona elige recordar su usuario y entra con usuario y contraseña correctos
- **THEN** la próxima vez que se abre la entrada en ese navegador su usuario ya está escrito, la opción elegida y el cursor en la contraseña
- **AND** la contraseña está vacía

#### Scenario: La contraseña no se guarda
- **WHEN** una persona elige recordar su usuario y entra
- **THEN** lo que el navegador guarda contiene su usuario y no contiene su contraseña

#### Scenario: Entrada rechazada
- **WHEN** una persona elige recordar su usuario y la entrada se rechaza
- **THEN** no se recuerda el usuario que escribió
- **AND** el que ya estuviera recordado sigue recordado

#### Scenario: Entrar sin elegir recordar
- **WHEN** una persona con un usuario recordado quita la opción y entra con éxito
- **THEN** ese navegador ya no recuerda ningún usuario

#### Scenario: Se recuerda el usuario como el sistema lo conoce
- **WHEN** una persona elige recordar su usuario, lo teclea con mayúsculas o con espacios alrededor y entra con éxito
- **THEN** el usuario recordado es el que el sistema tiene para esa cuenta

#### Scenario: Lo guardado no tiene forma de usuario
- **WHEN** alguien abre la pantalla de entrada en un navegador donde lo guardado como usuario recordado no tiene forma de usuario
- **THEN** el usuario está vacío, la opción sin elegir y el cursor en ningún campo

#### Scenario: La opción no cambia mientras la entrada viaja
- **WHEN** una persona envía la entrada y el servidor todavía no responde
- **THEN** la opción de recordar el usuario no se puede cambiar

#### Scenario: Navegador sin almacenamiento
- **WHEN** una persona elige recordar su usuario en un navegador que no deja guardar nada y entra con usuario y contraseña correctos
- **THEN** entra
- **AND** la próxima vez la entrada abre con el usuario vacío

### Requirement: Los formularios de acceso señalan y exigen lo obligatorio

El sistema SHALL señalar con un asterisco rojo junto a la etiqueta cada dato obligatorio del cambio de contraseña, del alta de cuenta, de la contraseña temporal de una cuenta y del formulario de rol, y SHALL rotular "(opcional)" el dato que puede quedar vacío.

El sistema NO SHALL avanzar de paso ni enviar ninguno de esos formularios mientras falte un dato obligatorio de lo que está en pantalla: SHALL marcar cada obligatorio vacío con el motivo, SHALL poner el cursor en el primero y SHALL conservar lo escrito. El botón SHALL seguir activo.

La entrada SHALL frenar igual con el usuario o la contraseña vacíos, y NO SHALL llevar asteriscos.

#### Scenario: Alta de cuenta sin un dato obligatorio
- **WHEN** en el paso Datos del alta de cuenta deja vacío el usuario y avanza
- **THEN** sigue en el paso Datos, con el usuario marcado con "Este dato es obligatorio." y el cursor en él
- **AND** no se envía nada al servidor

#### Scenario: Alta de cuenta con lo obligatorio lleno
- **WHEN** en el paso Datos llena nombre, apellido paterno y usuario, deja vacío el apellido materno y avanza
- **THEN** ve el paso Roles

#### Scenario: Entrada sin contraseña
- **WHEN** en la entrada escribe el usuario, deja vacía la contraseña y pulsa Entrar
- **THEN** la contraseña queda marcada con "Este dato es obligatorio."
- **AND** no se envía nada al servidor ni cuenta como intento fallido
- **AND** la entrada no muestra ningún asterisco

#### Scenario: Rol sin nombre
- **WHEN** guarda un rol con el nombre vacío
- **THEN** el nombre queda marcado con "Este dato es obligatorio."
- **AND** no se envía nada al servidor

#### Scenario: El servidor sigue decidiendo
- **WHEN** alguien envía al servidor, sin pasar por la interfaz, un alta de cuenta sin apellido paterno
- **THEN** el servidor la rechaza y no crea la cuenta

