import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'
import { defineConfig } from 'vite'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: { host: '127.0.0.1', port: 5182, strictPort: true, proxy: { '/api': 'http://127.0.0.1:5274' } },
  preview: { host: '127.0.0.1', port: 4182, strictPort: true, proxy: { '/api': 'http://127.0.0.1:5274' } },
})
