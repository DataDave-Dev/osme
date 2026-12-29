# Instalar OSME en Windows

Para instalar, actualizar o quitar OSME en una PC o un servidor con Windows, sin saber de sistemas. La máquina donde se instala guarda los datos de todos: elija una que pueda quedarse encendida.

## Qué hace falta

- Windows 11, o Windows Server 2022 o más nuevo, con procesador Intel o AMD de 64 bits. En Windows 10 también se instala, pero Microsoft ya no lo actualiza y OSME no se ha probado ahí.
- 2 GB libres en el disco.
- Una cuenta que administre la máquina.

No hay que instalar nada antes: OSME trae su propia base de datos. Si la máquina ya tiene un PostgreSQL de otro programa, no lo toca.

## Instalar

1. **Descargue** `osme-setup-<versión>-x64.exe` de la [página de versiones de OSME](https://github.com/DataDave-Dev/osme/releases).

   Si el navegador avisa que el archivo "no se descarga habitualmente", es por lo mismo que el aviso del paso 3. En Edge, escriba `edge://downloads` en la barra de direcciones, busque el archivo y elija **Conservar**.
2. **Compruebe que es el original** (opcional). La página de la versión trae su huella SHA-256. En la carpeta de la descarga, abra una terminal y escriba:

   ```
   certutil -hashfile osme-setup-0.1.0-x64.exe SHA256
   ```

   Si lo que aparece no es igual a la huella de la página, bórrelo y no lo abra.
3. **Ábralo con doble clic.** Windows muestra "Windows protegió su PC", porque el instalador todavía no lleva una firma de pago. Elija **Más información** y luego **Ejecutar de todas formas**. Si lo descargó con Edge y ya eligió Conservar, puede que este aviso no salga. Después Windows pide permiso para hacer cambios: acepte.

   ![Aviso "Windows protegió su PC", y lo que muestra al elegir Más información](../imagenes/windows-protegio-su-pc.png)

   El color del aviso cambia de una máquina a otra.
4. **Elija el idioma, acepte la licencia** y siga. La casilla "Permitir que otros equipos de la red usen OSME" viene marcada; quítela solo si nadie más va a entrar.
5. **Anote la contraseña.** La última pantalla muestra la dirección de OSME, el usuario `system` y una contraseña temporal, con un botón para copiarla. No se vuelve a mostrar.

   ![Última pantalla del instalador, con la dirección, el usuario y la contraseña temporal](../imagenes/instalador-listo.png)

6. Al terminar se abre el navegador. Entre con `system` y esa contraseña, cámbiela por una suya y cree su empresa. El paso a paso está en [primer arranque](primer-arranque.md).

OSME arranca solo con la máquina, aunque nadie inicie sesión en Windows. Para abrirlo después, está en el menú Inicio como **OSME**.

## Entrar desde otros equipos

Use la dirección que mostró la última pantalla, por ejemplo `https://recepcion:5080`. Tiene que empezar con `https://`.

- **La primera vez, el navegador muestra un aviso sobre el certificado.** Es normal: el certificado lo hizo su propia instalación. Elija **Opciones avanzadas** y luego **Continuar**. En la máquina del servidor ese aviso no aparece.
- **Si no abre**, vea cómo tiene Windows la red en la máquina del servidor: Configuración, Red e Internet, su conexión, y márquela como **privada**. En una red pública OSME no acepta a otros equipos.
- **Si desde un celular no reconoce el nombre**, use la dirección IP de la máquina en lugar del nombre: `https://192.168.1.20:5080`.

OSME está hecho para la red de la oficina. No está soportado detrás de un proxy, y no conviene abrirlo a internet.

## Si se pierde la contraseña de `system`

En la máquina del servidor, abra el menú Inicio y elija **OSME - Contraseña nueva para system**. Windows pide permiso de administrador. La contraseña anterior deja de servir y se cierran las sesiones de `system`; los demás pueden seguir trabajando.

## Actualizar

Descargue la versión nueva y ábrala igual que la primera vez, sin quitar la anterior. OSME se detiene unos minutos y conserva los datos, las cuentas y la dirección.

Antes de cambiar nada, el instalador copia los datos en `C:\ProgramData\OSME\backup`, en una carpeta con la versión y la fecha, por ejemplo `0.1.0-2026-12-28`. Guarda solo la última copia. Si la copia no se puede hacer, no actualiza y OSME sigue como estaba.

**Si se va la luz mientras actualiza**, encienda la máquina y abra otra vez el instalador de la versión nueva: termina lo que faltaba.

Esa copia es para volver atrás si una actualización sale mal. **No sustituye a sus respaldos**: está en el mismo disco que los datos.

## Reparar

Abra otra vez el instalador de la versión que tiene. Repone lo que falte del programa y no toca los datos. También sirve si, después de dos años, el navegador de la máquina del servidor vuelve a avisar del certificado.

## Volver a la versión anterior

Solo si una actualización salió mal. Se pierde lo que se haya registrado después de actualizar.

1. Desinstale OSME. Los datos se quedan.
2. Haga clic derecho en el botón Inicio y elija **Terminal (Administrador)** o **Windows PowerShell (Administrador)**.
3. Aparte los datos de ahora. No los borre todavía:

   ```powershell
   cd C:\ProgramData\OSME
   mkdir C:\osme-apartado
   move config, data, database C:\osme-apartado
   ```

4. Vea cómo se llama la copia, y tráigala. Cambie `0.1.0-2026-12-28` por el nombre que aparezca:

   ```powershell
   dir backup
   copy -Recurse backup\0.1.0-2026-12-28\* .
   ```

5. Abra el instalador de la versión anterior.

Compruebe que OSME abre y que están sus datos antes de borrar `C:\osme-apartado`.

**No use el Explorador para entrar a `C:\ProgramData\OSME`.** Cuando pide permiso y usted pulsa Continuar, deja a su cuenta con la entrada abierta para siempre. El siguiente instalador lo corrige en la carpeta principal, pero no en las de adentro. Desde la terminal no pasa.

## Usar los datos de un respaldo suyo

Si recupera `C:\ProgramData\OSME` desde un respaldo hecho por usted, el instalador avisa que no es la carpeta que creó OSME y no instala nada: así nadie puede poner ahí otra en su lugar. **No la borre.** El respaldo tiene que haberse hecho con OSME desinstalado o con sus dos servicios detenidos; si no, la base de datos puede venir incompleta.

1. Abra una terminal de administrador, como en la sección anterior, y aparte el respaldo:

   ```powershell
   move C:\ProgramData\OSME C:\osme-respaldo
   ```

2. Instale OSME, de la misma versión que el respaldo o de una más nueva, y después desinstálelo. Así queda hecha su carpeta.
3. Cambie los datos vacíos por los suyos:

   ```powershell
   cd C:\ProgramData\OSME
   del -Recurse -Force config, data, database
   copy -Recurse C:\osme-respaldo\config, C:\osme-respaldo\data, C:\osme-respaldo\database .
   ```

4. Abra otra vez el instalador. Se entra con las cuentas y contraseñas del respaldo.

## Quitar OSME

En Configuración, Aplicaciones, busque **OSME** y elija **Desinstalar**. Windows dice que se va también "su información relacionada", pero solo se va el programa. Los datos se quedan en `C:\ProgramData\OSME`: si vuelve a instalar OSME, los usa.

Para borrarlos también, después de desinstalar borre esa carpeta. No se pueden recuperar.

## Para quien da soporte

| Qué | Dónde |
|---|---|
| Programa | `C:\Program Files\OSME`, con las licencias de lo que trae en `licenses` |
| Datos | `C:\ProgramData\OSME`: `config`, `data` (adjuntos y certificado), `database` y `backup`. Solo los leen los administradores |
| Servicios | `OSME` y `OSME-PostgreSQL`, cada uno con su propia cuenta |
| Puerto | 5080, o el siguiente libre. Está en `config\osme.json` |
| Base de datos | PostgreSQL 18 en un puerto desde el 54320, solo para la misma máquina. Ese puerto queda apartado en Windows |
| Si se cae | Windows levanta OSME solo. Si lo que se cae es la base, OSME se cierra al minuto y Windows levanta los dos |
| Mensajes de OSME | Visor de eventos, Registros de Windows, Aplicación, origen `Osme.Host` |
| Mensajes de la base | `database\log`, un archivo por día de la semana |
| Instalar sin pantallas | `osme-setup-<versión>-x64.exe /VERYSILENT /SUPPRESSMSGBOXES /LOG="C:\osme.log"`. Termina en 0 si OSME quedó funcionando. La contraseña se pide después: desde el menú Inicio, o en una terminal de administrador (PowerShell) con `& "C:\Program Files\OSME\server\Osme.Host.exe" --settings-file C:\ProgramData\OSME\config\osme.json --issue-system-password` |
