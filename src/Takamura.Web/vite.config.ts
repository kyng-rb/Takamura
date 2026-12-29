/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react';
import { defineConfig, loadEnv } from 'vite';

export default defineConfig(({ mode }) => {
  // The API keeps CORS closed (NFR-SEC-08), so the browser only ever talks to this origin.
  const target = loadEnv(mode, import.meta.dirname, 'TAKAMURA_').TAKAMURA_API ?? 'http://localhost:5240';
  const proxy = { '/api': { target, changeOrigin: true } };
  return {
    plugins: [react()],
    server: { port: 5173, strictPort: true, proxy },
    preview: { port: 4173, proxy },
    // More at once overload the machine, and slow tests time out.
    test: { maxWorkers: 4, environment: 'jsdom', setupFiles: './src/test/setup.ts', css: false, restoreMocks: true, unstubGlobals: true },
  };
});
