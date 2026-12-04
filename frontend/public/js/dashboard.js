import {
  apiFetch,
  clearSession,
  getSession,
  isAdminRole,
  isSuperAdminRole,
  updateSessionContext
} from "/js/api.js";

const state = {
  session: null,
  activeTab: "overview",
  usuarios: [],
  empresas: [],
  editingUsuarioId: null,
  editingEmpresaId: null,
  deletingEmpresa: null
};

const els = {
  tenantPill: document.getElementById("tenantPill"),
  headerUserName: document.getElementById("headerUserName"),
  headerUserMeta: document.getElementById("headerUserMeta"),
  headerRoleBadge: document.getElementById("headerRoleBadge"),
  logoutBtn: document.getElementById("logoutBtn"),
  tabBtnUsuarios: document.getElementById("tabBtnUsuarios"),
  tabBtnEmpresas: document.getElementById("tabBtnEmpresas"),
  tabBtnConfiguracao: document.getElementById("tabBtnConfiguracao"),
  globalBanner: document.getElementById("globalBanner"),
  // Overview
  ovEmpresaNome: document.getElementById("ovEmpresaNome"),
  ovEmpresaApelido: document.getElementById("ovEmpresaApelido"),
  ovEmpresaCnpj: document.getElementById("ovEmpresaCnpj"),
  ovUsuarioNome: document.getElementById("ovUsuarioNome"),
  ovUsuarioEmail: document.getElementById("ovUsuarioEmail"),
  ovUsuarioRole: document.getElementById("ovUsuarioRole"),
  // Usuarios
  usuariosSubtitle: document.getElementById("usuariosSubtitle"),
  usuarioSearch: document.getElementById("usuarioSearch"),
  usuarioStatusFilter: document.getElementById("usuarioStatusFilter"),
  usuariosTbody: document.getElementById("usuariosTbody"),
  newUsuarioBtn: document.getElementById("newUsuarioBtn"),
  usuarioModalBackdrop: document.getElementById("usuarioModalBackdrop"),
  usuarioForm: document.getElementById("usuarioForm"),
  usuarioModalTitle: document.getElementById("usuarioModalTitle"),
  usuarioModalErr: document.getElementById("usuarioModalErr"),
  uNome: document.getElementById("uNome"),
  uEmail: document.getElementById("uEmail"),
  uSenha: document.getElementById("uSenha"),
  uSenhaHint: document.getElementById("uSenhaHint"),
  uRole: document.getElementById("uRole"),
  uAtivo: document.getElementById("uAtivo"),
  saveUsuarioBtn: document.getElementById("saveUsuarioBtn"),
  closeUsuarioModalBtn: document.getElementById("closeUsuarioModalBtn"),
  cancelUsuarioBtn: document.getElementById("cancelUsuarioBtn"),
  // Empresas
  empresaSearch: document.getElementById("empresaSearch"),
  empresaStatusFilter: document.getElementById("empresaStatusFilter"),
  empresasTbody: document.getElementById("empresasTbody"),
  newEmpresaBtn: document.getElementById("newEmpresaBtn"),
  empresaModalBackdrop: document.getElementById("empresaModalBackdrop"),
  empresaForm: document.getElementById("empresaForm"),
  empresaModalTitle: document.getElementById("empresaModalTitle"),
  empresaModalErr: document.getElementById("empresaModalErr"),
  eNome: document.getElementById("eNome"),
  eApelido: document.getElementById("eApelido"),
  eCnpj: document.getElementById("eCnpj"),
  eAtiva: document.getElementById("eAtiva"),
  saveEmpresaBtn: document.getElementById("saveEmpresaBtn"),
  closeEmpresaModalBtn: document.getElementById("closeEmpresaModalBtn"),
  cancelEmpresaBtn: document.getElementById("cancelEmpresaBtn"),
  deleteEmpresaModalBackdrop: document.getElementById("deleteEmpresaModalBackdrop"),
  deleteEmpresaModalErr: document.getElementById("deleteEmpresaModalErr"),
  deleteEmpresaMessage: document.getElementById("deleteEmpresaMessage"),
  closeDeleteEmpresaModalBtn: document.getElementById("closeDeleteEmpresaModalBtn"),
  cancelDeleteEmpresaBtn: document.getElementById("cancelDeleteEmpresaBtn"),
  confirmDeleteEmpresaBtn: document.getElementById("confirmDeleteEmpresaBtn"),

  sidebar: document.getElementById("sidebar"),
  toggleSidebarBtn: document.getElementById("toggleSidebarBtn"),
  logoutBtn: document.getElementById("logoutBtn")
};

