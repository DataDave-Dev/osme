# Tareas · se instala con doble clic

Ordenadas por dependencia real: decisiones → lo que no está verificado → servidor → instalador → comprobación automática → documentos → PC real → cierre. Cada tarea se cierra con un comando o una comprobación visible, y la evidencia se anota aquí con fecha.

## 1. Decisiones

- [x] 1.1 Decidir con un desarrollador las preguntas abiertas de la propuesta y lo que las decisiones 0037 y 0018 dejaron para este change. Cierra: `design.md` con cada decisión y lo descartado. **2026-12-26:** las tomó David De Leon (DataDave-Dev), respondiendo preguntas con opciones.
- [x] 1.2 Autorizar, cambiar o retirar las nueve propuestas del agente. **Ninguna tarea de código empieza antes.** Cierra: ninguna queda sin autorizar. **2026-12-26:** David De Leon (DataDave-Dev) autorizó las nueve sin cambios (`design.md`, decisión 16).

## 2. Lo que está supuesto, sin verificar

Se prueba en una máquina `windows-2025` de GitHub, con un flujo de trabajo de prueba en la rama. Si algo no sale como se supuso, se pregunta antes de seguir.

- [ ] 2.1 Recortar el zip de PostgreSQL 18 a lo que OSME usa y crear una base con él. Cierra: peso anotado, `initdb` con ICU correcto, y el orden de Andrés, Ángel, Nora, Ñandú, Zoila.
- [ ] 2.2 Registrar los dos servicios con cuentas propias de pocos permisos, sin tocar el PostgreSQL 17 que ya trae la máquina. Cierra: los dos en marcha, sus cuentas y los permisos de sus carpetas anotados.
- [ ] 2.3 Saber qué bibliotecas de Visual C++ pide PostgreSQL y llevarlas en el instalador. Cierra: la lista de lo que cargan sus ejecutables, y que arranca usando solo las del instalador.
- [ ] 2.4 Que Inno Setup lea la contraseña directo del programa, sin archivo. Cierra: una prueba mínima que la enseña, y su registro sin ella.
- [ ] 2.5 Que Edge abra sin aviso con el certificado registrado. Cierra: una visita automática a `https://localhost` sin ignorar errores de certificado.

## 3. Servidor

- [ ] 3.1 La versión en `Directory.Build.props`, y que el servidor la lleve. Cierra: una prueba que la lee del ensamblado.
- [ ] 3.2 Pruebas primero: el archivo de configuración aporta la conexión, el puerto y las carpetas; si no existe o no se puede leer, el servidor no arranca y dice cuál; sin el argumento, todo sigue como hoy. Cierra: fallan contra el código anterior.
- [ ] 3.3 El argumento del archivo de configuración. Cierra: las de 3.2 en verde.
- [ ] 3.4 Pruebas primero, contra Postgres real: la orden de contraseña nueva en una base vacía, con la cuenta ya creada y con un servidor en marcha; su salida trae solo la contraseña y su registro no la trae. Cierra: fallan sin la orden.
- [ ] 3.5 La orden de contraseña nueva. Cierra: las de 3.4 en verde.
- [ ] 3.6 Pruebas primero: creada como servicio de Windows, la cuenta de sistema no deja contraseña en el registro y dice cómo pedirla. Cierra: falla contra el código anterior.
- [ ] 3.7 Correr como servicio de Windows, y 3.6 en verde. Cierra: `dotnet test` completo y el servicio en marcha en Windows.
- [ ] 3.8 Pruebas del servidor también en PostgreSQL 18 en la integración continua. Cierra: las dos versiones en verde.

## 4. Instalador

- [ ] 4.1 Compilar el instalador con un solo comando: servidor autocontenido, interfaz, TI interno y PostgreSQL con su huella comprobada. Cierra: el `.exe` y su peso; una huella cambiada detiene la compilación.
- [ ] 4.2 Comprobaciones previas: Windows, procesador, permiso y espacio. Cierra: cada caso probado con valores simulados.
- [ ] 4.3 Instalar: carpetas y permisos, clave al azar, base, servicios y puertos libres. Cierra: OSME atiende tras una instalación silenciosa.
- [ ] 4.4 Casilla de la red, regla del cortafuegos y aviso de red pública. Cierra: la regla con sus perfiles, y ninguna sin la casilla.
- [ ] 4.5 Certificado de confianza, y su cambio al reparar. Cierra: uno solo registrado después de renovarlo.
- [ ] 4.6 Última pantalla: dirección, contraseña con copiar, avisos y navegador. Cierra: capturas en español e inglés.
- [ ] 4.7 Acceso del menú Inicio para una contraseña nueva. Cierra: la nueva entra, la anterior no, y OSME no se detuvo.
- [ ] 4.8 Actualizar encima, reparar y rechazar una versión más vieja, con la copia previa. Cierra: los seis escenarios de la spec.
- [ ] 4.9 Desinstalar y reinstalar conservando los datos. Cierra: los dos escenarios de la spec.
- [ ] 4.10 Textos en español e inglés y avisos de licencia de lo que va dentro. Cierra: ningún texto fijo fuera de los archivos de idioma.

## 5. Comprobación automática y release

- [ ] 5.1 Flujo de trabajo que en cada cambio compila el instalador y prueba en Windows instalar, entrar, actualizar, desinstalar y reinstalar, junto a un PostgreSQL ajeno y con el 5080 ocupado. Cierra: verde en un pull request, y rojo con un fallo puesto a propósito.
- [ ] 5.2 Que esa prueba busque la contraseña temporal en el Visor de eventos, las carpetas y los registros. Cierra: no aparece.
- [ ] 5.3 Flujo de trabajo de la etiqueta: borrador con el `.exe` y su huella, y fallo si la versión no coincide. Cierra: probado sin publicar nada, con un desarrollador empujando la etiqueta de prueba.

## 6. Documentos

- [ ] 6.1 `documents/guias/instalar-en-windows.md`: descargar, comprobar la huella, el aviso de Windows con su captura, otras máquinas, recuperar la contraseña, actualizar, volver atrás con la copia y desinstalar. Dice que no está soportado detrás de un proxy.
- [ ] 6.2 README en los dos idiomas, `primer-arranque.md`, `arquitectura.md`, `releases.md` y `backlog-0.1.md`.

## 7. En una PC real

La corre David De Leon (DataDave-Dev).

- [ ] 7.1 En un Windows 11 sin herramientas de desarrollo: de la descarga al primer ticket, siguiendo solo la guía. Cierra: captura del aviso de Windows y lo que haya estorbado.
- [ ] 7.2 Reiniciar la PC y entrar sin instalar nada más; entrar desde otra PC y desde un celular; Chrome y Edge sin advertencia en la del servidor.
- [ ] 7.3 Actualizar encima, desinstalar y reinstalar, con datos de verdad.

## 8. Cierre

- [ ] 8.1 Criterios de `documents/proceso/calidad.md`, con su evidencia y `trazabilidad.md`.
- [ ] 8.2 Una revisión independiente completa de código y de seguridad, y una comprobación corta de lo corregido (decisión 0045).
- [ ] 8.3 Firma de un desarrollador.
- [ ] 8.4 Archivar el change y pasar sus specs a las vigentes.
