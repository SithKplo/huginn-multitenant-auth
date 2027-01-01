import {
  apiFetch,
  clearSession,
  getSession,
  isAdminRole,
  isSuperAdminRole,
  updateSessionContext
} from "/js/api.js";

const SHAREPOINT_TOKEN_ENDPOINT = "/api/sharepoint/token";
const SHAREPOINT_SITES_ENDPOINT = "/api/sharepoint/sites";
const AGENDAMENTOS_ENDPOINT = "/api/configuracao/agendamentos";
const DEFAULT_AZURE_SCOPE = "https://graph.microsoft.com/.default";
const DEFAULT_TIMEZONE = "America/Sao_Paulo";

const RECORRENCIA_LABELS = {
  once: "Não repete",
  nao_repete: "Não repete",
  hourly: "Horário",
  por_hora: "Horário",
  daily: "Diário",
  diario: "Diário",
  weekly: "Semanal",
  semanal: "Semanal",
  monthly: "Mensal",
  mensal: "Mensal",
  yearly: "Anual",
  anual: "Anual"
};

const DIAS_SEMANA_ORDER = [1, 2, 3, 4, 5, 6, 0];
const DIAS_SEMANA_CURTOS = {
  0: "dom",
  1: "2ª",
  2: "3ª",
  3: "4ª",
  4: "5ª",
  5: "6ª",
  6: "sáb"
};

