## Context

Motivo y alcance: ver `proposal.md`. Decisiones de todo el proyecto que este change cumple: [0044](../../../documents/decisiones/0044-la-0-1-solo-instala.md) (solo instalador), [0046](../../../documents/decisiones/0046-instalador-de-windows.md) (instalador de Windows), [0047](../../../documents/decisiones/0047-como-se-arma-un-release.md) (release), [0018](../../../documents/decisiones/0018-firma-del-instalador.md) (sin firma de código) y [0029](../../../documents/decisiones/0029-cuenta-de-sistema.md) (cuenta `system`).

**Verificado el 2026-12-26, leyendo el código o la fuente oficial:**

- El servidor toma la conexión de `OSME_DB` y las rutas de `Osme:DataPath` y `Osme:PackagesPath`, relativas a su carpeta. No sabe correr como servicio de Windows.
- `SystemAccount.EnsureAsync` escribe la contraseña temporal en el registro, en el nivel más alto. Cuentas y sesiones viven en la base, y un candado de Postgres ordena dos arranques simultáneos: se puede cambiar la contraseña con el servidor andando.
- `InstallationCertificate` crea un certificado propio de 2 años con el nombre de la máquina y `localhost`, y en Windows ya protege su archivo.
- Las listas ordenan con `lower(nombre)`: el orden de los acentos depende de cómo se cree la base.
- La máquina `windows-2025` de GitHub trae Inno Setup 6.7.1 y un PostgreSQL 17 instalado: sirve para probar que OSME convive con otro.
- PostgreSQL se ofrece para Windows en un zip pensado para ir dentro de otro instalador. El de la 18.4 pesa 337 MB, con herramientas que OSME no usa.
- .NET 10 ya no da soporte a Windows 10 Home ni Pro. PostgreSQL 18 se prueba en Windows Server 2022 y 2025.

**Supuesto, sin verificar.** Se comprueba en la sección 2 de `tasks.md`, antes de construir encima:

- Que `initdb` y el registro del servicio funcionan desde un instalador con permiso de administrador y con cuentas virtuales de servicio.
- Que el zip trae soporte de ICU, y que una base creada con él ordena bien "Ángel" y "Ñandú".
- Que PostgreSQL necesita las bibliotecas de Visual C++. Un Windows recién instalado puede no tenerlas, y la máquina de GitHub sí las trae: **ahí no se notaría la falta**.
- Que Chrome y Edge dejan de avisar con el certificado registrado como de confianza en la máquina.
- Que Inno Setup puede leer la salida de un programa sin pasar por un archivo.
- Cuánto pesa el instalador ya recortado.

## Goals / Non-Goals

**Goals:**

- Que alguien sin conocimientos técnicos llegue de la descarga al alta de su empresa sin instalar nada más ni leer una consola.
- Que nadie pierda datos por actualizar o desinstalar.
- Que instalar OSME no debilite la máquina: servicios con pocos permisos, base cerrada a la red y ninguna contraseña a la vista de otros usuarios.
- Que cada cambio del repositorio pruebe el instalador de verdad, en Windows.

**Non-Goals:**

- Instalar paquetes desde archivo y su firma, actualizador con un clic, respaldos programados, restauración con un clic, Linux y Mac (entrega 0.7).
- Firma de código del instalador (se retoma al terminar la 0.1).
- Cambiar de versión mayor de PostgreSQL.
- Funcionar detrás de un proxy.

## Decisions

Las tomó David De Leon (DataDave-Dev) el 2026-12-26, respondiendo preguntas con opciones, antes de escribir este documento.

### 1. Inno Setup, en `installer/windows/`

Decisión 0046, puntos 1 y 2, con lo descartado.

### 2. PostgreSQL 18 propio, siempre

Servicio aparte, puerto 54320 o el siguiente libre, solo para la misma máquina. No busca ni usa otro PostgreSQL. **Descartado:** ofrecer usar el que ya exista.

### 3. En qué Windows instala

Windows 11 y Server 2022 en adelante. En Windows 10 avisa que Microsoft ya no lo actualiza y que no está probado, y deja seguir. En anteriores, en 32 bits y en ARM no instala y dice por qué. **Descartado:** rechazar Windows 10; prometer Windows 10 y Server 2016 sin aviso.

### 4. La contraseña temporal de `system` se muestra al terminar

La última pantalla enseña el usuario y la contraseña, con un botón para copiarla. Entrar con ella sigue obligando a cambiarla. Si la instalación encontró datos anteriores no hay contraseña que enseñar, y dice que se entra con las cuentas de siempre. **Descartado:** elegirla en el instalador (repetiría las reglas de contraseña); un pase de un solo uso (una puerta nueva, y reabre la decisión 0029).

