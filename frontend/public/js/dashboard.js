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
  configuracaoAtual: null,
  editingUsuarioId: null,
  editingEmpresaId: null,
  deletingUsuario: null,
  deletingEmpresa: null,
  deletingConfiguracao: null,
  qrConfiguracao: null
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
  ovTituloEmpresa: document.getElementById("ovTituloEmpresa"),
  ovEmpresaApelido: document.getElementById("ovEmpresaApelido"),
  ovEmpresaCnpj: document.getElementById("ovEmpresaCnpj"),
  ovUsuarioNome: document.getElementById("ovUsuarioNome"),
  ovUsuarioEmail: document.getElementById("ovUsuarioEmail"),
  ovUsuarioRole: document.getElementById("ovUsuarioRole"),
  ovStatusConexao: document.getElementById("ovStatusConexao"),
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
  uEmpresa: document.getElementById("uEmpresa"),
  uAtivo: document.getElementById("uAtivo"),
  saveUsuarioBtn: document.getElementById("saveUsuarioBtn"),
  cancelUsuarioBtn: document.getElementById("cancelUsuarioBtn"),
  deleteUsuarioModalBackdrop: document.getElementById("deleteUsuarioModalBackdrop"),
  deleteUsuarioModalErr: document.getElementById("deleteUsuarioModalErr"),
  deleteUsuarioMessage: document.getElementById("deleteUsuarioMessage"),
  cancelDeleteUsuarioBtn: document.getElementById("cancelDeleteUsuarioBtn"),
  confirmDeleteUsuarioBtn: document.getElementById("confirmDeleteUsuarioBtn"),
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
  cancelEmpresaBtn: document.getElementById("cancelEmpresaBtn"),
  deleteEmpresaModalBackdrop: document.getElementById("deleteEmpresaModalBackdrop"),
  deleteEmpresaModalErr: document.getElementById("deleteEmpresaModalErr"),
  deleteEmpresaMessage: document.getElementById("deleteEmpresaMessage"),
  cancelDeleteEmpresaBtn: document.getElementById("cancelDeleteEmpresaBtn"),
  confirmDeleteEmpresaBtn: document.getElementById("confirmDeleteEmpresaBtn"),
  // Configuração
  newConfiguracaoBtn: document.getElementById("newConfiguracaoBtn"),
  delConfiguracaoBtn: document.getElementById("delConfiguracaoBtn"),
  cfgEmpresaNome: document.getElementById("cfgEmpresaNome"),
  cfgInstanciaNome: document.getElementById("cfgInstanciaNome"),
  cfgStatusConexao: document.getElementById("cfgStatusConexao"),
  cfgIntegracao: document.getElementById("cfgIntegracao"),
  configuracaoModalBackdrop: document.getElementById("configuracaoModalBackdrop"),
  configuracaoForm: document.getElementById("configuracaoForm"),
  configuracaoModalErr: document.getElementById("configuracaoModalErr"),
  cancelConfiguracaoBtn: document.getElementById("cancelConfiguracaoBtn"),
  confirmConfiguracaoBtn: document.getElementById("confirmConfiguracaoBtn"),
  cfgEmpresaSelect: document.getElementById("cfgEmpresaSelect"),
  cfgIntegracaoInput: document.getElementById("cfgIntegracaoInput"),
  cfgQrcodeCheckbox: document.getElementById("cfgQrcodeCheckbox"),
  deleteConfiguracaoModalBackdrop: document.getElementById("deleteConfiguracaoModalBackdrop"),
  deleteConfiguracaoModalErr: document.getElementById("deleteConfiguracaoModalErr"),
  deleteConfiguracaoMessage: document.getElementById("deleteConfiguracaoMessage"),
  cancelDeleteConfiguracaoBtn: document.getElementById("cancelDeleteConfiguracaoBtn"),
  confirmDeleteConfiguracaoBtn: document.getElementById("confirmDeleteConfiguracaoBtn"),
  // QR Code Modal
  qrCodeModalBackdrop: document.getElementById("qrCodeModalBackdrop"),
  qrCodeModalTitle: document.getElementById("qrCodeModalTitle"),
  qrCodeModalErr: document.getElementById("qrCodeModalErr"),
  qrCodePromptStep: document.getElementById("qrCodePromptStep"),
  qrCodePromptMessage: document.getElementById("qrCodePromptMessage"),
  qrCodeDisplayStep: document.getElementById("qrCodeDisplayStep"),
  qrCodeInstructions: document.getElementById("qrCodeInstructions"),
  qrCodePreviewBox: document.getElementById("qrCodePreviewBox"),
  qrCodeImage: document.getElementById("qrCodeImage"),
  skipConnectPhoneBtn: document.getElementById("skipConnectPhoneBtn"),
  confirmConnectPhoneBtn: document.getElementById("confirmConnectPhoneBtn"),
  refreshQrCodeBtn: document.getElementById("refreshQrCodeBtn"),
  doneQrCodeBtn: document.getElementById("doneQrCodeBtn"),
  // Sidebar
  sidebar: document.getElementById("sidebar"),
  toggleSidebarBtn: document.getElementById("toggleSidebarBtn")
};

function isModalVisible(backdropEl) {
  return Boolean(backdropEl && !backdropEl.classList.contains("hidden"));
}

function showBanner(type, text) {
  if (!els.globalBanner) return;
  els.globalBanner.textContent = text;
  els.globalBanner.className = `banner ${type === "ok" ? "banner-ok" : "banner-err"}`;
}

function hideBanner() {
  if (!els.globalBanner) return;
  els.globalBanner.className = "banner hidden";
  els.globalBanner.textContent = "";
}

function setModalError(el, message) {
  if (!el) return;
  if (!message) {
    el.classList.add("hidden");
    el.textContent = "";
    return;
  }
  el.textContent = message;
  el.classList.remove("hidden");
}