const state = {
  session: null,
  activeTab: "overview",
  configModalSection: "comunicacao",
  usuarios: [],
  empresas: [],
  repositorios: [],
  repositoriosPorEmpresa: {},
  agendamentos: [],
  configuracaoAtual: null,
  sharepointToken: null,
  sharepointSites: [],
  selectedSharePointId: null,
  sharepointDrives: [],
  selectedDriveId: null,
  selectedFolderId: null,
  selectedFolderPath: "/",
  folderTreeDraft: {
    driveId: null,
    folderId: null,
    folderPath: "/",
    loadedNodes: {},
    expandedNodes: {}
  },
  qrConfiguracao: null,
  editingUsuarioId: null,
  editingEmpresaId: null,
  editingRepositorioId: null,
  editingRepositorioHasSecret: false,
  editingAgendamentoId: null,
  deletingUsuario: null,
  deletingEmpresa: null,
  deletingConfiguracao: null,
  deletingRepositorio: null,
  deletingAgendamento: null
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
  uRepositoriosSection: document.getElementById("uRepositoriosSection"),
  uRepositoriosSuperAdminNote: document.getElementById("uRepositoriosSuperAdminNote"),
  uRepositoriosBox: document.getElementById("uRepositoriosBox"),
  uRepositoriosList: document.getElementById("uRepositoriosList"),
  uRepositoriosHint: document.getElementById("uRepositoriosHint"),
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

  viewConfiguracao: document.getElementById("view-configuracao"),
  viewConfiguracaoRepositorio: document.getElementById("view-configuracao-repositorio"),
  newConfiguracaoBtn: document.getElementById("newConfiguracaoBtn"),
  connectTelefoneBtn: document.getElementById("connectTelefoneBtn"),
  delConfiguracaoBtn: document.getElementById("delConfiguracaoBtn"),
  cfgEmpresaNome: document.getElementById("cfgEmpresaNome"),
  cfgInstanciaNome: document.getElementById("cfgInstanciaNome"),
  cfgStatusConexao: document.getElementById("cfgStatusConexao"),
  cfgIntegracao: document.getElementById("cfgIntegracao"),

  newRepositorioBtn: document.getElementById("newRepositorioBtn"),
  modalNewRepositorioBtn: document.getElementById("modalNewRepositorioBtn"),
  repositoriosTbody: document.getElementById("repositoriosTbody"),
  modalRepositoriosTbody: document.getElementById("modalRepositoriosTbody"),

  viewAgendamentoCarga: document.getElementById("view-agendamento-carga"),
  newAgendamentoBtn: document.getElementById("newAgendamentoBtn"),
  modalNewAgendamentoBtn: document.getElementById("modalNewAgendamentoBtn"),
  agendamentosTbody: document.getElementById("agendamentosTbody"),
  modalAgendamentosTbody: document.getElementById("modalAgendamentosTbody"),

  agendamentoModalBackdrop: document.getElementById("agendamentoModalBackdrop"),
  agendamentoModalTitle: document.getElementById("agendamentoModalTitle"),
  agendamentoModalErr: document.getElementById("agendamentoModalErr"),
  agendamentoForm: document.getElementById("agendamentoForm"),
  closeAgendamentoModalBtn: document.getElementById("closeAgendamentoModalBtn"),
  cancelAgendamentoBtn: document.getElementById("cancelAgendamentoBtn"),
  confirmAgendamentoBtn: document.getElementById("confirmAgendamentoBtn"),
  agNome: document.getElementById("agNome"),
  agRepositorioId: document.getElementById("agRepositorioId"),
  agRecorrencia: document.getElementById("agRecorrencia"),
  agDiasSemanaWrap: document.getElementById("agDiasSemanaWrap"),
  agDiasSemanaGroup: document.getElementById("agDiasSemanaGroup"),
  agMensalWrap: document.getElementById("agMensalWrap"),
  agMensalDiaFixo: document.getElementById("agMensalDiaFixo"),
  agMensalDiaRelativo: document.getElementById("agMensalDiaRelativo"),
  agMensalFixoWrap: document.getElementById("agMensalFixoWrap"),
  agIntervaloMeses: document.getElementById("agIntervaloMeses"),
  agIntervaloMesesSuffix: document.getElementById("agIntervaloMesesSuffix"),
  agMensalRelativoWrap: document.getElementById("agMensalRelativoWrap"),
  agIntervaloMesesRelativo: document.getElementById("agIntervaloMesesRelativo"),
  agIntervaloMesesRelativoSuffix: document.getElementById("agIntervaloMesesRelativoSuffix"),
  agMensalPosicao: document.getElementById("agMensalPosicao"),
  agMensalDiasSemanaGroup: document.getElementById("agMensalDiasSemanaGroup"),
  agInicioWrap: document.getElementById("agInicioWrap"),
  agDataInicioLabel: document.getElementById("agDataInicioLabel"),
  agDataInicio: document.getElementById("agDataInicio"),
  agHoraInicioLabel: document.getElementById("agHoraInicioLabel"),
  agHoraInicio: document.getElementById("agHoraInicio"),
  agHoraInicioPicker: document.getElementById("agHoraInicioPicker"),
  agHoraInicioTrigger: document.getElementById("agHoraInicioTrigger"),
  agHoraInicioText: document.getElementById("agHoraInicioText"),
  agHoraInicioDropdown: document.getElementById("agHoraInicioDropdown"),
  agAnualWrap: document.getElementById("agAnualWrap"),
  agDataAnualLabel: document.getElementById("agDataAnualLabel"),
  agDataAnual: document.getElementById("agDataAnual"),
  agHoraAnualLabel: document.getElementById("agHoraAnualLabel"),
  agHoraAnual: document.getElementById("agHoraAnual"),
  agHoraAnualPicker: document.getElementById("agHoraAnualPicker"),
  agHoraAnualTrigger: document.getElementById("agHoraAnualTrigger"),
  agHoraAnualText: document.getElementById("agHoraAnualText"),
  agHoraAnualDropdown: document.getElementById("agHoraAnualDropdown"),
  agIntervaloWrap: document.getElementById("agIntervaloWrap"),
  agIntervalo: document.getElementById("agIntervalo"),
  agIntervaloSuffix: document.getElementById("agIntervaloSuffix"),
  agDiaSemanaWrap: document.getElementById("agDiaSemanaWrap"),
  agDiaSemana: document.getElementById("agDiaSemana"),
  agDiaMesWrap: document.getElementById("agDiaMesWrap"),
  agDiaMes: document.getElementById("agDiaMes"),
  agHoraExecucaoWrap: document.getElementById("agHoraExecucaoWrap"),
  agHoraExecucao: document.getElementById("agHoraExecucao"),
  agMinutoHoraWrap: document.getElementById("agMinutoHoraWrap"),
  agMinutoHora: document.getElementById("agMinutoHora"),
  agAtivo: document.getElementById("agAtivo"),
  deleteAgendamentoModalBackdrop: document.getElementById("deleteAgendamentoModalBackdrop"),
  deleteAgendamentoModalErr: document.getElementById("deleteAgendamentoModalErr"),
  deleteAgendamentoMessage: document.getElementById("deleteAgendamentoMessage"),
  closeDeleteAgendamentoModalBtn: document.getElementById("closeDeleteAgendamentoModalBtn"),
  cancelDeleteAgendamentoBtn: document.getElementById("cancelDeleteAgendamentoBtn"),
  confirmDeleteAgendamentoBtn: document.getElementById("confirmDeleteAgendamentoBtn"),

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
  cfgNomeRepositorio: document.getElementById("cfgNomeRepositorio"),
  cfgAzureTenantId: document.getElementById("cfgAzureTenantId"),
  cfgAzureClientId: document.getElementById("cfgAzureClientId"),
  cfgAzureClientSecret: document.getElementById("cfgAzureClientSecret"),
  cfgAzureClientSecretHint: document.getElementById("cfgAzureClientSecretHint"),
  cfgAzureScope: document.getElementById("cfgAzureScope"),
  btnConectarSharePoint: document.getElementById("btnConectarSharePoint"),
  sharepointConnectStatus: document.getElementById("sharepointConnectStatus"),
  sharepointSitesWrap: document.getElementById("sharepointSitesWrap"),
  sharepointSiteSelect: document.getElementById("sharepointSiteSelect"),
  cfgSharepointHostname: document.getElementById("cfgSharepointHostname"),
  cfgSharepointSite: document.getElementById("cfgSharepointSite"),
  cfgSharepointFolder: document.getElementById("cfgSharepointFolder"),
  btnEscolherPastaSharePoint: document.getElementById("btnEscolherPastaSharePoint"),
  cfgRepoAtivo: document.getElementById("cfgRepoAtivo"),
  cancelRepositorioBtn: document.getElementById("cancelRepositorioBtn"),
  btnSalvarRepositorio: document.getElementById("btnSalvarRepositorio"),

  folderTreeModalBackdrop: document.getElementById("folderTreeModalBackdrop"),
  folderTreeModalErr: document.getElementById("folderTreeModalErr"),
  sharepointDriveSelect: document.getElementById("sharepointDriveSelect"),
  folderTreeSelectedPath: document.getElementById("folderTreeSelectedPath"),
  folderTreeContainer: document.getElementById("folderTreeContainer"),
  cancelFolderTreeBtn: document.getElementById("cancelFolderTreeBtn"),
  confirmFolderTreeBtn: document.getElementById("confirmFolderTreeBtn"),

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

function getEl(key, id) {
  return els[key] || document.getElementById(id);
}

function isModalVisible(backdropEl) {
  return Boolean(backdropEl && !backdropEl.classList.contains("hidden"));
}

function showBanner(type, text) {
  const banner = getEl("globalBanner", "globalBanner");
  if (!banner) return;
  banner.textContent = text;
  banner.className = `banner ${type === "ok" ? "banner-ok" : "banner-err"}`;
}

function hideBanner() {
  const banner = getEl("globalBanner", "globalBanner");
  if (!banner) return;
  banner.className = "banner hidden";
  banner.textContent = "";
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

const FALLBACK_DDI_COUNTRIES = [
  { code: "+55", iso2: "br", country: "Brasil" },
  { code: "+49", iso2: "de", country: "Alemanha" },
  { code: "+244", iso2: "ao", country: "Angola" },
  { code: "+54", iso2: "ar", country: "Argentina" },
  { code: "+61", iso2: "au", country: "Austrália" },
  { code: "+32", iso2: "be", country: "Bélgica" },
  { code: "+591", iso2: "bo", country: "Bolívia" },
  { code: "+1", iso2: "ca", country: "Canadá" },
  { code: "+56", iso2: "cl", country: "Chile" },
  { code: "+86", iso2: "cn", country: "China" },
  { code: "+57", iso2: "co", country: "Colômbia" },
  { code: "+82", iso2: "kr", country: "Coreia do Sul" },
  { code: "+593", iso2: "ec", country: "Equador" },
  { code: "+34", iso2: "es", country: "Espanha" },
  { code: "+1", iso2: "us", country: "Estados Unidos" },
  { code: "+33", iso2: "fr", country: "França" },
  { code: "+353", iso2: "ie", country: "Irlanda" },
  { code: "+39", iso2: "it", country: "Itália" },
  { code: "+81", iso2: "jp", country: "Japão" },
  { code: "+52", iso2: "mx", country: "México" },
  { code: "+258", iso2: "mz", country: "Moçambique" },
  { code: "+31", iso2: "nl", country: "Países Baixos" },
  { code: "+595", iso2: "py", country: "Paraguai" },
  { code: "+51", iso2: "pe", country: "Peru" },
  { code: "+351", iso2: "pt", country: "Portugal" },
  { code: "+44", iso2: "gb", country: "Reino Unido" },
  { code: "+41", iso2: "ch", country: "Suíça" },
  { code: "+598", iso2: "uy", country: "Uruguai" },
  { code: "+58", iso2: "ve", country: "Venezuela" }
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

          parsed.push({ code, iso2, country: countryName });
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
  const ddi = normalizeDialCode(usuario?.nr_ddi_usuario ?? "");
  const ddd = String(usuario?.nr_ddd_usuario ?? "").replace(/\D/g, "").trim();
  const numero = String(usuario?.nr_telefone_movel_usuario ?? "").trim();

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
  const raw = empresa?.ds_repositorio_arquivos ?? "";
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
  const btnNova = getEl("newConfiguracaoBtn", "newConfiguracaoBtn");
  const btnConnect = getEl("connectTelefoneBtn", "connectTelefoneBtn");
  const btnExcluir = getEl("delConfiguracaoBtn", "delConfiguracaoBtn");

  const aguardandoCriacao = isAguardandoCriacaoStatus(cfg);
  const showConnect = canShowConnectTelefoneButton(cfg);

  if (btnNova) btnNova.disabled = !aguardandoCriacao;
  if (btnConnect) btnConnect.style.display = showConnect ? "inline-flex" : "none";
  if (btnExcluir) btnExcluir.style.display = aguardandoCriacao ? "none" : "inline-flex";
}

function renderOverviewStatus(cfg = state.configuracaoAtual) {
  const badgeEl = getEl("ovStatusConexao", "ovStatusConexao");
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

  const elEmpresa = getEl("cfgEmpresaNome", "cfgEmpresaNome");
  const elInstancia = getEl("cfgInstanciaNome", "cfgInstanciaNome");
  const elStatus = getEl("cfgStatusConexao", "cfgStatusConexao");
  const elIntegracao = getEl("cfgIntegracao", "cfgIntegracao");

  const empresa = state.session?.empresa;
  if (elEmpresa) {
    elEmpresa.textContent = empresa
      ? `${empresa.nm_empresa} (${empresa.nm_apelido_empresa})`
      : "-";
  }
  if (elInstancia) {
    elInstancia.textContent =
      activeCfg?.nm_instancia_evolution ??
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
      "WHATSAPP-BAILEYS";
  }

  syncConfiguracaoActionButtons(activeCfg);
}

function canManageConfiguracao() {
  const role = String(state.session?.usuario?.ds_role_usuario || "").toLowerCase();
  return role === "superadmin" || role === "admin";
}

function switchConfiguracaoModalSection(section = "comunicacao") {
  const modal = getEl("configuracaoModalBackdrop", "configuracaoModalBackdrop");
  if (!modal) return;

  const validSections = new Set(["comunicacao", "repositorio", "agendamento"]);
  const target = validSections.has(section) ? section : "comunicacao";
  state.configModalSection = target;

  modal.querySelectorAll("[data-config-section]").forEach((btn) => {
    const isActive = btn.dataset.configSection === target;
    btn.classList.toggle("active", isActive);
    btn.setAttribute("aria-selected", isActive ? "true" : "false");
  });

  modal.querySelectorAll("[data-config-panel]").forEach((panel) => {
    panel.classList.toggle("hidden", panel.dataset.configPanel !== target);
  });

  if (target === "repositorio") {
    renderRepositoriosTable();
    carregarViewRepositorio();
  } else if (target === "agendamento") {
    renderAgendamentosTable();
    carregarViewAgendamentos();
  }
}

function extractSharePointSitePath(rawPathOrUrl) {
  const value = String(rawPathOrUrl || "").trim();
  if (!value) return "";

  if (value.startsWith("http://") || value.startsWith("https://")) {
    try {
      const pathname = new URL(value).pathname;
      const parts = pathname.split("/").filter(Boolean);
      if (parts.length >= 2 && parts[0].toLowerCase() === "sites") {
        return `/sites/${parts[1]}`;
      }
      return pathname;
    } catch {
      return value;
    }
  }

  const parts = value.split("/").filter(Boolean);
  if (parts.length >= 2 && parts[0].toLowerCase() === "sites") {
    return `/sites/${parts[1]}`;
  }
  return value.startsWith("/") ? value : `/${value}`;
}

function normalizeFolderPath(rawPath) {
  const cleaned = String(rawPath || "").trim().replace(/\\/g, "/");
  if (!cleaned || cleaned === "/") return "/";
  return cleaned.startsWith("/") ? cleaned.replace(/\/+$/, "") || "/" : `/${cleaned.replace(/\/+$/, "")}`;
}

function getSelectedSharePointSite() {
  const rawIdx = els.sharepointSiteSelect?.value;
  if (rawIdx === undefined || rawIdx === "") return null;
  const idx = Number(rawIdx);
  if (Number.isNaN(idx) || idx < 0) return null;
  return state.sharepointSites[idx] || null;
}

function getEffectiveSharePointSiteId() {
  const selectedSite = getSelectedSharePointSite();
  const fromSelect = String(selectedSite?.id || "").trim();
  const fromInput = String(els.cfgSharepointHostname?.value || "").trim();
  const fromState = String(state.selectedSharePointId || "").trim();
  return fromSelect || fromState || fromInput || "";
}

function normalizeRepositorioItem(raw) {
  if (!raw || typeof raw !== "object" || Array.isArray(raw)) return null;

  const id = String(raw.id_configuracao_repositorio ?? "").trim();
  const idEmpresa = String(raw.id_empresa ?? "").trim();
  const nmRepositorio = String(raw.nm_repositorio ?? "").trim();
  const azureTenantId = String(raw.cd_azure_tenant_id ?? "").trim();
  const azureClientId = String(raw.id_azure_client ?? "").trim();
  const azureScope = String(raw.id_azure_scope ?? "").trim();
  const hasAzureClientSecret = Boolean(raw.has_azure_client_secret ?? false);
  const sharepointSiteId = String(raw.ds_sharepoint_hostname ?? raw.id_sharepoint_site ?? "").trim();
  const sharepointSite = String(raw.ds_sharepoint_site ?? "").trim();
  const sharepointDriveId = String(raw.ds_sharepoint_drive_id ?? "").trim();
  const sharepointFolderId = String(raw.ds_sharepoint_folder_id ?? "").trim();
  const sharepointFolderPath = String(raw.ds_sharepoint_folder_path ?? "").trim();
  const difyKnowledgeId = String(raw.id_dify_knowledge ?? "").trim();
  const isAtivo = raw.is_ativo !== undefined ? Boolean(raw.is_ativo) : true;

  const hasRecord = Boolean(
    id ||
      nmRepositorio ||
      azureTenantId ||
      azureClientId ||
      hasAzureClientSecret ||
      azureScope ||
      sharepointSiteId ||
      sharepointSite ||
      sharepointDriveId ||
      sharepointFolderId ||
      sharepointFolderPath ||
      difyKnowledgeId
  );

  if (!hasRecord) return null;

  return {
    ...raw,
    id_configuracao_repositorio: id,
    id_empresa: idEmpresa,
    nm_repositorio: nmRepositorio,
    cd_azure_tenant_id: azureTenantId,
    id_azure_client: azureClientId,
    has_azure_client_secret: hasAzureClientSecret,
    id_azure_scope: azureScope,
    ds_sharepoint_hostname: sharepointSiteId,
    ds_sharepoint_site: sharepointSite,
    ds_sharepoint_drive_id: sharepointDriveId,
    ds_sharepoint_folder_id: sharepointFolderId,
    ds_sharepoint_folder_path: sharepointFolderPath,
    id_dify_knowledge: difyKnowledgeId,
    is_ativo: isAtivo
  };
}

function normalizeRepositoriosList(rawResp) {
  if (!rawResp) return [];
  const candidate = Array.isArray(rawResp)
    ? rawResp
    : Array.isArray(rawResp.data)
      ? rawResp.data
      : Array.isArray(rawResp.repositorios)
        ? rawResp.repositorios
        : Array.isArray(rawResp.items)
          ? rawResp.items
          : (rawResp.data ?? rawResp.repositorio ?? rawResp);

  const arr = Array.isArray(candidate) ? candidate : [candidate];
  return arr.map(normalizeRepositorioItem).filter(Boolean);
}

function renderRepositoriosIntoTbody(tbody, list) {
  if (!tbody) return;
  tbody.replaceChildren();
  if (list.length === 0) {
    tbody.appendChild(createEmptyRow(5, "Nenhum repositório configurado."));
    return;
  }

  list.forEach((repo) => {
    const tr = document.createElement("tr");
    tr.appendChild(createTextCell(repo.nm_repositorio || "Repositório"));

    const siteLabel = repo.ds_sharepoint_site || repo.ds_sharepoint_hostname || "-";
    tr.appendChild(createTextCell(siteLabel));

    const folderLabel = repo.ds_sharepoint_folder_path || (repo.ds_sharepoint_drive_id ? "/" : "-");
    tr.appendChild(createTextCell(folderLabel));

    tr.appendChild(createStatusBadge(repo.is_ativo, "Ativo", "Inativo"));

    const actionTd = document.createElement("td");
    actionTd.className = "actions-cell";

    const editBtn = document.createElement("button");
    editBtn.type = "button";
    editBtn.className = "btn btn-secondary btn-sm";
    editBtn.textContent = "Editar";
    editBtn.addEventListener("click", () => openRepositorioModal(repo));
    actionTd.appendChild(editBtn);

    const deleteBtn = document.createElement("button");
    deleteBtn.type = "button";
    deleteBtn.className = "btn btn-danger btn-sm";
    deleteBtn.title = "Excluir repositório";
    deleteBtn.setAttribute("aria-label", `Excluir repositório ${repo.nm_repositorio || ""}`);
    deleteBtn.appendChild(createTrashIcon());
    deleteBtn.addEventListener("click", () => openDeleteRepositorioModal(repo));
    actionTd.appendChild(deleteBtn);

    tr.appendChild(actionTd);
    tbody.appendChild(tr);
  });
}

function renderRepositoriosTable() {
  const list = Array.isArray(state.repositorios) ? state.repositorios : [];
  renderRepositoriosIntoTbody(getEl("repositoriosTbody", "repositoriosTbody"), list);
  renderRepositoriosIntoTbody(getEl("modalRepositoriosTbody", "modalRepositoriosTbody"), list);
}

function normalizeRecorrenciaTipo(rawTipo) {
  const tipoRaw = String(rawTipo ?? "once").trim().toLowerCase();
  if (tipoRaw === "nao_repete" || tipoRaw === "manual") return "once";
  if (tipoRaw === "hourly" || tipoRaw === "por_hora") return "hourly";
  if (tipoRaw === "daily" || tipoRaw === "diario") return "daily";
  if (tipoRaw === "weekly" || tipoRaw === "semanal") return "weekly";
  if (tipoRaw === "monthly" || tipoRaw === "mensal") return "monthly";
  if (tipoRaw === "yearly" || tipoRaw === "anual") return "yearly";
  return "once";
}

function mapRecorrenciaTipoToBackend(tipoFront) {
  const normalized = normalizeRecorrenciaTipo(tipoFront);
  if (normalized === "once") return "nao_repete";
  if (normalized === "hourly") return "por_hora";
  if (normalized === "daily") return "diario";
  if (normalized === "weekly") return "semanal";
  if (normalized === "monthly") return "mensal";
  if (normalized === "yearly") return "anual";
  return "nao_repete";
}

function isNaoRepeteTipo(tipo) {
  const normalized = String(tipo || "").trim().toLowerCase();
  return normalized === "once" || normalized === "nao_repete";
}

function normalizeDiasSemana(rawDias, fallbackDiaSemana = null) {
  const validDays = new Set([0, 1, 2, 3, 4, 5, 6]);
  const source = Array.isArray(rawDias)
    ? rawDias
    : typeof rawDias === "string"
      ? rawDias.split(",")
      : [];

  const parsed = new Set();
  source.forEach((item) => {
    const num = Number(String(item ?? "").trim());
    if (validDays.has(num)) parsed.add(num);
  });

  if (parsed.size === 0 && fallbackDiaSemana !== null && fallbackDiaSemana !== undefined && fallbackDiaSemana !== "") {
    const num = Number(fallbackDiaSemana);
    if (validDays.has(num)) parsed.add(num);
  }

  return DIAS_SEMANA_ORDER.filter((d) => parsed.has(d));
}

function extractLocalDateAndTimeFromIso(rawIso, timezoneId = DEFAULT_TIMEZONE) {
  const rawStr = String(rawIso || "").trim();
  if (!rawStr) return { date: "", time: "" };
  if (/^\d{4}-\d{2}-\d{2}$/.test(rawStr)) return { date: rawStr, time: "" };

  const dt = new Date(rawStr);
  if (Number.isNaN(dt.getTime())) return { date: "", time: "" };

  try {
    const formatter = new Intl.DateTimeFormat("sv-SE", {
      timeZone: timezoneId || DEFAULT_TIMEZONE,
      year: "numeric",
      month: "2-digit",
      day: "2-digit",
      hour: "2-digit",
      minute: "2-digit",
      hour12: false
    });
    const formatted = formatter.format(dt);
    const [datePart, timePart] = formatted.split(" ");
    return {
      date: datePart || "",
      time: (timePart || "").slice(0, 5)
    };
  } catch {
    return {
      date: dt.toISOString().slice(0, 10),
      time: dt.toTimeString().slice(0, 5)
    };
  }
}

function syncWeeklyDayChips() {
  if (!els.agDiasSemanaGroup) return;
  els.agDiasSemanaGroup.querySelectorAll(".weekly-day-chip").forEach((chip) => {
    const input = chip.querySelector('input[type="checkbox"]');
    chip.classList.toggle("is-selected", Boolean(input?.checked));
  });
}

function setSelectedWeeklyDays(days = []) {
  if (!els.agDiasSemanaGroup) return;
  const selectedSet = new Set(normalizeDiasSemana(days));
  els.agDiasSemanaGroup.querySelectorAll('input[type="checkbox"][name="dias_semana"]').forEach((input) => {
    const dayNum = Number(input.value);
    input.checked = selectedSet.has(dayNum);
  });
  syncWeeklyDayChips();
}

function getSelectedWeeklyDays() {
  if (!els.agDiasSemanaGroup) return [];
  const selected = new Set();
  els.agDiasSemanaGroup.querySelectorAll('input[type="checkbox"][name="dias_semana"]:checked').forEach((input) => {
    const dayNum = Number(input.value);
    if ([0, 1, 2, 3, 4, 5, 6].includes(dayNum)) selected.add(dayNum);
  });
  return DIAS_SEMANA_ORDER.filter((d) => selected.has(d));
}

function syncMonthlyDayChips() {
  if (!els.agMensalDiasSemanaGroup) return;
  els.agMensalDiasSemanaGroup.querySelectorAll(".weekly-day-chip").forEach((chip) => {
    const input = chip.querySelector('input[type="checkbox"]');
    chip.classList.toggle("is-selected", Boolean(input?.checked));
  });
}

function setSelectedMonthlyDay(day = null) {
  if (!els.agMensalDiasSemanaGroup) return;
  const validDays = new Set([0, 1, 2, 3, 4, 5, 6]);
  const target = day !== null && day !== undefined && day !== "" ? Number(day) : null;
  const selectedDay = target !== null && validDays.has(target) ? target : null;

  els.agMensalDiasSemanaGroup.querySelectorAll('input[type="checkbox"][name="mensal_dia_semana"]').forEach((input) => {
    const dayNum = Number(input.value);
    input.checked = selectedDay !== null && dayNum === selectedDay;
  });
  syncMonthlyDayChips();
}

function getSelectedMonthlyDay() {
  if (!els.agMensalDiasSemanaGroup) return null;
  const checked = els.agMensalDiasSemanaGroup.querySelector('input[type="checkbox"][name="mensal_dia_semana"]:checked');
  if (!checked) return null;
  const dayNum = Number(checked.value);
  return [0, 1, 2, 3, 4, 5, 6].includes(dayNum) ? dayNum : null;
}

function updateIntervaloSuffix() {
  if (els.agIntervaloSuffix && els.agIntervalo) {
    const val = Number(els.agIntervalo.value || 1);
    els.agIntervaloSuffix.textContent = val === 1 ? "hora" : "horas";
  }
  if (els.agIntervaloMesesSuffix && els.agIntervaloMeses) {
    const val = Number(els.agIntervaloMeses.value || 1);
    els.agIntervaloMesesSuffix.textContent = val === 1 ? "mês" : "meses";
  }
  if (els.agIntervaloMesesRelativoSuffix && els.agIntervaloMesesRelativo) {
    const val = Number(els.agIntervaloMesesRelativo.value || 1);
    els.agIntervaloMesesRelativoSuffix.textContent = val === 1 ? "mês" : "meses";
  }
}

function setMonthlyMode(mode = "fixed") {
  const isRelative = mode === "relative";
  if (els.agMensalDiaFixo) els.agMensalDiaFixo.checked = !isRelative;
  if (els.agMensalDiaRelativo) els.agMensalDiaRelativo.checked = isRelative;

  const isMonthlyActive = normalizeRecorrenciaTipo(els.agRecorrencia?.value || "once") === "monthly";
  els.agMensalFixoWrap?.classList.toggle("hidden", !isMonthlyActive || isRelative);
  els.agMensalRelativoWrap?.classList.toggle("hidden", !isMonthlyActive || !isRelative);

  if (els.agIntervaloMeses) els.agIntervaloMeses.disabled = !isMonthlyActive || isRelative;
  if (els.agIntervaloMesesRelativo) els.agIntervaloMesesRelativo.disabled = !isMonthlyActive || !isRelative;
  if (els.agMensalPosicao) els.agMensalPosicao.disabled = !isMonthlyActive || !isRelative;
  if (els.agMensalDiasSemanaGroup) {
    els.agMensalDiasSemanaGroup.querySelectorAll('input[type="checkbox"]').forEach((input) => {
      input.disabled = !isMonthlyActive || !isRelative;
    });
  }
}

function extractDayOfMonthFromDate(dateStr) {
  const raw = String(dateStr || "").trim();
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(raw);
  if (!match) return null;
  const day = Number(match[3]);
  return day >= 1 && day <= 31 ? day : null;
}

function normalizeAgendamentoItem(raw) {
  if (!raw || typeof raw !== "object" || Array.isArray(raw)) return null;
  const id = String(raw.id_agendamento_carga ?? raw.idAgendamentoCarga ?? raw.id ?? "").trim();
  const idRepo = String(raw.id_configuracao_repositorio ?? raw.idConfiguracaoRepositorio ?? "").trim();
  const nome = String(raw.nm_agendamento ?? raw.nmAgendamento ?? "").trim();
  const tipo = normalizeRecorrenciaTipo(
    raw.tp_recorrencia ?? raw.ds_tipo_recorrencia ?? raw.dsTipoRecorrencia ?? "once"
  );
  const timezone = String(raw.ds_timezone ?? raw.dsTimezone ?? DEFAULT_TIMEZONE).trim() || DEFAULT_TIMEZONE;

  if (!id && !nome && !idRepo) return null;

  const tmHorario = String(
    raw.tm_horario_execucao ?? raw.tmHorarioExecucao ?? raw.hr_execucao ?? ""
  ).slice(0, 5);

  const inicioRaw = raw.dt_inicio_execucao ?? raw.dtInicioExecucao ?? raw.dt_inicio ?? null;
  const parsedInicio = extractLocalDateAndTimeFromIso(inicioRaw, timezone);
  const inicioDate = parsedInicio.date;
  const inicioTime = raw.hr_inicio
    ? String(raw.hr_inicio).slice(0, 5)
    : (parsedInicio.time || tmHorario || "08:00");

  const anualRaw = raw.dt_anual ?? raw.dtAnual ?? (tipo === "yearly" ? inicioRaw : null);
  const parsedAnual = extractLocalDateAndTimeFromIso(anualRaw, timezone);
  let anualDate = parsedAnual.date;
  const anualTime = raw.hr_anual
    ? String(raw.hr_anual).slice(0, 5)
    : (tmHorario || raw.hr_execucao || parsedAnual.time || inicioTime || "08:00");

  if (!anualDate && tipo === "yearly") {
    const mes = Number(raw.nr_mes_ano ?? raw.nrMesAno ?? 1);
    const dia = Number(raw.nr_dia_mes ?? raw.nrDiaMes ?? 1);
    if (mes >= 1 && mes <= 12 && dia >= 1 && dia <= 31) {
      const anoAtual = new Date().getFullYear();
      anualDate = `${anoAtual}-${String(mes).padStart(2, "0")}-${String(dia).padStart(2, "0")}`;
    }
  }

  const rawDiaSemana = raw.nr_dia_semana ?? raw.nrDiaSemana;
  const fallbackDiaSemana =
    rawDiaSemana !== null && rawDiaSemana !== undefined ? Number(rawDiaSemana) : 1;
  const diasSemana = normalizeDiasSemana(
    raw.dias_semana ?? raw.nr_dias_semana ?? raw.diasSemana,
    tipo === "weekly" ? fallbackDiaSemana : null
  );

  const rawModoMensal = String(
    raw.ds_modo_recorrencia_mensal ?? raw.dsModoRecorrenciaMensal ?? raw.modo_mensal ?? ""
  )
    .trim()
    .toLowerCase();
  const isRelativoMensal =
    rawModoMensal === "relative" ||
    rawModoMensal === "relativo" ||
    rawModoMensal === "primeiro_dia_semana" ||
    rawModoMensal === "ultimo_dia_semana";

  const posicaoMensalRaw = String(raw.ds_posicao_mensal ?? "").trim().toLowerCase();
  const posicaoMensal =
    posicaoMensalRaw === "first" || rawModoMensal === "primeiro_dia_semana" ? "first" : "last";

  const rawIntervalo = raw.nr_intervalo ?? raw.nrIntervalo ?? 1;
  const intervaloMeses = Math.min(
    12,
    Math.max(1, Number(raw.nr_intervalo_meses ?? rawIntervalo) || 1)
  );

  const rawDiaMes = raw.nr_dia_mes ?? raw.nrDiaMes;
  const rawMesAno = raw.nr_mes_ano ?? raw.nrMesAno;

  return {
    ...raw,
    id_agendamento_carga: id,
    id_configuracao_repositorio: idRepo,
    nm_agendamento: nome,
    nm_repositorio: String(raw.nm_repositorio ?? raw.nmRepositorio ?? "").trim(),
    tp_recorrencia: tipo,
    ds_tipo_recorrencia: mapRecorrenciaTipoToBackend(tipo),
    ds_timezone: timezone,
    nr_intervalo: Math.min(24, Math.max(1, Number(rawIntervalo) || 1)),
    nr_intervalo_meses: intervaloMeses,
    nr_dia_semana: fallbackDiaSemana,
    dias_semana: diasSemana,
    nr_dia_mes: rawDiaMes !== null && rawDiaMes !== undefined ? Number(rawDiaMes) : 1,
    nr_mes_ano: rawMesAno !== null && rawMesAno !== undefined ? Number(rawMesAno) : 1,
    ds_modo_recorrencia_mensal: isRelativoMensal ? "relative" : "fixed",
    ds_posicao_mensal: posicaoMensal,
    dt_inicio_date: inicioDate,
    dt_inicio_time: inicioTime,
    hr_inicio: inicioTime,
    dt_anual_date: anualDate,
    hr_anual: anualTime,
    tm_horario_execucao: tmHorario || inicioTime,
    hr_execucao: tmHorario || inicioTime,
    is_ativo: raw.is_ativo ?? raw.isAtivo ?? true
  };
}

function buildTimePickerOptions(dropdownEl, onSelect) {
  if (!dropdownEl || dropdownEl.children.length > 0) return;
  for (let totalMin = 0; totalMin < 24 * 60; totalMin += 15) {
    const hh = String(Math.floor(totalMin / 60)).padStart(2, "0");
    const mm = String(totalMin % 60).padStart(2, "0");
    const valor = `${hh}:${mm}`;

    const btn = document.createElement("button");
    btn.type = "button";
    btn.className = "time-picker-option";
    btn.dataset.value = valor;
    btn.setAttribute("role", "option");
    btn.textContent = valor;
    btn.addEventListener("click", () => onSelect(valor));
    dropdownEl.appendChild(btn);
  }
}

function setTimePickerOpen(dropdownEl, triggerEl, isOpen) {
  if (!dropdownEl || !triggerEl) return;
  if (isOpen && triggerEl.disabled) return;
  dropdownEl.classList.toggle("hidden", !isOpen);
  triggerEl.setAttribute("aria-expanded", isOpen ? "true" : "false");

  if (isOpen) {
    const selectedBtn = dropdownEl.querySelector(".time-picker-option.is-selected");
    selectedBtn?.scrollIntoView({ block: "nearest" });
  }
}

function applyTimePickerValue(inputEl, textEl, dropdownEl, selectedTime = "08:00") {
  const normalizada = String(selectedTime || "08:00").slice(0, 5);
  const valorFinal = /^\d{2}:\d{2}$/.test(normalizada) ? normalizada : "08:00";

  if (inputEl) inputEl.value = valorFinal;
  if (textEl) textEl.textContent = valorFinal;

  if (dropdownEl) {
    dropdownEl.querySelectorAll(".time-picker-option").forEach((btn) => {
      const isSelected = btn.dataset.value === valorFinal;
      btn.classList.toggle("is-selected", isSelected);
      btn.setAttribute("aria-selected", isSelected ? "true" : "false");
    });
  }
}

function setHoraInicioDropdownOpen(isOpen) {
  setTimePickerOpen(els.agHoraInicioDropdown, els.agHoraInicioTrigger, isOpen);
}

function applyHoraInicioValue(selectedTime = "08:00") {
  applyTimePickerValue(els.agHoraInicio, els.agHoraInicioText, els.agHoraInicioDropdown, selectedTime);
}

function populateHoraInicioOptions(selectedTime = "08:00") {
  buildTimePickerOptions(els.agHoraInicioDropdown, (valor) => {
    applyHoraInicioValue(valor);
    setHoraInicioDropdownOpen(false);
    els.agHoraInicioTrigger?.focus();
  });
  const normalizada = String(selectedTime || "08:00").slice(0, 5);
  const existe = Array.from(els.agHoraInicioDropdown?.querySelectorAll(".time-picker-option") || []).some(
    (btn) => btn.dataset.value === normalizada
  );
  applyHoraInicioValue(existe ? normalizada : "08:00");
}

function setHoraAnualDropdownOpen(isOpen) {
  setTimePickerOpen(els.agHoraAnualDropdown, els.agHoraAnualTrigger, isOpen);
}

function applyHoraAnualValue(selectedTime = "08:00") {
  applyTimePickerValue(els.agHoraAnual, els.agHoraAnualText, els.agHoraAnualDropdown, selectedTime);
}

function populateHoraAnualOptions(selectedTime = "08:00") {
  buildTimePickerOptions(els.agHoraAnualDropdown, (valor) => {
    applyHoraAnualValue(valor);
    setHoraAnualDropdownOpen(false);
    els.agHoraAnualTrigger?.focus();
  });
  const normalizada = String(selectedTime || "08:00").slice(0, 5);
  const existe = Array.from(els.agHoraAnualDropdown?.querySelectorAll(".time-picker-option") || []).some(
    (btn) => btn.dataset.value === normalizada
  );
  applyHoraAnualValue(existe ? normalizada : "08:00");
}

function syncRecorrenciaFields() {
  const tipo = normalizeRecorrenciaTipo(els.agRecorrencia?.value || "once");
  const isNaoRepete = isNaoRepeteTipo(tipo);
  const isHourly = tipo === "hourly";
  const isDaily = tipo === "daily";
  const isWeekly = tipo === "weekly";
  const isMonthly = tipo === "monthly";
  const isYearly = tipo === "yearly";
  const showInicio = isNaoRepete || isHourly || isDaily || isWeekly || isMonthly;

  els.agDiasSemanaWrap?.classList.toggle("hidden", !isWeekly);
  els.agMensalWrap?.classList.toggle("hidden", !isMonthly);
  els.agInicioWrap?.classList.toggle("hidden", !showInicio);
  els.agAnualWrap?.classList.toggle("hidden", !isYearly);
  els.agIntervaloWrap?.classList.toggle("hidden", !isHourly);
  els.agDiaSemanaWrap?.classList.toggle("hidden", true);
  els.agDiaMesWrap?.classList.toggle("hidden", true);
  els.agHoraExecucaoWrap?.classList.toggle("hidden", true);
  els.agMinutoHoraWrap?.classList.toggle("hidden", true);

  if (isMonthly) {
    const mode = els.agMensalDiaRelativo?.checked ? "relative" : "fixed";
    setMonthlyMode(mode);
  }

  if (els.agDataInicioLabel) {
    els.agDataInicioLabel.textContent =
      isHourly || isDaily || isWeekly || isMonthly ? "Data inicial" : "Data da execução";
  }
  if (els.agHoraInicioLabel) {
    els.agHoraInicioLabel.textContent = isHourly ? "Hora inicial" : "Hora da execução";
  }

  if (els.agDataInicio) {
    els.agDataInicio.disabled = !showInicio;
    els.agDataInicio.required = showInicio;
  }
  if (els.agHoraInicio) els.agHoraInicio.disabled = !showInicio;
  if (els.agHoraInicioTrigger) els.agHoraInicioTrigger.disabled = !showInicio;
  if (!showInicio) setHoraInicioDropdownOpen(false);

  if (els.agDataAnual) {
    els.agDataAnual.disabled = !isYearly;
    els.agDataAnual.required = isYearly;
  }
  if (els.agHoraAnual) els.agHoraAnual.disabled = !isYearly;
  if (els.agHoraAnualTrigger) els.agHoraAnualTrigger.disabled = !isYearly;
  if (!isYearly) setHoraAnualDropdownOpen(false);

  if (els.agIntervalo) {
    els.agIntervalo.disabled = !isHourly;
    els.agIntervalo.required = isHourly;
  }
  updateIntervaloSuffix();
}

function populateAgendamentoRepositoriosSelect(selectedId = "") {
  if (!els.agRepositorioId) return;
  const repos = Array.isArray(state.repositorios) ? state.repositorios : [];

  els.agRepositorioId.replaceChildren();
  const placeholder = document.createElement("option");
  placeholder.value = "";
  placeholder.textContent = repos.length > 0
    ? "Selecione um repositório..."
    : "Nenhum repositório cadastrado";
  els.agRepositorioId.appendChild(placeholder);

  repos.forEach((repo) => {
    const id = String(repo.id_configuracao_repositorio || "").trim();
    if (!id) return;
    const opt = document.createElement("option");
    opt.value = id;
    const pasta = repo.ds_sharepoint_folder_path || "/";
    const sufixo = repo.is_ativo === false ? " (inativo)" : "";
    opt.textContent = `${repo.nm_repositorio || "Repositório"} — ${pasta}${sufixo}`;
    if (String(id) === String(selectedId)) opt.selected = true;
    els.agRepositorioId.appendChild(opt);
  });
}

function formatAgendamentoRegra(ag) {
  const tipo = normalizeRecorrenciaTipo(ag.tp_recorrencia || ag.ds_tipo_recorrencia || "once");
  const dias = ["Dom", "Seg", "Ter", "Qua", "Qui", "Sex", "Sáb"];

  if (isNaoRepeteTipo(tipo)) {
    const hora = ag.hr_inicio || ag.dt_inicio_time || "08:00";
    return ag.dt_inicio_date ? `Única em ${ag.dt_inicio_date} às ${hora}` : "Execução única";
  }
  if (tipo === "hourly") {
    const intervalo = Math.min(24, Math.max(1, Number(ag.nr_intervalo ?? 1) || 1));
    const unidade = intervalo === 1 ? "hora" : "horas";
    return `A cada ${intervalo} ${unidade} (início ${ag.dt_inicio_date || "-"} ${ag.hr_inicio || ag.dt_inicio_time})`;
  }
  if (tipo === "daily") {
    const hora = ag.hr_inicio || ag.dt_inicio_time || "08:00";
    return ag.dt_inicio_date ? `Diária a partir de ${ag.dt_inicio_date} às ${hora}` : `Diária às ${hora}`;
  }
  if (tipo === "weekly") {
    const selectedDays = normalizeDiasSemana(ag.dias_semana, ag.nr_dia_semana);
    const diasLabel = selectedDays.length > 0
      ? selectedDays.map((d) => DIAS_SEMANA_CURTOS[d]).join(", ")
      : (dias[Number(ag.nr_dia_semana ?? 1)] || "2ª");
    const hora = ag.hr_inicio || ag.dt_inicio_time || ag.hr_execucao || ag.tm_horario_execucao || "08:00";
    return ag.dt_inicio_date
      ? `${diasLabel} a partir de ${ag.dt_inicio_date} às ${hora}`
      : `${diasLabel} às ${hora}`;
  }
  if (tipo === "monthly") {
    const hora = ag.hr_inicio || ag.dt_inicio_time || ag.hr_execucao || ag.tm_horario_execucao || "08:00";
    const meses = Math.min(12, Math.max(1, Number(ag.nr_intervalo_meses ?? ag.nr_intervalo ?? 1) || 1));
    const sufixoMes = meses === 1 ? "mês" : "meses";
    const inicioLabel = ag.dt_inicio_date ? ` (início ${ag.dt_inicio_date})` : "";

    if (ag.ds_modo_recorrencia_mensal === "relative") {
      const posLabel = ag.ds_posicao_mensal === "first" ? "Primeiro(a)" : "Último(a)";
      const diaSemanaLabel = DIAS_SEMANA_CURTOS[Number(ag.nr_dia_semana ?? 1)] || "2ª";
      return `A cada ${meses} ${sufixoMes}: ${posLabel} ${diaSemanaLabel} às ${hora}${inicioLabel}`;
    }

    const diaMes = extractDayOfMonthFromDate(ag.dt_inicio_date) ?? (ag.nr_dia_mes || 1);
    return `A cada ${meses} ${sufixoMes}: dia ${diaMes} às ${hora}${inicioLabel}`;
  }
  const horaAnual = ag.hr_anual || ag.hr_execucao || ag.tm_horario_execucao || "08:00";
  if (ag.dt_anual_date) {
    return `Anual em ${ag.dt_anual_date} às ${horaAnual}`;
  }
  const mes = String(ag.nr_mes_ano || 1).padStart(2, "0");
  const dia = String(ag.nr_dia_mes || 1).padStart(2, "0");
  return `Todo ${dia}/${mes} às ${horaAnual}`;
}

function renderAgendamentosIntoTbody(tbody, list, repoMap) {
  if (!tbody) return;
  tbody.replaceChildren();
  if (list.length === 0) {
    tbody.appendChild(createEmptyRow(6, "Nenhum agendamento configurado."));
    return;
  }

  list.forEach((ag) => {
    const tr = document.createElement("tr");
    const repoNome = ag.nm_repositorio || repoMap.get(String(ag.id_configuracao_repositorio)) || "Repositório não encontrado";
    const ativo = ag.is_ativo !== false;
    const tipo = normalizeRecorrenciaTipo(ag.tp_recorrencia || ag.ds_tipo_recorrencia || "once");

    tr.appendChild(createTextCell(ag.nm_agendamento || "-"));
    tr.appendChild(createTextCell(repoNome));
    tr.appendChild(createTextCell(RECORRENCIA_LABELS[tipo] || tipo || "-"));
    tr.appendChild(createTextCell(formatAgendamentoRegra(ag)));
    tr.appendChild(createStatusBadge(ativo, "Ativo", "Inativo"));

    const actionTd = document.createElement("td");
    actionTd.className = "actions-cell";

    const editBtn = document.createElement("button");
    editBtn.type = "button";
    editBtn.className = "btn btn-secondary btn-sm";
    editBtn.textContent = "Editar";
    editBtn.addEventListener("click", () => openAgendamentoModal(ag));
    actionTd.appendChild(editBtn);

    const deleteBtn = document.createElement("button");
    deleteBtn.type = "button";
    deleteBtn.className = "btn btn-danger btn-sm";
    deleteBtn.title = "Excluir agendamento";
    deleteBtn.setAttribute("aria-label", `Excluir agendamento ${ag.nm_agendamento || ""}`);
    deleteBtn.appendChild(createTrashIcon());
    deleteBtn.addEventListener("click", () => openDeleteAgendamentoModal(ag));
    actionTd.appendChild(deleteBtn);

    tr.appendChild(actionTd);
    tbody.appendChild(tr);
  });
}

function renderAgendamentosTable() {
  const list = Array.isArray(state.agendamentos) ? state.agendamentos : [];
  const repoMap = new Map(
    (state.repositorios || []).map((r) => [String(r.id_configuracao_repositorio), r.nm_repositorio])
  );
  renderAgendamentosIntoTbody(getEl("agendamentosTbody", "agendamentosTbody"), list, repoMap);
  renderAgendamentosIntoTbody(getEl("modalAgendamentosTbody", "modalAgendamentosTbody"), list, repoMap);
}

async function carregarViewAgendamentos() {
  try {
    const rawResp = await apiFetch(`${AGENDAMENTOS_ENDPOINT}?_t=${Date.now()}`, {
      cache: "no-store"
    });
    const candidate = Array.isArray(rawResp)
      ? rawResp
      : (rawResp?.data ?? rawResp?.agendamentos ?? rawResp?.items ?? []);
    state.agendamentos = (Array.isArray(candidate) ? candidate : [])
      .map(normalizeAgendamentoItem)
      .filter(Boolean);
  } catch (err) {
    console.warn("Falha ao consultar agendamentos de carga:", err);
  }
  renderAgendamentosTable();
  return state.agendamentos;
}

async function openAgendamentoModal(ag = null) {
  if (!canManageConfiguracao()) {
    showBanner("err", "Apenas usuários SuperAdmin ou Admin podem gerenciar agendamentos.");
    return;
  }

  if (!Array.isArray(state.repositorios) || state.repositorios.length === 0) {
    await carregarViewRepositorio();
  }

  const backdrop = getEl("agendamentoModalBackdrop", "agendamentoModalBackdrop");
  state.editingAgendamentoId = ag?.id_agendamento_carga || null;
  setModalError(els.agendamentoModalErr, null);
  setHoraInicioDropdownOpen(false);
  setHoraAnualDropdownOpen(false);

  if (els.agendamentoModalTitle) {
    els.agendamentoModalTitle.textContent = ag ? "Editar Agendamento" : "Novo Agendamento";
  }

  populateAgendamentoRepositoriosSelect(ag?.id_configuracao_repositorio || "");

  const horaInicial = ag?.hr_inicio || ag?.dt_inicio_time || ag?.tm_horario_execucao || ag?.hr_execucao || "08:00";
  populateHoraInicioOptions(horaInicial);

  const horaAnual = ag?.hr_anual || ag?.tm_horario_execucao || ag?.hr_execucao || "08:00";
  populateHoraAnualOptions(horaAnual);

  const tipoInicial = normalizeRecorrenciaTipo(ag?.tp_recorrencia ?? ag?.ds_tipo_recorrencia ?? "once");
  const hojeIso = new Date().toISOString().slice(0, 10);
  const intervaloInicial = Math.min(24, Math.max(1, Number(ag?.nr_intervalo ?? 1) || 1));
  const diasSemanaisIniciais = normalizeDiasSemana(
    ag?.dias_semana ?? ag?.nr_dias_semana,
    ag?.nr_dia_semana ?? 1
  );

  const intervaloMesesInicial = Math.min(
    12,
    Math.max(1, Number(ag?.nr_intervalo_meses ?? ag?.nr_intervalo ?? 1) || 1)
  );
  const modoMensalInicial = ag?.ds_modo_recorrencia_mensal === "relative" ? "relative" : "fixed";
  const posicaoMensalInicial = ag?.ds_posicao_mensal === "first" ? "first" : "last";

  if (els.agNome) els.agNome.value = ag?.nm_agendamento || "";
  if (els.agRecorrencia) els.agRecorrencia.value = tipoInicial;
  if (els.agDataInicio) els.agDataInicio.value = ag?.dt_inicio_date || hojeIso;
  if (els.agDataAnual) els.agDataAnual.value = ag?.dt_anual_date || hojeIso;
  if (els.agIntervalo) els.agIntervalo.value = String(intervaloInicial);
  setSelectedWeeklyDays(diasSemanaisIniciais);

  if (els.agIntervaloMeses) els.agIntervaloMeses.value = String(intervaloMesesInicial);
  if (els.agIntervaloMesesRelativo) els.agIntervaloMesesRelativo.value = String(intervaloMesesInicial);
  if (els.agMensalPosicao) els.agMensalPosicao.value = posicaoMensalInicial;
  setSelectedMonthlyDay(modoMensalInicial === "relative" ? (ag?.nr_dia_semana ?? 1) : null);
  setMonthlyMode(modoMensalInicial);

  if (els.agDiaSemana) els.agDiaSemana.value = String(ag?.nr_dia_semana ?? 1);
  if (els.agDiaMes) els.agDiaMes.value = String(ag?.nr_dia_mes ?? 1);
  if (els.agHoraExecucao) els.agHoraExecucao.value = ag?.tm_horario_execucao || ag?.hr_execucao || "08:00";
  if (els.agMinutoHora) els.agMinutoHora.value = String(ag?.nr_minuto_hora ?? 0);
  if (els.agAtivo) els.agAtivo.checked = ag ? ag.is_ativo !== false : true;

  syncRecorrenciaFields();
  backdrop?.classList.remove("hidden");
  els.agNome?.focus();
}

function closeAgendamentoModal() {
  const backdrop = getEl("agendamentoModalBackdrop", "agendamentoModalBackdrop");
  setHoraInicioDropdownOpen(false);
  setHoraAnualDropdownOpen(false);
  backdrop?.classList.add("hidden");
  setModalError(els.agendamentoModalErr, null);
  state.editingAgendamentoId = null;
}

function openDeleteAgendamentoModal(ag) {
  const backdrop = getEl("deleteAgendamentoModalBackdrop", "deleteAgendamentoModalBackdrop");
  state.deletingAgendamento = ag || null;
  setModalError(els.deleteAgendamentoModalErr, null);
  if (els.deleteAgendamentoMessage) {
    const nome = ag?.nm_agendamento || "selecionado";
    els.deleteAgendamentoMessage.textContent = `Confirma a exclusão do agendamento "${nome}"?`;
  }
  backdrop?.classList.remove("hidden");
  els.cancelDeleteAgendamentoBtn?.focus();
}

function closeDeleteAgendamentoModal() {
  const backdrop = getEl("deleteAgendamentoModalBackdrop", "deleteAgendamentoModalBackdrop");
  backdrop?.classList.add("hidden");
  setModalError(els.deleteAgendamentoModalErr, null);
  state.deletingAgendamento = null;
}

function extractUsuarioRepositorioIds(usuario) {
  if (!usuario || typeof usuario !== "object") return [];

  const rawList =
    usuario.ids_repositorios ??
    usuario.idsRepositorios ??
    usuario.repositorio_ids ??
    usuario.repositorios_ids ??
    usuario.repositorios ??
    [];

  if (!Array.isArray(rawList)) return [];

  return rawList
    .map((item) => {
      if (typeof item === "string") return item.trim();
      if (item && typeof item === "object") {
        return String(
          item.id_configuracao_repositorio ??
            item.idConfiguracaoRepositorio ??
            item.id ??
            ""
        ).trim();
      }
      return "";
    })
    .filter(Boolean);
}

function getEmpresaIdByApelido(apelido) {
  const clean = String(apelido || "").trim().toLowerCase();
  if (!clean) return "";

  const fromEmpresas = state.empresas.find(
    (e) => String(e.nm_apelido_empresa || "").trim().toLowerCase() === clean
  );
  if (fromEmpresas?.id_empresa) return String(fromEmpresas.id_empresa).trim();

  const currentEmpresa = state.session?.empresa;
  if (
    currentEmpresa?.id_empresa &&
    String(currentEmpresa.nm_apelido_empresa || "").trim().toLowerCase() === clean
  ) {
    return String(currentEmpresa.id_empresa).trim();
  }

  return "";
}

async function fetchRepositoriosForEmpresa(apelidoEmpresa = "") {
  const empresaId = getEmpresaIdByApelido(apelidoEmpresa);
  const cacheKey = empresaId || String(apelidoEmpresa || "").trim().toLowerCase() || "default";

  if (Array.isArray(state.repositoriosPorEmpresa[cacheKey])) {
    return state.repositoriosPorEmpresa[cacheKey];
  }

  const queryParams = new URLSearchParams();
  if (empresaId) queryParams.set("id_empresa", empresaId);
  queryParams.set("_t", String(Date.now()));

  try {
    const rawResp = await apiFetch(`/api/configuracao/repositorio?${queryParams.toString()}`, {
      cache: "no-store"
    });
    const normalized = normalizeRepositoriosList(rawResp);
    const filtered = empresaId
      ? normalized.filter((r) => !r.id_empresa || r.id_empresa.toLowerCase() === empresaId.toLowerCase())
      : normalized;

    state.repositoriosPorEmpresa[cacheKey] = filtered;
    if (empresaId && empresaId === String(state.session?.empresa?.id_empresa || "").trim()) {
      state.repositorios = filtered;
    }
    return filtered;
  } catch (err) {
    console.warn("Falha ao carregar repositórios para o modal de usuário:", err);
    return Array.isArray(state.repositorios) ? state.repositorios : [];
  }
}

function getSelectedUsuarioRepositorioIds() {
  if (!els.uRepositoriosList) return [];
  return Array.from(
    els.uRepositoriosList.querySelectorAll('input[type="checkbox"][data-repo-id]:checked')
  )
    .map((input) => String(input.dataset.repoId || "").trim())
    .filter(Boolean);
}

function syncUsuarioRepositoriosVisibility() {
  const role = String(els.uRole?.value || "user").toLowerCase();
  const isSuper = role === "superadmin";

  els.uRepositoriosSuperAdminNote?.classList.toggle("hidden", !isSuper);
  els.uRepositoriosBox?.classList.toggle("hidden", isSuper);
  els.uRepositoriosHint?.classList.toggle("hidden", isSuper);
}

function renderUsuarioRepositoriosChecklist(repositorios = [], selectedIds = []) {
  if (!els.uRepositoriosList) return;
  const selectedSet = new Set(
    (Array.isArray(selectedIds) ? selectedIds : []).map((id) => String(id).trim().toLowerCase())
  );

  els.uRepositoriosList.replaceChildren();

  const available = (Array.isArray(repositorios) ? repositorios : []).filter(
    (repo) => repo && repo.id_configuracao_repositorio
  );

  if (available.length === 0) {
    const empty = document.createElement("div");
    empty.className = "repo-picker-empty";
    empty.textContent = "Nenhum repositório cadastrado para esta empresa.";
    els.uRepositoriosList.appendChild(empty);
    return;
  }

  available.forEach((repo) => {
    const repoId = String(repo.id_configuracao_repositorio).trim();
    const label = document.createElement("label");
    label.className = "repo-picker-item";

    const checkbox = document.createElement("input");
    checkbox.type = "checkbox";
    checkbox.dataset.repoId = repoId;
    checkbox.checked = selectedSet.has(repoId.toLowerCase());

    const meta = document.createElement("span");
    meta.className = "repo-picker-meta";

    const nameSpan = document.createElement("span");
    nameSpan.className = "repo-picker-name";
    nameSpan.textContent = repo.nm_repositorio || "Repositório";
    meta.appendChild(nameSpan);

    const subText = [
      repo.ds_sharepoint_site || repo.ds_sharepoint_hostname || "",
      repo.ds_sharepoint_folder_path || "",
      repo.is_ativo === false ? "(inativo)" : ""
    ]
      .filter(Boolean)
      .join(" • ");

    if (subText) {
      const subSpan = document.createElement("span");
      subSpan.className = "repo-picker-sub";
      subSpan.textContent = subText;
      meta.appendChild(subSpan);
    }

    label.appendChild(checkbox);
    label.appendChild(meta);
    els.uRepositoriosList.appendChild(label);
  });
}

async function refreshUsuarioRepositoriosChecklist(apelidoEmpresa = "", selectedIds = null) {
  const currentSelected = Array.isArray(selectedIds)
    ? selectedIds
    : getSelectedUsuarioRepositorioIds();

  if (els.uRepositoriosList) {
    els.uRepositoriosList.replaceChildren();
    const loading = document.createElement("div");
    loading.className = "repo-picker-empty";
    loading.textContent = "Carregando repositórios...";
    els.uRepositoriosList.appendChild(loading);
  }

  const repos = await fetchRepositoriosForEmpresa(apelidoEmpresa);
  renderUsuarioRepositoriosChecklist(repos, currentSelected);
  syncUsuarioRepositoriosVisibility();
}

function setSharePointStatus(message, type = "neutral") {
  const el = els.sharepointConnectStatus;
  if (!el) return;
  if (!message) {
    el.textContent = "";
    el.className = "sharepoint-status hidden";
    return;
  }
  el.textContent = message;
  el.className = `sharepoint-status ${type === "ok" ? "is-ok" : type === "err" ? "is-err" : ""}`;
}

function resetSharePointConnectionState() {
  state.sharepointToken = null;
  state.sharepointSites = [];
  state.selectedSharePointId = null;
  state.sharepointDrives = [];
  setSharePointStatus(null);
  if (els.sharepointSitesWrap) els.sharepointSitesWrap.classList.add("hidden");
  if (els.sharepointSiteSelect) {
    els.sharepointSiteSelect.replaceChildren();
    const opt = document.createElement("option");
    opt.value = "";
    opt.textContent = "Selecione um site...";
    els.sharepointSiteSelect.appendChild(opt);
  }
}

function extractSharePointToken(resp) {
  if (!resp || typeof resp !== "object") return "";
  return String(
    resp.access_token ??
      resp.token ??
      resp.data?.access_token ??
      resp.data?.token ??
      ""
  ).trim();
}

function extractSharePointSites(resp) {
  const rawList = Array.isArray(resp)
    ? resp
    : (resp?.value ?? resp?.sites ?? resp?.items ?? resp?.data?.value ?? resp?.data?.sites ?? resp?.data ?? []);

  if (!Array.isArray(rawList)) return [];

  return rawList
    .map((site, index) => {
      const id = String(site?.id ?? site?.site_id ?? "").trim();
      const displayName = String(
        site?.displayName ?? site?.display_name ?? site?.name ?? site?.nm_site ?? `Site ${index + 1}`
      ).trim();
      const webUrl = String(site?.webUrl ?? site?.web_url ?? site?.url ?? "").trim();

      let hostname = String(site?.hostname ?? site?.siteCollection?.hostname ?? "").trim();
      if (!hostname && webUrl) {
        try {
          hostname = new URL(webUrl).hostname;
        } catch {
          hostname = "";
        }
      }

      const rawSite = String(
        site?.site ??
          site?.path ??
          site?.ds_sharepoint_site ??
          site?.serverRelativeUrl ??
          webUrl ??
          ""
      ).trim();

      const sitePath = extractSharePointSitePath(rawSite);
      return { id, displayName, hostname, webUrl, path: sitePath };
    })
    .filter((s) => s.id || s.displayName || s.path);
}

function renderSharePointSitesSelect(sites) {
  if (!els.sharepointSiteSelect || !els.sharepointSitesWrap) return;

  els.sharepointSiteSelect.replaceChildren();
  const placeholder = document.createElement("option");
  placeholder.value = "";
  placeholder.textContent = sites.length > 0 ? "Selecione um site..." : "Nenhum site encontrado";
  els.sharepointSiteSelect.appendChild(placeholder);

  sites.forEach((site, idx) => {
    const opt = document.createElement("option");
    opt.value = String(idx);
    const label = [site.hostname, site.path].filter(Boolean).join("");
    opt.textContent = label ? `${site.displayName} (${label})` : site.displayName;
    els.sharepointSiteSelect.appendChild(opt);
  });

  els.sharepointSitesWrap.classList.remove("hidden");
}

async function ensureSharePointToken() {
  if (state.sharepointToken) return state.sharepointToken;

  const tenantId = (els.cfgAzureTenantId?.value || "").trim();
  const clientId = (els.cfgAzureClientId?.value || "").trim();
  const clientSecret = (els.cfgAzureClientSecret?.value || "").trim();
  const scope = (els.cfgAzureScope?.value || "").trim() || DEFAULT_AZURE_SCOPE;
  const idConfiguracaoRepositorio = state.editingRepositorioId || null;

  if (!tenantId && !idConfiguracaoRepositorio) {
    throw new Error("Informe o Directory (tenant) ID antes de conectar.");
  }
  if (!clientId && !idConfiguracaoRepositorio) {
    throw new Error("Informe o Application (client) ID antes de conectar.");
  }
  if (!clientSecret && !state.editingRepositorioHasSecret) {
    throw new Error("Informe o Client Secret antes de conectar.");
  }

  const tokenResp = await apiFetch(SHAREPOINT_TOKEN_ENDPOINT, {
    method: "POST",
    cache: "no-store",
    body: JSON.stringify({
      id_configuracao_repositorio: idConfiguracaoRepositorio,
      cd_azure_tenant_id: tenantId || null,
      id_azure_client: clientId || null,
      id_azure_client_secret: clientSecret || null,
      id_azure_scope: scope
    })
  });

  const token = extractSharePointToken(tokenResp);
  if (!token) {
    throw new Error("A API /api/sharepoint/token não retornou um access_token válido.");
  }
  state.sharepointToken = token;
  return token;
}

async function conectarSharePointEListarSites() {
  setModalError(els.repositorioModalErr, null);
  resetSharePointConnectionState();

  if (els.btnConectarSharePoint) els.btnConectarSharePoint.disabled = true;
  setSharePointStatus("Solicitando token do SharePoint...");

  try {
    const token = await ensureSharePointToken();
    setSharePointStatus("Token obtido. Buscando sites do SharePoint...", "ok");

    const sitesResp = await apiFetch(SHAREPOINT_SITES_ENDPOINT, {
      method: "GET",
      cache: "no-store",
      headers: { "X-SharePoint-Token": token }
    });

    const sites = extractSharePointSites(sitesResp);
    state.sharepointSites = sites;
    renderSharePointSitesSelect(sites);

    if (sites.length === 0) {
      setSharePointStatus("Token obtido, mas nenhum site foi retornado.", "ok");
    } else {
      setSharePointStatus(`Conectado! ${sites.length} site(s) encontrado(s).`, "ok");
    }
  } catch (err) {
    setSharePointStatus(err?.message || "Falha ao conectar no SharePoint.", "err");
  } finally {
    if (els.btnConectarSharePoint) els.btnConectarSharePoint.disabled = false;
  }
}

function extractDrivesList(resp) {
  const rawList = Array.isArray(resp)
    ? resp
    : (resp?.value ?? resp?.drives ?? resp?.items ?? resp?.data?.value ?? resp?.data ?? []);
  if (!Array.isArray(rawList)) return [];
  return rawList
    .map((d) => ({
      id: String(d?.id ?? "").trim(),
      name: String(d?.name ?? d?.displayName ?? "Documentos").trim(),
      driveType: String(d?.driveType ?? "").trim()
    }))
    .filter((d) => d.id);
}

function extractFoldersList(resp, parentPath = "/") {
  const rawList = Array.isArray(resp)
    ? resp
    : (resp?.value ?? resp?.folders ?? resp?.items ?? resp?.data?.value ?? resp?.data ?? []);
  if (!Array.isArray(rawList)) return [];

  const basePath = normalizeFolderPath(parentPath);
  return rawList
    .filter((item) => item && (item.folder != null || item.isFolder === true || typeof item.childCount === "number"))
    .map((item) => {
      const id = String(item?.id ?? "").trim();
      const name = String(item?.name ?? "Pasta").trim();
      const childCount = Number(item?.folder?.childCount ?? item?.childCount ?? 0);
      const path = basePath === "/" ? `/${name}` : `${basePath}/${name}`;
      return { id, name, path, childCount };
    })
    .filter((f) => f.id);
}

function updateFolderTreeSelectedLabel() {
  if (!els.folderTreeSelectedPath) return;
  els.folderTreeSelectedPath.textContent = normalizeFolderPath(state.folderTreeDraft.folderPath);
}

async function loadSharePointDrives(siteId, token) {
  const url = `/api/sharepoint/sites/${encodeURIComponent(siteId)}/drives`;
  const resp = await apiFetch(url, {
    method: "GET",
    cache: "no-store",
    headers: { "X-SharePoint-Token": token }
  });
  return extractDrivesList(resp);
}

async function loadFolderChildren(driveId, itemId, parentPath, token) {
  const query = itemId ? `?itemId=${encodeURIComponent(itemId)}` : "";
  const url = `/api/sharepoint/drives/${encodeURIComponent(driveId)}/folders${query}`;
  const resp = await apiFetch(url, {
    method: "GET",
    cache: "no-store",
    headers: { "X-SharePoint-Token": token }
  });
  return extractFoldersList(resp, parentPath);
}

function renderFolderTree() {
  if (!els.folderTreeContainer) return;
  const draft = state.folderTreeDraft;
  els.folderTreeContainer.replaceChildren();

  const rootRow = document.createElement("div");
  rootRow.className = "folder-tree-node";
  if (draft.folderId === null) rootRow.classList.add("is-selected");

  const rootSpacer = document.createElement("span");
  rootSpacer.className = "folder-tree-toggle-placeholder";
  rootRow.appendChild(rootSpacer);

  const rootBtn = document.createElement("button");
  rootBtn.type = "button";
  rootBtn.className = "folder-tree-label";
  rootBtn.textContent = "📁 Raiz da biblioteca (/)";
  rootBtn.addEventListener("click", () => {
    draft.folderId = null;
    draft.folderPath = "/";
    updateFolderTreeSelectedLabel();
    renderFolderTree();
  });
  rootRow.appendChild(rootBtn);
  els.folderTreeContainer.appendChild(rootRow);

  const renderLevel = (parentKey, depth) => {
    const children = draft.loadedNodes[parentKey] || [];
    children.forEach((folder) => {
      const nodeKey = folder.id;
      const isExpanded = Boolean(draft.expandedNodes[nodeKey]);
      const isSelected = draft.folderId === folder.id;

      const row = document.createElement("div");
      row.className = "folder-tree-node";
      row.style.paddingLeft = `${depth * 18 + 6}px`;
      if (isSelected) row.classList.add("is-selected");

      const toggleBtn = document.createElement("button");
      toggleBtn.type = "button";
      toggleBtn.className = "folder-tree-toggle";
      toggleBtn.setAttribute("aria-label", isExpanded ? "Recolher pasta" : "Expandir pasta");
      toggleBtn.textContent = isExpanded ? "▾" : "▸";
      toggleBtn.addEventListener("click", async (ev) => {
        ev.stopPropagation();
        if (toggleBtn.disabled) return;

        if (isExpanded) {
          draft.expandedNodes[nodeKey] = false;
          renderFolderTree();
          return;
        }

        draft.expandedNodes[nodeKey] = true;
        if (!Array.isArray(draft.loadedNodes[nodeKey])) {
          toggleBtn.disabled = true;
          toggleBtn.textContent = "…";
          setModalError(els.folderTreeModalErr, null);
          try {
            const token = await ensureSharePointToken();
            const subFolders = await loadFolderChildren(draft.driveId, folder.id, folder.path, token);
            draft.loadedNodes[nodeKey] = subFolders;
          } catch (err) {
            draft.expandedNodes[nodeKey] = false;
            setModalError(els.folderTreeModalErr, err?.message || "Falha ao carregar subpastas.");
          } finally {
            toggleBtn.disabled = false;
          }
        }
        renderFolderTree();
      });

      const labelBtn = document.createElement("button");
      labelBtn.type = "button";
      labelBtn.className = "folder-tree-label";
      labelBtn.textContent = `📁 ${folder.name}`;
      labelBtn.addEventListener("click", () => {
        draft.folderId = folder.id;
        draft.folderPath = normalizeFolderPath(folder.path);
        updateFolderTreeSelectedLabel();
        renderFolderTree();
      });

      row.appendChild(toggleBtn);
      row.appendChild(labelBtn);
      els.folderTreeContainer.appendChild(row);

      if (isExpanded) renderLevel(nodeKey, depth + 1);
    });
  };

  renderLevel("root", 1);
}

async function selectDriveAndLoadRoot(driveId) {
  const draft = state.folderTreeDraft;
  draft.driveId = driveId || null;
  draft.folderId = null;
  draft.folderPath = "/";
  draft.loadedNodes = {};
  draft.expandedNodes = {};
  updateFolderTreeSelectedLabel();
  setModalError(els.folderTreeModalErr, null);

  if (!driveId) {
    els.folderTreeContainer?.replaceChildren();
    return;
  }

  if (els.folderTreeContainer) els.folderTreeContainer.textContent = "Carregando pastas...";

  try {
    const token = await ensureSharePointToken();
    const rootFolders = await loadFolderChildren(driveId, null, "/", token);
    draft.loadedNodes.root = rootFolders;
    renderFolderTree();
  } catch (err) {
    setModalError(els.folderTreeModalErr, err?.message || "Falha ao listar pastas da biblioteca.");
    if (els.folderTreeContainer) els.folderTreeContainer.replaceChildren();
  }
}

async function openFolderTreeModal() {
  setModalError(els.repositorioModalErr, null);
  setModalError(els.folderTreeModalErr, null);

  const siteId = getEffectiveSharePointSiteId();
  if (!siteId) {
    setModalError(
      els.repositorioModalErr,
      "Conecte no SharePoint e escolha um Site (ou informe o Site ID) antes de escolher a pasta."
    );
    return;
  }

  if (els.btnEscolherPastaSharePoint) els.btnEscolherPastaSharePoint.disabled = true;
  els.folderTreeModalBackdrop?.classList.remove("hidden");

  if (els.sharepointDriveSelect) {
    els.sharepointDriveSelect.replaceChildren();
    const opt = document.createElement("option");
    opt.value = "";
    opt.textContent = "Carregando bibliotecas...";
    els.sharepointDriveSelect.appendChild(opt);
  }
  if (els.folderTreeContainer) els.folderTreeContainer.textContent = "Carregando bibliotecas do site...";

  try {
    const token = await ensureSharePointToken();
    const drives = await loadSharePointDrives(siteId, token);
    state.sharepointDrives = drives;

    els.sharepointDriveSelect?.replaceChildren();
    if (drives.length === 0) {
      const opt = document.createElement("option");
      opt.value = "";
      opt.textContent = "Nenhuma biblioteca encontrada";
      els.sharepointDriveSelect?.appendChild(opt);
      if (els.folderTreeContainer) els.folderTreeContainer.textContent = "Nenhuma biblioteca encontrada.";
      return;
    }

    drives.forEach((d) => {
      const opt = document.createElement("option");
      opt.value = d.id;
      opt.textContent = d.driveType ? `${d.name} (${d.driveType})` : d.name;
      els.sharepointDriveSelect?.appendChild(opt);
    });

    const preferredDriveId =
      (state.selectedDriveId && drives.some((d) => d.id === state.selectedDriveId)
        ? state.selectedDriveId
        : drives[0].id);

    if (els.sharepointDriveSelect) els.sharepointDriveSelect.value = preferredDriveId;

    await selectDriveAndLoadRoot(preferredDriveId);

    if (state.selectedDriveId === preferredDriveId && state.selectedFolderId) {
      state.folderTreeDraft.folderId = state.selectedFolderId;
      state.folderTreeDraft.folderPath = normalizeFolderPath(
        els.cfgSharepointFolder?.value || state.selectedFolderPath || "/"
      );
      updateFolderTreeSelectedLabel();
      renderFolderTree();
    }
  } catch (err) {
    setModalError(els.folderTreeModalErr, err?.message || "Falha ao carregar bibliotecas do SharePoint.");
    if (els.folderTreeContainer) els.folderTreeContainer.replaceChildren();
  } finally {
    if (els.btnEscolherPastaSharePoint) els.btnEscolherPastaSharePoint.disabled = false;
  }
}

function closeFolderTreeModal() {
  els.folderTreeModalBackdrop?.classList.add("hidden");
  setModalError(els.folderTreeModalErr, null);
}

async function carregarViewRepositorio() {
  try {
    const rawResp = await apiFetch(`/api/configuracao/repositorio?_t=${Date.now()}`, {
      cache: "no-store"
    });
    const list = normalizeRepositoriosList(rawResp);
    state.repositorios = list;
    const empresaId = String(state.session?.empresa?.id_empresa || "").trim();
    if (empresaId) state.repositoriosPorEmpresa[empresaId] = list;
    renderRepositoriosTable();
    renderAgendamentosTable();
    if (isModalVisible(els.agendamentoModalBackdrop)) {
      populateAgendamentoRepositoriosSelect(els.agRepositorioId?.value || "");
    }
    return list;
  } catch (err) {
    console.warn("Falha ao consultar configurações de repositório:", err);
    renderRepositoriosTable();
    return state.repositorios;
  }
}

function openRepositorioModal(repo = null) {
  if (!canManageConfiguracao()) {
    showBanner("err", "Apenas usuários SuperAdmin ou Admin podem configurar repositórios.");
    return;
  }

  const backdrop = getEl("repositorioModalBackdrop", "repositorioModalBackdrop");
  const isEditing = Boolean(repo?.id_configuracao_repositorio);
  state.editingRepositorioId = repo?.id_configuracao_repositorio || null;
  state.editingRepositorioHasSecret = Boolean(repo?.has_azure_client_secret);

  setModalError(els.repositorioModalErr, null);
  resetSharePointConnectionState();
  state.selectedSharePointId = repo?.ds_sharepoint_hostname || repo?.id_sharepoint_site || null;
  state.selectedDriveId = repo?.ds_sharepoint_drive_id || null;
  state.selectedFolderId = repo?.ds_sharepoint_folder_id || null;
  state.selectedFolderPath = repo?.ds_sharepoint_folder_path || "/";

  if (els.repositorioModalTitle) {
    els.repositorioModalTitle.textContent = isEditing ? "Editar Repositório" : "Novo Repositório";
  }
  if (els.cfgNomeRepositorio) {
    els.cfgNomeRepositorio.value = repo?.nm_repositorio || "";
    els.cfgNomeRepositorio.disabled = isEditing;
  }
  if (els.cfgAzureTenantId) els.cfgAzureTenantId.value = repo?.cd_azure_tenant_id || "";
  if (els.cfgAzureClientId) els.cfgAzureClientId.value = repo?.id_azure_client || "";
  if (els.cfgAzureClientSecret) els.cfgAzureClientSecret.value = "";
  if (els.cfgAzureClientSecretHint) {
    els.cfgAzureClientSecretHint.textContent = repo?.has_azure_client_secret
      ? "Client Secret já cadastrado e protegido. Deixe em branco para manter o valor atual."
      : "Armazenado criptografado no servidor.";
  }
  if (els.cfgAzureScope) els.cfgAzureScope.value = repo?.id_azure_scope || DEFAULT_AZURE_SCOPE;
  if (els.cfgSharepointHostname) {
    els.cfgSharepointHostname.value = repo?.ds_sharepoint_hostname || repo?.id_sharepoint_site || "";
  }
  if (els.cfgSharepointSite) els.cfgSharepointSite.value = repo?.ds_sharepoint_site || "";
  if (els.cfgSharepointFolder) els.cfgSharepointFolder.value = repo?.ds_sharepoint_folder_path || "";
  if (els.cfgRepoAtivo) els.cfgRepoAtivo.checked = repo ? Boolean(repo.is_ativo) : true;

  backdrop?.classList.remove("hidden");
  if (isEditing) els.cfgAzureTenantId?.focus();
  else els.cfgNomeRepositorio?.focus();
}

function closeRepositorioModal() {
  const backdrop = getEl("repositorioModalBackdrop", "repositorioModalBackdrop");
  backdrop?.classList.add("hidden");
  setModalError(els.repositorioModalErr, null);
  resetSharePointConnectionState();
  state.selectedDriveId = null;
  state.selectedFolderId = null;
  state.selectedFolderPath = "/";
  if (els.cfgNomeRepositorio) els.cfgNomeRepositorio.disabled = false;
  state.editingRepositorioId = null;
  state.editingRepositorioHasSecret = false;
}

function openDeleteRepositorioModal(repo) {
  const backdrop = getEl("deleteRepositorioModalBackdrop", "deleteRepositorioModalBackdrop");
  state.deletingRepositorio = repo || null;
  setModalError(els.deleteRepositorioModalErr, null);
  if (els.deleteRepositorioMessage) {
    const nome = repo?.nm_repositorio || "selecionado";
    els.deleteRepositorioMessage.textContent = `Confirma a exclusão do repositório "${nome}"?`;
  }
  backdrop?.classList.remove("hidden");
  els.cancelDeleteRepositorioBtn?.focus();
}

function closeDeleteRepositorioModal() {
  const backdrop = getEl("deleteRepositorioModalBackdrop", "deleteRepositorioModalBackdrop");
  backdrop?.classList.add("hidden");
  setModalError(els.deleteRepositorioModalErr, null);
  state.deletingRepositorio = null;
}

async function openConfiguracaoModal(initialSection = "comunicacao") {
  if (!canManageConfiguracao()) {
    showBanner("err", "Apenas usuários SuperAdmin ou Admin podem criar configurações de instância.");
    return;
  }

  const backdrop = getEl("configuracaoModalBackdrop", "configuracaoModalBackdrop");
  setModalError(els.configuracaoModalErr, null);
  await refreshSessionEmpresa();
  await Promise.allSettled([
    carregarViewConfiguracao(),
    carregarViewRepositorio(),
    carregarViewAgendamentos()
  ]);

  const empresa = state.session?.empresa;
  if (els.cfgEmpresaSelect) {
    els.cfgEmpresaSelect.value = empresa
      ? `${empresa.nm_empresa} (${empresa.nm_apelido_empresa})`
      : "Empresa não identificada";
  }
  if (els.cfgIntegracaoInput) {
    els.cfgIntegracaoInput.value = state.configuracaoAtual?.ds_integracao ?? "WHATSAPP-BAILEYS";
  }
  if (els.cfgQrcodeCheckbox) els.cfgQrcodeCheckbox.checked = true;

  switchConfiguracaoModalSection(initialSection);
  backdrop?.classList.remove("hidden");
  els.confirmConfiguracaoBtn?.focus();
}

function closeConfiguracaoModal() {
  const backdrop = getEl("configuracaoModalBackdrop", "configuracaoModalBackdrop");
  backdrop?.classList.add("hidden");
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
      state.configuracaoAtual?.ds_qrcode_base64 ??
      null;

    state.configuracaoAtual = cfg
      ? {
          ...cfg,
          ds_qrcode_base64: cfg.ds_qrcode_base64 ?? preservedQr,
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
    console.warn("Falha ao consultar status da configuração:", error);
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
      state.qrConfiguracao?.ds_qrcode_base64 ??
      state.configuracaoAtual?.ds_qrcode_base64 ??
      ""
  ).trim();
  const dataUrl = buildQrCodeDataUrl(base64);

  if (!dataUrl) {
    if (els.qrCodeImage) els.qrCodeImage.removeAttribute("src");
    setModalError(
      els.qrCodeModalErr,
      "QR Code não retornado no momento. Clique em 'Atualizar QR Code' para tentar novamente."
    );
    return false;
  }

  setModalError(els.qrCodeModalErr, null);
  if (els.qrCodeImage) els.qrCodeImage.src = dataUrl;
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

    let latestStatusCfg = null;
    try {
      latestStatusCfg = await refreshEvolutionConnectionStatus();
    } catch {
      latestStatusCfg = null;
    }

    const newQr =
      refreshPayload?.ds_qrcode_base64 ??
      latestStatusCfg?.ds_qrcode_base64 ??
      state.qrConfiguracao?.ds_qrcode_base64 ??
      state.configuracaoAtual?.ds_qrcode_base64 ??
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
  if (els.qrCodeImage) els.qrCodeImage.removeAttribute("src");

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
    if (refreshed) activeCfg = refreshed;
  } else {
    const latest = await carregarViewConfiguracao();
    if (latest) activeCfg = latest;
  }

  const currentQr =
    activeCfg?.ds_qrcode_base64 ??
    state.qrConfiguracao?.ds_qrcode_base64 ??
    state.configuracaoAtual?.ds_qrcode_base64 ??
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

function syncConfiguracaoSectionsVisibility(isConfigTab) {
  const viewCfg = getEl("viewConfiguracao", "view-configuracao");
  const viewRepo = getEl("viewConfiguracaoRepositorio", "view-configuracao-repositorio");
  const viewAg = getEl("viewAgendamentoCarga", "view-agendamento-carga");

  viewCfg?.classList.toggle("hidden", !isConfigTab);
  viewRepo?.classList.toggle("hidden", !isConfigTab);
  viewAg?.classList.toggle("hidden", !isConfigTab);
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

  const isConfigTab = tab === "configuracao";
  syncConfiguracaoSectionsVisibility(isConfigTab);

  if (tab === "usuarios") {
    loadUsuarios();
  } else if (tab === "empresas") {
    loadEmpresas();
  } else if (isConfigTab) {
    (async () => {
      await refreshSessionEmpresa();
      renderConfiguracaoSummary(state.configuracaoAtual);
      renderRepositoriosTable();
      renderAgendamentosTable();
      const [cfgResult] = await Promise.allSettled([
        carregarViewConfiguracao(),
        carregarViewRepositorio(),
        carregarViewAgendamentos()
      ]);
      if (cfgResult.status === "fulfilled") {
        renderConfiguracaoSummary(cfgResult.value);
      }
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

  const ddiInicial = usuario ? (usuario.nr_ddi_usuario ?? "+55") : "+55";
  await initDdiPicker(ddiInicial);

  if (els.uDdd) els.uDdd.value = usuario ? (usuario.nr_ddd_usuario ?? "") : "";
  if (els.uTelefoneMovel) {
    els.uTelefoneMovel.value = usuario ? (usuario.nr_telefone_movel_usuario ?? "") : "";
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

  const roleInicial = usuario ? String(usuario.ds_role_usuario || "user").toLowerCase() : "user";
  syncUsuarioRoleOptions(roleInicial);
  if (els.uAtivo) els.uAtivo.checked = usuario ? Boolean(usuario.is_active_usuario) : true;

  const apelidoInicial = usuario?.nm_apelido_empresa || state.session?.empresa?.nm_apelido_empresa || "";
  await populateUsuarioEmpresaSelect(apelidoInicial);

  const selectedRepoIds = extractUsuarioRepositorioIds(usuario);
  await refreshUsuarioRepositoriosChecklist(els.uEmpresa?.value || apelidoInicial, selectedRepoIds);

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
  if (els.eRepositorio) els.eRepositorio.value = empresa ? getEmpresaRepositorio(empresa) : "";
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
  if (els.agHoraInicioDropdown && !els.agHoraInicioDropdown.classList.contains("hidden")) {
    ev.preventDefault();
    setHoraInicioDropdownOpen(false);
    els.agHoraInicioTrigger?.focus();
    return;
  }
  if (els.agHoraAnualDropdown && !els.agHoraAnualDropdown.classList.contains("hidden")) {
    ev.preventDefault();
    setHoraAnualDropdownOpen(false);
    els.agHoraAnualTrigger?.focus();
    return;
  }
  if (isModalVisible(els.folderTreeModalBackdrop)) {
    ev.preventDefault();
    closeFolderTreeModal();
    return;
  }
  if (isModalVisible(els.qrCodeModalBackdrop)) {
    ev.preventDefault();
    finishQrCodeModalFlow();
    return;
  }
  if (isModalVisible(els.deleteAgendamentoModalBackdrop)) {
    ev.preventDefault();
    closeDeleteAgendamentoModal();
    return;
  }
  if (isModalVisible(els.agendamentoModalBackdrop)) {
    ev.preventDefault();
    closeAgendamentoModal();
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

document.addEventListener("keydown", handleEscapeKeydown);

els.configuracaoModalBackdrop?.addEventListener("click", (ev) => {
  const tabBtn = ev.target.closest("[data-config-section]");
  if (!tabBtn) return;
  switchConfiguracaoModalSection(tabBtn.dataset.configSection);
});

els.uDdiTrigger?.addEventListener("click", async () => {
  const willOpen = els.uDdiDropdown?.classList.contains("hidden");
  if (willOpen) await loadWorldDdiCountries();
  setDdiDropdownOpen(Boolean(willOpen));
});

els.uDdiSearch?.addEventListener("input", (ev) => {
  renderDdiOptionsList(ev.target.value);
});

els.agHoraInicioTrigger?.addEventListener("click", () => {
  const willOpen = els.agHoraInicioDropdown?.classList.contains("hidden");
  setHoraInicioDropdownOpen(Boolean(willOpen));
});

els.agHoraAnualTrigger?.addEventListener("click", () => {
  const willOpen = els.agHoraAnualDropdown?.classList.contains("hidden");
  setHoraAnualDropdownOpen(Boolean(willOpen));
});

els.agDiasSemanaGroup?.addEventListener("change", syncWeeklyDayChips);

els.agMensalDiaFixo?.addEventListener("change", () => {
  setMonthlyMode(els.agMensalDiaFixo?.checked ? "fixed" : "relative");
});

els.agMensalDiaRelativo?.addEventListener("change", () => {
  setMonthlyMode(els.agMensalDiaRelativo?.checked ? "relative" : "fixed");
});

els.agMensalDiasSemanaGroup?.addEventListener("change", (ev) => {
  const target = ev.target;
  if (!(target instanceof HTMLInputElement) || target.type !== "checkbox") return;
  if (target.checked) setSelectedMonthlyDay(Number(target.value));
  else syncMonthlyDayChips();
});

document.addEventListener("click", (ev) => {
  if (els.uDdiPicker && !els.uDdiDropdown?.classList.contains("hidden")) {
    if (!els.uDdiPicker.contains(ev.target)) setDdiDropdownOpen(false);
  }
  if (els.agHoraInicioPicker && !els.agHoraInicioDropdown?.classList.contains("hidden")) {
    if (!els.agHoraInicioPicker.contains(ev.target)) setHoraInicioDropdownOpen(false);
  }
  if (els.agHoraAnualPicker && !els.agHoraAnualDropdown?.classList.contains("hidden")) {
    if (!els.agHoraAnualPicker.contains(ev.target)) setHoraAnualDropdownOpen(false);
  }
});

els.uRole?.addEventListener("change", syncUsuarioRepositoriosVisibility);
els.uEmpresa?.addEventListener("change", async (ev) => {
  await refreshUsuarioRepositoriosChecklist(ev.target.value, []);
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
  const role = String(els.uRole?.value || "user").toLowerCase();
  const isSuperAdmin = role === "superadmin";
  const selectedRepoIds = isSuperAdmin ? [] : getSelectedUsuarioRepositorioIds();

  if (!isSuperAdmin && selectedRepoIds.length === 0) {
    setModalError(
      els.usuarioModalErr,
      "Selecione ao menos um repositório para o usuário (apenas superadmin dispensa vínculo N:N)."
    );
    if (els.saveUsuarioBtn) els.saveUsuarioBtn.disabled = false;
    return;
  }

  const nrDdiUsuario = normalizeDialCode(els.uDdi?.value || "") || null;
  const nrDddUsuario = String(els.uDdd?.value || "").replace(/\D/g, "").trim() || null;
  const nrTelefoneMovelUsuario = String(els.uTelefoneMovel?.value || "").replace(/\D/g, "").trim() || null;

  const payload = {
    nm_usuario: els.uNome?.value.trim(),
    nm_apelido_empresa: els.uEmpresa?.value,
    ds_email_usuario: els.uEmail?.value.trim(),
    nr_ddi_usuario: nrDdiUsuario,
    nr_ddd_usuario: nrDddUsuario,
    nr_telefone_movel_usuario: nrTelefoneMovelUsuario,
    ds_role_usuario: role,
    is_active_usuario: Boolean(els.uAtivo?.checked),
    ids_repositorios: selectedRepoIds
  };

  const senha = els.uSenha?.value || "";
  if (senha) payload.ds_password_usuario = senha;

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
    is_active_empresa: Boolean(els.eAtiva?.checked)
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

getEl("newConfiguracaoBtn", "newConfiguracaoBtn")?.addEventListener("click", () => {
  hideBanner();
  openConfiguracaoModal("comunicacao");
});

getEl("connectTelefoneBtn", "connectTelefoneBtn")?.addEventListener("click", openConnectTelefoneModal);

getEl("delConfiguracaoBtn", "delConfiguracaoBtn")?.addEventListener("click", () => {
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
      `Instância "${activeCfg?.nm_instancia_evolution || ""}" criada/salva com sucesso (status: ${normalizeConfigStatus(activeCfg)}).`
    );

    openQrCodePromptModal(activeCfg);
  } catch (err) {
    setModalError(els.configuracaoModalErr, err.message);
  } finally {
    if (els.confirmConfiguracaoBtn) els.confirmConfiguracaoBtn.disabled = false;
  }
});

getEl("newRepositorioBtn", "newRepositorioBtn")?.addEventListener("click", () => {
  hideBanner();
  openRepositorioModal(null);
});
getEl("modalNewRepositorioBtn", "modalNewRepositorioBtn")?.addEventListener("click", () => {
  hideBanner();
  openRepositorioModal(null);
});

els.cancelRepositorioBtn?.addEventListener("click", closeRepositorioModal);
els.btnConectarSharePoint?.addEventListener("click", conectarSharePointEListarSites);

els.sharepointSiteSelect?.addEventListener("change", (ev) => {
  const idx = Number(ev.target.value);
  if (Number.isNaN(idx) || idx < 0 || !state.sharepointSites[idx]) return;
  const selected = state.sharepointSites[idx];

  const siteId = String(selected.id || "").trim() || null;
  state.selectedSharePointId = siteId;
  state.selectedDriveId = null;
  state.selectedFolderId = null;
  state.selectedFolderPath = "/";

  if (els.cfgSharepointHostname) els.cfgSharepointHostname.value = siteId || "";
  if (els.cfgSharepointSite && selected.path) els.cfgSharepointSite.value = extractSharePointSitePath(selected.path);
  if (els.cfgSharepointFolder) els.cfgSharepointFolder.value = "";
});

els.btnEscolherPastaSharePoint?.addEventListener("click", openFolderTreeModal);
els.sharepointDriveSelect?.addEventListener("change", async (ev) => {
  await selectDriveAndLoadRoot(ev.target.value);
});
els.cancelFolderTreeBtn?.addEventListener("click", closeFolderTreeModal);

els.confirmFolderTreeBtn?.addEventListener("click", () => {
  const draft = state.folderTreeDraft;
  const normalizedPath = normalizeFolderPath(draft.folderPath);

  state.selectedDriveId = draft.driveId || null;
  state.selectedFolderId = draft.folderId || null;
  state.selectedFolderPath = normalizedPath;

  if (els.cfgSharepointFolder) els.cfgSharepointFolder.value = normalizedPath;
  closeFolderTreeModal();
});

els.repositorioForm?.addEventListener("submit", async (ev) => {
  ev.preventDefault();
  hideBanner();
  setModalError(els.repositorioModalErr, null);

  if (!canManageConfiguracao()) {
    setModalError(els.repositorioModalErr, "Acesso permitido apenas para SuperAdmin e Admin.");
    return;
  }

  const nmRepositorio = (els.cfgNomeRepositorio?.value || "").trim();
  if (!nmRepositorio) {
    setModalError(els.repositorioModalErr, "Informe o nome do repositório.");
    els.cfgNomeRepositorio?.focus();
    return;
  }

  if (els.btnSalvarRepositorio) els.btnSalvarRepositorio.disabled = true;

  const isEditing = Boolean(state.editingRepositorioId);
  const azureTenantId = (els.cfgAzureTenantId?.value || "").trim() || null;
  const azureClientId = (els.cfgAzureClientId?.value || "").trim() || null;
  const azureClientSecret = (els.cfgAzureClientSecret?.value || "").trim() || null;
  const azureScope = (els.cfgAzureScope?.value || "").trim() || null;

  const selectedSite = getSelectedSharePointSite();
  const siteIdFromInput = (els.cfgSharepointHostname?.value || "").trim();
  const siteIdFromSite = String(selectedSite?.id || "").trim();

  const sharepointSiteId =
    siteIdFromSite ||
    (state.selectedSharePointId ? String(state.selectedSharePointId).trim() : "") ||
    siteIdFromInput ||
    null;
  const sharepointSite = extractSharePointSitePath(els.cfgSharepointSite?.value || "") || null;

  const rawFolderInput = (els.cfgSharepointFolder?.value || "").trim();
  const sharepointFolderPath = rawFolderInput ? normalizeFolderPath(rawFolderInput) : null;
  const sharepointFolderId =
    sharepointFolderPath && sharepointFolderPath === normalizeFolderPath(state.selectedFolderPath)
      ? (state.selectedFolderId || null)
      : null;
  const sharepointDriveId = state.selectedDriveId || null;

  const isAtivo = Boolean(els.cfgRepoAtivo?.checked);

  const payload = {
    id_configuracao_repositorio: state.editingRepositorioId || null,
    nm_repositorio: nmRepositorio,
    cd_azure_tenant_id: azureTenantId,
    id_azure_client: azureClientId,
    id_azure_client_secret: azureClientSecret,
    id_azure_scope: azureScope,
    ds_sharepoint_hostname: sharepointSiteId,
    ds_sharepoint_site: sharepointSite,
    ds_sharepoint_drive_id: sharepointDriveId,
    ds_sharepoint_folder_id: sharepointFolderId,
    ds_sharepoint_folder_path: sharepointFolderPath,
    is_ativo: isAtivo
  };

  try {
    if (isEditing) {
      await apiFetch(`/api/configuracao/repositorio/${encodeURIComponent(state.editingRepositorioId)}`, {
        method: "PUT",
        body: JSON.stringify(payload)
      });
      showBanner("ok", `Repositório "${nmRepositorio}" atualizado com sucesso.`);
    } else {
      await apiFetch("/api/configuracao/repositorio", {
        method: "POST",
        body: JSON.stringify(payload)
      });
      showBanner("ok", `Repositório "${nmRepositorio}" cadastrado com sucesso.`);
    }

    state.repositoriosPorEmpresa = {};
    closeRepositorioModal();
    await carregarViewRepositorio();
    await refreshSessionEmpresa();
  } catch (err) {
    setModalError(els.repositorioModalErr, err.message || "Falha ao salvar configuração de repositório.");
  } finally {
    if (els.btnSalvarRepositorio) els.btnSalvarRepositorio.disabled = false;
  }
});

els.cancelDeleteRepositorioBtn?.addEventListener("click", closeDeleteRepositorioModal);

els.confirmDeleteRepositorioBtn?.addEventListener("click", async () => {
  if (!state.deletingRepositorio) return;
  setModalError(els.deleteRepositorioModalErr, null);
  if (els.confirmDeleteRepositorioBtn) els.confirmDeleteRepositorioBtn.disabled = true;

  try {
    const repoId = state.deletingRepositorio.id_configuracao_repositorio;
    const repoNome = state.deletingRepositorio.nm_repositorio || "selecionado";
    const deleteUrl = repoId
      ? `/api/configuracao/repositorio/${encodeURIComponent(repoId)}`
      : "/api/configuracao/repositorio";

    await apiFetch(deleteUrl, { method: "DELETE" });
    state.repositoriosPorEmpresa = {};
    closeDeleteRepositorioModal();
    await carregarViewRepositorio();
    showBanner("ok", `Repositório "${repoNome}" excluído com sucesso.`);
  } catch (err) {
    setModalError(els.deleteRepositorioModalErr, err.message || "Falha ao excluir configuração de repositório.");
  } finally {
    if (els.confirmDeleteRepositorioBtn) els.confirmDeleteRepositorioBtn.disabled = false;
  }
});

getEl("newAgendamentoBtn", "newAgendamentoBtn")?.addEventListener("click", () => {
  hideBanner();
  openAgendamentoModal(null);
});
getEl("modalNewAgendamentoBtn", "modalNewAgendamentoBtn")?.addEventListener("click", () => {
  hideBanner();
  openAgendamentoModal(null);
});

els.closeAgendamentoModalBtn?.addEventListener("click", closeAgendamentoModal);
els.cancelAgendamentoBtn?.addEventListener("click", closeAgendamentoModal);
els.agRecorrencia?.addEventListener("change", syncRecorrenciaFields);
els.agIntervalo?.addEventListener("change", updateIntervaloSuffix);
els.agIntervaloMeses?.addEventListener("change", updateIntervaloSuffix);
els.agIntervaloMesesRelativo?.addEventListener("change", updateIntervaloSuffix);

els.agendamentoForm?.addEventListener("submit", async (ev) => {
  ev.preventDefault();
  hideBanner();
  setModalError(els.agendamentoModalErr, null);

  if (!canManageConfiguracao()) {
    setModalError(els.agendamentoModalErr, "Acesso permitido apenas para SuperAdmin e Admin.");
    return;
  }

  const tipo = normalizeRecorrenciaTipo(els.agRecorrencia?.value || "once");
  const isNaoRepete = isNaoRepeteTipo(tipo);
  const isHourly = tipo === "hourly";
  const isDaily = tipo === "daily";
  const isWeekly = tipo === "weekly";
  const isMonthly = tipo === "monthly";
  const isYearly = tipo === "yearly";
  const showInicio = isNaoRepete || isHourly || isDaily || isWeekly || isMonthly;
  const rawIntervalo = Math.min(24, Math.max(1, Number(els.agIntervalo?.value || 1) || 1));
  const dtInicio = (els.agDataInicio?.value || "").trim() || null;
  const hrInicio = (els.agHoraInicio?.value || "08:00").trim() || "08:00";
  const dtAnual = (els.agDataAnual?.value || "").trim() || null;
  const hrAnual = (els.agHoraAnual?.value || "08:00").trim() || "08:00";
  const diasSemana = isWeekly ? getSelectedWeeklyDays() : [];

  const isMonthlyRelative = isMonthly && Boolean(els.agMensalDiaRelativo?.checked);
  const monthlyInterval = isMonthly
    ? Math.min(
        12,
        Math.max(
          1,
          Number(
            (isMonthlyRelative ? els.agIntervaloMesesRelativo?.value : els.agIntervaloMeses?.value) || 1
          ) || 1
        )
      )
    : null;
  const monthlyPosicao = isMonthlyRelative
    ? (els.agMensalPosicao?.value === "first" ? "first" : "last")
    : null;
  const monthlyDiaSemana = isMonthlyRelative ? getSelectedMonthlyDay() : null;
  const monthlyDiaMes =
    isMonthly && !isMonthlyRelative ? extractDayOfMonthFromDate(dtInicio) : null;

  const anualMatch = isYearly && dtAnual ? /^(\d{4})-(\d{2})-(\d{2})$/.exec(dtAnual) : null;
  const anualMes = anualMatch ? Number(anualMatch[2]) : null;
  const anualDia = anualMatch ? Number(anualMatch[3]) : null;

  const timezone = String(state.session?.empresa?.ds_timezone || DEFAULT_TIMEZONE).trim() || DEFAULT_TIMEZONE;
  const dsTipoRecorrencia = mapRecorrenciaTipoToBackend(tipo);
  const dsModoMensalBackend = isMonthly
    ? (isMonthlyRelative
        ? (monthlyPosicao === "first" ? "primeiro_dia_semana" : "ultimo_dia_semana")
        : "dia_mes")
    : null;

  const dtInicioExecucaoIso = showInicio && dtInicio
    ? `${dtInicio}T${hrInicio}:00`
    : null;

  const tmHorarioExecucao = isYearly
    ? hrAnual
    : (isMonthly || isDaily)
      ? hrInicio
      : null;

  const payload = {
    nm_agendamento: (els.agNome?.value || "").trim(),
    id_configuracao_repositorio: (els.agRepositorioId?.value || "").trim(),
    ds_tipo_recorrencia: dsTipoRecorrencia,
    dt_inicio_execucao: dtInicioExecucaoIso,
    tm_horario_execucao: tmHorarioExecucao,
    ds_timezone: timezone,
    nr_intervalo: isHourly ? rawIntervalo : (isMonthly ? (monthlyInterval ?? 1) : 1),
    ds_modo_recorrencia_mensal: dsModoMensalBackend,
    nr_dia_semana: isWeekly
      ? (diasSemana[0] ?? 1)
      : isMonthlyRelative
        ? monthlyDiaSemana
        : null,
    nr_mes_ano: isYearly ? anualMes : null,
    nr_dia_mes: isMonthly
      ? (isMonthlyRelative ? null : monthlyDiaMes)
      : isYearly
        ? anualDia
        : null,
    is_ativo: Boolean(els.agAtivo?.checked),
    // Campos auxiliares preservados para compatibilidade/leitura
    tp_recorrencia: tipo,
    dt_inicio: showInicio ? dtInicio : null,
    hr_inicio: showInicio ? hrInicio : null,
    dt_anual: isYearly ? dtAnual : null,
    hr_anual: isYearly ? hrAnual : null,
    nr_intervalo_meses: monthlyInterval,
    ds_posicao_mensal: monthlyPosicao,
    dias_semana: isWeekly ? diasSemana : null
  };

  if (!payload.nm_agendamento || !payload.id_configuracao_repositorio) {
    setModalError(els.agendamentoModalErr, "Informe o nome do agendamento e selecione um repositório.");
    return;
  }

  if (isWeekly && diasSemana.length === 0) {
    setModalError(els.agendamentoModalErr, "Selecione ao menos um dia da semana.");
    return;
  }

  if (isMonthlyRelative && monthlyDiaSemana === null) {
    setModalError(els.agendamentoModalErr, "Selecione um dia da semana para o Dia Relativo.");
    return;
  }

  if (showInicio && (!dtInicio || !hrInicio)) {
    setModalError(els.agendamentoModalErr, "Informe a data inicial e a hora inicial da execução.");
    return;
  }

  if (isYearly && (!dtAnual || !hrAnual)) {
    setModalError(els.agendamentoModalErr, "Informe a data e a hora da execução anual.");
    return;
  }

  if (els.confirmAgendamentoBtn) els.confirmAgendamentoBtn.disabled = true;

  try {
    const isEdit = Boolean(state.editingAgendamentoId);
    const url = isEdit
      ? `${AGENDAMENTOS_ENDPOINT}/${encodeURIComponent(state.editingAgendamentoId)}`
      : AGENDAMENTOS_ENDPOINT;

    await apiFetch(url, {
      method: isEdit ? "PUT" : "POST",
      body: JSON.stringify(payload)
    });

    closeAgendamentoModal();
    await carregarViewAgendamentos();
    showBanner("ok", isEdit ? "Agendamento atualizado com sucesso." : "Agendamento criado com sucesso.");
  } catch (err) {
    setModalError(els.agendamentoModalErr, err.message || "Falha ao salvar agendamento.");
  } finally {
    if (els.confirmAgendamentoBtn) els.confirmAgendamentoBtn.disabled = false;
  }
});

els.closeDeleteAgendamentoModalBtn?.addEventListener("click", closeDeleteAgendamentoModal);
els.cancelDeleteAgendamentoBtn?.addEventListener("click", closeDeleteAgendamentoModal);

els.confirmDeleteAgendamentoBtn?.addEventListener("click", async () => {
  const id = state.deletingAgendamento?.id_agendamento_carga;
  if (!id) {
    setModalError(els.deleteAgendamentoModalErr, "ID do agendamento não encontrado.");
    return;
  }
  setModalError(els.deleteAgendamentoModalErr, null);
  if (els.confirmDeleteAgendamentoBtn) els.confirmDeleteAgendamentoBtn.disabled = true;

  try {
    const nome = state.deletingAgendamento?.nm_agendamento || "selecionado";
    await apiFetch(`${AGENDAMENTOS_ENDPOINT}/${encodeURIComponent(id)}`, { method: "DELETE" });
    closeDeleteAgendamentoModal();
    await carregarViewAgendamentos();
    showBanner("ok", `Agendamento "${nome}" excluído com sucesso.`);
  } catch (err) {
    setModalError(els.deleteAgendamentoModalErr, err.message || "Falha ao excluir agendamento.");
  } finally {
    if (els.confirmDeleteAgendamentoBtn) els.confirmDeleteAgendamentoBtn.disabled = false;
  }
});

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
  [
    els.usuarioModalBackdrop,
    els.deleteUsuarioModalBackdrop,
    els.empresaModalBackdrop,
    els.deleteEmpresaModalBackdrop,
    els.configuracaoModalBackdrop,
    els.deleteConfiguracaoModalBackdrop,
    els.repositorioModalBackdrop,
    els.agendamentoModalBackdrop,
    els.deleteAgendamentoModalBackdrop,
    els.folderTreeModalBackdrop,
    els.deleteRepositorioModalBackdrop,
    els.qrCodeModalBackdrop
  ].forEach((backdrop) => backdrop?.classList.add("hidden"));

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
  renderRepositoriosTable();
  renderAgendamentosTable();
  populateHoraInicioOptions("08:00");
  populateHoraAnualOptions("08:00");
  setSelectedWeeklyDays([1]);
  setSelectedMonthlyDay(null);
  setMonthlyMode("fixed");
  updateIntervaloSuffix();
  loadWorldDdiCountries();

  const customSelectRegistry = [];

  function closeAllCustomSelects(exceptWrapper = null) {
    customSelectRegistry.forEach(({ wrapper, trigger, dropdown }) => {
      if (wrapper === exceptWrapper) return;
      dropdown.classList.add("hidden");
      trigger.setAttribute("aria-expanded", "false");
    });
  }

  function syncCustomSelect(entry) {
    const { select, trigger, textSpan, dropdown } = entry;
    const selectedOpt = select.options[select.selectedIndex] || select.options[0];
    textSpan.textContent = selectedOpt ? selectedOpt.textContent : "";
    trigger.disabled = Boolean(select.disabled);
    if (select.disabled) {
      dropdown.classList.add("hidden");
      trigger.setAttribute("aria-expanded", "false");
    }

    dropdown.replaceChildren();
    Array.from(select.options).forEach((opt, idx) => {
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = "custom-select-option";
      btn.setAttribute("role", "option");
      const isSelected = idx === select.selectedIndex;
      btn.classList.toggle("is-selected", isSelected);
      btn.setAttribute("aria-selected", isSelected ? "true" : "false");
      btn.disabled = Boolean(opt.disabled);
      btn.textContent = opt.textContent;

      btn.addEventListener("click", () => {
        if (opt.disabled) return;
        select.value = opt.value;
        select.dispatchEvent(new Event("change", { bubbles: true }));
        syncCustomSelect(entry);
        closeAllCustomSelects();
        trigger.focus();
      });

      dropdown.appendChild(btn);
    });
  }

  function initModalCustomSelects() {
    const selects = document.querySelectorAll(".modal select, .toolbar select");
    selects.forEach((select) => {
      if (select.dataset.customSelectEnhanced === "1") return;
      select.dataset.customSelectEnhanced = "1";

      const wrapper = document.createElement("div");
      wrapper.className = "custom-select-wrapper";

      const trigger = document.createElement("button");
      trigger.type = "button";
      trigger.className = "custom-select-trigger";
      trigger.setAttribute("aria-haspopup", "listbox");
      trigger.setAttribute("aria-expanded", "false");

      const textSpan = document.createElement("span");
      textSpan.className = "custom-select-trigger-text";

      const caret = document.createElement("span");
      caret.className = "ddi-caret";
      caret.setAttribute("aria-hidden", "true");
      caret.textContent = "▾";

      trigger.appendChild(textSpan);
      trigger.appendChild(caret);

      const dropdown = document.createElement("div");
      dropdown.className = "custom-select-dropdown hidden";
      dropdown.setAttribute("role", "listbox");

      select.parentNode.insertBefore(wrapper, select);
      wrapper.appendChild(select);
      wrapper.appendChild(trigger);
      wrapper.appendChild(dropdown);
      select.classList.add("custom-select-native");

      const entry = { select, wrapper, trigger, textSpan, dropdown };
      customSelectRegistry.push(entry);

      trigger.addEventListener("click", () => {
        if (trigger.disabled) return;
        const willOpen = dropdown.classList.contains("hidden");
        closeAllCustomSelects(wrapper);
        dropdown.classList.toggle("hidden", !willOpen);
        trigger.setAttribute("aria-expanded", willOpen ? "true" : "false");
        if (willOpen) {
          syncCustomSelect(entry);
          const selBtn = dropdown.querySelector(".custom-select-option.is-selected");
          selBtn?.scrollIntoView({ block: "nearest" });
        }
      });

      select.addEventListener("change", () => syncCustomSelect(entry));

      const observer = new MutationObserver(() => syncCustomSelect(entry));
      observer.observe(select, {
        childList: true,
        subtree: true,
        attributes: true,
        attributeFilter: ["disabled", "selected", "value"]
      });

      syncCustomSelect(entry);
    });

    document.addEventListener("click", (ev) => {
      const clickedInside = customSelectRegistry.some(({ wrapper }) => wrapper.contains(ev.target));
      if (!clickedInside) closeAllCustomSelects();
    });

    document.addEventListener("keydown", (ev) => {
      if (ev.key === "Escape") closeAllCustomSelects();
    });
  }

  initModalCustomSelects();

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
    const [cfgResult] = await Promise.allSettled([
      carregarViewConfiguracao(),
      carregarViewRepositorio(),
      carregarViewAgendamentos()
    ]);
    if (cfgResult.status === "fulfilled") {
      renderConfiguracaoSummary(cfgResult.value);
    }
  } catch (err) {
    showBanner("err", err.message);
  }

  syncConfiguracaoSectionsVisibility(state.activeTab === "configuracao");
  switchTab("overview");
}

init();