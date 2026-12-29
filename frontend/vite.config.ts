import { fileURLToPath, URL } from 'node:url'
import react from '@vitejs/plugin-react'
import { defineConfig, loadEnv } from 'vite'

export default defineConfig(({ mode }) => {
  const { API_TARGET } = loadEnv(mode, process.cwd(), 'API_TARGET')
  const target = API_TARGET || 'http://localhost:49815'
  return {
    plugins: [react()],
    resolve: {
      alias: {
        '@': fileURLToPath(new URL('./src', import.meta.url)),
      },
    },
    server: {
      proxy: {
        // В RemindersController три абсолютных маршрута ~/reminders обходят префикс контроллера.
        '^/api/reminders(?:/(?:archive|calendar))?([?]|$)': {
          target,
          rewrite: path => path.slice('/api'.length),
        },
        '/api': { target },
      },
    },
  }
})
