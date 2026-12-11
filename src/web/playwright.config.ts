// SPDX-License-Identifier: LGPL-3.0-or-later
import { defineConfig } from '@playwright/test'
import { serverOutputName } from './e2e/server-output.ts'

const port = 5080

// End to end means the real server, with its real packages, on a real PostgreSQL (OSME_DB).
export default defineConfig({
  testDir: './e2e',
  // One installation for all the tests: access.spec.ts does the initial setup and the rest build on it.
  workers: 1,
  // Whatever ran or did not: what the server wrote does not outlive the tests.
  globalTeardown: './e2e/teardown.ts',
  fullyParallel: false,
  use: {
    baseURL: `https://localhost:${port}`,
    locale: 'es-MX',
    // The server's certificate is its own, self-signed.
    ignoreHTTPSErrors: true,
    // Set PLAYWRIGHT_CHROMIUM to use a browser already installed instead of Playwright's download.
    launchOptions: { executablePath: process.env.PLAYWRIGHT_CHROMIUM || undefined },
  },
  webServer: {
    // The tests start from an installation without a company: the database OSME_DB names is
    // emptied first, and everything in it is lost.
    // What the server writes is kept too: the first test reads from it the temporary password
    // of the system account, as whoever installs reads it from the console (change 0-2-2, decision 22).
    // It runs from this folder. The file is made anew, for its owner only. Needs a POSIX shell:
    // these tests run on Linux and macOS.
    command: `dotnet run --project ../../tests/Osme.E2E.Reset && rm -f '${serverOutputName}' && (umask 077 && dotnet run --project ../Host 2>&1 | tee '${serverOutputName}')`,
    // The tool that empties the database does nothing without this: only these tests ask for it.
    env: { OSME_E2E_RESET: '1' },
    // The state answers without a session; everything else asks for one.
    url: `https://localhost:${port}/api/session`,
    ignoreHTTPSErrors: true,
    // Never a server that was already running: its database would not be empty.
    reuseExistingServer: false,
    timeout: 120_000,
  },
})
