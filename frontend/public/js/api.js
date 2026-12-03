const TOKEN_KEY = "huginn_token";
const EMPRESA_KEY = "huginn_empresa";
const USUARIO_KEY = "huginn_usuario";

export function getApiBaseUrl() {
  return (window.__AUTH_CONFIG__?.apiUrl || "").replace(/\/$/, "");
}

export function getSession() {
  const token = localStorage.getItem(TOKEN_KEY) || sessionStorage.getItem(TOKEN_KEY);
  const empresaRaw = localStorage.getItem(EMPRESA_KEY) || sessionStorage.getItem(EMPRESA_KEY);
  const usuarioRaw = localStorage.getItem(USUARIO_KEY) || sessionStorage.getItem(USUARIO_KEY);

  if (!token || !empresaRaw || !usuarioRaw) {
    return null;
  }

  try {
    return {
      token,
      empresa: JSON.parse(empresaRaw),
      usuario: JSON.parse(usuarioRaw)
    };
  } catch {
    clearSession();
    return null;
  }
}

export function saveSession(data) {
  localStorage.setItem(TOKEN_KEY, data.token);
  localStorage.setItem(EMPRESA_KEY, JSON.stringify(data.empresa));
  localStorage.setItem(USUARIO_KEY, JSON.stringify(data.usuario));

  sessionStorage.setItem(TOKEN_KEY, data.token);
  sessionStorage.setItem(EMPRESA_KEY, JSON.stringify(data.empresa));
  sessionStorage.setItem(USUARIO_KEY, JSON.stringify(data.usuario));
}

export function updateSessionContext(empresa, usuario) {
  localStorage.setItem(EMPRESA_KEY, JSON.stringify(empresa));
  localStorage.setItem(USUARIO_KEY, JSON.stringify(usuario));

  sessionStorage.setItem(EMPRESA_KEY, JSON.stringify(empresa));
  sessionStorage.setItem(USUARIO_KEY, JSON.stringify(usuario));
}

export function clearSession() {
  localStorage.removeItem(TOKEN_KEY);
  localStorage.removeItem(EMPRESA_KEY);
  localStorage.removeItem(USUARIO_KEY);

  sessionStorage.removeItem(TOKEN_KEY);
  sessionStorage.removeItem(EMPRESA_KEY);
  sessionStorage.removeItem(USUARIO_KEY);
}

export function isSuperAdminRole(role) {
  return (role || "").trim().toLowerCase() === "superadmin";
}

export function isAdminRole(role) {
  const normalized = (role || "").trim().toLowerCase();
  return normalized === "admin" || normalized === "master" || normalized === "superadmin";
}

export async function apiFetch(path, options = {}) {
  const session = getSession();
  const headers = new Headers(options.headers || {});

  if (!headers.has("Content-Type") && options.body !== undefined) {
    headers.set("Content-Type", "application/json");
  }

  if (session?.token) {
    headers.set("Authorization", `Bearer ${session.token}`);
  }

  const response = await fetch(`${getApiBaseUrl()}${path}`, {
    ...options,
    headers
  });

  if (response.status === 401 && !options.skipAuthRedirect) {
    clearSession();
    window.location.href = "/index.html?expired=1";
    throw new Error("Sessão expirada. Faça login novamente.");
  }

  let body = null;
  const contentType = response.headers.get("content-type") || "";
  if (contentType.includes("application/json")) {
    body = await response.json();
  }

  if (!response.ok) {
    const message =
      body?.error ||
      (response.status === 403
        ? "Você não tem permissão para executar esta operação."
        : `Erro na requisição (${response.status}).`);
    const err = new Error(message);
    err.status = response.status;
    err.body = body;
    throw err;
  }

  return body;
}