function createTrashIcon() {
  const ns = "http://www.w3.org/2000/svg";
  const svg = document.createElementNS(ns, "svg");
  svg.setAttribute("width", "14");
  svg.setAttribute("height", "14");
  svg.setAttribute("viewBox", "0 0 24 24");
  svg.setAttribute("fill", "none");
  svg.setAttribute("stroke", "currentColor");
  svg.setAttribute("stroke-width", "2");
  svg.setAttribute("stroke-linecap", "round");
  svg.setAttribute("stroke-linejoin", "round");
  svg.setAttribute("aria-hidden", "true");

  const polyline = document.createElementNS(ns, "polyline");
  polyline.setAttribute("points", "3 6 5 6 21 6");
  svg.appendChild(polyline);

  const path1 = document.createElementNS(ns, "path");
  path1.setAttribute("d", "M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6");
  svg.appendChild(path1);

  const line1 = document.createElementNS(ns, "line");
  line1.setAttribute("x1", "10");
  line1.setAttribute("y1", "11");
  line1.setAttribute("x2", "10");
  line1.setAttribute("y2", "17");
  svg.appendChild(line1);

  const line2 = document.createElementNS(ns, "line");
  line2.setAttribute("x1", "14");
  line2.setAttribute("y1", "11");
  line2.setAttribute("x2", "14");
  line2.setAttribute("y2", "17");
  svg.appendChild(line2);

  const path2 = document.createElementNS(ns, "path");
  path2.setAttribute("d", "M9 6V4a1 1 0 0 1 1-1h4a1 1 0 0 1 1 1v2");
  svg.appendChild(path2);

  return svg;
}

function renderSessionHeader() {
  const empresa = state.session?.empresa || {};
  const usuario = state.session?.usuario || {};
  const role = String(usuario.ds_role_usuario || "user").toLowerCase();

  if (els.tenantPill) {
    els.tenantPill.textContent = empresa.nm_empresa
      ? `${empresa.nm_empresa} (${empresa.nm_apelido_empresa || ""})`
      : "Empresa não informada";
  }
  if (els.headerUserName) els.headerUserName.textContent = usuario.nm_usuario || "-";
  if (els.headerUserMeta) els.headerUserMeta.textContent = usuario.ds_email_usuario || "-";
  if (els.headerRoleBadge) {
    els.headerRoleBadge.textContent = role;
    els.headerRoleBadge.className = `badge badge-role ${role}`;
  }

  if (els.ovEmpresaNome) els.ovEmpresaNome.textContent = empresa.nm_empresa || "-";
  if (els.ovTituloEmpresa) els.ovTituloEmpresa.textContent = empresa.nm_empresa || "-";
  if (els.ovEmpresaApelido) els.ovEmpresaApelido.textContent = empresa.nm_apelido_empresa || "-";
  if (els.ovEmpresaCnpj) els.ovEmpresaCnpj.textContent = formatCnpj(empresa.nm_cnpj_empresa) || "Não informado";
  if (els.ovUsuarioNome) els.ovUsuarioNome.textContent = usuario.nm_usuario || "-";
  if (els.ovUsuarioEmail) els.ovUsuarioEmail.textContent = usuario.ds_email_usuario || "-";
  if (els.ovUsuarioRole) els.ovUsuarioRole.textContent = role;

  if (els.usuariosSubtitle && empresa.nm_empresa) {
    els.usuariosSubtitle.textContent = `Usuários isolados no tenant ${empresa.nm_empresa} (${empresa.nm_apelido_empresa || ""}).`;
  }

  const admin = isAdminRole(role);
  const superadmin = isSuperAdminRole(role);
  els.tabBtnUsuarios?.classList.toggle("hidden", !admin);
  els.tabBtnEmpresas?.classList.toggle("hidden", !superadmin);
  els.tabBtnConfiguracao?.classList.toggle("hidden", !admin);
}

async function refreshSessionEmpresa() {
  const currentEmpresa = state.session?.empresa;
  if (!currentEmpresa) return null;

  try {
    const me = await apiFetch("/api/auth/me");
    if (me?.empresa) {
      state.session = {
        ...state.session,
        empresa: { ...currentEmpresa, ...me.empresa },
        usuario: me.usuario ? { ...state.session.usuario, ...me.usuario } : state.session.usuario
      };
      updateSessionContext(state.session.empresa, state.session.usuario);
      renderSessionHeader();
      return state.session.empresa;
    }
  } catch {
    // Fallback abaixo
  }

  try {
    const empresas = await apiFetch("/api/empresas");
    if (Array.isArray(empresas)) {
      state.empresas = empresas;
      const updated = empresas.find(
        (e) =>
          (currentEmpresa.id_empresa && e.id_empresa === currentEmpresa.id_empresa) ||
          e.nm_apelido_empresa === currentEmpresa.nm_apelido_empresa
      );
      if (updated) {
        state.session.empresa = { ...currentEmpresa, ...updated };
        updateSessionContext(state.session.empresa, state.session.usuario);
        renderSessionHeader();
      }
    }
  } catch {
    // Mantém dados atuais se sem permissão
  }

  return state.session?.empresa ?? null;
}