function showBanner(type, text) {
  els.globalBanner.textContent = text;
  els.globalBanner.className = `banner ${type === "ok" ? "banner-ok" : "banner-err"}`;
}

function hideBanner() {
  els.globalBanner.className = "banner hidden";
  els.globalBanner.textContent = "";
}

function setModalError(el, message) {
  if (!message) {
    el.classList.add("hidden");
    el.textContent = "";
    return;
  }
  el.textContent = message;
  el.classList.remove("hidden");
}

function renderSessionHeader() {
  const { empresa, usuario } = state.session;
  const role = (usuario.ds_role_usuario || "user").toLowerCase();

  els.tenantPill.textContent = `${empresa.nm_empresa} (${empresa.nm_apelido_empresa})`;
  els.headerUserName.textContent = usuario.nm_usuario;
  els.headerUserMeta.textContent = usuario.ds_email_usuario;
  els.headerRoleBadge.textContent = role;
  els.headerRoleBadge.className = `badge badge-role ${role}`;

  els.ovEmpresaNome.textContent = empresa.nm_empresa;
  els.ovEmpresaApelido.textContent = empresa.nm_apelido_empresa;
  els.ovEmpresaCnpj.textContent = formatCnpj(empresa.nm_cnpj_empresa) || "Não informado";
  els.ovUsuarioNome.textContent = usuario.nm_usuario;
  els.ovUsuarioEmail.textContent = usuario.ds_email_usuario;
  els.ovUsuarioRole.textContent = role;

  els.usuariosSubtitle.textContent = `Usuários isolados no tenant ${empresa.nm_empresa} (${empresa.nm_apelido_empresa}).`;

  const admin = isAdminRole(role);
  const superadmin = isSuperAdminRole(role);
  els.tabBtnUsuarios.classList.toggle("hidden", !admin);
  els.tabBtnEmpresas.classList.toggle("hidden", !superadmin);
  els.tabBtnConfiguracao.classList.toggle("hidden", !superadmin);
}

function switchTab(tab) {
  state.activeTab = tab;
  hideBanner();

  document.querySelectorAll(".nav-tab").forEach((btn) => {
    btn.classList.toggle("active", btn.dataset.tab === tab);
  });

  ["overview", "usuarios", "empresas"].forEach((name) => {
    document.getElementById(`view-${name}`).classList.toggle("hidden", name !== tab);
  });

  if (tab === "usuarios") {
    loadUsuarios();
  } else if (tab === "empresas") {
    loadEmpresas();
  }
}

function createTextCell(text) {
  const td = document.createElement("td");
  td.textContent = text;
  return td;
}

function createStatusBadge(isActive, activeLabel, inactiveLabel) {
  const td = document.createElement("td");
  const span = document.createElement("span");
  span.className = `badge ${isActive ? "badge-ok" : "badge-off"}`;
  span.textContent = isActive ? activeLabel : inactiveLabel;
  td.appendChild(span);
  return td;
}

function createEmptyRow(colSpan, text) {
  const tr = document.createElement("tr");
  const td = document.createElement("td");
  td.colSpan = colSpan;
  td.className = "empty-state";
  td.textContent = text;
  tr.appendChild(td);
  return tr;
}

