<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="brand/osme/osme-logo-dark.svg">
    <img src="brand/osme/osme-logo.svg" alt="OSME" width="360">
  </picture>
</p>

<p align="center">
  <strong>Open Source Modular Enterprise</strong> — a complete, modular, open source ERP.
</p>

<p align="center">
  <a href="https://github.com/DataDave-Dev/osme/actions/workflows/ci.yml"><img src="https://github.com/DataDave-Dev/osme/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-LGPL--3.0--or--later-blue" alt="License: LGPL-3.0-or-later"></a>
  <a href="https://github.com/DataDave-Dev/osme/discussions"><img src="https://img.shields.io/github/discussions/DataDave-Dev/osme" alt="Discussions"></a>
  <a href="https://discord.gg/RMKhNJr2CF"><img src="https://img.shields.io/badge/discord-OSME-5865F2?logo=discord&logoColor=white" alt="Discord"></a>
</p>

<p align="center">
  English · <a href="README.es.md">Español</a>
</p>

<table>
  <tr>
    <td><img src="documents/imagenes/tickets.png" alt="Ticket list of the internal IT module"></td>
    <td><img src="documents/imagenes/usuarios.png" alt="Users with their roles and the state of each account"></td>
  </tr>
  <tr>
    <td><img src="documents/imagenes/alta-inicial.png" alt="Step-by-step initial setup: company and administrator account"></td>
    <td><img src="documents/imagenes/entrada.png" alt="Sign-in screen with the IT Desk logo"></td>
  </tr>
</table>

## Why OSME

