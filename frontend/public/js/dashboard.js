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
  repositorioAtual: null,
  qrConfiguracao: null,
  editingUsuarioId: null,
  editingEmpresaId: null,
  deletingUsuario: null,
  deletingEmpresa: null,
  deletingConfiguracao: null,
  deletingRepositorio: null
};

const els = {
  globalBanner: document.getElementById("globalBanner"),
  tenantPill: document.getElementById("tenantPill"),
  headerUserName: document.getElementById("headerUserName"),
  headerUserMeta: document.getElementById("headerUserMeta"),
  headerRoleBadge: document.getElementById("headerRoleBadge"),
  logoutBtn: document.getElementById("logoutBtn"),

  tabBtnUsuarios: document.getElementById("tabBtnUsuarios"),
  tabBtnEmpresas: document.getElementById("tabBtnEmpresas"),
  tabBtnConfiguracao: document.getElementById("tabBtnConfiguracao"),

  ovTituloEmpresa: document.getElementById("ovTituloEmpresa"),
  ovEmpresaNome: document.getElementById("ovEmpresaNome"),
  ovEmpresaApelido: document.getElementById("ovEmpresaApelido"),
  ovEmpresaCnpj: document.getElementById("ovEmpresaCnpj"),
  ovUsuarioNome: document.getElementById("ovUsuarioNome"),
  ovUsuarioEmail: document.getElementById("ovUsuarioEmail"),
  ovUsuarioRole: document.getElementById("ovUsuarioRole"),
  ovStatusConexao: document.getElementById("ovStatusConexao"),

  usuariosSubtitle: document.getElementById("usuariosSubtitle"),
  newUsuarioBtn: document.getElementById("newUsuarioBtn"),
  usuarioSearch: document.getElementById("usuarioSearch"),
  usuarioStatusFilter: document.getElementById("usuarioStatusFilter"),
  usuariosTbody: document.getElementById("usuariosTbody"),

  newEmpresaBtn: document.getElementById("newEmpresaBtn"),
  empresaSearch: document.getElementById("empresaSearch"),
  empresaStatusFilter: document.getElementById("empresaStatusFilter"),
  empresasTbody: document.getElementById("empresasTbody"),

  usuarioModalBackdrop: document.getElementById("usuarioModalBackdrop"),
  usuarioForm: document.getElementById("usuarioForm"),
  usuarioModalTitle: document.getElementById("usuarioModalTitle"),
  usuarioModalErr: document.getElementById("usuarioModalErr"),
  closeUsuarioModalBtn: document.getElementById("closeUsuarioModalBtn"),
  cancelUsuarioBtn: document.getElementById("cancelUsuarioBtn"),
  saveUsuarioBtn: document.getElementById("saveUsuarioBtn"),
  uNome: document.getElementById("uNome"),
  uEmpresa: document.getElementById("uEmpresa"),
  uEmail: document.getElementById("uEmail"),
  uDdi: document.getElementById("uDdi"),
  uDdiPicker: document.getElementById("uDdiPicker"),
  uDdiTrigger: document.getElementById("uDdiTrigger"),
  uDdiFlagImg: document.getElementById("uDdiFlagImg"),
  uDdiCodeText: document.getElementById("uDdiCodeText"),
  uDdiDropdown: document.getElementById("uDdiDropdown"),
  uDdiSearch: document.getElementById("uDdiSearch"),
  uDdiOptionsList: document.getElementById("uDdiOptionsList"),
  uDdd: document.getElementById("uDdd"),
  uTelefoneMovel: document.getElementById("uTelefoneMovel"),
  uSenha: document.getElementById("uSenha"),
  uSenhaHint: document.getElementById("uSenhaHint"),
  uRole: document.getElementById("uRole"),
  uAtivo: document.getElementById("uAtivo"),

  deleteUsuarioModalBackdrop: document.getElementById("deleteUsuarioModalBackdrop"),
  deleteUsuarioModalErr: document.getElementById("deleteUsuarioModalErr"),
  deleteUsuarioMessage: document.getElementById("deleteUsuarioMessage"),
  closeDeleteUsuarioModalBtn: document.getElementById("closeDeleteUsuarioModalBtn"),
  cancelDeleteUsuarioBtn: document.getElementById("cancelDeleteUsuarioBtn"),
  confirmDeleteUsuarioBtn: document.getElementById("confirmDeleteUsuarioBtn"),

  empresaModalBackdrop: document.getElementById("empresaModalBackdrop"),
  empresaForm: document.getElementById("empresaForm"),
  empresaModalTitle: document.getElementById("empresaModalTitle"),
  empresaModalErr: document.getElementById("empresaModalErr"),
  closeEmpresaModalBtn: document.getElementById("closeEmpresaModalBtn"),
  cancelEmpresaBtn: document.getElementById("cancelEmpresaBtn"),
  saveEmpresaBtn: document.getElementById("saveEmpresaBtn"),
  eNome: document.getElementById("eNome"),
  eApelido: document.getElementById("eApelido"),
  eCnpj: document.getElementById("eCnpj"),
  eRepositorio: document.getElementById("eRepositorio"),
  eAtiva: document.getElementById("eAtiva"),

  deleteEmpresaModalBackdrop: document.getElementById("deleteEmpresaModalBackdrop"),
  deleteEmpresaModalErr: document.getElementById("deleteEmpresaModalErr"),
  deleteEmpresaMessage: document.getElementById("deleteEmpresaMessage"),
  closeDeleteEmpresaModalBtn: document.getElementById("closeDeleteEmpresaModalBtn"),
  cancelDeleteEmpresaBtn: document.getElementById("cancelDeleteEmpresaBtn"),
  confirmDeleteEmpresaBtn: document.getElementById("confirmDeleteEmpresaBtn"),

  viewConfiguracaoRepositorio: document.getElementById("view-configuracao-repositorio"),
  newConfiguracaoBtn: document.getElementById("newConfiguracaoBtn"),
  connectTelefoneBtn: document.getElementById("connectTelefoneBtn"),
  delConfiguracaoBtn: document.getElementById("delConfiguracaoBtn"),
  cfgEmpresaNome: document.getElementById("cfgEmpresaNome"),
  cfgInstanciaNome: document.getElementById("cfgInstanciaNome"),
  cfgStatusConexao: document.getElementById("cfgStatusConexao"),
  cfgIntegracao: document.getElementById("cfgIntegracao"),

  newRepositorioBtn: document.getElementById("newRepositorioBtn"),
  delRepositorioBtn: document.getElementById("delRepositorioBtn"),
  repoAzureTenantId: document.getElementById("repoAzureTenantId"),
  repoAzureClientId: document.getElementById("repoAzureClientId"),
  repoAzureClientSecretStatus: document.getElementById("repoAzureClientSecretStatus"),
  repoAzureScope: document.getElementById("repoAzureScope"),
  repoSharepointPath: document.getElementById("repoSharepointPath"),
  repoDifyKnowledgeId: document.getElementById("repoDifyKnowledgeId"),
  repoStatusAtivo: document.getElementById("repoStatusAtivo"),

  configuracaoModalBackdrop: document.getElementById("configuracaoModalBackdrop"),
  configuracaoForm: document.getElementById("configuracaoForm"),
  configuracaoModalErr: document.getElementById("configuracaoModalErr"),
  closeConfiguracaoModalBtn: document.getElementById("closeConfiguracaoModalBtn"),
  cancelConfiguracaoBtn: document.getElementById("cancelConfiguracaoBtn"),
  confirmConfiguracaoBtn: document.getElementById("confirmConfiguracaoBtn"),
  cfgEmpresaSelect: document.getElementById("cfgEmpresaSelect"),
  cfgIntegracaoInput: document.getElementById("cfgIntegracaoInput"),
  cfgQrcodeCheckbox: document.getElementById("cfgQrcodeCheckbox"),

  repositorioModalBackdrop: document.getElementById("repositorioModalBackdrop"),
  repositorioForm: document.getElementById("repositorioForm"),
  repositorioModalTitle: document.getElementById("repositorioModalTitle"),
  repositorioModalErr: document.getElementById("repositorioModalErr"),
  cfgAzureTenantId: document.getElementById("cfgAzureTenantId"),
  cfgAzureClientId: document.getElementById("cfgAzureClientId"),
  cfgAzureClientSecret: document.getElementById("cfgAzureClientSecret"),
  cfgAzureClientSecretHint: document.getElementById("cfgAzureClientSecretHint"),
  cfgAzureScope: document.getElementById("cfgAzureScope"),
  cfgSharepointPath: document.getElementById("cfgSharepointPath"),
  cfgRepoAtivo: document.getElementById("cfgRepoAtivo"),
  cancelRepositorioBtn: document.getElementById("cancelRepositorioBtn"),
  btnSalvarRepositorio: document.getElementById("btnSalvarRepositorio"),

  deleteRepositorioModalBackdrop: document.getElementById("deleteRepositorioModalBackdrop"),
  deleteRepositorioModalErr: document.getElementById("deleteRepositorioModalErr"),
  deleteRepositorioMessage: document.getElementById("deleteRepositorioMessage"),
  cancelDeleteRepositorioBtn: document.getElementById("cancelDeleteRepositorioBtn"),
  confirmDeleteRepositorioBtn: document.getElementById("confirmDeleteRepositorioBtn"),

  deleteConfiguracaoModalBackdrop: document.getElementById("deleteConfiguracaoModalBackdrop"),
  deleteConfiguracaoModalErr: document.getElementById("deleteConfiguracaoModalErr"),
  deleteConfiguracaoMessage: document.getElementById("deleteConfiguracaoMessage"),
  closeDeleteConfiguracaoModalBtn: document.getElementById("closeDeleteConfiguracaoModalBtn"),
  cancelDeleteConfiguracaoBtn: document.getElementById("cancelDeleteConfiguracaoBtn"),
  confirmDeleteConfiguracaoBtn: document.getElementById("confirmDeleteConfiguracaoBtn"),

  qrCodeModalBackdrop: document.getElementById("qrCodeModalBackdrop"),
  qrCodeModalTitle: document.getElementById("qrCodeModalTitle"),
  qrCodeModalErr: document.getElementById("qrCodeModalErr"),
  qrCodePromptStep: document.getElementById("qrCodePromptStep"),
  qrCodePromptMessage: document.getElementById("qrCodePromptMessage"),
  closeQrCodeModalBtn: document.getElementById("closeQrCodeModalBtn"),
  skipConnectPhoneBtn: document.getElementById("skipConnectPhoneBtn"),
  confirmConnectPhoneBtn: document.getElementById("confirmConnectPhoneBtn"),
  qrCodeDisplayStep: document.getElementById("qrCodeDisplayStep"),
  qrCodeInstructions: document.getElementById("qrCodeInstructions"),
  qrCodePreviewBox: document.getElementById("qrCodePreviewBox"),
  qrCodeImage: document.getElementById("qrCodeImage"),
  refreshQrCodeBtn: document.getElementById("refreshQrCodeBtn"),
  doneQrCodeBtn: document.getElementById("doneQrCodeBtn"),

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

function formatCnpj(value) {
  const digits = String(value || "").replace(/\D/g, "").slice(0, 14);
  if (digits.length <= 2) return digits;
  if (digits.length <= 5) return `${digits.slice(0, 2)}.${digits.slice(2)}`;
  if (digits.length <= 8) return `${digits.slice(0, 2)}.${digits.slice(2, 5)}.${digits.slice(5)}`;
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

// DDI + Bandeiras (restcountries.com + flagcdn.com)
const FALLBACK_DDI_COUNTRIES = [
  { code: "+55", iso2: "br", country: "Brasil" },
  { code: "+1", iso2: "us", country: "Estados Unidos" },
  { code: "+1", iso2: "ca", country: "Canadá" },
  { code: "+351", iso2: "pt", country: "Portugal" },
  { code: "+54", iso2: "ar", country: "Argentina" },
  { code: "+598", iso2: "uy", country: "Uruguai" },
  { code: "+595", iso2: "py", country: "Paraguai" },
  { code: "+56", iso2: "cl", country: "Chile" },
  { code: "+57", iso2: "co", country: "Colômbia" },
  { code: "+51", iso2: "pe", country: "Peru" },
  { code: "+591", iso2: "bo", country: "Bolívia" },
  { code: "+593", iso2: "ec", country: "Equador" },
  { code: "+58", iso2: "ve", country: "Venezuela" },
  { code: "+52", iso2: "mx", country: "México" },
  { code: "+34", iso2: "es", country: "Espanha" },
  { code: "+33", iso2: "fr", country: "França" },
  { code: "+39", iso2: "it", country: "Itália" },
  { code: "+49", iso2: "de", country: "Alemanha" },
  { code: "+44", iso2: "gb", country: "Reino Unido" },
  { code: "+41", iso2: "ch", country: "Suíça" },
  { code: "+31", iso2: "nl", country: "Países Baixos" },
  { code: "+32", iso2: "be", country: "Bélgica" },
  { code: "+353", iso2: "ie", country: "Irlanda" },
  { code: "+81", iso2: "jp", country: "Japão" },
  { code: "+82", iso2: "kr", country: "Coreia do Sul" },
  { code: "+86", iso2: "cn", country: "China" },
  { code: "+61", iso2: "au", country: "Austrália" },
  { code: "+244", iso2: "ao", country: "Angola" },
  { code: "+258", iso2: "mz", country: "Moçambique" }
];

let ddiCountriesCache = null;
let ddiFetchPromise = null;
let currentSelectedDdi = "+55";
let currentSelectedIso2 = "br";

function buildFlagCdnUrl(iso2, width = 20) {
  const cleanIso = String(iso2 || "").trim().toLowerCase();
  if (!/^[a-z]{2}$/.test(cleanIso)) {
    return "https://flagcdn.com/w20/un.png";
  }
  return `https://flagcdn.com/w${width}/${cleanIso}.png`;
}

function normalizeDialCode(rawCode) {
  const digits = String(rawCode || "").replace(/[^\d+]/g, "").trim();
  if (!digits) return "";
  return digits.startsWith("+") ? digits : `+${digits}`;
}

async function loadWorldDdiCountries() {
  if (Array.isArray(ddiCountriesCache) && ddiCountriesCache.length > 0) {
    return ddiCountriesCache;
  }
  if (ddiFetchPromise) {
    return ddiFetchPromise;
  }

  ddiFetchPromise = (async () => {
    try {
      const resp = await fetch("https://restcountries.com/v3.1/all?fields=name,translations,idd,cca2", {
        cache: "force-cache"
      });
      if (!resp.ok) throw new Error(`HTTP ${resp.status}`);

      const data = await resp.json();
      const parsed = [];
      const seen = new Set();

      for (const item of Array.isArray(data) ? data : []) {
        const iso2 = String(item?.cca2 || "").trim().toLowerCase();
        const root = String(item?.idd?.root || "").trim();
        const suffixes = Array.isArray(item?.idd?.suffixes) ? item.idd.suffixes : [];

        const countryName =
          item?.translations?.por?.common ||
          item?.translations?.por?.official ||
          item?.name?.common ||
          "";

        if (!iso2 || !root || !countryName) continue;

        const codes =
          suffixes.length === 1 && String(suffixes[0] || "").trim()
            ? [`${root}${String(suffixes[0]).trim()}`]
            : [root];

        for (const rawDial of codes) {
          const code = normalizeDialCode(rawDial);
          if (!code || code === "+") continue;

          const dedupeKey = `${code}|${iso2}|${countryName}`;
          if (seen.has(dedupeKey)) continue;
          seen.add(dedupeKey);

          parsed.push({
            code,
            iso2,
            country: countryName
          });
        }
      }

      parsed.sort((a, b) => {
        if (a.iso2 === "br") return -1;
        if (b.iso2 === "br") return 1;
        if (a.iso2 === "pt") return -1;
        if (b.iso2 === "pt") return 1;
        if (a.iso2 === "us") return -1;
        if (b.iso2 === "us") return 1;
        return a.country.localeCompare(b.country, "pt-BR");
      });

      if (parsed.length > 0) {
        ddiCountriesCache = parsed;
        return ddiCountriesCache;
      }
    } catch (err) {
      console.warn("Falha ao carregar países na restcountries.com; usando fallback local:", err);
    } finally {
      ddiFetchPromise = null;
    }

    ddiCountriesCache = FALLBACK_DDI_COUNTRIES;
    return ddiCountriesCache;
  })();

  return ddiFetchPromise;
}

function setDdiDropdownOpen(isOpen) {
  if (!els.uDdiDropdown || !els.uDdiTrigger) return;
  els.uDdiDropdown.classList.toggle("hidden", !isOpen);
  els.uDdiTrigger.setAttribute("aria-expanded", isOpen ? "true" : "false");
  if (isOpen) {
    renderDdiOptionsList(els.uDdiSearch?.value || "");
    els.uDdiSearch?.focus();
  }
}

function applySelectedDdi(code, iso2 = "") {
  const normalizedCode = normalizeDialCode(code) || "+55";
  const countries =
    Array.isArray(ddiCountriesCache) && ddiCountriesCache.length > 0
      ? ddiCountriesCache
      : FALLBACK_DDI_COUNTRIES;

  const matched =
    (iso2 && countries.find((c) => c.code === normalizedCode && c.iso2 === iso2.toLowerCase())) ||
    countries.find((c) => c.code === normalizedCode) ||
    { code: normalizedCode, iso2: "un", country: normalizedCode };

  currentSelectedDdi = matched.code;
  currentSelectedIso2 = matched.iso2;

  if (els.uDdi) els.uDdi.value = matched.code;
  if (els.uDdiCodeText) els.uDdiCodeText.textContent = matched.code;
  if (els.uDdiFlagImg) {
    els.uDdiFlagImg.src = buildFlagCdnUrl(matched.iso2, 20);
    els.uDdiFlagImg.alt = `Bandeira de ${matched.country}`;
    els.uDdiFlagImg.onerror = () => {
      els.uDdiFlagImg.onerror = null;
      els.uDdiFlagImg.src = "https://flagcdn.com/w20/un.png";
    };
  }
}

function renderDdiOptionsList(filterText = "") {
  if (!els.uDdiOptionsList) return;
  const countries =
    Array.isArray(ddiCountriesCache) && ddiCountriesCache.length > 0
      ? ddiCountriesCache
      : FALLBACK_DDI_COUNTRIES;

  const q = String(filterText || "").trim().toLowerCase();
  const qDigits = q.replace(/\D/g, "");

  const filtered = countries.filter((item) => {
    if (!q) return true;
    const countryMatch = item.country.toLowerCase().includes(q);
    const codeMatch = item.code.toLowerCase().includes(q);
    const digitsMatch = qDigits ? item.code.replace(/\D/g, "").includes(qDigits) : false;
    return countryMatch || codeMatch || digitsMatch;
  });

  els.uDdiOptionsList.replaceChildren();

  if (filtered.length === 0) {
    const empty = document.createElement("div");
    empty.className = "ddi-option";
    empty.textContent = "Nenhum país encontrado.";
    els.uDdiOptionsList.appendChild(empty);
    return;
  }

  filtered.forEach((item) => {
    const btn = document.createElement("button");
    btn.type = "button";
    btn.className = "ddi-option";
    if (item.code === currentSelectedDdi && item.iso2 === currentSelectedIso2) {
      btn.classList.add("is-selected");
    }

    const img = document.createElement("img");
    img.className = "ddi-flag-img";
    img.src = buildFlagCdnUrl(item.iso2, 20);
    img.alt = `Bandeira de ${item.country}`;
    img.width = 20;
    img.height = 15;
    img.loading = "lazy";
    img.onerror = () => {
      img.onerror = null;
      img.src = "https://flagcdn.com/w20/un.png";
    };

    const codeSpan = document.createElement("span");
    codeSpan.className = "ddi-option-code";
    codeSpan.textContent = item.code;

    const countrySpan = document.createElement("span");
    countrySpan.className = "ddi-option-country";
    countrySpan.textContent = item.country;

    btn.appendChild(img);
    btn.appendChild(codeSpan);
    btn.appendChild(countrySpan);

    btn.addEventListener("click", () => {
      applySelectedDdi(item.code, item.iso2);
      setDdiDropdownOpen(false);
      els.uDdd?.focus();
    });

    els.uDdiOptionsList.appendChild(btn);
  });
}

async function initDdiPicker(selectedDdi = "+55") {
  if (els.uDdiSearch) els.uDdiSearch.value = "";
  applySelectedDdi(selectedDdi);
  await loadWorldDdiCountries();
  applySelectedDdi(selectedDdi);
  renderDdiOptionsList("");
}

function createUsuarioTelefoneCell(usuario) {
  const ddi = normalizeDialCode(usuario?.nr_ddi ?? usuario?.nrDdi ?? "");
  const ddd = String(usuario?.nr_ddd ?? usuario?.nrDdd ?? "").replace(/\D/g, "").trim();
  const numero = String(usuario?.nr_telefone_movel ?? usuario?.nrTelefoneMovel ?? "").trim();

  const td = document.createElement("td");
  if (!ddi && !ddd && !numero) {
    td.textContent = "-";
    return td;
  }

  const countries =
    Array.isArray(ddiCountriesCache) && ddiCountriesCache.length > 0
      ? ddiCountriesCache
      : FALLBACK_DDI_COUNTRIES;
  const matched = countries.find((c) => c.code === ddi);

  const wrap = document.createElement("span");
  wrap.style.display = "inline-flex";
  wrap.style.alignItems = "center";
  wrap.style.gap = "6px";

  if (matched?.iso2) {
    const img = document.createElement("img");
    img.className = "ddi-flag-img";
    img.src = buildFlagCdnUrl(matched.iso2, 20);
    img.alt = `Bandeira de ${matched.country}`;
    img.width = 20;
    img.height = 15;
    img.onerror = () => {
      img.onerror = null;
      img.src = "https://flagcdn.com/w20/un.png";
    };
    wrap.appendChild(img);
  }

  const texto = [ddi, ddd ? `(${ddd})` : "", numero].filter(Boolean).join(" ").trim();
  const txtSpan = document.createElement("span");
  txtSpan.textContent = texto || "-";
  wrap.appendChild(txtSpan);

  td.appendChild(wrap);
  return td;
}

function sanitizeApelido(value) {
  return String(value || "")
    .replace(/[^a-zA-Z0-9]/g, "")
    .toLowerCase();
}

function getEmpresaRepositorio(empresa) {
  const raw =
    empresa?.ds_repositorio_arquivos ??
    empresa?.DsRepositorioArquivos ??
    "";
  return String(raw || "").trim();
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

  if (els.ovTituloEmpresa) els.ovTituloEmpresa.textContent = empresa.nm_empresa || "-";
  if (els.ovEmpresaNome) els.ovEmpresaNome.textContent = empresa.nm_empresa || "-";
  if (els.ovEmpresaApelido) els.ovEmpresaApelido.textContent = empresa.nm_apelido_empresa || "-";
  if (els.ovEmpresaCnpj) {
    els.ovEmpresaCnpj.textContent = formatCnpj(empresa.nm_cnpj_empresa) || "Não informado";
  }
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

function normalizeConfigStatus(cfg) {
  if (!cfg || typeof cfg !== "object") return "Aguardando criação";

  const raw =
    cfg.ds_status_conexao ??
    cfg.DsStatusConexao ??
    cfg.status ??
    cfg.state ??
    cfg.instance?.state ??
    cfg.instance?.status ??
    "Aguardando criação";

  const cleaned = String(raw || "Aguardando criação").trim();
  const lower = cleaned.toLowerCase();

  if (lower === "conneting" || lower === "connecting") return "connecting";
  if (lower === "open" || lower === "connected") return "open";
  if (lower === "close" || lower === "closed" || lower === "disconnected") return "close";

  return cleaned;
}

function isAguardandoCriacaoStatus(cfg) {
  if (!cfg) return true;
  const normalized = normalizeConfigStatus(cfg).toLowerCase();
  return normalized === "aguardando criação" || normalized === "aguardando criacao";
}

function isOpenConnectionStatus(cfg) {
  if (!cfg) return false;
  return normalizeConfigStatus(cfg).toLowerCase() === "open";
}

function canShowConnectTelefoneButton(cfg) {
  if (!cfg) return false;
  if (isAguardandoCriacaoStatus(cfg)) return false;
  if (isOpenConnectionStatus(cfg)) return false;
  return true;
}

function syncConfiguracaoActionButtons(cfg) {
  const btnNova = els.newConfiguracaoBtn || document.getElementById("newConfiguracaoBtn");
  const btnConnect = els.connectTelefoneBtn || document.getElementById("connectTelefoneBtn");
  const btnExcluir = els.delConfiguracaoBtn || document.getElementById("delConfiguracaoBtn");

  const aguardandoCriacao = isAguardandoCriacaoStatus(cfg);
  const showConnect = canShowConnectTelefoneButton(cfg);

  if (btnNova) {
    btnNova.disabled = !aguardandoCriacao;
  }

  if (btnConnect) {
    btnConnect.style.display = showConnect ? "inline-flex" : "none";
  }

  if (btnExcluir) {
    btnExcluir.style.display = aguardandoCriacao ? "none" : "inline-flex";
  }
}

function renderOverviewStatus(cfg = state.configuracaoAtual) {
  const badgeEl = els.ovStatusConexao || document.getElementById("ovStatusConexao");
  if (!badgeEl) return;

  const status = cfg ? normalizeConfigStatus(cfg) : "Aguardando criação";
  badgeEl.textContent = status;

  const normalized = status.toLowerCase();
  badgeEl.classList.remove("badge-ok", "badge-off");
  if (normalized === "open" || normalized === "connected" || normalized === "ativo") {
    badgeEl.classList.add("badge-ok");
  } else if (normalized === "close" || normalized === "closed" || normalized === "disconnected" || normalized === "erro") {
    badgeEl.classList.add("badge-off");
  }
}

function renderConfiguracaoSummary(cfg = null) {
  const activeCfg = cfg ?? state.configuracaoAtual;
  renderOverviewStatus(activeCfg);

  const elEmpresa = els.cfgEmpresaNome || document.getElementById("cfgEmpresaNome");
  const elInstancia = els.cfgInstanciaNome || document.getElementById("cfgInstanciaNome");
  const elStatus = els.cfgStatusConexao || document.getElementById("cfgStatusConexao");
  const elIntegracao = els.cfgIntegracao || document.getElementById("cfgIntegracao");

  const empresa = state.session?.empresa;
  if (elEmpresa) {
    elEmpresa.textContent = empresa
      ? `${empresa.nm_empresa} (${empresa.nm_apelido_empresa})`
      : "-";
  }
  if (elInstancia) {
    elInstancia.textContent =
      activeCfg?.nm_instancia_evolution ??
      activeCfg?.NmInstanciaEvolution ??
      empresa?.nm_apelido_empresa ??
      "-";
  }
  if (elStatus) {
    elStatus.textContent = activeCfg
      ? normalizeConfigStatus(activeCfg)
      : "Aguardando criação";
  }
  if (elIntegracao) {
    elIntegracao.textContent =
      activeCfg?.ds_integracao ??
      activeCfg?.DsIntegracao ??
      "WHATSAPP-BAILEYS";
  }

  syncConfiguracaoActionButtons(activeCfg);
}

function canManageConfiguracao() {
  const role = String(state.session?.usuario?.ds_role_usuario || "").toLowerCase();
  return role === "superadmin" || role === "admin";
}

// --- Configuração Repositório ---
function normalizeRepositorioPayload(rawResp) {
  const repoObj =
    rawResp && typeof rawResp === "object" && !Array.isArray(rawResp)
      ? (rawResp.data ?? rawResp.repositorio ?? rawResp)
      : null;

  const azureTenantId = String(
    repoObj?.cd_azure_tenant_id ??
      repoObj?.cdAzureTenantId ??
      repoObj?.CdAzureTenantId ??
      ""
  ).trim();

  const azureClientId = String(
    repoObj?.id_azure_client ??
      repoObj?.idAzureClient ??
      repoObj?.IdAzureClient ??
      ""
  ).trim();

  const azureScope = String(
    repoObj?.id_azure_scope ??
      repoObj?.idAzureScope ??
      repoObj?.IdAzureScope ??
      ""
  ).trim();

  const hasAzureClientSecret = Boolean(
    repoObj?.has_azure_client_secret ??
      repoObj?.hasAzureClientSecret ??
      repoObj?.HasAzureClientSecret ??
      false
  );

  const sharepointPath = String(
    repoObj?.ds_sharepoint_path ??
      repoObj?.dsSharepointPath ??
      repoObj?.DsSharepointPath ??
      ""
  ).trim();

  const difyKnowledgeId = String(
    repoObj?.id_dify_knowledge ??
      repoObj?.idDifyKnowledge ??
      repoObj?.IdDifyKnowledge ??
      ""
  ).trim();

  const hasRecord = Boolean(
    repoObj?.id_configuracao_repositorio ||
      repoObj?.idConfiguracaoRepositorio ||
      azureTenantId ||
      azureClientId ||
      hasAzureClientSecret ||
      azureScope ||
      sharepointPath ||
      difyKnowledgeId
  );

  if (!hasRecord) return null;

  return {
    ...(repoObj || {}),
    cd_azure_tenant_id: azureTenantId,
    id_azure_client: azureClientId,
    has_azure_client_secret: hasAzureClientSecret,
    id_azure_scope: azureScope,
    ds_sharepoint_path: sharepointPath,
    id_dify_knowledge: difyKnowledgeId
  };
}

function renderRepositorioSummary(repo = state.repositorioAtual) {
  const activeRepo = repo ?? state.repositorioAtual;
  const tenantId = activeRepo?.cd_azure_tenant_id || "-";
  const clientId = activeRepo?.id_azure_client || "-";
  const hasSecret = Boolean(activeRepo?.has_azure_client_secret);
  const scope = activeRepo?.id_azure_scope || "-";
  const spPath = activeRepo?.ds_sharepoint_path || "-";
  const difyId = activeRepo?.id_dify_knowledge || "-";

  const hasConfig = Boolean(
    activeRepo &&
      (activeRepo.cd_azure_tenant_id ||
        activeRepo.id_azure_client ||
        hasSecret ||
        activeRepo.id_azure_scope ||
        activeRepo.ds_sharepoint_path ||
        activeRepo.id_dify_knowledge)
  );

  if (els.repoAzureTenantId) els.repoAzureTenantId.textContent = tenantId || "-";
  if (els.repoAzureClientId) els.repoAzureClientId.textContent = clientId || "-";
  if (els.repoAzureClientSecretStatus) {
    els.repoAzureClientSecretStatus.textContent = hasSecret ? "Configurado (criptografado)" : "Não configurado";
  }
  if (els.repoAzureScope) els.repoAzureScope.textContent = scope || "-";
  if (els.repoSharepointPath) els.repoSharepointPath.textContent = spPath || "-";
  if (els.repoDifyKnowledgeId) els.repoDifyKnowledgeId.textContent = difyId || "-";

  if (els.repoStatusAtivo) {
    els.repoStatusAtivo.textContent = hasConfig ? "Configurado" : "Não configurado";
    els.repoStatusAtivo.classList.remove("badge-ok", "badge-off");
    if (hasConfig) {
      els.repoStatusAtivo.classList.add("badge-ok");
    }
  }

  if (els.delRepositorioBtn) {
    els.delRepositorioBtn.style.display = hasConfig ? "inline-flex" : "none";
  }
}

async function carregarViewRepositorio() {
  try {
    const rawResp = await apiFetch(`/api/configuracao/repositorio?_t=${Date.now()}`, {
      cache: "no-store"
    });
    const repo = normalizeRepositorioPayload(rawResp);
    state.repositorioAtual = repo;
    renderRepositorioSummary(repo);
    return repo;
  } catch (err) {
    console.warn("Falha ao consultar configuração de repositório:", err);
    renderRepositorioSummary(state.repositorioAtual);
    return state.repositorioAtual;
  }
}

async function openRepositorioModal() {
  if (!canManageConfiguracao()) {
    showBanner("err", "Apenas usuários SuperAdmin ou Admin podem configurar repositórios.");
    return;
  }

  setModalError(els.repositorioModalErr, null);
  const currentRepo = (await carregarViewRepositorio()) || state.repositorioAtual;

  if (els.repositorioModalTitle) {
    els.repositorioModalTitle.textContent = currentRepo ? "Editar Repositório" : "Novo Repositório";
  }
  if (els.cfgAzureTenantId) {
    els.cfgAzureTenantId.value = currentRepo?.cd_azure_tenant_id || "";
  }
  if (els.cfgAzureClientId) {
    els.cfgAzureClientId.value = currentRepo?.id_azure_client || "";
  }
  if (els.cfgAzureClientSecret) {
    els.cfgAzureClientSecret.value = "";
  }
  if (els.cfgAzureClientSecretHint) {
    els.cfgAzureClientSecretHint.textContent = currentRepo?.has_azure_client_secret
      ? "Client Secret já cadastrado e protegido. Deixe em branco para manter o valor atual."
      : "Armazenado criptografado no servidor.";
  }
 
  const DEFAULT_AZURE_SCOPE = "https://graph.microsoft.com/.default";

  if (els.cfgAzureScope) {
    els.cfgAzureScope.value =
      currentRepo?.ds_azure_scope ||
      currentRepo?.cd_azure_scope ||
      DEFAULT_AZURE_SCOPE;
  }
  if (els.cfgSharepointPath) {
    els.cfgSharepointPath.value = currentRepo?.ds_sharepoint_path || "";
  }
  if (els.cfgRepoAtivo) {
    els.cfgRepoAtivo.checked = currentRepo?.is_ativo ?? true;
  }

  els.repositorioModalBackdrop?.classList.remove("hidden");
  els.cfgAzureTenantId?.focus();
}

function closeRepositorioModal() {
  els.repositorioModalBackdrop?.classList.add("hidden");
  setModalError(els.repositorioModalErr, null);
}

function openDeleteRepositorioModal() {
  state.deletingRepositorio = state.repositorioAtual || {};
  setModalError(els.deleteRepositorioModalErr, null);
  if (els.deleteRepositorioMessage) {
    const empresaNome = state.session?.empresa?.nm_empresa || "desta empresa";
    els.deleteRepositorioMessage.textContent = `Confirma a exclusão da configuração de repositório e a limpeza do Dify Knowledge da empresa "${empresaNome}"?`;
  }
  els.deleteRepositorioModalBackdrop?.classList.remove("hidden");
  els.cancelDeleteRepositorioBtn?.focus();
}

function closeDeleteRepositorioModal() {
  els.deleteRepositorioModalBackdrop?.classList.add("hidden");
  setModalError(els.deleteRepositorioModalErr, null);
  state.deletingRepositorio = null;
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

function closeConfiguracaoModal() {
  els.configuracaoModalBackdrop?.classList.add("hidden");
  setModalError(els.configuracaoModalErr, null);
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

async function carregarViewConfiguracao() {
  try {
    const cfg = await refreshEvolutionConnectionStatus();

    const preservedQr =
      cfg?.ds_qrcode_base64 ??
      cfg?.DsQrcodeBase64 ??
      state.configuracaoAtual?.ds_qrcode_base64 ??
      state.configuracaoAtual?.DsQrcodeBase64 ??
      null;

    state.configuracaoAtual = cfg
      ? {
          ...cfg,
          ds_qrcode_base64: cfg.ds_qrcode_base64 ?? cfg.DsQrcodeBase64 ?? preservedQr,
          ds_status_conexao: normalizeConfigStatus(cfg)
        }
      : null;

    if (state.qrConfiguracao && state.configuracaoAtual) {
      state.qrConfiguracao = {
        ...state.qrConfiguracao,
        ds_status_conexao: state.configuracaoAtual.ds_status_conexao,
        ds_qrcode_base64: state.configuracaoAtual.ds_qrcode_base64 ?? state.qrConfiguracao.ds_qrcode_base64
      };
    }

    renderConfiguracaoSummary(state.configuracaoAtual);
    return state.configuracaoAtual;
  } catch (error) {
    console.error("Falha ao consultar status da configuração:", error);
    const fallbackCfg = state.configuracaoAtual;
    renderConfiguracaoSummary(fallbackCfg);
    return fallbackCfg;
  }
}

function buildQrCodeDataUrl(rawBase64) {
  if (!rawBase64) return "";
  const trimmed = String(rawBase64).trim();
  if (!trimmed) return "";

  const cleanBase64 = trimmed.replace(/^data:image\/[a-zA-Z0-9+.-]+;base64,/, "");
  if (!cleanBase64) return "";

  return `data:image/png;base64,${cleanBase64}`;
}

function renderQrCodeImageFromConfig(cfg) {
  const base64 = String(
    cfg?.ds_qrcode_base64 ??
      cfg?.DsQrcodeBase64 ??
      state.qrConfiguracao?.ds_qrcode_base64 ??
      state.qrConfiguracao?.DsQrcodeBase64 ??
      state.configuracaoAtual?.ds_qrcode_base64 ??
      state.configuracaoAtual?.DsQrcodeBase64 ??
      ""
  ).trim();
  const dataUrl = buildQrCodeDataUrl(base64);

  if (!dataUrl) {
    if (els.qrCodeImage) {
      els.qrCodeImage.removeAttribute("src");
    }
    setModalError(
      els.qrCodeModalErr,
      "QR Code não retornado no momento. Clique em 'Atualizar QR Code' para tentar novamente."
    );
    return false;
  }

  setModalError(els.qrCodeModalErr, null);
  if (els.qrCodeImage) {
    els.qrCodeImage.src = dataUrl;
  }
  return true;
}

function setQrRefreshButtonsDisabled(disabled) {
  if (els.refreshQrCodeBtn) els.refreshQrCodeBtn.disabled = disabled;
  if (els.confirmConnectPhoneBtn) els.confirmConnectPhoneBtn.disabled = disabled;
  if (els.connectTelefoneBtn) els.connectTelefoneBtn.disabled = disabled;
  if (els.doneQrCodeBtn) els.doneQrCodeBtn.disabled = disabled;
}

async function refreshQrCodeFromEvolution() {
  setModalError(els.qrCodeModalErr, null);
  setQrRefreshButtonsDisabled(true);

  try {
    const rawResp = await apiFetch("/api/configuracao/evolution/qrcode/refresh", {
      method: "POST",
      cache: "no-store"
    });

    const refreshPayload =
      rawResp && typeof rawResp === "object" && !Array.isArray(rawResp)
        ? (rawResp.data ?? rawResp.configuracao ?? rawResp)
        : null;

    const latestStatusCfg = await refreshEvolutionConnectionStatus();

    const newQr =
      refreshPayload?.ds_qrcode_base64 ??
      refreshPayload?.DsQrcodeBase64 ??
      latestStatusCfg?.ds_qrcode_base64 ??
      latestStatusCfg?.DsQrcodeBase64 ??
      state.qrConfiguracao?.ds_qrcode_base64 ??
      state.qrConfiguracao?.DsQrcodeBase64 ??
      state.configuracaoAtual?.ds_qrcode_base64 ??
      state.configuracaoAtual?.DsQrcodeBase64 ??
      null;

    const baseCfg = latestStatusCfg || refreshPayload || state.qrConfiguracao || state.configuracaoAtual;
    if (baseCfg) {
      const mergedCfg = {
        ...state.configuracaoAtual,
        ...refreshPayload,
        ...latestStatusCfg,
        ds_qrcode_base64: newQr,
        ds_status_conexao: normalizeConfigStatus(latestStatusCfg || refreshPayload || baseCfg)
      };

      state.configuracaoAtual = mergedCfg;
      state.qrConfiguracao = mergedCfg;
      renderConfiguracaoSummary(mergedCfg);
      return mergedCfg;
    }

    return state.qrConfiguracao || state.configuracaoAtual || null;
  } catch (err) {
    setModalError(
      els.qrCodeModalErr,
      err?.message || "Não foi possível atualizar o QR Code na Evolution API."
    );
    await carregarViewConfiguracao();
    return state.qrConfiguracao || state.configuracaoAtual || null;
  } finally {
    setQrRefreshButtonsDisabled(false);
  }
}

function openQrCodePromptModal(cfg) {
  state.qrConfiguracao = cfg || state.configuracaoAtual;
  setModalError(els.qrCodeModalErr, null);

  const inst =
    state.qrConfiguracao?.nm_instancia_evolution ??
    state.qrConfiguracao?.NmInstanciaEvolution ??
    state.session?.empresa?.nm_apelido_empresa ??
    "";

  if (els.qrCodeModalTitle) {
    els.qrCodeModalTitle.textContent = inst
      ? `Conectar WhatsApp — ${inst}`
      : "Conectar WhatsApp";
  }

  if (els.qrCodePromptMessage) {
    els.qrCodePromptMessage.textContent = inst
      ? `Instância "${inst}" criada/salva com sucesso. Deseja conectar o telefone agora?`
      : "Instância criada com sucesso. Deseja conectar o telefone agora?";
  }

  els.qrCodePromptStep?.classList.remove("hidden");
  els.qrCodeDisplayStep?.classList.add("hidden");
  if (els.qrCodeImage) {
    els.qrCodeImage.removeAttribute("src");
  }

  els.qrCodeModalBackdrop?.classList.remove("hidden");
  els.confirmConnectPhoneBtn?.focus();
}

async function showQrCodeInModal(cfg, forceRefresh = false) {
  setModalError(els.qrCodeModalErr, null);
  els.qrCodePromptStep?.classList.add("hidden");
  els.qrCodeDisplayStep?.classList.remove("hidden");
  els.qrCodeModalBackdrop?.classList.remove("hidden");

  let activeCfg = cfg || state.qrConfiguracao || state.configuracaoAtual;

  if (forceRefresh) {
    const refreshed = await refreshQrCodeFromEvolution();
    if (refreshed) {
      activeCfg = refreshed;
    }
  } else {
    const latest = await carregarViewConfiguracao();
    if (latest) {
      activeCfg = latest;
    }
  }

  const currentQr =
    activeCfg?.ds_qrcode_base64 ??
    activeCfg?.DsQrcodeBase64 ??
    state.qrConfiguracao?.ds_qrcode_base64 ??
    state.qrConfiguracao?.DsQrcodeBase64 ??
    state.configuracaoAtual?.ds_qrcode_base64 ??
    state.configuracaoAtual?.DsQrcodeBase64 ??
    "";

  const mergedCfg = activeCfg
    ? { ...activeCfg, ds_qrcode_base64: currentQr }
    : (currentQr ? { ds_qrcode_base64: currentQr } : null);

  renderQrCodeImageFromConfig(mergedCfg);
}

function closeQrCodeModal() {
  els.qrCodeModalBackdrop?.classList.add("hidden");
  setModalError(els.qrCodeModalErr, null);
}

async function finishQrCodeModalFlow() {
  closeQrCodeModal();
  try {
    const latest = await carregarViewConfiguracao();
    renderConfiguracaoSummary(latest);
  } catch (err) {
    console.error("Erro ao sincronizar status após leitura do QR Code:", err);
  }
}

async function openConnectTelefoneModal() {
  hideBanner();

  if (!canManageConfiguracao()) {
    showBanner("err", "Apenas usuários SuperAdmin ou Admin podem conectar o telefone da instância.");
    return;
  }

  const cfg = (await carregarViewConfiguracao()) || state.configuracaoAtual;
  if (!cfg || isAguardandoCriacaoStatus(cfg)) {
    showBanner("err", "Nenhuma instância ativa encontrada para conectar o telefone.");
    return;
  }

  if (isOpenConnectionStatus(cfg)) {
    renderConfiguracaoSummary(cfg);
    showBanner("ok", "Instância já está conectada (status: open).");
    return;
  }

  state.qrConfiguracao = cfg;
  await showQrCodeInModal(cfg, true);
}

function renderUsuariosTable() {
  if (!els.usuariosTbody) return;
  const query = (els.usuarioSearch?.value || "").trim().toLowerCase();
  const status = els.usuarioStatusFilter?.value || "all";

  const filtered = state.usuarios.filter((u) => {
    const matchesQuery =
      !query ||
      String(u.nm_usuario || "").toLowerCase().includes(query) ||
      String(u.ds_email_usuario || "").toLowerCase().includes(query);
    const matchesStatus =
      status === "all" ||
      (status === "active" && u.is_active_usuario) ||
      (status === "inactive" && !u.is_active_usuario);
    return matchesQuery && matchesStatus;
  });

  els.usuariosTbody.replaceChildren();
  if (filtered.length === 0) {
    els.usuariosTbody.appendChild(createEmptyRow(7, "Nenhum usuário encontrado."));
    return;
  }

  filtered.forEach((u) => {
    const tr = document.createElement("tr");
    tr.appendChild(createTextCell(u.nm_usuario || "-"));
    tr.appendChild(createTextCell(u.nm_apelido_empresa || "-"));
    tr.appendChild(createTextCell(u.ds_email_usuario || "-"));
    tr.appendChild(createUsuarioTelefoneCell(u));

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
    els.usuariosTbody.appendChild(tr);
  });
}

function renderEmpresasTable() {
  if (!els.empresasTbody) return;
  const query = (els.empresaSearch?.value || "").trim().toLowerCase();
  const status = els.empresaStatusFilter?.value || "all";

  const filtered = state.empresas.filter((e) => {
    const repositorio = getEmpresaRepositorio(e);
    const matchesQuery =
      !query ||
      String(e.nm_empresa || "").toLowerCase().includes(query) ||
      String(e.nm_apelido_empresa || "").toLowerCase().includes(query) ||
      String(e.nm_cnpj_empresa || "").toLowerCase().includes(query) ||
      repositorio.toLowerCase().includes(query);
    const matchesStatus =
      status === "all" ||
      (status === "active" && e.is_active_empresa) ||
      (status === "inactive" && !e.is_active_empresa);
    return matchesQuery && matchesStatus;
  });

  els.empresasTbody.replaceChildren();
  if (filtered.length === 0) {
    els.empresasTbody.appendChild(createEmptyRow(6, "Nenhuma empresa encontrada."));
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
    tr.appendChild(createTextCell(getEmpresaRepositorio(e) || "—"));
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
    els.empresasTbody.appendChild(tr);
  });
}

async function loadUsuarios() {
  const isSuper = isSuperAdminRole(state.session?.usuario?.ds_role_usuario);
  if (els.usuariosSubtitle) {
    els.usuariosSubtitle.textContent = isSuper
      ? "Gerencie todos os usuários cadastrados em todas as empresas."
      : "Gerencie os usuários vinculados à sua empresa.";
  }

  try {
    const list = await apiFetch("/api/usuarios");
    state.usuarios = Array.isArray(list) ? list : [];
    renderUsuariosTable();
  } catch (err) {
    showBanner("err", err.message);
  }
}

async function loadEmpresas() {
  try {
    els.empresasTbody?.replaceChildren(createEmptyRow(6, "Carregando empresas..."));
    const list = await apiFetch("/api/empresas");
    state.empresas = Array.isArray(list) ? list : [];
    renderEmpresasTable();
  } catch (err) {
    els.empresasTbody?.replaceChildren(createEmptyRow(6, err.message));
    showBanner("err", err.message);
  }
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

  if (els.viewConfiguracaoRepositorio) {
    els.viewConfiguracaoRepositorio.classList.toggle("hidden", tab !== "configuracao");
  }

  if (tab === "usuarios") {
    loadUsuarios();
  } else if (tab === "empresas") {
    loadEmpresas();
  } else if (tab === "configuracao") {
    (async () => {
      await refreshSessionEmpresa();
      renderConfiguracaoSummary(state.configuracaoAtual);
      renderRepositorioSummary(state.repositorioAtual);
      const [latestCfg] = await Promise.all([
        carregarViewConfiguracao(),
        carregarViewRepositorio()
      ]);
      renderConfiguracaoSummary(latestCfg);
    })();
  } else if (tab === "overview") {
    carregarViewConfiguracao().then((latest) => renderOverviewStatus(latest));
  }
}

function syncUsuarioRoleOptions(selectedRole = "user") {
  if (!els.uRole) return;
  const currentRole = String(state.session?.usuario?.ds_role_usuario || "").toLowerCase();
  const isSuper = isSuperAdminRole(currentRole);

  const options = isSuper
    ? [
        { value: "user", label: "user" },
        { value: "admin", label: "admin" },
        { value: "master", label: "master" },
        { value: "superadmin", label: "superadmin" }
      ]
    : [
        { value: "user", label: "user" },
        { value: "admin", label: "admin" },
        { value: "master", label: "master" }
      ];

  els.uRole.replaceChildren();
  options.forEach((optData) => {
    const opt = document.createElement("option");
    opt.value = optData.value;
    opt.textContent = optData.label;
    els.uRole.appendChild(opt);
  });

  if (selectedRole && !options.some((o) => o.value === selectedRole)) {
    const extra = document.createElement("option");
    extra.value = selectedRole;
    extra.textContent = selectedRole;
    els.uRole.appendChild(extra);
  }

  els.uRole.value = selectedRole || "user";
}

async function populateUsuarioEmpresaSelect(selectedApelido = "") {
  if (!els.uEmpresa) return;
  const currentRole = String(state.session?.usuario?.ds_role_usuario || "").toLowerCase();
  const currentEmpresa = state.session?.empresa;

  els.uEmpresa.replaceChildren();

  if (isSuperAdminRole(currentRole)) {
    if (!Array.isArray(state.empresas) || state.empresas.length === 0) {
      try {
        const list = await apiFetch("/api/empresas");
        if (Array.isArray(list)) state.empresas = list;
      } catch {
        // Ignora se falhar
      }
    }

    const empresasOrdenadas = [...state.empresas].sort((a, b) =>
      String(a.nm_apelido_empresa || "").localeCompare(String(b.nm_apelido_empresa || ""), "pt-BR")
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
  setDdiDropdownOpen(false);

  if (els.usuarioModalTitle) {
    els.usuarioModalTitle.textContent = usuario ? "Editar Usuário" : "Novo Usuário";
  }
  if (els.uNome) els.uNome.value = usuario ? usuario.nm_usuario : "";
  if (els.uEmail) els.uEmail.value = usuario ? usuario.ds_email_usuario : "";

  const ddiInicial = usuario ? (usuario.nr_ddi ?? usuario.nrDdi ?? "+55") : "+55";
  await initDdiPicker(ddiInicial);

  if (els.uDdd) els.uDdd.value = usuario ? (usuario.nr_ddd ?? usuario.nrDdd ?? "") : "";
  if (els.uTelefoneMovel) {
    els.uTelefoneMovel.value = usuario ? (usuario.nr_telefone_movel ?? usuario.nrTelefoneMovel ?? "") : "";
  }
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
  setDdiDropdownOpen(false);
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

  if (els.empresaModalTitle) {
    els.empresaModalTitle.textContent = empresa ? "Editar Empresa" : "Nova Empresa";
  }
  if (els.eNome) els.eNome.value = empresa ? empresa.nm_empresa : "";
  if (els.eApelido) els.eApelido.value = empresa ? empresa.nm_apelido_empresa : "";
  if (els.eCnpj) els.eCnpj.value = empresa ? formatCnpj(empresa.nm_cnpj_empresa) : "";
  if (els.eRepositorio) {
    els.eRepositorio.value = empresa ? getEmpresaRepositorio(empresa) : "";
  }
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

function handleEscapeKeydown(ev) {
  if (ev.key !== "Escape") return;

  if (els.uDdiDropdown && !els.uDdiDropdown.classList.contains("hidden")) {
    ev.preventDefault();
    setDdiDropdownOpen(false);
    els.uDdiTrigger?.focus();
    return;
  }
  if (isModalVisible(els.qrCodeModalBackdrop)) {
    ev.preventDefault();
    finishQrCodeModalFlow();
    return;
  }
  if (isModalVisible(els.deleteRepositorioModalBackdrop)) {
    ev.preventDefault();
    closeDeleteRepositorioModal();
    return;
  }
  if (isModalVisible(els.repositorioModalBackdrop)) {
    ev.preventDefault();
    closeRepositorioModal();
    return;
  }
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

// Event Listeners
document.addEventListener("keydown", handleEscapeKeydown);

els.uDdiTrigger?.addEventListener("click", async () => {
  const willOpen = els.uDdiDropdown?.classList.contains("hidden");
  if (willOpen) {
    await loadWorldDdiCountries();
  }
  setDdiDropdownOpen(Boolean(willOpen));
});

els.uDdiSearch?.addEventListener("input", (ev) => {
  renderDdiOptionsList(ev.target.value);
});

document.addEventListener("click", (ev) => {
  if (!els.uDdiPicker || els.uDdiDropdown?.classList.contains("hidden")) return;
  if (!els.uDdiPicker.contains(ev.target)) {
    setDdiDropdownOpen(false);
  }
});

els.logoutBtn?.addEventListener("click", () => {
  clearSession();
  window.location.replace("/index.html");
});

document.querySelectorAll(".nav-tab").forEach((btn) => {
  btn.addEventListener("click", () => {
    const targetTab = btn.dataset.tab;
    if (targetTab) switchTab(targetTab);
  });
});

els.usuarioSearch?.addEventListener("input", renderUsuariosTable);
els.usuarioStatusFilter?.addEventListener("change", renderUsuariosTable);
els.empresaSearch?.addEventListener("input", renderEmpresasTable);
els.empresaStatusFilter?.addEventListener("change", renderEmpresasTable);

els.eCnpj?.addEventListener("input", (event) => {
  event.target.value = formatCnpj(event.target.value);
});

els.eApelido?.addEventListener("input", (event) => {
  event.target.value = sanitizeApelido(event.target.value);
});

els.newUsuarioBtn?.addEventListener("click", () => {
  hideBanner();
  openUsuarioModal(null);
});

els.closeUsuarioModalBtn?.addEventListener("click", closeUsuarioModal);
els.cancelUsuarioBtn?.addEventListener("click", closeUsuarioModal);

els.usuarioForm?.addEventListener("submit", async (ev) => {
  ev.preventDefault();
  setModalError(els.usuarioModalErr, null);
  if (els.saveUsuarioBtn) els.saveUsuarioBtn.disabled = true;

  const isEditing = Boolean(state.editingUsuarioId);
  const nrDdiValue = normalizeDialCode(els.uDdi?.value || "") || null;
  const nrDddValue = (els.uDdd?.value || "").replace(/\D/g, "").trim() || null;
  const nrTelefoneMovelValue = (els.uTelefoneMovel?.value || "").trim() || null;

  const payload = {
    nm_usuario: els.uNome?.value.trim(),
    nm_apelido_empresa: els.uEmpresa?.value,
    ds_email_usuario: els.uEmail?.value.trim(),
    ds_role_usuario: els.uRole?.value,
    is_active_usuario: Boolean(els.uAtivo?.checked),
    nmUsuario: els.uNome?.value.trim(),
    nmApelidoEmpresa: els.uEmpresa?.value,
    dsEmailUsuario: els.uEmail?.value.trim(),
    nrDdi: nrDdiValue,
    nrDdd: nrDddValue,
    nrTelefoneMovel: nrTelefoneMovelValue,
    dsRoleUsuario: els.uRole?.value,
    isActiveUsuario: Boolean(els.uAtivo?.checked)
  };
  const senha = els.uSenha?.value || "";
  if (senha) {
    payload.ds_password_usuario = senha;
    payload.dsPasswordUsuario = senha;
  }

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

els.closeDeleteUsuarioModalBtn?.addEventListener("click", closeDeleteUsuarioModal);
els.cancelDeleteUsuarioBtn?.addEventListener("click", closeDeleteUsuarioModal);

els.confirmDeleteUsuarioBtn?.addEventListener("click", async () => {
  if (!state.deletingUsuario) return;
  setModalError(els.deleteUsuarioModalErr, null);
  if (els.confirmDeleteUsuarioBtn) els.confirmDeleteUsuarioBtn.disabled = true;

  try {
    const deletedName = state.deletingUsuario.nm_usuario;
    await apiFetch(`/api/usuarios/${state.deletingUsuario.id_usuario}`, {
      method: "DELETE"
    });
    closeDeleteUsuarioModal();
    showBanner("ok", `Usuário "${deletedName}" excluído com sucesso.`);
    await loadUsuarios();
  } catch (err) {
    setModalError(els.deleteUsuarioModalErr, err.message);
  } finally {
    if (els.confirmDeleteUsuarioBtn) els.confirmDeleteUsuarioBtn.disabled = false;
  }
});

els.newEmpresaBtn?.addEventListener("click", () => {
  hideBanner();
  openEmpresaModal(null);
});

els.closeEmpresaModalBtn?.addEventListener("click", closeEmpresaModal);
els.cancelEmpresaBtn?.addEventListener("click", closeEmpresaModal);

els.empresaForm?.addEventListener("submit", async (ev) => {
  ev.preventDefault();
  setModalError(els.empresaModalErr, null);

  const cnpjDigits = String(els.eCnpj?.value || "").replace(/\D/g, "");
  if (!cnpjDigits || !isValidCnpj(cnpjDigits)) {
    setModalError(els.empresaModalErr, "CNPJ inválido. Verifique os dígitos informados.");
    return;
  }

  const apelidoLimpo = sanitizeApelido(els.eApelido?.value);
  if (!apelidoLimpo) {
    setModalError(
      els.empresaModalErr,
      "Informe um apelido contendo apenas letras e números (sem caracteres especiais)."
    );
    els.eApelido?.focus();
    return;
  }

  if (els.saveEmpresaBtn) els.saveEmpresaBtn.disabled = true;

  const repositorioValue = String(els.eRepositorio?.value || "").trim() || null;

  const payload = {
    nm_empresa: els.eNome?.value.trim(),
    nm_apelido_empresa: apelidoLimpo,
    nm_cnpj_empresa: cnpjDigits,
    ds_repositorio_arquivos: repositorioValue,
    is_active_empresa: Boolean(els.eAtiva?.checked),
    nmEmpresa: els.eNome?.value.trim(),
    nmApelidoEmpresa: apelidoLimpo,
    nmCnpjEmpresa: cnpjDigits,
    dsRepositorioArquivos: repositorioValue,
    isActiveEmpresa: Boolean(els.eAtiva?.checked)
  };

  try {
    if (state.editingEmpresaId) {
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
    await refreshSessionEmpresa();
  } catch (err) {
    setModalError(els.empresaModalErr, err.message);
  } finally {
    if (els.saveEmpresaBtn) els.saveEmpresaBtn.disabled = false;
  }
});

els.closeDeleteEmpresaModalBtn?.addEventListener("click", closeDeleteEmpresaModal);
els.cancelDeleteEmpresaBtn?.addEventListener("click", closeDeleteEmpresaModal);

els.confirmDeleteEmpresaBtn?.addEventListener("click", async () => {
  if (!state.deletingEmpresa) return;
  setModalError(els.deleteEmpresaModalErr, null);
  if (els.confirmDeleteEmpresaBtn) els.confirmDeleteEmpresaBtn.disabled = true;

  try {
    const deletedName = state.deletingEmpresa.nm_empresa;
    await apiFetch(`/api/empresas/${state.deletingEmpresa.id_empresa}`, {
      method: "DELETE"
    });
    closeDeleteEmpresaModal();
    showBanner("ok", `Empresa "${deletedName}" excluída com sucesso.`);
    await loadEmpresas();
  } catch (err) {
    setModalError(els.deleteEmpresaModalErr, err.message);
  } finally {
    if (els.confirmDeleteEmpresaBtn) els.confirmDeleteEmpresaBtn.disabled = false;
  }
});

// Configuração Evolution
els.newConfiguracaoBtn?.addEventListener("click", () => {
  hideBanner();
  openConfiguracaoModal();
});

els.connectTelefoneBtn?.addEventListener("click", openConnectTelefoneModal);

els.delConfiguracaoBtn?.addEventListener("click", () => {
  hideBanner();
  if (!canManageConfiguracao()) {
    showBanner("err", "Apenas usuários SuperAdmin ou Admin podem excluir configurações de instância.");
    return;
  }
  openDeleteConfiguracaoModal();
});

els.closeDeleteConfiguracaoModalBtn?.addEventListener("click", closeDeleteConfiguracaoModal);
els.cancelDeleteConfiguracaoBtn?.addEventListener("click", closeDeleteConfiguracaoModal);

els.confirmDeleteConfiguracaoBtn?.addEventListener("click", async () => {
  if (!state.deletingConfiguracao) return;
  setModalError(els.deleteConfiguracaoModalErr, null);
  if (els.confirmDeleteConfiguracaoBtn) els.confirmDeleteConfiguracaoBtn.disabled = true;
  if (els.delConfiguracaoBtn) els.delConfiguracaoBtn.disabled = true;

  try {
    const result = await apiFetch("/api/configuracao/evolution/instancia", {
      method: "DELETE"
    });
    closeDeleteConfiguracaoModal();
    state.configuracaoAtual = null;
    state.qrConfiguracao = null;
    renderConfiguracaoSummary(null);
    await carregarViewConfiguracao();
    showBanner(
      "ok",
      result?.nm_instancia_evolution
        ? `Instância "${result.nm_instancia_evolution}" e configuração removidas com sucesso.`
        : "Configuração e instância excluídas com sucesso."
    );
  } catch (err) {
    setModalError(els.deleteConfiguracaoModalErr, err.message);
  } finally {
    if (els.confirmDeleteConfiguracaoBtn) els.confirmDeleteConfiguracaoBtn.disabled = false;
    if (els.delConfiguracaoBtn) els.delConfiguracaoBtn.disabled = false;
  }
});

els.closeConfiguracaoModalBtn?.addEventListener("click", closeConfiguracaoModal);
els.cancelConfiguracaoBtn?.addEventListener("click", closeConfiguracaoModal);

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
    const rawResp = await apiFetch("/api/configuracao/evolution/instancia", {
      method: "POST",
      body: JSON.stringify({
        ds_integracao: els.cfgIntegracaoInput?.value || "WHATSAPP-BAILEYS",
        qrcode: true
      })
    });

    const cfg =
      rawResp && typeof rawResp === "object" && !Array.isArray(rawResp)
        ? (rawResp.data ?? rawResp.configuracao ?? rawResp)
        : null;

    state.configuracaoAtual = cfg || null;
    state.qrConfiguracao = cfg || null;

    renderConfiguracaoSummary(cfg);
    const synced = await carregarViewConfiguracao();
    closeConfiguracaoModal();

    const activeCfg = synced || cfg;
    showBanner(
      "ok",
      `Instância "${activeCfg?.nm_instancia_evolution || activeCfg?.NmInstanciaEvolution || ""}" criada/salva com sucesso (status: ${normalizeConfigStatus(activeCfg)}).`
    );

    openQrCodePromptModal(activeCfg);
  } catch (err) {
    setModalError(els.configuracaoModalErr, err.message);
  } finally {
    if (els.confirmConfiguracaoBtn) els.confirmConfiguracaoBtn.disabled = false;
  }
});

// Configuração Repositório listeners
els.newRepositorioBtn?.addEventListener("click", () => {
  hideBanner();
  openRepositorioModal();
});

els.cancelRepositorioBtn?.addEventListener("click", closeRepositorioModal);

els.repositorioForm?.addEventListener("submit", async (ev) => {
  ev.preventDefault();
  hideBanner();
  setModalError(els.repositorioModalErr, null);

  if (!canManageConfiguracao()) {
    setModalError(els.repositorioModalErr, "Acesso permitido apenas para SuperAdmin e Admin.");
    return;
  }

  if (els.btnSalvarRepositorio) els.btnSalvarRepositorio.disabled = true;

  const azureTenantId = (els.cfgAzureTenantId?.value || "").trim() || null;
  const azureClientId = (els.cfgAzureClientId?.value || "").trim() || null;
  const azureClientSecret = (els.cfgAzureClientSecret?.value || "").trim() || null;
  const azureScope = (els.cfgAzureScope?.value || "").trim() || null;
  const sharepointPath = (els.cfgSharepointPath?.value || "").trim() || null;
  const isAtivo = Boolean(els.cfgRepoAtivo?.checked);

  const payload = {
    cd_azure_tenant_id: azureTenantId,
    id_azure_client: azureClientId,
    id_azure_client_secret: azureClientSecret,
    id_azure_scope: azureScope,
    ds_sharepoint_path: sharepointPath,
    is_ativo: isAtivo,
    cdAzureTenantId: azureTenantId,
    idAzureClient: azureClientId,
    idAzureClientSecret: azureClientSecret,
    idAzureScope: azureScope,
    dsSharepointPath: sharepointPath,
    isAtivo
  };

  try {
    const rawResp = await apiFetch("/api/configuracao/repositorio", {
      method: "PUT",
      body: JSON.stringify(payload)
    });

    const saved = normalizeRepositorioPayload(rawResp) || {
      cd_azure_tenant_id: azureTenantId || "",
      id_azure_client: azureClientId || "",
      has_azure_client_secret: Boolean(azureClientSecret || state.repositorioAtual?.has_azure_client_secret),
      id_azure_scope: azureScope || "",
      ds_sharepoint_path: sharepointPath || "",
      id_dify_knowledge: "",
      is_ativo: isAtivo
    };

    state.repositorioAtual = saved;
    renderRepositorioSummary(saved);
    await carregarViewRepositorio();
    await refreshSessionEmpresa();
    closeRepositorioModal();
    showBanner("ok", "Configuração de repositório salva com sucesso.");
  } catch (err) {
    setModalError(els.repositorioModalErr, err.message || "Falha ao salvar configuração de repositório.");
  } finally {
    if (els.btnSalvarRepositorio) els.btnSalvarRepositorio.disabled = false;
  }
});

els.delRepositorioBtn?.addEventListener("click", () => {
  hideBanner();
  if (!canManageConfiguracao()) {
    showBanner("err", "Apenas usuários SuperAdmin ou Admin podem excluir configurações de repositório.");
    return;
  }
  openDeleteRepositorioModal();
});

els.cancelDeleteRepositorioBtn?.addEventListener("click", closeDeleteRepositorioModal);

els.confirmDeleteRepositorioBtn?.addEventListener("click", async () => {
  if (!state.deletingRepositorio) return;
  setModalError(els.deleteRepositorioModalErr, null);
  if (els.confirmDeleteRepositorioBtn) els.confirmDeleteRepositorioBtn.disabled = true;
  if (els.delRepositorioBtn) els.delRepositorioBtn.disabled = true;

  try {
    await apiFetch("/api/configuracao/repositorio", {
      method: "DELETE"
    });
    closeDeleteRepositorioModal();
    state.repositorioAtual = null;
    renderRepositorioSummary(null);
    await carregarViewRepositorio();
    showBanner("ok", "Configuração de repositório removida com sucesso.");
  } catch (err) {
    setModalError(els.deleteRepositorioModalErr, err.message || "Falha ao excluir configuração de repositório.");
  } finally {
    if (els.confirmDeleteRepositorioBtn) els.confirmDeleteRepositorioBtn.disabled = false;
    if (els.delRepositorioBtn) els.delRepositorioBtn.disabled = false;
  }
});

// QR Code Modal listeners
els.closeQrCodeModalBtn?.addEventListener("click", finishQrCodeModalFlow);
els.skipConnectPhoneBtn?.addEventListener("click", async () => {
  closeQrCodeModal();
  const latest = await carregarViewConfiguracao();
  renderConfiguracaoSummary(latest);
});

els.confirmConnectPhoneBtn?.addEventListener("click", async () => {
  await showQrCodeInModal(state.qrConfiguracao || state.configuracaoAtual, true);
});

els.refreshQrCodeBtn?.addEventListener("click", async () => {
  await showQrCodeInModal(state.qrConfiguracao || state.configuracaoAtual, true);
});

els.doneQrCodeBtn?.addEventListener("click", finishQrCodeModalFlow);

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
  renderSessionHeader();
  renderConfiguracaoSummary();
  renderRepositorioSummary();
  loadWorldDdiCountries();

  try {
    const me = await apiFetch("/api/auth/me");
    if (me?.empresa && me?.usuario) {
      state.session = {
        ...state.session,
        empresa: me.empresa,
        usuario: me.usuario
      };
      updateSessionContext(me.empresa, me.usuario);
      renderSessionHeader();
      renderConfiguracaoSummary();
    }
    const [latestCfg] = await Promise.all([
      carregarViewConfiguracao(),
      carregarViewRepositorio()
    ]);
    renderConfiguracaoSummary(latestCfg);
  } catch (err) {
    showBanner("err", err.message);
  }

  switchTab("overview");
}

init();