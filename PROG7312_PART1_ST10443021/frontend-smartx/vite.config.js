import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// Smart-X dashboard dev server. Runs on a fixed port so the README's
// setup instructions and the backend API's CORS policy stay predictable.
export default defineConfig({
    plugins: [react()],
    server: {
        port: 5500,
        open: false,
    },
    preview: {
        port: 5500,
    },
});
