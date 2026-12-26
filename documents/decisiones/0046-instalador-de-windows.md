# 0046 — Instalador de Windows: Inno Setup, PostgreSQL 18 propio y en este repositorio

Fecha: 2026-12-26 · Estado: decidido · Decidió: David De Leon (DataDave-Dev) · Relacionado: [0001 base de datos](0001-base-de-datos.md), [0004 stack](0004-stack-dotnet-react.md), [0013 repositorio único](0013-repositorio-unico.md), [0018 firma del instalador](0018-firma-del-instalador.md), [0029 cuenta de sistema](0029-cuenta-de-sistema.md), [0044 la 0.1 solo instala](0044-la-0-1-solo-instala.md), change `0-5-1`

## Decisión

1. **Se construye con Inno Setup:** un solo `.exe` de doble clic, en español e inglés.
2. **Su código vive en este repositorio**, en `installer/windows/`. Cierra el "repositorio aparte o carpeta, por decidir" de la arquitectura.
3. **Lleva dentro su propio PostgreSQL 18**, siempre, aunque la máquina ya tenga otro, que no toca ni pregunta por él. Solo atiende a la misma máquina.
4. **Windows 11 y Server 2022 en adelante**, de 64 bits Intel o AMD. En Windows 10 instala con un aviso; en anteriores y en ARM no instala.
5. **OSME y su base corren como servicios con cuentas de pocos permisos.** El programa y los datos van en carpetas separadas.
6. **En Windows, la contraseña temporal de `system` no se escribe en el registro del sistema.** La enseñan el instalador al terminar y un acceso del menú Inicio que pide permiso de administrador. Fuera de Windows sigue como dice la decisión 0029.
7. **Desinstalar nunca borra los datos;** dice dónde quedaron.
8. **La 0.1 no se ofrece detrás de un proxy.**

El detalle está en el `design.md` del change `0-5-1`.

## Alternativas descartadas

- **WiX:** hace `.msi`, útil para repartir en muchas máquinas; OSME va en una sola. Es más complejo y su versión 7 cobra una cuota a quien gana más de 10 000 USD al año usándolo.
- **NSIS:** libre, pero el servicio, los idiomas y el desinstalador se programan a mano.
- **Usar un PostgreSQL ya instalado:** hace preguntas técnicas a gente no técnica y multiplica los casos por probar.
- **PostgreSQL 17**, con un año menos de soporte, y **19**, sin ninguna versión de corrección publicada.
- **Un repositorio aparte:** un cambio de OSME podría romper el instalador sin que nadie lo note.

## Consecuencias

- La integración continua corre las pruebas del servidor también en PostgreSQL 18.
- Pasar a otra versión mayor de PostgreSQL necesita su propio mecanismo. No está hecho.
