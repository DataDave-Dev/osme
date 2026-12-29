# instalacion-en-windows Specification

## Purpose
TBD - created by archiving change c0-5-1-se-instala-con-doble-clic. Update Purpose after archive.
## Requirements
### Requirement: OSME se instala con doble clic y queda funcionando

El instalador SHALL ser un solo archivo que deje funcionando el servidor, su base de datos y el módulo de TI interno, sin pedir que se instale ni se descargue nada más. Al terminar SHALL abrir el navegador en la dirección de OSME.

OSME SHALL arrancar con la máquina, sin que nadie inicie sesión en Windows, y levantarse solo si él o su base de datos se caen.

El instalador SHALL mostrarse en español o en inglés, según el idioma de Windows, con la opción de cambiarlo.

#### Scenario: Instalación en una máquina limpia
- **WHEN** una persona abre el instalador en un Windows soportado, acepta lo que propone y termina
- **THEN** el navegador se abre en la pantalla de entrada de OSME
- **AND** tras entrar con `system` y cambiar su contraseña puede crear la empresa
- **AND** TI interno está disponible

#### Scenario: Después de reiniciar
- **WHEN** la máquina se reinicia y nadie inicia sesión en Windows
- **THEN** OSME atiende en la misma dirección, con los mismos datos

#### Scenario: Se cae la base de datos
- **WHEN** la base de datos de OSME se detiene por una falla
- **THEN** la base y OSME vuelven a funcionar sin que nadie haga nada

#### Scenario: La máquina ya tiene otro PostgreSQL
- **WHEN** se instala OSME donde ya hay un PostgreSQL en marcha
- **THEN** OSME queda funcionando con el suyo
- **AND** el otro sigue en marcha, con su puerto y sus datos como estaban

#### Scenario: Idioma
- **WHEN** se abre el instalador en un Windows en inglés
- **THEN** todas sus pantallas están en inglés

### Requirement: El instalador comprueba la máquina antes de cambiar nada

El instalador SHALL comprobar la versión de Windows, el procesador, el permiso de administrador y el espacio libre antes de cambiar nada. Si no puede instalar SHALL decir por qué, en palabras sencillas, y NO SHALL dejar nada a medias.

#### Scenario: Windows 10
- **WHEN** se abre en Windows 10
- **THEN** avisa que Microsoft ya no lo actualiza y que OSME no está probado ahí, y deja continuar

#### Scenario: Windows no soportado
- **WHEN** se abre en un Windows anterior al 10, en un Server anterior al 2022, o en un procesador que no es Intel o AMD de 64 bits
- **THEN** no instala y dice qué hace falta

#### Scenario: Carpeta de datos ajena
- **WHEN** la carpeta de datos de OSME ya existe y no la creó OSME
- **THEN** no instala, dice qué carpeta es y no toca lo que tiene dentro

#### Scenario: Datos de OSME puestos desde un respaldo
- **WHEN** la carpeta de datos no es la que creó OSME, pero tiene datos de OSME
- **THEN** no instala, dice que no se borre y explica cómo usar esos datos

#### Scenario: Sin espacio
- **WHEN** no hay espacio suficiente en el disco
- **THEN** no instala, dice cuánto falta y la máquina queda como estaba

### Requirement: El puerto se elige solo

OSME SHALL atender en el puerto 5080 o, si está ocupado, en el siguiente libre. El instalador NO SHALL preguntar por él y SHALL enseñar al terminar la dirección completa para entrar.

#### Scenario: Puerto libre
- **WHEN** nadie usa el 5080
- **THEN** la dirección que enseña termina en `:5080`

#### Scenario: Puerto ocupado
- **WHEN** otro programa usa el 5080
- **THEN** OSME queda atendiendo en otro, que es el de la dirección que enseña y el que abre el navegador
- **AND** el otro programa sigue funcionando

### Requirement: Entrar desde otras máquinas se decide al instalar

El instalador SHALL ofrecer una casilla, ya marcada, para permitir entrar desde otras máquinas de la red. Marcada, SHALL abrir el puerto de OSME en el cortafuegos de Windows solo para redes privadas y de dominio, y SHALL enseñar al terminar la dirección para las demás máquinas.

