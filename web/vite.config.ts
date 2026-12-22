import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// In development Vite proxies API calls to the .NET host so the browser sees one origin.
// In production NGINX serves the built assets and routes /api to the API instances.
const apiTarget = process.env.VITE_API_PROXY_TARGET ?? 'http://localhost:5278'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': { target: apiTarget, changeOrigin: true },
      '/health': { target: apiTarget, changeOrigin: true },
    },
  },
})
