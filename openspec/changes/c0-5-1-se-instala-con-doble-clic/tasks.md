# Tareas · se instala con doble clic

Ordenadas por dependencia real: decisiones → lo que no está verificado → servidor → instalador → comprobación automática → documentos → PC real → cierre. Cada tarea se cierra con un comando o una comprobación visible, y la evidencia se anota aquí con fecha.

## 1. Decisiones

- [x] 1.1 Decidir con un desarrollador las preguntas abiertas de la propuesta y lo que las decisiones 0037 y 0018 dejaron para este change. Cierra: `design.md` con cada decisión y lo descartado. **2026-12-26:** las tomó David De Leon (DataDave-Dev), respondiendo preguntas con opciones.
- [x] 1.2 Autorizar, cambiar o retirar las nueve propuestas del agente. **Ninguna tarea de código empieza antes.** Cierra: ninguna queda sin autorizar. **2026-12-26:** David De Leon (DataDave-Dev) autorizó las nueve sin cambios (`design.md`, decisión 16).

## 2. Lo que está supuesto, sin verificar

Se prueba en una máquina `windows-2025` de GitHub, con un flujo de trabajo de prueba en la rama. Si algo no sale como se supuso, se pregunta antes de seguir.

- [x] 2.1 Recortar el zip de PostgreSQL 18 a lo que OSME usa y crear una base con él. Cierra: peso anotado, `initdb` con ICU correcto, y el orden de Andrés, Ángel, Nora, Ñandú, Zoila. **2026-12-28** (corrida 52316132889 de `spike-windows`, rama `test/windows-assumptions`): con `bin`, `lib` y `share` queda en 144 MB, 26 MB comprimido (el servidor, 125 y 35). `initdb` con ICU `es` correcto y el orden da Andrés, Ángel, Nora, Ñandú, Zoila. SHA-256 del zip 18.7-2: `74F3740A2E7844118857F297C2067D226F8F2B0652DE96022CE54BB27CD60A79`.
- [x] 2.2 Registrar los dos servicios con cuentas propias de pocos permisos, sin tocar el PostgreSQL 17 que ya trae la máquina. Cierra: los dos en marcha, sus cuentas y los permisos de sus carpetas anotados. **2026-12-28, parcial** (misma corrida): `OSME-PostgreSQL` en marcha con `NT SERVICE\OSME-PostgreSQL`, solo en 127.0.0.1:54320; a su carpeta entran esa cuenta, SYSTEM y administradores, y un usuario sin permisos recibe `Access is denied` en la base y en la conexión. El PostgreSQL 17 siguió en marcha. El servicio `OSME` (corrida 52322321123): en marcha con `NT SERVICE\OSME`, arranque automático, depende de `OSME-PostgreSQL`, responde al segundo de arrancar y vuelve solo si se le mata; un usuario sin permisos lee 0 bytes de `osme.json` y del certificado.
- [x] 2.3 Saber qué bibliotecas de Visual C++ pide PostgreSQL y llevarlas en el instalador. Cierra: la lista de lo que cargan sus ejecutables, y que arranca usando solo las del instalador. **2026-12-28** (misma corrida): `vcruntime140.dll`, `vcruntime140_1.dll` y `msvcp140.dll`. Copiadas junto a PostgreSQL, el servidor en marcha cargó esas tres de su carpeta y no de Windows. Un Windows que no las tenga se prueba en 7.1.
- [x] 2.4 Que Inno Setup lea la contraseña directo del programa, sin archivo. Cierra: una prueba mínima que la enseña, y su registro sin ella. **2026-12-28:** Inno Setup lee la salida sin archivo (misma huella SHA-256 que la contraseña) y su registro no la trae; enseñada en pantalla y copiada con su botón en la corrida 52345569732 de `installer` (`documents/imagenes/instalador-listo.png`).
- [x] 2.5 Que Edge abra sin aviso con el certificado registrado. Cierra: una visita automática a `https://localhost` sin ignorar errores de certificado. **2026-12-28** (misma corrida): sin registrar el certificado, Edge y Chrome no llegan a la entrada; registrado, los dos la muestran en `https://localhost:5080` sin ignorar errores. Al almacén de Windows va solo la parte pública.