function renderUsuariosTable() {
  const query = els.usuarioSearch.value.trim().toLowerCase();
  const status = els.usuarioStatusFilter.value;

  const filtered = state.usuarios.filter((u) => {
    const matchesQuery =
      !query ||
      u.nm_usuario.toLowerCase().includes(query) ||
      u.ds_email_usuario.toLowerCase().includes(query);

    const matchesStatus =
      status === "all" ||
      (status === "active" && u.is_active_usuario) ||
      (status === "inactive" && !u.is_active_usuario);

    return matchesQuery && matchesStatus;
  });

  els.usuariosTbody.replaceChildren();

  if (filtered.length === 0) {
    els.usuariosTbody.appendChild(createEmptyRow(5, "Nenhum usuário encontrado."));
    return;
  }

  filtered.forEach((u) => {
    //console.log("Rendering user:", u); // Debugging line to check user data
    const tr = document.createElement("tr");
    tr.appendChild(createTextCell(u.nm_usuario));
    tr.appendChild(createTextCell(u.nm_apelido_empresa));
    tr.appendChild(createTextCell(u.ds_email_usuario));

    const roleTd = document.createElement("td");
    const roleSpan = document.createElement("span");
    const role = (u.ds_role_usuario || "user").toLowerCase();
    roleSpan.className = `badge badge-role ${role}`;
    roleSpan.textContent = role;
    roleTd.appendChild(roleSpan);
    tr.appendChild(roleTd);

    tr.appendChild(createStatusBadge(u.is_active_usuario, "Ativo", "Inativo"));

    const actionTd = document.createElement("td");
    const editBtn = document.createElement("button");
    editBtn.type = "button";
    editBtn.className = "btn btn-secondary btn-sm";
    editBtn.textContent = "Editar";
    editBtn.addEventListener("click", () => openUsuarioModal(u));
    actionTd.appendChild(editBtn);
    tr.appendChild(actionTd);

    els.usuariosTbody.appendChild(tr);
  });
}

function renderEmpresasTable() {
  const query = els.empresaSearch.value.trim().toLowerCase();
  const status = els.empresaStatusFilter.value;

  const filtered = state.empresas.filter((e) => {
    const matchesQuery =
      !query ||
      e.nm_empresa.toLowerCase().includes(query) ||
      e.nm_apelido_empresa.toLowerCase().includes(query) ||
      (e.nm_cnpj_empresa || "").toLowerCase().includes(query);

    const matchesStatus =
      status === "all" ||
      (status === "active" && e.is_active_empresa) ||
      (status === "inactive" && !e.is_active_empresa);

    return matchesQuery && matchesStatus;
  });

  els.empresasTbody.replaceChildren();

  if (filtered.length === 0) {
    els.empresasTbody.appendChild(createEmptyRow(5, "Nenhuma empresa encontrada."));
    return;
  }

  filtered.forEach((e) => {
    const tr = document.createElement("tr");
    tr.appendChild(createTextCell(e.nm_empresa));

    const apelidoTd = document.createElement("td");
    const code = document.createElement("code");
    code.textContent = e.nm_apelido_empresa;
    apelidoTd.appendChild(code);
    tr.appendChild(apelidoTd);

    tr.appendChild(createTextCell(formatCnpj(e.nm_cnpj_empresa) || "—"));
    tr.appendChild(createStatusBadge(e.is_active_empresa, "Ativa", "Inativa"));

    const actionTd = document.createElement("td");
    actionTd.className = "actions-cell";

    const editBtn = document.createElement("button");
    editBtn.type = "button";
    editBtn.className = "btn btn-secondary btn-sm";
    editBtn.textContent = "Editar";
    editBtn.addEventListener("click", () => openEmpresaModal(e));
    actionTd.appendChild(editBtn);

    const isCurrentTenant = e.id_empresa === state.session?.empresa?.id_empresa;
    const deleteBtn = document.createElement("button");
    deleteBtn.type = "button";
    deleteBtn.className = "btn btn-danger btn-sm";
    deleteBtn.textContent = "Excluir";
    deleteBtn.disabled = isCurrentTenant;
    if (isCurrentTenant) {
      deleteBtn.title = "Não é possível excluir a empresa da sessão atual.";
    }
    deleteBtn.addEventListener("click", () => openDeleteEmpresaModal(e));
    actionTd.appendChild(deleteBtn);

    tr.appendChild(actionTd);

    els.empresasTbody.appendChild(tr);
  });
}

