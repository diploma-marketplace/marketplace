import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';
import path from 'node:path';

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  resolve: {
    alias: { '@': path.resolve(import.meta.dirname, 'src') },
  },
  server: {
    proxy: {
      '/api': { target: 'http://localhost:5003', changeOrigin: true },
      // the backend returns product photos as /uploads/... (nginx serves them in production)
      '/uploads': { target: 'http://localhost:5003', changeOrigin: true },
    },
  },
});
