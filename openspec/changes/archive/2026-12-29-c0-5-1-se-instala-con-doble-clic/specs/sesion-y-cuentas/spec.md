## MODIFIED Requirements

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