## 3. Servidor

- [x] 3.1 La versión en `Directory.Build.props`, y que el servidor la lleve. Cierra: una prueba que la lee del ensamblado. **2026-12-28:** `The_server_carries_the_version_written_in_the_repository` en verde; sin `<Version>` falla.
- [x] 3.2 Pruebas primero: el archivo de configuración aporta la conexión, el puerto y las carpetas; si no existe o no se puede leer, el servidor no arranca y dice cuál; sin el argumento, todo sigue como hoy. Cierra: fallan contra el código anterior. **2026-12-28:** 4 pruebas en `InstalledServerTests` (10 casos); la del puerto y las carpetas corre el programa real y se agregó hoy. Con el argumento sin efecto fallan los 10.
- [x] 3.3 El argumento del archivo de configuración. Cierra: las de 3.2 en verde. **2026-12-28:** en verde, dentro de `dotnet test` completo: 1089 pruebas, ninguna omitida.
- [x] 3.4 Pruebas primero, contra Postgres real: la orden de contraseña nueva en una base vacía, con la cuenta ya creada y con un servidor en marcha; su salida trae solo la contraseña y su registro no la trae. Cierra: fallan sin la orden. **2026-12-28:** 3 pruebas que corren el programa en su propio proceso contra Postgres real; sin la orden fallan las dos que la usan con base. La tercera, sin base, comprueba que no enseña nada y pasa igual en los dos casos.
- [x] 3.5 La orden de contraseña nueva. Cierra: las de 3.4 en verde. **2026-12-28:** en verde, en la misma corrida.
- [x] 3.6 Pruebas primero: creada como servicio de Windows, la cuenta de sistema no deja contraseña en el registro y dice cómo pedirla. Cierra: falla contra el código anterior. **2026-12-28:** `Where_the_log_must_not_carry_it…`, al crear y al reiniciar; fallan los dos casos sin el cambio. Prueba la regla, no el servicio: que Windows la active se comprueba en 3.7 y 5.2.
- [x] 3.7 Correr como servicio de Windows, y 3.6 en verde. Cierra: `dotnet test` completo y el servicio en marcha en Windows. **2026-12-28:** `dotnet test` completo en Linux, 1089 en verde contra PostgreSQL 17.12 y 18.7, y compilación sin advertencias. Como servicio en Windows (corrida 52322321123) queda en marcha; el Visor de eventos dice cómo pedir la contraseña y no trae ninguna.
- [x] 3.8 Pruebas del servidor también en PostgreSQL 18 en la integración continua. Cierra: las dos versiones en verde. **2026-12-28:** en la PC de desarrollo, 1089 en verde en PostgreSQL 17.12 y 1089 en 18.7. En GitHub, `build-and-test` (17) y `server-on-postgres-18` en verde, corrida 52320974417.

## 4. Instalador