function switchTab(tab) {
  state.activeTab = tab;
  hideBanner();

  document.querySelectorAll(".nav-tab").forEach((btn) => {
    btn.classList.toggle("active", btn.dataset.tab === tab);
  });

  ["overview", "usuarios", "empresas", "configuracao"].forEach((name) => {
    document.getElementById(`view-${name}`)?.classList.toggle("hidden", name !== tab);
  });

  if (tab === "usuarios") {
    loadUsuarios();
  } else if (tab === "empresas") {
    loadEmpresas();
  } else if (tab === "configuracao") {
    (async () => {
      await refreshSessionEmpresa();
      renderConfiguracaoSummary(state.configuracaoAtual);
      await carregarViewConfiguracao();
    })();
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

function renderOverviewStatus(cfg = state.configuracaoAtual) {
  if (!els.ovStatusConexao) return;

  els.ovStatusConexao.textContent = cfg
    ? normalizeConfigStatus(cfg)
    : "Aguardando criação";
}

function renderUsuariosTable() {
  const query = (els.usuarioSearch?.value || "").trim().toLowerCase();
  const status = els.usuarioStatusFilter?.value || "all";

  const filtered = state.usuarios.filter((u) => {
    const matchesQuery =
      !query ||
      (u.nm_usuario || "").toLowerCase().includes(query) ||
      (u.ds_email_usuario || "").toLowerCase().includes(query);

    const matchesStatus =
      status === "all" ||
      (status === "active" && u.is_active_usuario) ||
      (status === "inactive" && !u.is_active_usuario);

    return matchesQuery && matchesStatus;
  });

  els.usuariosTbody?.replaceChildren();

  if (filtered.length === 0) {
    els.usuariosTbody?.appendChild(createEmptyRow(6, "Nenhum usuário encontrado."));
    return;
  }

  filtered.forEach((u) => {
    const tr = document.createElement("tr");
    tr.appendChild(createTextCell(u.nm_usuario || "-"));
    tr.appendChild(createTextCell(u.nm_apelido_empresa || "-"));
    tr.appendChild(createTextCell(u.ds_email_usuario || "-"));

    const roleTd = document.createElement("td");
    const roleSpan = document.createElement("span");
    const role = String(u.ds_role_usuario || "user").toLowerCase();
    roleSpan.className = `badge badge-role ${role}`;
    roleSpan.textContent = role;
    roleTd.appendChild(roleSpan);
    tr.appendChild(roleTd);

    tr.appendChild(createStatusBadge(u.is_active_usuario, "Ativo", "Inativo"));

    const actionTd = document.createElement("td");
    actionTd.className = "actions-cell";

    const editBtn = document.createElement("button");
    editBtn.type = "button";
    editBtn.className = "btn btn-secondary btn-sm";
    editBtn.textContent = "Editar";
    editBtn.addEventListener("click", () => openUsuarioModal(u));
    actionTd.appendChild(editBtn);

    const isCurrentUser = Boolean(u.id_usuario && u.id_usuario === state.session?.usuario?.id_usuario);
    const deleteBtn = document.createElement("button");
    deleteBtn.type = "button";
    deleteBtn.className = "btn btn-danger btn-sm";
    deleteBtn.title = isCurrentUser
      ? "Não é possível excluir o usuário da sessão atual."
      : "Excluir usuário";
    deleteBtn.setAttribute("aria-label", `Excluir usuário ${u.nm_usuario || ""}`);
    deleteBtn.disabled = isCurrentUser;
    deleteBtn.appendChild(createTrashIcon());
    deleteBtn.addEventListener("click", () => openDeleteUsuarioModal(u));
    actionTd.appendChild(deleteBtn);

    tr.appendChild(actionTd);
    els.usuariosTbody?.appendChild(tr);
  });
}

function renderEmpresasTable() {
  const query = (els.empresaSearch?.value || "").trim().toLowerCase();
  const status = els.empresaStatusFilter?.value || "all";

  const filtered = state.empresas.filter((e) => {
    const matchesQuery =
      !query ||
      (e.nm_empresa || "").toLowerCase().includes(query) ||
      (e.nm_apelido_empresa || "").toLowerCase().includes(query) ||
      (e.nm_cnpj_empresa || "").toLowerCase().includes(query);

    const matchesStatus =
      status === "all" ||
      (status === "active" && e.is_active_empresa) ||
      (status === "inactive" && !e.is_active_empresa);

    return matchesQuery && matchesStatus;
  });

  els.empresasTbody?.replaceChildren();

  if (filtered.length === 0) {
    els.empresasTbody?.appendChild(createEmptyRow(5, "Nenhuma empresa encontrada."));
    return;
  }

  filtered.forEach((e) => {
    const tr = document.createElement("tr");
    tr.appendChild(createTextCell(e.nm_empresa || "-"));

    const apelidoTd = document.createElement("td");
    const code = document.createElement("code");
    code.textContent = e.nm_apelido_empresa || "-";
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

    const isCurrentTenant = Boolean(e.id_empresa && e.id_empresa === state.session?.empresa?.id_empresa);
    const deleteBtn = document.createElement("button");
    deleteBtn.type = "button";
    deleteBtn.className = "btn btn-danger btn-sm";
    deleteBtn.setAttribute("aria-label", `Excluir empresa ${e.nm_empresa || ""}`);
    deleteBtn.disabled = isCurrentTenant;
    deleteBtn.title = isCurrentTenant
      ? "Não é possível excluir a empresa da sessão atual."
      : "Excluir empresa";
    deleteBtn.appendChild(createTrashIcon());
    deleteBtn.addEventListener("click", () => openDeleteEmpresaModal(e));
    actionTd.appendChild(deleteBtn);

    tr.appendChild(actionTd);
    els.empresasTbody?.appendChild(tr);
  });
}

async function loadUsuarios() {
  const isSuper = isSuperAdminRole(state.session?.usuario?.ds_role_usuario);

  if (els.usuariosSubtitle) {
    els.usuariosSubtitle.textContent = isSuper
      ? "Gerencie todos os usuários cadastrados em todas as empresas."
      : "Gerencie os usuários vinculados à sua empresa.";
  }

  state.usuarios = await apiFetch("/api/usuarios");
  renderUsuariosTable();
}

async function loadEmpresas() {
  try {
    els.empresasTbody?.replaceChildren(createEmptyRow(5, "Carregando empresas..."));
    state.empresas = await apiFetch("/api/empresas");
    renderEmpresasTable();
  } catch (err) {
    els.empresasTbody?.replaceChildren(createEmptyRow(5, err.message));
    showBanner("err", err.message);
  }
}

function syncUsuarioRoleOptions(selectedRole) {
  const roles = ["user", "admin", "master"];
  if (isSuperAdminRole(state.session?.usuario?.ds_role_usuario)) {
    roles.push("superadmin");
  }

  els.uRole?.replaceChildren();
  roles.forEach((r) => {
    const opt = document.createElement("option");
    opt.value = r;
    opt.textContent = r;
    els.uRole?.appendChild(opt);
  });

  if (selectedRole && !roles.includes(selectedRole)) {
    const extra = document.createElement("option");
    extra.value = selectedRole;
    extra.textContent = selectedRole;
    els.uRole?.appendChild(extra);
  }

  if (els.uRole) els.uRole.value = selectedRole || "user";
}

async function populateUsuarioEmpresaSelect(selectedApelido = "") {
  if (!els.uEmpresa) return;

  const isSuper = isSuperAdminRole(state.session?.usuario?.ds_role_usuario);
  const currentEmpresa = state.session?.empresa;

  els.uEmpresa.replaceChildren();

  if (isSuper) {
    if (state.empresas.length === 0) {
      state.empresas = await apiFetch("/api/empresas");
    }

    const empresasOrdenadas = [...state.empresas].sort((a, b) =>
      (a.nm_apelido_empresa || "").localeCompare(b.nm_apelido_empresa || "", "pt-BR")
    );

    empresasOrdenadas.forEach((emp) => {
      const opt = document.createElement("option");
      opt.value = emp.nm_apelido_empresa;
      opt.textContent = emp.is_active_empresa
        ? `${emp.nm_apelido_empresa} — ${emp.nm_empresa}`
        : `${emp.nm_apelido_empresa} — ${emp.nm_empresa} (inativa)`;
      els.uEmpresa.appendChild(opt);
    });

    if (selectedApelido && !empresasOrdenadas.some((e) => e.nm_apelido_empresa === selectedApelido)) {
      const extraOpt = document.createElement("option");
      extraOpt.value = selectedApelido;
      extraOpt.textContent = selectedApelido;
      els.uEmpresa.appendChild(extraOpt);
    }

    els.uEmpresa.disabled = false;
    els.uEmpresa.value =
      selectedApelido || currentEmpresa?.nm_apelido_empresa || (empresasOrdenadas[0]?.nm_apelido_empresa ?? "");
  } else if (currentEmpresa) {
    const opt = document.createElement("option");
    opt.value = currentEmpresa.nm_apelido_empresa;
    opt.textContent = `${currentEmpresa.nm_apelido_empresa} — ${currentEmpresa.nm_empresa}`;
    els.uEmpresa.appendChild(opt);

    els.uEmpresa.disabled = true;
    els.uEmpresa.value = currentEmpresa.nm_apelido_empresa;
  }
}

async function openUsuarioModal(usuario = null) {
  state.editingUsuarioId = usuario ? usuario.id_usuario : null;
  setModalError(els.usuarioModalErr, null);

  if (els.usuarioModalTitle) els.usuarioModalTitle.textContent = usuario ? "Editar Usuário" : "Novo Usuário";
  if (els.uNome) els.uNome.value = usuario ? usuario.nm_usuario : "";
  if (els.uEmail) els.uEmail.value = usuario ? usuario.ds_email_usuario : "";
  if (els.uSenha) {
    els.uSenha.value = "";
    els.uSenha.required = !usuario;
  }
  if (els.uSenhaHint) {
    els.uSenhaHint.textContent = usuario
      ? "Deixe em branco para manter a senha atual."
      : "Obrigatória no cadastro (hash BCrypt gerado no servidor).";
  }
  syncUsuarioRoleOptions(usuario ? String(usuario.ds_role_usuario || "user").toLowerCase() : "user");
  if (els.uAtivo) els.uAtivo.checked = usuario ? Boolean(usuario.is_active_usuario) : true;

  const apelidoInicial = usuario?.nm_apelido_empresa || state.session?.empresa?.nm_apelido_empresa || "";
  await populateUsuarioEmpresaSelect(apelidoInicial);

  els.usuarioModalBackdrop?.classList.remove("hidden");
  els.uNome?.focus();
}

function closeUsuarioModal() {
  els.usuarioModalBackdrop?.classList.add("hidden");
  state.editingUsuarioId = null;
}

function openDeleteUsuarioModal(usuario) {
  state.deletingUsuario = usuario;
  setModalError(els.deleteUsuarioModalErr, null);
  if (els.deleteUsuarioMessage) {
    els.deleteUsuarioMessage.textContent = `Confirma a exclusão do usuário "${usuario.nm_usuario}" (${usuario.ds_email_usuario})?`;
  }
  els.deleteUsuarioModalBackdrop?.classList.remove("hidden");
  els.cancelDeleteUsuarioBtn?.focus();
}

function closeDeleteUsuarioModal() {
  els.deleteUsuarioModalBackdrop?.classList.add("hidden");
  setModalError(els.deleteUsuarioModalErr, null);
  state.deletingUsuario = null;
}

function openEmpresaModal(empresa = null) {
  state.editingEmpresaId = empresa ? empresa.id_empresa : null;
  setModalError(els.empresaModalErr, null);

  if (els.empresaModalTitle) els.empresaModalTitle.textContent = empresa ? "Editar Empresa" : "Nova Empresa";
  if (els.eNome) els.eNome.value = empresa ? empresa.nm_empresa : "";
  if (els.eApelido) els.eApelido.value = empresa ? empresa.nm_apelido_empresa : "";
  if (els.eCnpj) els.eCnpj.value = empresa ? formatCnpj(empresa.nm_cnpj_empresa) : "";
  if (els.eAtiva) els.eAtiva.checked = empresa ? Boolean(empresa.is_active_empresa) : true;

  els.empresaModalBackdrop?.classList.remove("hidden");
  els.eNome?.focus();
}

function closeEmpresaModal() {
  els.empresaModalBackdrop?.classList.add("hidden");
  state.editingEmpresaId = null;
}

function openDeleteEmpresaModal(empresa) {
  state.deletingEmpresa = empresa;
  setModalError(els.deleteEmpresaModalErr, null);
  if (els.deleteEmpresaMessage) {
    els.deleteEmpresaMessage.textContent = `Confirma a exclusão permanente da empresa "${empresa.nm_empresa}" (${empresa.nm_apelido_empresa})?`;
  }
  els.deleteEmpresaModalBackdrop?.classList.remove("hidden");
  els.cancelDeleteEmpresaBtn?.focus();
}

function closeDeleteEmpresaModal() {
  els.deleteEmpresaModalBackdrop?.classList.add("hidden");
  setModalError(els.deleteEmpresaModalErr, null);
  state.deletingEmpresa = null;
}

function formatCnpj(value) {
  const digits = String(value || "").replace(/\D/g, "").slice(0, 14);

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
  const digits = String(value || "").replace(/\D/g, "");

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

function canManageConfiguracao() {
  const role = String(state.session?.usuario?.ds_role_usuario || "").toLowerCase();
  return role === "superadmin" || role === "admin";
}

function normalizeConfigStatus(cfg) {
  const raw =
    cfg?.ds_status_conexao ??
    cfg?.DsStatusConexao ??
    "Aguardando criação";
  const cleaned = String(raw || "Aguardando criação").trim();
  return cleaned.toLowerCase() === "connecting" ? "connecting" : cleaned;
}

function buildQrCodeDataUrl(rawBase64) {
  const cleaned = String(rawBase64 || "").trim();
  if (!cleaned) return "";
  if (cleaned.startsWith("data:image/")) return cleaned;
  return `data:image/png;base64,${cleaned}`;
}

async function resolveQrCodeBase64(cfg = null) {
  const direct =
    cfg?.ds_qrcode_base64 ??
    cfg?.DsQrcodeBase64 ??
    state.qrConfiguracao?.ds_qrcode_base64 ??
    state.qrConfiguracao?.DsQrcodeBase64 ??
    state.configuracaoAtual?.ds_qrcode_base64 ??
    state.configuracaoAtual?.DsQrcodeBase64 ??
    "";

  if (String(direct || "").trim()) {
    return String(direct).trim();
  }

  const latest = await carregarViewConfiguracao();
  const fromDb =
    latest?.ds_qrcode_base64 ??
    latest?.DsQrcodeBase64 ??
    "";

  return String(fromDb || "").trim();
}

function closeQrCodeModal() {
  els.qrCodeModalBackdrop?.classList.add("hidden");
  setModalError(els.qrCodeModalErr, null);
  state.qrConfiguracao = null;
}

async function refreshEvolutionConnectionStatus() {
  const cacheBust = `_t=${Date.now()}`;
  const rawResp = await apiFetch(`/api/configuracao/evolution?${cacheBust}`, {
    cache: "no-store"
  });
  return rawResp && typeof rawResp === "object" && !Array.isArray(rawResp)
    ? (rawResp.data ?? rawResp.configuracao ?? rawResp)
    : null;
}

async function finishQrCodeModalFlow() {
  if (els.doneQrCodeBtn) els.doneQrCodeBtn.disabled = true;
  if (els.refreshQrCodeBtn) els.refreshQrCodeBtn.disabled = true;

  try {
    await refreshEvolutionConnectionStatus();
    const latest = await carregarViewConfiguracao();
    renderConfiguracaoSummary(latest);
    closeQrCodeModal();
  } catch (err) {
    console.error("Erro ao atualizar status da Evolution após leitura do QR Code:", err);
    const latest = await carregarViewConfiguracao();
    renderConfiguracaoSummary(latest);
    closeQrCodeModal();
  } finally {
    if (els.doneQrCodeBtn) els.doneQrCodeBtn.disabled = false;
    if (els.refreshQrCodeBtn) els.refreshQrCodeBtn.disabled = false;
  }
}

function openQrCodePromptModal(cfg = null) {
  state.qrConfiguracao = cfg || state.configuracaoAtual || null;
  setModalError(els.qrCodeModalErr, null);

  const instanceName =
    state.qrConfiguracao?.nm_instancia_evolution ??
    state.qrConfiguracao?.NmInstanciaEvolution ??
    state.session?.empresa?.nm_apelido_empresa ??
    "";

  if (els.qrCodeModalTitle) {
    els.qrCodeModalTitle.textContent = instanceName
      ? `Conectar WhatsApp — ${instanceName}`
      : "Conectar WhatsApp";
  }

  if (els.qrCodePromptMessage) {
    els.qrCodePromptMessage.textContent = instanceName
      ? `A instância "${instanceName}" foi criada com sucesso. Deseja conectar o telefone agora?`
      : "A instância foi criada com sucesso. Deseja conectar o telefone agora?";
  }

  els.qrCodePromptStep?.classList.remove("hidden");
  els.qrCodeDisplayStep?.classList.add("hidden");
  if (els.qrCodeImage) {
    els.qrCodeImage.removeAttribute("src");
  }

  els.qrCodeModalBackdrop?.classList.remove("hidden");
  els.confirmConnectPhoneBtn?.focus();
}

async function showQrCodeInModal(cfg = null) {
  setModalError(els.qrCodeModalErr, null);
  if (els.confirmConnectPhoneBtn) els.confirmConnectPhoneBtn.disabled = true;
  if (els.refreshQrCodeBtn) els.refreshQrCodeBtn.disabled = true;

  try {
    const targetCfg = cfg || state.qrConfiguracao || state.configuracaoAtual;
    const base64 = await resolveQrCodeBase64(targetCfg);
    const dataUrl = buildQrCodeDataUrl(base64);

    if (!dataUrl) {
      setModalError(
        els.qrCodeModalErr,
        "QR Code (ds_qrcode_base64) ainda não disponível para esta instância."
      );
      els.qrCodeDisplayStep?.classList.add("hidden");
      els.qrCodePromptStep?.classList.remove("hidden");
      return;
    }

    if (els.qrCodeImage) {
      els.qrCodeImage.src = dataUrl;
    }

    els.qrCodePromptStep?.classList.add("hidden");
    els.qrCodeDisplayStep?.classList.remove("hidden");
  } catch (err) {
    setModalError(
      els.qrCodeModalErr,
      err?.message || "Não foi possível carregar o QR Code da instância."
    );
  } finally {
    if (els.confirmConnectPhoneBtn) els.confirmConnectPhoneBtn.disabled = false;
    if (els.refreshQrCodeBtn) els.refreshQrCodeBtn.disabled = false;
  }
}

function renderConfiguracaoSummary(cfg = null) {
  const activeCfg = cfg ?? state.configuracaoAtual;
  renderOverviewStatus(activeCfg);

  const empresa = state.session?.empresa;
  if (els.cfgEmpresaNome) {
    els.cfgEmpresaNome.textContent = empresa
      ? `${empresa.nm_empresa} (${empresa.nm_apelido_empresa})`
      : "-";
  }
  if (els.cfgInstanciaNome) {
    els.cfgInstanciaNome.textContent =
      activeCfg?.nm_instancia_evolution ??
      activeCfg?.NmInstanciaEvolution ??
      empresa?.nm_apelido_empresa ??
      "-";
  }
  if (els.cfgStatusConexao) {
    els.cfgStatusConexao.textContent = activeCfg
      ? normalizeConfigStatus(activeCfg)
      : "Aguardando criação";
  }
  if (els.cfgIntegracao) {
    els.cfgIntegracao.textContent =
      activeCfg?.ds_integracao ??
      activeCfg?.DsIntegracao ??
      "WHATSAPP-BAILEYS";
  }
}

async function openConfiguracaoModal() {
  if (!canManageConfiguracao()) {
    showBanner("err", "Apenas usuários SuperAdmin ou Admin podem criar configurações de instância.");
    return;
  }

  setModalError(els.configuracaoModalErr, null);
  await refreshSessionEmpresa();
  await carregarViewConfiguracao();

  const empresa = state.session?.empresa;
  if (els.cfgEmpresaSelect) {
    els.cfgEmpresaSelect.value = empresa
      ? `${empresa.nm_empresa} (${empresa.nm_apelido_empresa})`
      : "Empresa não identificada";
  }
  if (els.cfgIntegracaoInput) {
    els.cfgIntegracaoInput.value =
      state.configuracaoAtual?.ds_integracao ??
      state.configuracaoAtual?.DsIntegracao ??
      "WHATSAPP-BAILEYS";
  }
  if (els.cfgQrcodeCheckbox) {
    els.cfgQrcodeCheckbox.checked = true;
  }

  els.configuracaoModalBackdrop?.classList.remove("hidden");
  els.confirmConfiguracaoBtn?.focus();
}

async function carregarViewConfiguracao() {
  const btnNova = els.newConfiguracaoBtn || document.getElementById("newConfiguracaoBtn");
  const btnExcluir = els.delConfiguracaoBtn || document.getElementById("delConfiguracaoBtn");

  const elEmpresa = els.cfgEmpresaNome || document.getElementById("cfgEmpresaNome");
  const elInstancia = els.cfgInstanciaNome || document.getElementById("cfgInstanciaNome");
  const elStatus = els.cfgStatusConexao || document.getElementById("cfgStatusConexao");
  const elIntegracao = els.cfgIntegracao || document.getElementById("cfgIntegracao");

  try {
    const cfg = await refreshEvolutionConnectionStatus();

    state.configuracaoAtual = cfg;
    renderOverviewStatus(state.configuracaoAtual);

    const statusConexao = normalizeConfigStatus(cfg);
    const isAguardandoCriacao =
      !cfg ||
      statusConexao.toLowerCase() === "aguardando criação" ||
      statusConexao.toLowerCase() === "aguardando criacao";

    const instanciaNome =
      cfg?.nm_instancia_evolution ??
      cfg?.NmInstanciaEvolution ??
      "-";

    const integracaoNome =
      cfg?.ds_integracao ??
      cfg?.DsIntegracao ??
      "WHATSAPP-BAILEYS";

    if (elInstancia) {
      elInstancia.textContent = instanciaNome || "-";
    }

    if (elStatus) {
      elStatus.textContent = statusConexao;
    }

    if (elIntegracao) {
      elIntegracao.textContent = integracaoNome || "WHATSAPP-BAILEYS";
    }

    const empresaSessao = state.session?.empresa;
    if (elEmpresa) {
      if (empresaSessao?.nm_empresa) {
        elEmpresa.textContent = empresaSessao.nm_apelido_empresa
          ? `${empresaSessao.nm_empresa} (${empresaSessao.nm_apelido_empresa})`
          : empresaSessao.nm_empresa;
      } else if (cfg?.nm_empresa || cfg?.NmEmpresa || cfg?.nm_apelido_empresa) {
        elEmpresa.textContent =
          cfg?.nm_empresa ?? cfg?.NmEmpresa ?? cfg?.nm_apelido_empresa;
      }
    }

    if (btnNova) {
      btnNova.disabled = !isAguardandoCriacao;
    }

    if (btnExcluir) {
      btnExcluir.style.display = isAguardandoCriacao ? "none" : "inline-flex";
    }

    return cfg;
  } catch (error) {
    console.error("Falha ao consultar status da configuração:", error);
    state.configuracaoAtual = null;
    renderOverviewStatus(state.configuracaoAtual);

    if (elStatus) {
      elStatus.textContent = "Aguardando criação";
    }

    if (btnNova) {
      btnNova.disabled = false;
    }

    if (btnExcluir) {
      btnExcluir.style.display = "none";
    }

    return null;
  }
}

function openDeleteConfiguracaoModal() {
  const instanciaNome =
    state.configuracaoAtual?.nm_instancia_evolution ??
    state.configuracaoAtual?.NmInstanciaEvolution ??
    state.session?.empresa?.nm_apelido_empresa ??
    "";

  state.deletingConfiguracao = state.configuracaoAtual || { nm_instancia_evolution: instanciaNome };
  setModalError(els.deleteConfiguracaoModalErr, null);

  if (els.deleteConfiguracaoMessage) {
    els.deleteConfiguracaoMessage.textContent = instanciaNome
      ? `Confirma a exclusão da instância "${instanciaNome}" na Evolution API e a remoção da configuração desta empresa?`
      : "Confirma a exclusão da instância na Evolution API e a remoção da configuração desta empresa?";
  }

  els.deleteConfiguracaoModalBackdrop?.classList.remove("hidden");
  els.cancelDeleteConfiguracaoBtn?.focus();
}

function closeDeleteConfiguracaoModal() {
  els.deleteConfiguracaoModalBackdrop?.classList.add("hidden");
  setModalError(els.deleteConfiguracaoModalErr, null);
  state.deletingConfiguracao = null;
}

els.delConfiguracaoBtn?.addEventListener("click", () => {
  hideBanner();

  if (!canManageConfiguracao()) {
    showBanner("err", "Apenas usuários SuperAdmin ou Admin podem excluir configurações de instância.");
    return;
  }

  openDeleteConfiguracaoModal();
});

els.cancelDeleteConfiguracaoBtn?.addEventListener("click", closeDeleteConfiguracaoModal);

els.deleteConfiguracaoModalBackdrop?.addEventListener("click", (ev) => {
  if (ev.target === els.deleteConfiguracaoModalBackdrop) {
    closeDeleteConfiguracaoModal();
  }
});

els.confirmDeleteConfiguracaoBtn?.addEventListener("click", async () => {
  if (!state.deletingConfiguracao) return;

  setModalError(els.deleteConfiguracaoModalErr, null);
  if (els.confirmDeleteConfiguracaoBtn) els.confirmDeleteConfiguracaoBtn.disabled = true;
  if (els.delConfiguracaoBtn) els.delConfiguracaoBtn.disabled = true;

  try {
    const result = await apiFetch("/api/configuracao/evolution/instancia", {
      method: "DELETE"
    });

    state.configuracaoAtual = null;
    closeDeleteConfiguracaoModal();
    renderConfiguracaoSummary(null);
    await carregarViewConfiguracao();

    showBanner(
      "ok",
      result?.nm_instancia_evolution
        ? `Instância "${result.nm_instancia_evolution}" e configuração removidas com sucesso.`
        : "Configuração removida com sucesso."
    );
  } catch (err) {
    setModalError(
      els.deleteConfiguracaoModalErr,
      err?.message || "Falha ao excluir a configuração da instância."
    );
  } finally {
    if (els.confirmDeleteConfiguracaoBtn) els.confirmDeleteConfiguracaoBtn.disabled = false;
    if (els.delConfiguracaoBtn) els.delConfiguracaoBtn.disabled = false;
  }
});

function closeConfiguracaoModal() {
  els.configuracaoModalBackdrop?.classList.add("hidden");
  setModalError(els.configuracaoModalErr, null);
}

function handleEscapeKeydown(ev) {
  if (ev.key !== "Escape") return;

  if (isModalVisible(els.deleteConfiguracaoModalBackdrop)) {
    ev.preventDefault();
    closeDeleteConfiguracaoModal();
    return;
  }

  if (isModalVisible(els.configuracaoModalBackdrop)) {
    ev.preventDefault();
    closeConfiguracaoModal();
    return;
  }

  if (isModalVisible(els.deleteEmpresaModalBackdrop)) {
    ev.preventDefault();
    closeDeleteEmpresaModal();
    return;
  }

  if (isModalVisible(els.empresaModalBackdrop)) {
    ev.preventDefault();
    closeEmpresaModal();
    return;
  }

  if (isModalVisible(els.deleteUsuarioModalBackdrop)) {
    ev.preventDefault();
    closeDeleteUsuarioModal();
    return;
  }

  if (isModalVisible(els.usuarioModalBackdrop)) {
    ev.preventDefault();
    closeUsuarioModal();
  }
}

els.usuarioForm?.addEventListener("submit", async (e) => {
  e.preventDefault();
  setModalError(els.usuarioModalErr, null);
  if (els.saveUsuarioBtn) els.saveUsuarioBtn.disabled = true;

  const isEditing = Boolean(state.editingUsuarioId);
  const payload = {
    nmUsuario: (els.uNome?.value || "").trim(),
    nmApelidoEmpresa: els.uEmpresa?.value || state.session?.empresa?.nm_apelido_empresa,
    dsEmailUsuario: (els.uEmail?.value || "").trim(),
    dsPasswordUsuario: els.uSenha?.value || null,
    dsRoleUsuario: els.uRole?.value || "user",
    isActiveUsuario: Boolean(els.uAtivo?.checked)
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
    if (els.saveUsuarioBtn) els.saveUsuarioBtn.disabled = false;
  }
});

els.empresaForm?.addEventListener("submit", async (e) => {
  e.preventDefault();
  setModalError(els.empresaModalErr, null);
  if (els.saveEmpresaBtn) els.saveEmpresaBtn.disabled = true;

  const isEditing = Boolean(state.editingEmpresaId);
  const cnpjDigits = (els.eCnpj?.value || "").replace(/\D/g, "");

  if (!cnpjDigits || !isValidCnpj(cnpjDigits)) {
    setModalError(els.empresaModalErr, "Informe um CNPJ válido com 14 dígitos.");
    if (els.saveEmpresaBtn) els.saveEmpresaBtn.disabled = false;
    els.eCnpj?.focus();
    return;
  }

  const payload = {
    nmEmpresa: (els.eNome?.value || "").trim(),
    nmApelidoEmpresa: (els.eApelido?.value || "").trim().toLowerCase(),
    nmCnpjEmpresa: cnpjDigits,
    isActiveEmpresa: Boolean(els.eAtiva?.checked)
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
    if (els.saveEmpresaBtn) els.saveEmpresaBtn.disabled = false;
  }
});

// Event listeners
document.addEventListener("keydown", handleEscapeKeydown);

document.querySelectorAll(".nav-tab").forEach((btn) => {
  btn.addEventListener("click", () => switchTab(btn.dataset.tab));
});

els.logoutBtn?.addEventListener("click", () => {
  clearSession();
  window.location.replace("/index.html");
});

els.usuarioSearch?.addEventListener("input", renderUsuariosTable);
els.usuarioStatusFilter?.addEventListener("change", renderUsuariosTable);
els.newUsuarioBtn?.addEventListener("click", () => openUsuarioModal());
els.cancelUsuarioBtn?.addEventListener("click", closeUsuarioModal);

els.cancelDeleteUsuarioBtn?.addEventListener("click", closeDeleteUsuarioModal);

els.deleteUsuarioModalBackdrop?.addEventListener("click", (ev) => {
  if (ev.target === els.deleteUsuarioModalBackdrop) {
    closeDeleteUsuarioModal();
  }
});

els.confirmDeleteUsuarioBtn?.addEventListener("click", async () => {
  if (!state.deletingUsuario) return;
  setModalError(els.deleteUsuarioModalErr, null);
  if (els.confirmDeleteUsuarioBtn) els.confirmDeleteUsuarioBtn.disabled = true;

  try {
    await apiFetch(`/api/usuarios/${state.deletingUsuario.id_usuario}`, {
      method: "DELETE"
    });
    const deletedName = state.deletingUsuario.nm_usuario;
    closeDeleteUsuarioModal();
    showBanner("ok", `Usuário "${deletedName}" excluído com sucesso.`);
    await loadUsuarios();
  } catch (err) {
    setModalError(els.deleteUsuarioModalErr, err.message);
  } finally {
    if (els.confirmDeleteUsuarioBtn) els.confirmDeleteUsuarioBtn.disabled = false;
  }
});

els.empresaSearch?.addEventListener("input", renderEmpresasTable);
els.empresaStatusFilter?.addEventListener("change", renderEmpresasTable);
els.newEmpresaBtn?.addEventListener("click", () => openEmpresaModal());
els.cancelEmpresaBtn?.addEventListener("click", closeEmpresaModal);

els.cancelDeleteEmpresaBtn?.addEventListener("click", () => {
  closeDeleteEmpresaModal();
});

els.deleteEmpresaModalBackdrop?.addEventListener("click", (ev) => {
  if (ev.target === els.deleteEmpresaModalBackdrop) {
    closeDeleteEmpresaModal();
  }
});

els.confirmDeleteEmpresaBtn?.addEventListener("click", async () => {
  if (!state.deletingEmpresa) return;
  setModalError(els.deleteEmpresaModalErr, null);
  if (els.confirmDeleteEmpresaBtn) els.confirmDeleteEmpresaBtn.disabled = true;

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
    if (els.confirmDeleteEmpresaBtn) els.confirmDeleteEmpresaBtn.disabled = false;
  }
});

// Configuração
els.newConfiguracaoBtn?.addEventListener("click", () => {
  hideBanner();
  openConfiguracaoModal();
});

els.cancelConfiguracaoBtn?.addEventListener("click", closeConfiguracaoModal);

els.configuracaoModalBackdrop?.addEventListener("click", (ev) => {
  if (ev.target === els.configuracaoModalBackdrop) {
    closeConfiguracaoModal();
  }
});

els.configuracaoForm?.addEventListener("submit", async (ev) => {
  ev.preventDefault();
  hideBanner();
  setModalError(els.configuracaoModalErr, null);

  if (!canManageConfiguracao()) {
    setModalError(els.configuracaoModalErr, "Acesso permitido apenas para SuperAdmin e Admin.");
    return;
  }

  if (els.confirmConfiguracaoBtn) els.confirmConfiguracaoBtn.disabled = true;

  try {
    const cfg = await apiFetch("/api/configuracao/evolution/instancia", {
      method: "POST"
    });

    state.configuracaoAtual = cfg || null;
    renderConfiguracaoSummary(cfg);
    await carregarViewConfiguracao();
    closeConfiguracaoModal();
    showBanner(
      "ok",
      `Instância "${cfg.nm_instancia_evolution}" criada/salva com sucesso (status: ${cfg.ds_status_conexao || "ok"}).`
    );
    openQrCodePromptModal(cfg);
  } catch (err) {
    setModalError(els.configuracaoModalErr, err.message);
  } finally {
    if (els.confirmConfiguracaoBtn) els.confirmConfiguracaoBtn.disabled = false;
  }
});

// QR Code Modal listeners
els.skipConnectPhoneBtn?.addEventListener("click", closeQrCodeModal);
els.doneQrCodeBtn?.addEventListener("click", finishQrCodeModalFlow);

els.qrCodeModalBackdrop?.addEventListener("click", (ev) => {
  if (ev.target === els.qrCodeModalBackdrop) {
    finishQrCodeModalFlow();
  }
});

els.confirmConnectPhoneBtn?.addEventListener("click", async () => {
  await showQrCodeInModal(state.qrConfiguracao);
});

els.refreshQrCodeBtn?.addEventListener("click", async () => {
  const latest = await carregarViewConfiguracao();
  renderConfiguracaoSummary(latest);
  if (latest) {
    state.qrConfiguracao = latest;
  }
  await showQrCodeInModal(latest);
});

async function init() {
  const SIDEBAR_COLLAPSED_KEY = "huginn_sidebar_collapsed";

  if (els.toggleSidebarBtn && els.sidebar) {
    const savedCollapsed = sessionStorage.getItem(SIDEBAR_COLLAPSED_KEY) === "1";
    els.sidebar.classList.toggle("collapsed", savedCollapsed);

    els.toggleSidebarBtn.addEventListener("click", () => {
      const isCollapsed = els.sidebar.classList.toggle("collapsed");
      sessionStorage.setItem(SIDEBAR_COLLAPSED_KEY, isCollapsed ? "1" : "0");
    });
  }

  const session = getSession();
  if (!session) {
    window.location.replace("/index.html");
    return;
  }

  state.session = session;

  try {
    renderSessionHeader();
    renderConfiguracaoSummary();
  } catch (err) {
    console.error("Erro ao renderizar sessão inicial:", err);
  }

  try {
    const me = await apiFetch("/api/auth/me");
    if (me?.empresa && me?.usuario) {
      state.session = { ...state.session, empresa: me.empresa, usuario: me.usuario };
      updateSessionContext(me.empresa, me.usuario);
      renderSessionHeader();
      renderConfiguracaoSummary();
    }
    await carregarViewConfiguracao();
  } catch (err) {
    showBanner("err", err.message);
  }

  switchTab("overview");
}

init();