This is what OSME sets out to be. Most of it is the plan, not yet the product: what already runs is under [Status](#status).

- **It lives next to the ERP you already have.** Each module installs on its own and works alone. Each one brings a documented public API, event notifications (webhooks) and Excel/CSV import and export.
- **It adapts to the company without touching the module.** A document (ticket, invoice, journal entry) is declared once, and its table, validation, API, form, list and change log come from that. Common cases are configured on screen; the rest goes into installable extensions that an update does not overwrite.
- **You install it wherever you decide.** The project runs no cloud: an installation is one company with its own database, in the office or on a server you rent. The goal of phase 0 is a double-click Windows installer for non-technical people.
- **Deep localization for Mexico and Latin America.** The core is fiscally neutral; each country's tax rules go in their own package. Mexico comes first.
- **No paid edition.** Every official module is free and complete.

## Status

Under construction. What runs end to end today:

- Sign-in with username and password; accounts, editable roles and per-module permissions.
- Step-by-step initial setup: company and first administrator account.
- Internal IT module: a ticket is filed from the browser, taken or assigned, edited, and moved through its states (open, in progress, resolved, closed), with its history in view.
- Every ticket can be discussed: comments, internal notes hidden from whoever only sees their own tickets, and attached files.
- Configurable catalogs, starting with the ticket priority.
- Change log: every creation and every edit is recorded with who, when and what changed, and exports to CSV or Excel.
- The whole interface in English and Spanish, on a computer or a phone.
- The server answers the whole local network, over an encrypted connection (HTTPS) only.

Only closing the Windows installer is left for release 0.1 (change `0-5-1`): a real PC has yet to try it, and it has yet to be reviewed.

There is no installable release yet. Until there is, the installer can be [built from the code](#building-the-windows-installer).

## Modules

Each module has its own logo. This list grows as modules are built.

| | Module | What it does | Status |
|---|---|---|---|
| <picture><source media="(prefers-color-scheme: dark)" srcset="brand/itdesk/osme-it-desk-logo-dark.svg"><img src="brand/itdesk/osme-it-desk-logo.svg" alt="OSME IT Desk" width="160"></picture> | **IT Desk** (internal IT) | IT tickets and equipment inventory | Under construction |

## How to help

OSME is an open community project. There are four doors, depending on what you know:

| If you are… | Where to start |
|---|---|
| **A .NET or React developer** | Issues labeled [`good first issue`](https://github.com/DataDave-Dev/osme/labels/good%20first%20issue) and [`help wanted`](https://github.com/DataDave-Dev/osme/labels/help%20wanted) |
| **A translator or documentation writer** | The documentation is in Spanish and the English version is missing: issues labeled [`documentation`](https://github.com/DataDave-Dev/osme/labels/documentation) |
| **An ERP or business person** (accounting, warehouse, purchasing, IT) | Tell us how your company does it, in [Discussions](https://github.com/DataDave-Dev/osme/discussions). No programming needed |
| **A module or country localization author** | External modules cannot be built yet: the public interface for extensions does not exist. Sign up in [Discussions](https://github.com/DataDave-Dev/osme/discussions) and say what you need |

Good places to start today (these issues are written in Spanish; ask in English if you prefer):

- [#39](https://github.com/DataDave-Dev/osme/issues/39) — identifier validation accepts a trailing line break (.NET).
- [#34](https://github.com/DataDave-Dev/osme/issues/34) — account creation marks its finished steps with styling only (React, accessibility).
- [#44](https://github.com/DataDave-Dev/osme/issues/44) — on an account's detail page, Deactivate hides the temporary password without clearing what was typed (React).
- [#11](https://github.com/DataDave-Dev/osme/issues/11) to [#17](https://github.com/DataDave-Dev/osme/issues/17) — translate one document of `documents/` into English, one per issue.

Questions? Ask on [Discord](https://discord.gg/RMKhNJr2CF) or in [Discussions](https://github.com/DataDave-Dev/osme/discussions).

Before sending anything, read the [contributing guide](CONTRIBUTING.md) and the [code of conduct](CODE_OF_CONDUCT.md).

## Roadmap

"Operations first" order: it follows the path of the goods. Each phase delivers something that can be installed and used.

| Phase | What works when it is done | Status |
|---|---|---|
| 0 — Base + internal IT + installer | Install on Windows with a double click, create company and users, IT tickets and equipment inventory | Under construction |
| 1 — Products + Inventory | Items, warehouses, receipts, issues, stock and costs | Pending |
| 16 — Internal IT, second round | Service catalog, recurring tickets, loans, contracts | Pending |
| 2 — Taxes + Purchasing | Requisition → purchase order → receipt → inventory | Pending |
| 3 — AI package | Optional assistant that queries and operates what is built | Pending |
| 4 onward | Sales and invoicing, Accounting, Banking, Support, CRM, Payroll, Point of sale and more | Pending |

The table is in build order. Details and reasons in the [full roadmap](documents/hoja-de-ruta/hoja-de-ruta.md) (Spanish).

## Running it locally

You need: the .NET 10 SDK (exact version in `global.json`), Node 24 with `pnpm`, and Docker.

```sh
cp .env.example .env                 # development values
docker compose up -d --wait          # PostgreSQL on localhost:5433
pnpm --dir src/web install
pnpm --dir src/web build             # puts the UI where the server serves it
dotnet build                         # builds everything and leaves packages in artifacts/packages
set -a; . ./.env; set +a             # exports OSME_DB
dotnet run --project src/Host        # https://localhost:5080
```

To work on the UI with hot reload: `pnpm --dir src/web dev` (proxies `/api` to the server).

### Signing in for the first time

Open `https://localhost:5080` (`https://` only), accept the browser warning for the installation's own certificate, and sign in as `system` with the temporary password the server writes once to its console. Next comes the initial setup: company and administrator account, in four steps.

Step by step, and what to do if that password is lost: [first start](documents/guias/primer-arranque.md) (Spanish).

### Building the Windows installer

On 64-bit Windows, with the above (Docker aside), Inno Setup 6, and Visual Studio or its Build Tools with C++:

```sh
pwsh installer/windows/build.ps1     # leaves artifacts/installer/osme-setup-<version>-x64.exe
```

Every pull request builds it and installs, updates and uninstalls it on Windows (`installer/windows/test.ps1`, which is not to be run on a machine you need). How to use it: [installing on Windows](documents/guias/instalar-en-windows.md) (Spanish).

## Tests

```sh
dotnet test                          # server, against real PostgreSQL; includes the boundary between packages
pnpm --dir src/web test              # UI components
pnpm --dir src/web e2e               # browser against the real server; WIPES the OSME_DB database; Linux or macOS only
```

**`e2e` deletes everything in the database named by `OSME_DB`**: the browser tests start from an installation with no company, so before starting the server they drop that database and create it again (`tests/Osme.E2E.Reset`, which only accepts a PostgreSQL on this machine and deletes nothing without the `OSME_E2E_RESET=1` variable; `pnpm e2e` sets it by itself). It needs `OSME_DB` exported and port 5080 free: if a server is already running, stop it first.

The first time, `pnpm --dir src/web exec playwright install chromium` downloads the test browser; to use one already installed, set `PLAYWRIGHT_CHROMIUM=/usr/bin/chromium`.

## Documentation

The documentation is written in Spanish first. A document that has been translated has its English version under the plain name and its Spanish original next to it as `.es.md`; none is translated yet, so the links below are in Spanish.

- [Documentation index](documents/README.md)
- [Architecture](documents/arquitectura/arquitectura.md)
- [Roadmap](documents/hoja-de-ruta/hoja-de-ruta.md)
- [Decisions](documents/decisiones/README.md)
- [Backlog for release 0.1](documents/fases/fase-00-base-ti-interno/backlog-0.1.md)

The backlog lives in [`openspec/changes/`](openspec/changes/) and on the [project board](https://github.com/users/DataDave-Dev/projects/4).

## Stack

.NET server (C#) · PostgreSQL · React + TypeScript UI.

## Security

Vulnerabilities are reported privately. See [SECURITY.md](SECURITY.md).

## License

GNU Lesser General Public License, version 3 or later (`LGPL-3.0-or-later`). See [LICENSE](LICENSE) and [LICENSE.GPL](LICENSE.GPL).

Third-party extensions may be published under their own license.
