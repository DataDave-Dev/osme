# Primer arranque

Qué pasa la primera vez que se abre una instalación de OSME, y cómo se cuida la cuenta de sistema. Los comandos para levantar el servidor están en el [README](../../README.es.md#levantar-el-entorno). Si OSME se instaló con el instalador de Windows, lea primero [instalar en Windows](instalar-en-windows.md): ahí la contraseña temporal la muestra el instalador, y no la consola.

## Entrar por primera vez

El servidor solo atiende por `https://`; quien escribe `http://` no conecta.

1. **Abre `https://localhost:5080`** en la máquina del servidor. Desde otro equipo o celular de la misma red, usa el nombre o la dirección IP de esa máquina: `https://<nombre-o-ip>:5080`.
2. **El navegador muestra una advertencia.** La conexión va cifrada con un certificado propio de la instalación, que el servidor genera en su primer arranque (queda en `src/Host/data/`) y que ninguna autoridad firmó; por eso el navegador no lo reconoce. En Chrome y Edge: **Opciones avanzadas** y luego **Continuar a localhost (no seguro)**; las palabras exactas cambian con el idioma del navegador. En Firefox: **Avanzado** y luego **Aceptar el riesgo y continuar**.

   ![Advertencia del navegador ante el certificado propio de la instalación](../imagenes/advertencia-certificado.png)

3. **Entra con la cuenta de sistema.** Toda instalación tiene una cuenta de administración, `system`, que el servidor crea al arrancar. Su contraseña temporal aparece una sola vez, en la consola del servidor (y en su registro). Como servicio de Windows no la escribe: el registro dice cómo pedir una.

   ```
   crit: Osme.Host[0]
         Access: temporary password of the system account system, written this once; whoever signs in with it must change it: xxxxx-xxxxx-xxxxx-xxxxx
   ```

   Escribe `system` y esa contraseña, con sus guiones, en la pantalla de entrada. Lo único que se puede hacer con ella es cambiarla por una propia. Vale desde cualquier equipo de la red: quien la tiene leyó la consola del servidor.
4. **Alta inicial.** Mientras la instalación no tiene empresa, lo siguiente que ve `system` pide, en cuatro pasos con una revisión al final, el nombre de la empresa y los datos de la cuenta personal del administrador. Se hace una sola vez. Al terminar sigue dentro `system`; la persona entra después con el usuario y la contraseña que se escribieron ahí.

## La cuenta de sistema

- **No se desactiva ni se le quitan roles**, y aparece en Usuarios sin acciones. Así la instalación nunca se queda sin quien la administre, aunque se desactive a todas las personas administradoras.
- **Al actualizar una instalación que ya tenía empresa**, el primer arranque crea `system` y escribe su contraseña temporal en la consola, igual que en una instalación nueva. La empresa y las demás cuentas no cambian. Conviene entrar con ella y cambiarle la contraseña en ese momento.
- **Si se pierde su contraseña**, o la temporal antes de usarla, se arranca el servidor una vez con `--reset-system-password`:

  ```sh
  dotnet run --project src/Host -- --reset-system-password
  ```

  En una instalación de Windows no hace falta: está **OSME - Contraseña nueva para system** en el menú Inicio, que no detiene el servidor. Lo mismo hace en cualquier sistema `--issue-system-password`: escribe la contraseña temporal nueva en la terminal donde se ejecuta y termina, con el servidor en marcha o sin él.

  Con `--reset-system-password`, el servidor escribe una contraseña temporal nueva en la consola, cierra las sesiones de `system`, le quita el bloqueo por intentos fallidos si lo tenía, y sigue arrancando. Los arranques siguientes van sin el argumento. Se escribe exacto y sin valor: con algo parecido (`--reset-system-password=true`) el servidor no arranca y dice cómo va.
- **Si una instalación anterior tiene una cuenta de persona con el usuario `system`**, el servidor no arranca y lo dice en la consola: ese usuario está reservado.