async function loadUsuarios() {
  try {
    els.usuariosTbody.replaceChildren(createEmptyRow(5, "Carregando usuários..."));
    state.usuarios = await apiFetch("/api/usuarios");
    renderUsuariosTable();
  } catch (err) {
    els.usuariosTbody.replaceChildren(createEmptyRow(5, err.message));
    showBanner("err", err.message);
  }
}

async function loadEmpresas() {
  try {
    els.empresasTbody.replaceChildren(createEmptyRow(5, "Carregando empresas..."));
    state.empresas = await apiFetch("/api/empresas");
    renderEmpresasTable();
  } catch (err) {
    els.empresasTbody.replaceChildren(createEmptyRow(5, err.message));
    showBanner("err", err.message);
  }
}

function syncUsuarioRoleOptions(selectedRole) {
  const roles = ["user", "admin", "master"];
  if (isSuperAdminRole(state.session?.usuario?.ds_role_usuario)) {
    roles.push("superadmin");
  }

  els.uRole.replaceChildren();
  roles.forEach((r) => {
    const opt = document.createElement("option");
    opt.value = r;
    opt.textContent = r;
    els.uRole.appendChild(opt);
  });

  if (selectedRole && !roles.includes(selectedRole)) {
    const extra = document.createElement("option");
    extra.value = selectedRole;
    extra.textContent = selectedRole;
    els.uRole.appendChild(extra);
  }

  els.uRole.value = selectedRole || "user";
}

function openUsuarioModal(usuario = null) {
  state.editingUsuarioId = usuario ? usuario.id_usuario : null;
  setModalError(els.usuarioModalErr, null);

  els.usuarioModalTitle.textContent = usuario ? "Editar Usuário" : "Novo Usuário";
  els.uNome.value = usuario ? usuario.nm_usuario : "";
  els.uEmail.value = usuario ? usuario.ds_email_usuario : "";
  els.uSenha.value = "";
  els.uSenha.required = !usuario;
  els.uSenhaHint.textContent = usuario
    ? "Deixe em branco para manter a senha atual."
    : "Obrigatória no cadastro (hash BCrypt gerado no servidor).";
  syncUsuarioRoleOptions(usuario ? (usuario.ds_role_usuario || "user").toLowerCase() : "user");
  els.uAtivo.checked = usuario ? Boolean(usuario.is_active_usuario) : true;

  els.usuarioModalBackdrop.classList.remove("hidden");
  els.uNome.focus();
}

function closeUsuarioModal() {
  els.usuarioModalBackdrop.classList.add("hidden");
  state.editingUsuarioId = null;
}

function openEmpresaModal(empresa = null) {
  state.editingEmpresaId = empresa ? empresa.id_empresa : null;
  setModalError(els.empresaModalErr, null);

  els.empresaModalTitle.textContent = empresa ? "Editar Empresa" : "Nova Empresa";
  els.eNome.value = empresa ? empresa.nm_empresa : "";
  els.eApelido.value = empresa ? empresa.nm_apelido_empresa : "";
  els.eCnpj.value = empresa ? formatCnpj(empresa.nm_cnpj_empresa) : "";
  els.eAtiva.checked = empresa ? Boolean(empresa.is_active_empresa) : true;

  els.empresaModalBackdrop.classList.remove("hidden");
  els.eNome.focus();
}

function closeEmpresaModal() {
  els.empresaModalBackdrop.classList.add("hidden");
  state.editingEmpresaId = null;
}

function openDeleteEmpresaModal(empresa) {
  state.deletingEmpresa = empresa;
  setModalError(els.deleteEmpresaModalErr, null);
  els.deleteEmpresaMessage.textContent = `Confirma a exclusão permanente da empresa "${empresa.nm_empresa}" (${empresa.nm_apelido_empresa})?`;
  els.deleteEmpresaModalBackdrop.classList.remove("hidden");
}

function closeDeleteEmpresaModal() {
  els.deleteEmpresaModalBackdrop.classList.add("hidden");
  state.deletingEmpresa = null;
}

