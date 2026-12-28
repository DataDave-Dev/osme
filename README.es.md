<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="brand/osme/osme-logo-dark.svg">
    <img src="brand/osme/osme-logo.svg" alt="OSME" width="360">
  </picture>
</p>

<p align="center">
  <strong>Open Source Modular Enterprise</strong> — ERP de código abierto, completo y modular.
</p>

<p align="center">
  <a href="https://github.com/DataDave-Dev/osme/actions/workflows/ci.yml"><img src="https://github.com/DataDave-Dev/osme/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/licencia-LGPL--3.0--or--later-blue" alt="Licencia: LGPL-3.0-or-later"></a>
  <a href="https://github.com/DataDave-Dev/osme/discussions"><img src="https://img.shields.io/github/discussions/DataDave-Dev/osme?label=discusiones" alt="Discusiones"></a>
  <a href="https://discord.gg/RMKhNJr2CF"><img src="https://img.shields.io/badge/discord-OSME-5865F2?logo=discord&logoColor=white" alt="Discord"></a>
</p>

<p align="center">
  <a href="README.md">English</a> · Español
</p>

<table>
  <tr>
    <td><img src="documents/imagenes/tickets.png" alt="Lista de tickets del módulo de TI interno"></td>
    <td><img src="documents/imagenes/usuarios.png" alt="Usuarios con sus roles y el estado de cada cuenta"></td>
  </tr>
  <tr>
    <td><img src="documents/imagenes/alta-inicial.png" alt="Alta inicial por pasos: empresa y cuenta del administrador"></td>
    <td><img src="documents/imagenes/entrada.png" alt="Pantalla de entrada con el logo de IT Desk"></td>
  </tr>
</table>

## Por qué OSME