- [x] 4.1 Compilar el instalador con un solo comando: servidor autocontenido, interfaz, TI interno y PostgreSQL con su huella comprobada. Cierra: el `.exe` y su peso; una huella cambiada detiene la compilación. **2026-12-28** (corrida 52321731283 de `installer`): `installer/windows/build.ps1` deja `osme-setup-0.1.0-x64.exe`, 62.6 MB. Con otra huella se detiene diciendo la esperada y la encontrada, y no deja `.exe`.
- [x] 4.2 Comprobaciones previas: Windows, procesador, permiso y espacio. Cierra: cada caso probado con valores simulados. **2026-12-28:** 19 casos simulados de la máquina, y 16 más de versiones, puertos y configuración, en `installer/windows/tests/checks.iss`; con dos reglas cambiadas a propósito fallan los tres que deben. En Windows, quien no administra la máquina recibe la petición de un administrador, y sin él no cambia nada; sin espacio dice cuánto falta (corrida 52345569732 de `installer`).
- [x] 4.3 Instalar: carpetas y permisos, clave al azar, base, servicios y puertos libres. Cierra: OSME atiende tras una instalación silenciosa. **2026-12-28** (corrida 52345569732 de `installer`): con `/VERYSILENT`, OSME atiende; el 5080 estaba ocupado y tomó el 5081; dos servicios con cuenta propia; la base solo en 127.0.0.1; el PostgreSQL 17 de la máquina siguió en marcha. Una carpeta de datos que no hizo OSME no se toca, ni la que alguien vuelve a crear después de borrarla.
- [x] 4.4 Casilla de la red, regla del cortafuegos y aviso de red pública. Cierra: la regla con sus perfiles, y ninguna sin la casilla. **2026-12-28** (corrida 52345569732 de `installer`): una regla, `Domain, Private`, solo para el puerto de OSME; ninguna sin la casilla; el aviso sale con la red pública y no con la privada.
- [x] 4.5 Certificado de confianza, y su cambio al reparar. Cierra: uno solo registrado después de renovarlo. **2026-12-28** (corrida 52345569732 de `installer`): tras renovarlo y reparar queda registrado solo el nuevo; al desinstalar no queda, y el certificado ajeno con el mismo nombre de máquina sigue en su sitio.
- [x] 4.6 Última pantalla: dirección, contraseña con copiar, avisos y navegador. Cierra: capturas en español e inglés. **2026-12-28** (corrida 52345569732 de `installer`): `documents/imagenes/instalador-listo.png` e `instalador-listo-en.png`; la contraseña que enseñan entra, el botón la copia y se abre el navegador en la dirección.
- [x] 4.7 Acceso del menú Inicio para una contraseña nueva. Cierra: la nueva entra, la anterior no, y OSME no se detuvo. **2026-12-28** (corrida 52345569732 de `installer`): la nueva entra y solo deja cambiarla, la anterior no, se cierra la sesión de `system` y no la de Ana, y el proceso de OSME es el mismo. Sin administrador no cambia nada.
- [x] 4.8 Actualizar encima, reparar y rechazar una versión más vieja, con la copia previa. Cierra: los seis escenarios de la spec. **2026-12-28** (corrida 52345569732 de `installer`): los seis: más nueva, más vieja, no cabe la copia, no arranca, reparar y segunda actualización; además, la copia que falla a medias deja OSME como estaba, y volver a la versión anterior con la copia, como dice la guía. La prueba encontró un defecto: Windows levantaba el servicio caído a mitad de la reparación; ahora queda deshabilitado mientras se trabaja.
- [x] 4.9 Desinstalar y reinstalar conservando los datos. Cierra: los dos escenarios de la spec. **2026-12-28** (corrida 52345569732 de `installer`): no quedan servicios, programa, accesos, regla ni certificado; los datos siguen y el desinstalador dice dónde; al reinstalar están las cuentas, el ticket y su adjunto.
- [x] 4.10 Textos en español e inglés y avisos de licencia de lo que va dentro. Cierra: ningún texto fijo fuera de los archivos de idioma. **2026-12-28** (corrida 52345569732 de `installer`): textos en `texts.*.isl` y `new-password.*.isl`; en los `.iss` no queda ninguno para la persona. Las licencias van en `licenses`, y un componente sin la suya detiene la compilación.

## 5. Comprobación automática y release