function formatCnpj(value) {
  const digits = (value || "").replace(/\D/g, "").slice(0, 14);

  if (digits.length <= 2) return digits;
  if (digits.length <= 5) return `${digits.slice(0, 2)}.${digits.slice(2)}`;
  if (digits.length <= 8) {
    return `${digits.slice(0, 2)}.${digits.slice(2, 5)}.${digits.slice(5)}`;
  }
  if (digits.length <= 12) {
    return `${digits.slice(0, 2)}.${digits.slice(2, 5)}.${digits.slice(5, 8)}/${digits.slice(8)}`;
  }
  return `${digits.slice(0, 2)}.${digits.slice(2, 5)}.${digits.slice(5, 8)}/${digits.slice(8, 12)}-${digits.slice(12)}`;
}

function isValidCnpj(value) {
  const digits = (value || "").replace(/\D/g, "");

  if (digits.length !== 14) return false;
  if (/^(\d)\1{13}$/.test(digits)) return false;

  const calcDigit = (base, weights) => {
    const sum = base
      .split("")
      .reduce((acc, digit, idx) => acc + Number(digit) * weights[idx], 0);
    const remainder = sum % 11;
    return remainder < 2 ? 0 : 11 - remainder;
  };

  const weights1 = [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
  const weights2 = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];

  const digit1 = calcDigit(digits.slice(0, 12), weights1);
  if (digit1 !== Number(digits[12])) return false;

  const digit2 = calcDigit(digits.slice(0, 13), weights2);
  return digit2 === Number(digits[13]);
}

const eCnpjInput = document.getElementById("eCnpj");
if (eCnpjInput) {
  eCnpjInput.addEventListener("input", (event) => {
    event.target.value = formatCnpj(event.target.value);
  });
}

els.usuarioForm.addEventListener("submit", async (e) => {
  e.preventDefault();
  setModalError(els.usuarioModalErr, null);
  els.saveUsuarioBtn.disabled = true;

  const isEditing = Boolean(state.editingUsuarioId);
  const payload = {
    nmUsuario: els.uNome.value.trim(),
    dsEmailUsuario: els.uEmail.value.trim(),
    dsPasswordUsuario: els.uSenha.value || null,
    dsRoleUsuario: els.uRole.value,
    isActiveUsuario: els.uAtivo.checked
  };

  try {
    if (isEditing) {
      await apiFetch(`/api/usuarios/${state.editingUsuarioId}`, {
        method: "PUT",
        body: JSON.stringify(payload)
      });
      showBanner("ok", "Usuário atualizado com sucesso.");
    } else {
      await apiFetch("/api/usuarios", {
        method: "POST",
        body: JSON.stringify(payload)
      });
      showBanner("ok", "Usuário cadastrado com sucesso.");
    }

    closeUsuarioModal();
    await loadUsuarios();
  } catch (err) {
    setModalError(els.usuarioModalErr, err.message);
  } finally {
    els.saveUsuarioBtn.disabled = false;
  }
});

els.empresaForm.addEventListener("submit", async (e) => {
  e.preventDefault();
  setModalError(els.empresaModalErr, null);
  els.saveEmpresaBtn.disabled = true;

  const isEditing = Boolean(state.editingEmpresaId);
  const cnpjDigits = els.eCnpj.value.replace(/\D/g, "");

  if (!cnpjDigits || !isValidCnpj(cnpjDigits)) {
    setModalError(els.empresaModalErr, "Informe um CNPJ válido com 14 dígitos.");
    els.saveEmpresaBtn.disabled = false;
    els.eCnpj.focus();
    return;
  }

  const payload = {
    nmEmpresa: els.eNome.value.trim(),
    nmApelidoEmpresa: els.eApelido.value.trim().toLowerCase(),
    nmCnpjEmpresa: cnpjDigits,
    isActiveEmpresa: els.eAtiva.checked
  };

  try {
    if (isEditing) {
      await apiFetch(`/api/empresas/${state.editingEmpresaId}`, {
        method: "PUT",
        body: JSON.stringify(payload)
      });
      showBanner("ok", "Empresa atualizada com sucesso.");
    } else {
      await apiFetch("/api/empresas", {
        method: "POST",
        body: JSON.stringify(payload)
      });
      showBanner("ok", "Empresa cadastrada com sucesso.");
    }

    closeEmpresaModal();
    await loadEmpresas();
  } catch (err) {
    setModalError(els.empresaModalErr, err.message);
  } finally {
    els.saveEmpresaBtn.disabled = false;
  }
});

