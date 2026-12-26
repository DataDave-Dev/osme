// SPDX-License-Identifier: LGPL-3.0-or-later
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

const server = 'https://localhost:5080'

export default defineConfig({
  plugins: [react()],
  // The server serves the compiled interface from its wwwroot.
  build: { outDir: '../Host/wwwroot', emptyOutDir: true },
  // The server's certificate is its own, self-signed: the proxy does not validate it.
  server: { proxy: { '/api': { target: server, secure: false } } },
  test: {
    environment: 'jsdom',
    setupFiles: './src/test-setup.ts',
    include: ['src/**/*.test.tsx', 'lint.test.ts'],
    restoreMocks: true,
    // Styles are read as text by the test that checks nothing points outside the installation.
    css: true,
  },
})
