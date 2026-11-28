import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  server: {
    // In development the API runs separately (Visual Studio or `dotnet run`).
    proxy: {
      '/api': 'http://localhost:5080',
    },
  },
  build: {
    // The API serves the built app from its wwwroot folder.
    outDir: '../src/HomeToSchool.Api/wwwroot',
    emptyOutDir: true,
  },
})
