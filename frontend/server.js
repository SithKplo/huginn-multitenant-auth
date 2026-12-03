import express from "express";
import path from "path";
import { fileURLToPath } from "url";

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);

const app = express();
const PORT = process.env.PORT || 3000;
const AUTH_API_URL = process.env.AUTH_API_URL || "http://localhost:5080";

app.get("/config.js", (_req, res) => {
  res
    .set("Cache-Control", "no-store")
    .type("application/javascript")
    .send(`window.__AUTH_CONFIG__ = { apiUrl: ${JSON.stringify(AUTH_API_URL)} };`);
});

app.use(express.static(path.join(__dirname, "public")));

app.listen(PORT, "0.0.0.0", () => {
  console.log(`Frontend Node.js rodando em http://0.0.0.0:${PORT}`);
});
