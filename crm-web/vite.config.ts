import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// Geliştirmede API'ye proxy: tarayıcı her şeyi http://localhost:5173'ten ister, Vite /api ve /hubs isteklerini
// .NET API'ye (http://localhost:5018) iletir. Aynı origin → CORS gerekmez, SignalR WebSocket'i de geçer (ws: true).
const api = process.env.CRM_API_URL ?? 'http://localhost:5018'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': { target: api, changeOrigin: true },
      '/hubs': { target: api, changeOrigin: true, ws: true },
    },
  },
})