// Event listeners
document.querySelectorAll(".nav-tab").forEach((btn) => {
  btn.addEventListener("click", () => switchTab(btn.dataset.tab));
});

els.logoutBtn.addEventListener("click", () => {
  clearSession();
  window.location.replace("/index.html");
});

els.usuarioSearch.addEventListener("input", renderUsuariosTable);
els.usuarioStatusFilter.addEventListener("change", renderUsuariosTable);
els.newUsuarioBtn.addEventListener("click", () => openUsuarioModal());
els.closeUsuarioModalBtn.addEventListener("click", closeUsuarioModal);
els.cancelUsuarioBtn.addEventListener("click", closeUsuarioModal);

els.empresaSearch.addEventListener("input", renderEmpresasTable);
els.empresaStatusFilter.addEventListener("change", renderEmpresasTable);
els.newEmpresaBtn.addEventListener("click", () => openEmpresaModal());
els.closeEmpresaModalBtn.addEventListener("click", closeEmpresaModal);
els.cancelEmpresaBtn.addEventListener("click", closeEmpresaModal);

//els.usuarioModalBackdrop.addEventListener("click", (e) => {
//  if (e.target === els.usuarioModalBackdrop) closeUsuarioModal();
//});
//els.empresaModalBackdrop.addEventListener("click", (e) => {
//  if (e.target === els.empresaModalBackdrop) closeEmpresaModal();
//});

els.closeDeleteEmpresaModalBtn.addEventListener("click", closeDeleteEmpresaModal);
els.cancelDeleteEmpresaBtn.addEventListener("click", closeDeleteEmpresaModal);

//els.deleteEmpresaModalBackdrop.addEventListener("click", (e) => {
//  if (e.target === els.deleteEmpresaModalBackdrop) closeDeleteEmpresaModal();
//});

els.confirmDeleteEmpresaBtn.addEventListener("click", async () => {
  if (!state.deletingEmpresa) return;
  setModalError(els.deleteEmpresaModalErr, null);
  els.confirmDeleteEmpresaBtn.disabled = true;

  try {
    await apiFetch(`/api/empresas/${state.deletingEmpresa.id_empresa}`, {
      method: "DELETE"
    });
    const deletedName = state.deletingEmpresa.nm_empresa;
    closeDeleteEmpresaModal();
    showBanner("ok", `Empresa "${deletedName}" excluída com sucesso.`);
    await loadEmpresas();
  } catch (err) {
    setModalError(els.deleteEmpresaModalErr, err.message);
  } finally {
    els.confirmDeleteEmpresaBtn.disabled = false;
  }
});

async function init() {
  const session = getSession();
  if (!session) {
    window.location.replace("/index.html");
    return;
  }

  state.session = session;
  renderSessionHeader();

  try {
    const me = await apiFetch("/api/auth/me");
    state.session = { ...state.session, empresa: me.empresa, usuario: me.usuario };
    updateSessionContext(me.empresa, me.usuario);
    renderSessionHeader();
  } catch (err) {
    showBanner("err", err.message);
    return;
  }

  const role = state.session.usuario.ds_role_usuario;
  const defaultTab = isSuperAdminRole(role)
    ? "empresas"
    : isAdminRole(role)
      ? "usuarios"
      : "overview";
  switchTab(defaultTab);

  const SIDEBAR_COLLAPSED_KEY = "huginn_sidebar_collapsed";

  if (els.toggleSidebarBtn && els.sidebar) {
    const savedCollapsed = sessionStorage.getItem(SIDEBAR_COLLAPSED_KEY) === "1";
    els.sidebar.classList.toggle("collapsed", savedCollapsed);

    els.toggleSidebarBtn.addEventListener("click", () => {
      const isCollapsed = els.sidebar.classList.toggle("collapsed");
      sessionStorage.setItem(SIDEBAR_COLLAPSED_KEY, isCollapsed ? "1" : "0");
    });
  }

}

init();