Esto es lo que OSME se propone ser. Casi todo es plan y todavía no producto: lo que ya corre está en [Estado](#estado).

- **Convive con el ERP que ya tienes.** Cada módulo se instala por separado y funciona solo. Cada uno trae API pública documentada, avisos de eventos (webhooks) e importar y exportar Excel/CSV.
- **Se adapta a la empresa sin tocar el módulo.** Un documento (ticket, factura, póliza) se declara una vez, y de ahí salen tabla, validación, API, formulario, lista y bitácora. Lo común se configura desde pantalla; lo demás va en extensiones instalables que una actualización no pisa.
- **Se instala donde tú decidas.** El proyecto no opera ninguna nube: una instalación es una empresa con su base de datos, en la oficina o en el servidor que contrates. La meta de la fase 0 es un instalador de Windows de doble clic para gente no técnica.
- **Localización a fondo para México y Latinoamérica.** El núcleo es fiscalmente neutro; lo fiscal de cada país va en su propio paquete. México es el primero.
- **Sin edición de pago.** Todos los módulos oficiales son libres y completos.

## Estado

En construcción. Lo que corre hoy de punta a punta:

- Entrada con usuario y contraseña; cuentas, roles editables y permisos por módulo.
- Alta inicial por pasos: empresa y primera cuenta de administrador.
- Módulo de TI interno: un ticket se levanta desde el navegador, se toma o se asigna, se edita y pasa por sus estados (abierto, en proceso, resuelto, cerrado), con su historial a la vista.
- Cada ticket se conversa: comentarios, notas internas que no ve quien solo ve sus propios tickets, y archivos adjuntos.
- Catálogos configurables, empezando por la prioridad del ticket.
- Bitácora de cambios: cada alta y cada edición queda registrada con quién, cuándo y qué cambió, y se exporta a CSV o Excel.
- Toda la interfaz en español e inglés, en computadora y en celular.
- El servidor atiende a toda la red local, solo por conexión cifrada (HTTPS).

De la entrega 0.1 solo falta cerrar el instalador de Windows (change `0-5-1`): probarlo en una PC real y revisarlo.

Todavía no hay versión instalable. Mientras tanto, el instalador se puede [compilar desde el código](#compilar-el-instalador-de-windows).

## Módulos

Cada módulo tiene su propio logo. Esta lista crece conforme se construyen.

| | Módulo | Qué hace | Estado |
|---|---|---|---|
| <picture><source media="(prefers-color-scheme: dark)" srcset="brand/itdesk/osme-it-desk-logo-dark.svg"><img src="brand/itdesk/osme-it-desk-logo.svg" alt="OSME IT Desk" width="160"></picture> | **IT Desk** (TI interno) | Tickets de sistemas e inventario de equipos | En construcción |

## Cómo ayudar

OSME es un proyecto de comunidad abierta. Hay cuatro puertas, según lo que sepas hacer:

| Si eres… | Por dónde entrar |
|---|---|
| **Dev .NET o React** | Issues con [`good first issue`](https://github.com/DataDave-Dev/osme/labels/good%20first%20issue) y [`help wanted`](https://github.com/DataDave-Dev/osme/labels/help%20wanted) |
| **Traductor o te gusta documentar** | La documentación está en español y falta en inglés: issues con [`documentation`](https://github.com/DataDave-Dev/osme/labels/documentation) |
| **Gente de ERP o de negocio** (contabilidad, almacén, compras, TI) | Cuenta cómo se hace en tu empresa, en [Discusiones](https://github.com/DataDave-Dev/osme/discussions). No hace falta programar |
| **Autor de módulos o de una localización de país** | Todavía no se puede construir un módulo externo: la interfaz pública para extensiones aún no existe. Apúntate en [Discusiones](https://github.com/DataDave-Dev/osme/discussions) y di qué necesitas |

Para empezar hoy mismo:

- [#39](https://github.com/DataDave-Dev/osme/issues/39) — la validación de identificadores acepta un salto de línea al final (.NET).
- [#34](https://github.com/DataDave-Dev/osme/issues/34) — el alta de cuenta marca sus pasos hechos solo con estilo (React, accesibilidad).
- [#44](https://github.com/DataDave-Dev/osme/issues/44) — en el detalle de una cuenta, Desactivar oculta la contraseña temporal sin borrar lo escrito (React).
- [#11](https://github.com/DataDave-Dev/osme/issues/11) a [#17](https://github.com/DataDave-Dev/osme/issues/17) — traducir al inglés un documento de `documents/`, uno por issue.

¿Dudas? Pregunta en [Discord](https://discord.gg/RMKhNJr2CF) o en [Discusiones](https://github.com/DataDave-Dev/osme/discussions).

Antes de mandar algo, lee la [guía para contribuir](CONTRIBUTING.es.md) y el [código de conducta](CODE_OF_CONDUCT.es.md).

## Hoja de ruta

Orden "operación primero": sigue el camino de la mercancía. Cada fase entrega algo que se instala y se usa.

| Fase | Qué funciona al terminar | Estado |
|---|---|---|
| 0 — Base + TI interno + instalador | Instalar en Windows con doble clic, crear empresa y usuarios, tickets de sistemas e inventario de equipos | En construcción |
| 1 — Productos + Inventario | Artículos, almacenes, entradas, salidas, existencias y costos | Pendiente |
| 16 — TI interno, segunda vuelta | Catálogo de servicios, tickets recurrentes, préstamos, contratos | Pendiente |
| 2 — Impuestos + Compras | Requisición → orden de compra → recepción → inventario | Pendiente |
| 3 — Paquete de IA | Asistente opcional que consulta y opera lo construido | Pendiente |
| 4 en adelante | Ventas y facturación, Contabilidad, Bancos, Soporte, CRM, Nómina, Punto de venta y más | Pendiente |

La tabla va en orden de construcción. Detalle y razones en la [hoja de ruta completa](documents/hoja-de-ruta/hoja-de-ruta.md).

## Levantar el entorno

Hace falta: SDK de .NET 10 (la versión exacta está en `global.json`), Node 24 con `pnpm`, y Docker.

```sh
cp .env.example .env                 # valores de desarrollo
docker compose up -d --wait          # PostgreSQL en localhost:5433
pnpm --dir src/web install
pnpm --dir src/web build             # deja la interfaz donde el servidor la sirve
dotnet build                         # compila todo y deja los paquetes en artifacts/packages
set -a; . ./.env; set +a             # exporta OSME_DB
dotnet run --project src/Host        # https://localhost:5080
```

Para trabajar en la interfaz con recarga: `pnpm --dir src/web dev` (redirige `/api` al servidor).

### Entrar por primera vez

Abre `https://localhost:5080` (solo `https://`), acepta la advertencia del navegador por el certificado propio de la instalación, y entra con el usuario `system` y la contraseña temporal que el servidor escribe una sola vez en su consola. Lo siguiente es el alta inicial: empresa y cuenta del administrador, en cuatro pasos.

Paso a paso, y qué hacer si se pierde esa contraseña: [primer arranque](documents/guias/primer-arranque.md).

### Compilar el instalador de Windows

En un Windows de 64 bits, con lo anterior (menos Docker), Inno Setup 6, y Visual Studio o sus Build Tools con C++:

```sh
pwsh installer/windows/build.ps1     # deja artifacts/installer/osme-setup-<versión>-x64.exe
```

Cada pull request lo compila, y en Windows lo instala, actualiza y desinstala (`installer/windows/test.ps1`, que no se debe correr en una máquina que se use). Cómo se usa: [instalar en Windows](documents/guias/instalar-en-windows.md).

## Pruebas

```sh
dotnet test                          # servidor, contra PostgreSQL real; incluye la frontera entre paquetes
pnpm --dir src/web test              # componentes de la interfaz
pnpm --dir src/web e2e               # navegador contra el servidor real; VACÍA la base de OSME_DB; solo en Linux o macOS
```

**`e2e` borra todo lo que haya en la base que nombra `OSME_DB`**: las pruebas de navegador parten de una instalación sin empresa, así que antes de levantar el servidor borran esa base y la crean de nuevo (`tests/Osme.E2E.Reset`, que solo acepta un PostgreSQL de esta máquina y no borra nada sin la variable `OSME_E2E_RESET=1`; `pnpm e2e` la pone por su cuenta). Necesita `OSME_DB` exportada y el puerto 5080 libre: si ya hay un servidor corriendo, hay que detenerlo antes.

La primera vez, `pnpm --dir src/web exec playwright install chromium` descarga el navegador de las pruebas; para usar uno ya instalado, `PLAYWRIGHT_CHROMIUM=/usr/bin/chromium`.

## Documentación

- [Índice de la documentación](documents/README.md)
- [Arquitectura](documents/arquitectura/arquitectura.md)
- [Hoja de ruta](documents/hoja-de-ruta/hoja-de-ruta.md)
- [Decisiones](documents/decisiones/README.md)
- [Backlog de la entrega 0.1](documents/fases/fase-00-base-ti-interno/backlog-0.1.md)

El backlog vive en [`openspec/changes/`](openspec/changes/) y en el [tablero del proyecto](https://github.com/users/DataDave-Dev/projects/4).

## Stack

Servidor .NET (C#) · PostgreSQL · interfaz React + TypeScript.

## Seguridad

Las vulnerabilidades se reportan en privado. Ver [SECURITY.md](SECURITY.md).

## Licencia

GNU Lesser General Public License, versión 3 o posterior (`LGPL-3.0-or-later`). Ver [LICENSE](LICENSE) y [LICENSE.GPL](LICENSE.GPL).

Las extensiones de terceros pueden publicarse bajo su propia licencia.
