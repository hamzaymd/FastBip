import react, { reactCompilerPreset } from '@vitejs/plugin-react'
import babel from '@rolldown/plugin-babel'
import { defineConfig } from 'vite'
import tailwindcss from '@tailwindcss/vite'

export default defineConfig({
  plugins: [
    react(),
    babel({ presets: [reactCompilerPreset()] }),
    tailwindcss(),
  ],

  server: {
    host: true,
    port: 5173,
    strictPort: true,
    // Public tunnel hosts used for testing from a phone / outside the LAN.
    proxy: {
      '/api': { target: 'http://localhost:5149', changeOrigin: true },
    },
  },
  logLevel: 'info',
})