### 5. Otra contraseña temporal desde el menú Inicio

Un acceso pide permiso de administrador de Windows, genera una nueva, la enseña y cierra las sesiones de `system`. No reinicia OSME ni interrumpe a nadie. **Descartado:** solo el comando documentado.

### 6. La contraseña temporal nunca llega al registro de Windows

Cuando OSME corre como servicio de Windows no la escribe: deja dicho que la cuenta existe y cómo pedir otra. El instalador y el acceso la reciben directo del programa que la genera, sin archivo de por medio. Cierra el pendiente del `0-2-2` sobre el Visor de eventos. En consola y fuera de Windows no cambia nada.

### 7. Puerto 5080, o el siguiente libre, sin preguntar

La última pantalla enseña la dirección completa. Al actualizar se conserva el que ya tenía. **Descartado:** preguntar.

### 8. La red se abre con una casilla marcada

"Permitir entrar desde otras máquinas de la red" viene marcada y se puede quitar. La regla del cortafuegos vale en redes privadas y de dominio, nunca en públicas. Si Windows tiene la red actual como pública, la última pantalla avisa que las demás máquinas no podrán entrar y cómo cambiarlo. **Descartado:** casilla sin marcar; abrir sin preguntar.

### 9. El certificado queda como de confianza en esa máquina

Solo ahí, y se quita al desinstalar. En las demás máquinas el aviso del navegador sale una vez, como hoy. Al renovarse el certificado, a los 2 años, vuelve a salir también en la del servidor; abrir de nuevo el instalador lo quita. **Descartado:** dejar el aviso y solo explicarlo; darle a OSME permisos para registrar él mismo su certificado.

### 10. Programa y datos separados, con pocos permisos

El programa va en Archivos de programa y los datos en ProgramData. OSME y su base corren con cuentas propias que solo alcanzan lo suyo. La clave de la base se genera al azar en cada instalación y solo la leen los administradores y OSME.

### 11. Actualizar encima

Una versión más nueva cambia el programa y conserva datos, puerto y configuración; la misma repara; una más vieja se rechaza. Antes comprueba el espacio y copia los datos con OSME detenido. Si la copia falla no actualiza, y todo queda como estaba. Guarda solo la copia más reciente. **Descartado:** actualizar sin copia; no permitir actualizar.

### 12. Desinstalar conserva los datos

Quita programa, servicios, regla del cortafuegos, confianza del certificado y accesos. No ofrece borrar los datos: dice en qué carpeta quedaron. Reinstalar los vuelve a usar. **Descartado:** preguntar, con conservar ya elegido, que era lo que decía la propuesta.

### 13. El orden alfabético no depende de Windows

La base se crea con las reglas de orden de ICU, que respetan acentos y eñes igual en cualquier idioma de Windows.

### 14. Sin proxy en la 0.1

El límite de intentos de entrada cuenta por dirección, y detrás de un proxy todos comparten una. El instalador no pone ninguno y la guía dice que no está soportado. Se retoma al abrir OSME a internet.

### 15. Cómo se prueba

En cada cambio, GitHub Actions compila el instalador en Windows e instala, entra, actualiza, desinstala y reinstala. Antes de cerrar, David lo prueba en una PC real. Lo que la máquina de GitHub no puede demostrar se comprueba ahí: el aviso de Windows al abrir el `.exe`, reiniciar la PC, un Windows sin las bibliotecas de Visual C++, entrar desde otra máquina y que Chrome y Edge no avisen.

### 16. Nombres y valores, autorizados

Las nueve propuestas del agente, autorizadas sin cambios por David De Leon (DataDave-Dev) el 2026-12-26:

| # | Qué | Valor |
|---|---|---|
| a | Nombre del archivo | `osme-setup-<versión>-x64.exe` |
| b | Servicios de Windows | `OSME` y `OSME-PostgreSQL`. El primero espera al segundo, y los dos arrancan con la máquina y se levantan solos si se caen |
| c | Carpetas de datos | `C:\ProgramData\OSME\` con `config`, `data`, `database` y `backup` |
| d | Archivo de configuración | `config\osme.json`, con el puerto y la conexión a la base. El servidor lo recibe por el argumento `--settings-file` |
| e | Orden para una contraseña nueva | `--issue-system-password`: genera, enseña y termina, sin quedarse atendiendo. `--reset-system-password` sigue igual |
| f | Usuario y base | `osme` en los dos. El superusuario de PostgreSQL no puede entrar por la red ni desde la misma máquina |
| g | Si después de actualizar OSME no arranca | El instalador lo dice, con la carpeta de la copia. Volver atrás es a mano, con la guía: la restauración con un clic es de la 0.7. **Descartado:** volver atrás solo |
| h | Descarga de PostgreSQL al compilar | Del sitio que enlaza postgresql.org, y se rechaza si su huella SHA-256 no es la anotada en el repositorio |
| i | Licencias | El instalador muestra la LGPL y deja en la carpeta del programa los avisos de PostgreSQL, .NET, Inno Setup y demás componentes |

### 17. Valores del instalador, autorizados

Los decidió David De Leon (DataDave-Dev) el 2026-12-28, respondiendo preguntas con opciones, antes de construir de la tarea 4.2 en adelante:

| # | Qué | Valor |
|---|---|---|
| a | Espacio libre para una instalación nueva | 2 GB. Al actualizar se suma lo que pese la copia de los datos. **Descartado:** 1 GB; 5 GB |
| b | Idioma si Windows no está en español ni en inglés | Inglés. **Descartado:** español |
| c | Icono del instalador y de los accesos | El logo de OSME, en un `.ico` hecho desde `brand/osme/osme-logo.svg`. **Descartado:** el de Inno Setup |
| d | Dónde busca puerto libre | Del 5080 al 5179 para OSME y del 54320 al 54419 para su base. Si no hay ninguno, no instala y lo dice |
| e | Cuánto espera a que OSME responda | Hasta 60 segundos antes de decir que no arrancó |
| f | Dónde va la lógica | Toda dentro de Inno Setup, sin scripts de PowerShell |
| g | Editor en la lista de programas de Windows | `OSME` |

### 18. Carpeta ajena, menú Inicio, copia y registro de la base

Los decidió David De Leon (DataDave-Dev) el 2026-12-28, respondiendo preguntas con opciones:

| # | Qué | Valor |
|---|---|---|
| a | Si `C:\ProgramData\OSME` existe y no la creó OSME | No instala, y dice qué carpeta es y que hay que moverla o borrarla. Cualquier usuario puede crearla antes y dejar algo dentro. **Descartado:** apartarla con otro nombre; usarla |
| b | Accesos del menú Inicio | Dos: "OSME", que abre el navegador en su dirección, y "OSME - Contraseña nueva para system". **Descartado:** solo el segundo |
| c | Carpeta de la copia previa a actualizar | `backup\<versión>-<fecha>`, por ejemplo `backup\0.1.0-2026-12-28`. **Descartado:** solo la versión |
| d | Registro de PostgreSQL | En `database\log`, un archivo por día de la semana que se reescribe solo. **Descartado:** el Visor de eventos, que cualquier usuario puede leer |

### 19. Lo que cambió con la revisión independiente

La revisión del 2026-12-28 dio un hallazgo crítico, tres altos, ocho medios y seis bajos. Los cuatro primeros se corrigieron sin preguntar, como manda `calidad.md`. Los demás los decidió David De Leon (DataDave-Dev) el 2026-12-28, uno por uno, respondiendo preguntas con opciones: **todos se corrigen ahora**.

| # | Gravedad | Qué pasaba | Cómo queda |
|---|---|---|---|
| 1 y 2 | Crítico y alto | Un usuario sin permisos podía crear la carpeta de datos entre que el instalador la miraba y la usaba, y llegar a administrador. En Windows, el instalador adoptó la carpeta ajena | La carpeta nace ya cerrada, en una sola operación, y se comprueba antes de leer nada de ella |
| 3 | Alto | Cada actualización o reparación abría los datos por un momento. En Windows, un usuario sin permisos leyó la clave de la base | Los permisos se ponen en una sola operación y nunca se quitan |
| 4 | Alto | Una marca que no se pudo borrar hacía que la siguiente actualización borrara la base | La marca no cuenta si ya hay una versión anotada |
| 5 | Medio | Al actualizar se borraba de `backup` una carpeta de otro | Solo se borra lo que se llama `<versión>-<fecha>` |
| 6 | Medio | Los servicios podían quedar deshabilitados | Vuelven termine como termine el instalador. Solo se deshabilita el que ya se había caído, así que un corte de luz durante la copia no deja OSME apagado |
| 7 | Medio | Windows espera 30 segundos a un servicio, y OSME respondía al final | Responde primero y se prepara después |
| 8 | Medio | Si la primera instalación fallaba al final, la contraseña no se enseñaba | También sale en la pantalla de error |
| 9 | Medio | Si PostgreSQL se caía, Windows no lo levantaba | OSME se cierra tras 60 segundos sin base, y Windows levanta los dos. PostgreSQL tiene 10 minutos para ordenar sus datos tras un corte de luz, en lugar de 60 segundos |
| 10 | Medio | Windows podía dar a otro el puerto de la base al reiniciar | Se aparta al instalar y se suelta al desinstalar |
| 11 | Medio | El certificado que se vuelve de confianza salía de una carpeta donde escribe el servicio | OSME lo entrega con `--certificate-to-trust`, y se niega si sirve para algo más que esta máquina. Ya no se escribe `osme-certificate.cer` |
| 12 | Medio | Bastaba el dueño para dar por propia la carpeta de datos | También tiene que ser la misma carpeta, por su identificador en el disco |
| 13 | Bajo | Dos instaladores a la vez | Solo uno; y la versión se compara otra vez justo antes de instalar |
| 14 | Bajo | OSME podía dar la clave de la base sin cifrar | Solo acepta SCRAM |
| 15 | Bajo | Acciones de GitHub fijadas por etiqueta | Fijadas por su commit, en el flujo del instalador |
| 16 | Bajo | El Explorador deja a esa cuenta con permiso sobre los datos | Lo dice la guía, que ya no manda usar el Explorador (ver abajo) |
| 17 | Bajo | Actualizar pide reiniciar una y otra vez si OSME se desinstaló con la base mal cerrada | Al backlog |
| 18 | Bajo | Archivos de idioma y flujo sin aviso de licencia | Lo llevan |

Autorizó además, el mismo día: reparar con la misma versión pide los mismos 2 GB libres que instalar; en el Visor de eventos el origen es `Osme.Host`; los 10 minutos de PostgreSQL (**descartado:** 5; 30); y que, si Windows no deja registrar el certificado, el instalador termina bien y lo anota en su registro (**descartado:** avisar en la última pantalla; terminar con error).

**La comprobación corta**, del mismo día, dio 16 cerrados, el 16 a medias y el 17 en el backlog, y cuatro defectos nuevos que metieron las correcciones. David De Leon (DataDave-Dev) decidió el 2026-12-28 corregir ya los que le tocan:

| | Gravedad | Qué pasaba | Cómo queda |
|---|---|---|---|
| A | Medio, pérdida de datos | Si una actualización se cortaba a la mitad, la versión nueva podía cambiar los datos sin quedar anotada, y al reintentar se pisaba la única copia buena | La versión se anota con la copia ya hecha y antes de cambiar el programa. Desde ahí, reintentar no copia otra vez |
| B | Medio, pérdida de datos | A quien restauraba la carpeta desde su propio respaldo, el instalador le sugería borrarla | Sigue sin instalar, pero dice que son datos de OSME, que no los borre y cómo usarlos. También en la guía. **Descartado:** que el administrador confirme y se acepte la carpeta, porque reabre el 12 |
| C | Bajo, pérdida de datos | Detener OSME mientras se preparaba contaba como caída, y Windows lo volvía a levantar | Termina de prepararse, no atiende y avisa que se detuvo |
| 16 | Bajo, seguridad | El instalador solo quita permisos ajenos en la carpeta principal, y la guía prometía más | La guía manda usar una terminal de administrador, que no cambia permisos. **Descartado:** que el instalador limpie también las subcarpetas |

El cuarto, D (bajo, corrección), completa el 10: si una primera instalación se cortaba, el puerto que ya había apartado para la base quedaba apartado para siempre. Ahora se suelta antes de buscar uno.

**Descartado:** quitar las acciones de recuperación de Windows en lugar de deshabilitar el servicio: medido, no cancela un reinicio que ya estaba pendiente.

## Risks / Trade-offs

- **[Riesgo] La máquina de GitHub no se parece a la PC de una oficina.** → Lo que no demuestra está en la lista de la decisión 15 y lo prueba David.
- **[Riesgo] Un antivirus puede marcar un instalador sin firma y recién publicado.** → No hay remedio antes de la firma de código; la guía lo explica y publica la huella SHA-256.
- **[Riesgo] La copia previa duplica el espacio de los datos.** → Se comprueba antes, y solo se guarda la última.
- **[Aceptado] El certificado registrado como de confianza vale solo para esa máquina y su nombre.** Quien pudiera leer su clave privada ya sería administrador de ella.
- **[Aceptado] Quien administra la PC puede tomar la cuenta `system`.** Ya lo decía la decisión 0029.
- **[Aceptado] Las redes marcadas como públicas quedan cerradas.** Se avisa en vez de abrirlas.

## Migration Plan

- No hay instalaciones de Windows anteriores. Las de desarrollo siguen con sus variables de entorno, sin cambios.
- La integración continua agrega PostgreSQL 18 a las pruebas del servidor y conserva la 17.
- No cambia ninguna tabla.

## Open Questions

Ninguna. Lo que está supuesto sin verificar se comprueba en la sección 2 de `tasks.md`; si algo no sale como se supuso, se pregunta.
