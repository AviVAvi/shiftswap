import tailwindcss from '@tailwindcss/vite'
import vue from '@vitejs/plugin-vue'
import { fileURLToPath } from 'node:url'
import { defineConfig } from 'vitest/config'

export default defineConfig({
  plugins: [vue(), tailwindcss()],
  resolve: { alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) } },
  // In development the API runs on its own port. In production it serves this app, so there is no CORS setup.
  server: { proxy: { '/api': process.env.API_URL ?? 'http://localhost:5080' } },
  test: { environment: 'jsdom', include: ['src/**/*.test.ts'] },
})