Cuando la red actual esté marcada como pública en Windows, SHALL avisar que las demás máquinas no podrán entrar y cómo cambiarlo. NO SHALL cambiar por su cuenta el tipo de red.

#### Scenario: Casilla marcada
- **WHEN** se instala sin tocar la casilla
- **THEN** existe una regla del cortafuegos para el puerto de OSME en redes privadas y de dominio, y no en públicas

#### Scenario: Casilla sin marcar
- **WHEN** se quita la marca antes de instalar
- **THEN** no se crea ninguna regla en el cortafuegos

#### Scenario: Red pública
- **WHEN** la casilla está marcada y Windows tiene la red actual como pública
- **THEN** la última pantalla avisa que desde otras máquinas no se podrá entrar y dice cómo cambiarlo

### Requirement: Quien instala recibe la contraseña temporal de `system`

Al terminar una instalación nueva, el instalador SHALL enseñar el usuario `system` y su contraseña temporal, con la forma de copiarla. NO SHALL dejarla escrita en ningún archivo ni en el registro de Windows.

Cuando la instalación use datos de una anterior NO SHALL cambiar la contraseña de `system`, y SHALL decir que se entra con las cuentas que ya existían.

#### Scenario: Instalación nueva
- **WHEN** termina una instalación sin datos anteriores
- **THEN** la última pantalla enseña el usuario y la contraseña temporal
- **AND** con ellos se entra y lo primero que se pide es cambiarla

#### Scenario: No queda escrita
- **WHEN** se busca esa contraseña en el Visor de eventos, en las carpetas de OSME y en lo que el instalador haya dejado escrito
- **THEN** no aparece

#### Scenario: Con datos de una instalación anterior
- **WHEN** se instala donde quedaron datos
- **THEN** la contraseña de `system` sigue siendo la misma y la última pantalla no enseña ninguna

### Requirement: La contraseña de `system` se recupera desde el menú Inicio

El instalador SHALL dejar en el menú Inicio un acceso que genera una contraseña temporal nueva para `system` y la enseña. SHALL pedir permiso de administrador de Windows, y NO SHALL detener OSME.

#### Scenario: Recuperarla
- **WHEN** un administrador de la máquina abre el acceso y lo autoriza
- **THEN** ve una contraseña temporal nueva, y la anterior deja de servir
- **AND** se cierran las sesiones de `system`, y las de las demás personas siguen abiertas

#### Scenario: Sin permiso de administrador
- **WHEN** alguien que no administra la máquina lo abre
- **THEN** Windows le pide una cuenta de administrador, y sin ella no cambia nada

### Requirement: En la máquina del servidor el navegador no advierte

El instalador SHALL registrar el certificado de esa instalación como de confianza solo en esa máquina, y abrirlo de nuevo SHALL registrar el que esté en uso.

#### Scenario: Abrir OSME en la máquina del servidor
- **WHEN** se abre OSME en Chrome o Edge en la máquina donde se instaló
- **THEN** no aparece ninguna advertencia

#### Scenario: Certificado renovado
- **WHEN** el certificado se renovó y se vuelve a abrir el instalador de la misma versión
- **THEN** el nuevo queda registrado como de confianza y el anterior deja de estarlo

### Requirement: Instalar OSME no debilita la máquina

El servidor y su base de datos SHALL correr con cuentas propias que no son administradoras y que solo alcanzan sus carpetas. La base SHALL atender solo a la misma máquina, con una clave generada al azar en cada instalación.

Los datos, la configuración y las copias SHALL ser legibles solo para los administradores de la máquina y para la cuenta que los usa.

#### Scenario: Cuentas de los servicios
- **WHEN** se consultan los dos servicios
- **THEN** ninguno corre como administrador ni como cuenta del sistema

#### Scenario: Otra persona usa la misma máquina
- **WHEN** alguien sin permiso de administrador intenta leer la configuración, los datos, los adjuntos o una copia
- **THEN** Windows se lo niega

#### Scenario: La base desde la red
- **WHEN** otra máquina intenta conectarse a la base de datos de OSME
- **THEN** no hay nada atendiendo