- [x] 5.1 Flujo de trabajo que en cada cambio compila el instalador y prueba en Windows instalar, entrar, actualizar, desinstalar y reinstalar, junto a un PostgreSQL ajeno y con el 5080 ocupado. Cierra: verde en un pull request, y rojo con un fallo puesto a propósito. **2026-12-28:** en verde en la corrida 52347609277 de `installer`, unos 8 minutos de prueba. Con un fallo puesto a propósito en la rama de ensayos (la base no deja entrar a OSME) queda en rojo y dice por qué: corrida 52347651483. Con las correcciones de la revisión, 122 comprobaciones en verde: corrida 52369695913.
- [x] 5.2 Que esa prueba busque la contraseña temporal en el Visor de eventos, las carpetas y los registros. Cierra: no aparece. **2026-12-28** (corrida 52345569732 de `installer`): ninguna contraseña temporal, ni nada con su forma, en el Visor de eventos, las carpetas de datos, los registros del instalador ni la carpeta temporal; una puesta a propósito sí se encuentra.
- [ ] 5.3 Flujo de trabajo de la etiqueta: borrador con el `.exe` y su huella, y fallo si la versión no coincide. Cierra: probado sin publicar nada, con un desarrollador empujando la etiqueta de prueba. **2026-12-28, parcial:** construido en `.github/workflows/installer.yml`. Falta probarlo: la etiqueta la empuja un desarrollador.

## 6. Documentos

- [ ] 6.1 `documents/guias/instalar-en-windows.md`: descargar, comprobar la huella, el aviso de Windows con su captura, otras máquinas, recuperar la contraseña, actualizar, volver atrás con la copia y desinstalar. Dice que no está soportado detrás de un proxy. **2026-12-28, parcial:** escrita. Falta la captura del aviso de Windows, que sale en 7.1.
- [x] 6.2 README en los dos idiomas, `primer-arranque.md`, `arquitectura.md`, `releases.md` y `backlog-0.1.md`. **2026-12-28.**

## 7. En una PC real

La corre David De Leon (DataDave-Dev).

- [ ] 7.1 En un Windows 11 sin herramientas de desarrollo: de la descarga al primer ticket, siguiendo solo la guía. Cierra: captura del aviso de Windows y lo que haya estorbado.
- [ ] 7.2 Reiniciar la PC y entrar sin instalar nada más; entrar desde otra PC y desde un celular; Chrome y Edge sin advertencia en la del servidor.
- [ ] 7.3 Actualizar encima, volver a la versión anterior con los comandos de la guía, desinstalar y reinstalar, con datos de verdad.

## 8. Cierre

- [ ] 8.1 Criterios de `documents/proceso/calidad.md`, con su evidencia y `trazabilidad.md`. **2026-12-28, parcial** (`aed56f3`, corridas 52369695946 de `ci` y 52369695913 de `installer`):
  - 1, compila: 0 advertencias y 0 errores. 2, pruebas: servidor 1098 de 1098 en PostgreSQL 17 y otras tantas en 18; interfaz 375; de extremo a extremo 21; instalador 122 comprobaciones en Windows Server 2025. 3, lint: limpio.
  - 4, trazabilidad: 43 de 47 escenarios con su prueba; 4 esperan a una persona (7.1, 7.2 y 5.3). **No se cumple todavía.**
  - 5, sin pendientes de autorizar: decisión 19 completa. 8 y 9, revisión: ver 8.2.
  - 6, equipo real: **falta**, sección 7. 7, reglas de arquitectura: sin tablas ni textos fijos nuevos, aviso de licencia en cada archivo nuevo, sin secretos en el código.
  - Sin prueba automática: que la contraseña salga también en la pantalla de error (se vio el 2026-12-28 en un Windows simulado, Wine) y que el instalador termine bien si Windows no acepta el certificado.
- [x] 8.2 Una revisión independiente completa de código y de seguridad, y una comprobación corta de lo corregido (decisión 0045). **2026-12-28:** revisión de `787693a`, 18 hallazgos (1 crítico, 3 altos, 8 medios, 6 bajos), y comprobación corta de `44d3f0b`: críticos y altos cerrados, y cuatro defectos nuevos, ninguno crítico ni alto, ya corregidos en `aed56f3` con su prueba. Cada hallazgo y quién lo decidió, en la decisión 19 de `design.md`. Las correcciones de la comprobación corta no las miró otro agente: la 0045 pide una sola.
- [ ] 8.3 Firma de un desarrollador.
- [ ] 8.4 Archivar el change y pasar sus specs a las vigentes.