#### Scenario: Dos instalaciones
- **WHEN** se instala OSME en dos máquinas
- **THEN** las claves de sus bases son distintas

### Requirement: Abrir el instalador con OSME ya instalado lo actualiza sin perder datos

Con una versión más nueva SHALL cambiar el programa y conservar datos, puerto y configuración. Con la misma versión SHALL reparar la instalación. Con una más vieja NO SHALL cambiar nada y SHALL decir por qué.

Antes de actualizar SHALL detener OSME y copiar los datos a una carpeta aparte, comprobando antes que quepan. Si la copia no se completa NO SHALL actualizar, y OSME SHALL quedar funcionando como estaba. SHALL conservar solo la copia más reciente. Si OSME no arranca después de actualizar, SHALL decirlo y nombrar la carpeta de la copia.

#### Scenario: Versión más nueva
- **WHEN** se abre una versión más nueva y se termina
- **THEN** OSME corre esa versión en la misma dirección, con las cuentas, los tickets y los adjuntos que había
- **AND** existe una copia de los datos de antes de actualizar

#### Scenario: Versión más vieja
- **WHEN** se abre una versión más vieja que la instalada
- **THEN** dice que no puede y la instalación sigue igual

#### Scenario: No cabe la copia
- **WHEN** no hay espacio para copiar los datos
- **THEN** no actualiza, dice cuánto falta y OSME sigue funcionando con la versión que tenía

#### Scenario: No arranca después de actualizar
- **WHEN** la actualización termina y OSME no queda atendiendo
- **THEN** la última pantalla lo dice y nombra la carpeta donde está la copia de los datos

#### Scenario: Reparar
- **WHEN** falta un archivo del programa y se abre el instalador de la misma versión
- **THEN** OSME vuelve a funcionar, con los mismos datos

#### Scenario: Segunda actualización
- **WHEN** se actualiza por segunda vez
- **THEN** queda una sola copia, la de justo antes de esta actualización

### Requirement: Desinstalar conserva los datos

Desinstalar SHALL quitar el programa, los servicios, la regla del cortafuegos, la confianza del certificado y los accesos. NO SHALL borrar los datos ni ofrecerlo, y SHALL decir en qué carpeta quedaron. Una instalación posterior SHALL volver a usarlos.

#### Scenario: Desinstalar
- **WHEN** se desinstala OSME
- **THEN** no quedan servicios, regla del cortafuegos, certificado de confianza ni accesos
- **AND** los datos siguen en su carpeta, que la última pantalla nombra

#### Scenario: Reinstalar
- **WHEN** se vuelve a instalar después de desinstalar
- **THEN** se entra con las mismas cuentas y están los mismos tickets y adjuntos

### Requirement: Los nombres se ordenan igual en cualquier Windows

La base de datos que crea el instalador SHALL ordenar los nombres respetando acentos y eñes, sin depender del idioma de Windows.

#### Scenario: Nombres con acento
- **WHEN** hay cuentas llamadas "Zoila", "Ángel", "Andrés", "Ñandú" y "Nora"
- **THEN** su orden es Andrés, Ángel, Nora, Ñandú, Zoila, en un Windows en español y en uno en inglés

### Requirement: El instalador publicado sale del código y se prueba solo

Cada cambio propuesto al repositorio SHALL compilar el instalador y probarlo en Windows: instalar, entrar, actualizar, desinstalar y reinstalar.

Al recibir la etiqueta de una versión, el repositorio SHALL preparar un release en borrador con el instalador y su huella SHA-256, y NO SHALL publicarlo por su cuenta. Si la etiqueta no coincide con la versión del código SHALL fallar sin crear nada.

#### Scenario: Un cambio rompe el instalador
- **WHEN** se propone un cambio con el que OSME no queda funcionando al instalarse
- **THEN** la comprobación del cambio falla

#### Scenario: Etiqueta de una versión
- **WHEN** un desarrollador empuja la etiqueta que coincide con la versión del código
- **THEN** existe un release en borrador con el instalador y su huella, sin publicar

#### Scenario: Etiqueta equivocada
- **WHEN** la etiqueta no coincide con la versión del código
- **THEN** falla y no se crea ningún release

