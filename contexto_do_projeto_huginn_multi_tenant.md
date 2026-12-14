# Contexto do Projeto: Huginn Multi-Tenant Auth & RAG Platform

Este documento consolida o histórico técnico, a arquitetura de infraestrutura, o modelo de dados, os problemas já resolvidos e os próximos passos do projeto **`huginn-multitenant-auth`**, preparado para ser usado como contexto de desenvolvimento no VS Code / Antigravity.

---

## 1. Visão Geral da Arquitetura

O ecossistema **Huginn** é uma plataforma multi-tenant hospedada em uma VPS Ubuntu (**HuginnServer** - Hostinger) gerenciada via **Docker Swarm**, **Portainer** e **Traefik**, composta por:

1. **Ingestão e Base de Conhecimento (RAG):**
   - **SharePoint Online** (via Microsoft Graph API com permissão de aplicação `Sites.Read.All` no Entra ID) para leitura direta de documentos sem duplicação local completa.
   - **Dify** (`https://api-dify.huginn.tec.br`) para vetorização e recuperação de conhecimento (`/retrieve`).
   - **n8n** para orquestração de fluxos de ingestão e atendimento automatizado via WhatsApp (AI Agent + Google Gemini + memória PostgreSQL + ferramenta Dify).
   - **Evolution API** para integração com WhatsApp.
2. **Autenticação e Gestão Multi-Tenant (`SithKplo/huginn-multitenant-auth`):**
   - **Backend (`AuthService`):** API REST em **C# / .NET 9.0** (Minimal API, Dapper, Npgsql, BCrypt.Net-Next, JWT HMAC-SHA256) rodando na porta `5080`.
   - **Frontend (`auth-web`):** Aplicação **Node.js 20** servindo interface web na porta `3000` e expondo configurações dinâmicas (`/config.js`) com `AUTH_API_URL`.
   - **Banco de Dados:** **PostgreSQL 14** (`huginn_mind`) compartilhado na rede Docker overlay `HuginnNet`.

---

## 2. Infraestrutura no `HuginnServer`

- **Repositório GitHub:** `https://github.com/SithKplo/huginn-multitenant-auth.git` (usuário GitHub: `SithKplo`)
- **Diretório na VPS:** `/opt/huginn-multitenant-auth`
- **Rede Docker Swarm Externa:** `HuginnNet`
- **Proxy Reverso & SSL:** Traefik v3 (`--providers.docker.network=HuginnNet`, entrypoint `websecure`, certresolver `letsencryptresolver` com DNS challenge Cloudflare).
- **Serviços da Stack `huginn-auth`:**
  - `huginn-auth_auth-api` -> Imagem local `huginn-auth-api:latest` | Domínio: `https://auth-api.huginn.tec.br` | Porta interna: `5080`
  - `huginn-auth_auth-web` -> Imagem local `huginn-auth-web:latest` | Domínio: `https://auth.huginn.tec.br` | Porta interna: `3000`
  - **PostgreSQL na rede `HuginnNet`:** Serviço `postgres_postgres` (porta `5432`, banco `huginn_mind`).

### Variáveis de Ambiente em Produção (Portainer Stack)
- **`auth-api`:**
  - `ASPNETCORE_ENVIRONMENT=Production`
  - `ConnectionStrings__HuginnBotDb=Host=postgres_postgres;Port=5432;Database=huginn_mind;Username=<USER>;Password=<PASSWORD>`
  - `Jwt__Key=<CHAVE_HEX_256_BITS_OU_MAIOR>` (gerada via `openssl rand -hex 32`)
  - `Jwt__Issuer=huginn-auth-service`
- **`auth-web`:**
  - `PORT=3000`
  - `AUTH_API_URL=https://auth-api.huginn.tec.br`

---

## 3. Modelo de Dados (`huginn_mind` - PostgreSQL)

O isolamento multi-tenant utiliza `id_empresa` como chave de partição lógica entre as empresas cadastradas:

### Tabela `tb_empresas`
- `id_empresa` (`UUID`, PK)
- `nm_empresa` (`VARCHAR`) — Razão social / nome completo (ex.: `FE/NI Consulting`)
- `nm_apelido_empresa` (`VARCHAR`) — Identificador curto usado no login (ex.: `feni`)
- `nm_cnpj_empresa` (`VARCHAR`) — CNPJ da empresa
- `is_active_empresa` (`BOOLEAN`) — Status ativo/inativo

### Tabela `tb_usuarios`
- `id_usuario` (`UUID`, PK)
- `id_empresa` (`UUID`, FK -> `tb_empresas.id_empresa`)
- `nm_usuario` (`VARCHAR`) — Nome completo do usuário (ex.: `Administrador`)
- `ds_email_usuario` (`VARCHAR`) — E-mail de login
- `ds_password_usuario` (`VARCHAR`) — Hash BCrypt da senha (`workFactor: 11`)
- `ds_role_usuario` (`VARCHAR`) — Perfil/papel de acesso (ex.: `admin`, `user`)
- `is_active_usuario` (`BOOLEAN`) — Status ativo/inativo

---

## 4. Estrutura Atual do Repositório Local

```text
huginn-multitenant-auth/
├── backend/
│   └── AuthService/
│       ├── AuthService.csproj   # TargetFramework: net9.0 (Dapper, Npgsql, BCrypt.Net-Next, JwtBearer)
│       ├── Dockerfile           # Build multi-stage com sdk:9.0 e aspnet:9.0 na porta 5080
│       └── Program.cs           # Minimal API com CORS, /health, /api/auth/dev-hash e /api/auth/login
└── frontend/
    ├── Dockerfile               # Node 20 Alpine executando CMD ["node", "server.js"] na porta 3000
    ├── server.js                # Servidor HTTP Node.js servindo arquivos estáticos e /config.js
    └── public/
        └── index.html           # Tela de login multi-tenant (Empresa, E-mail e Senha)
```

---

## 5. Marcos Concluídos e Problemas Resolvidos

1. **Autenticação GitHub no Windows:** Resolvido conflito de credenciais (`403 Permission denied to marcelocapelo`) ajustando o Windows Credential Manager para a conta `SithKplo`.
2. **Build .NET 9 & BCrypt:** Alinhado `Dockerfile` para `mcr.microsoft.com/dotnet/sdk:9.0` / `aspnet:9.0`, adicionados pacotes `Npgsql`, `Dapper`, `BCrypt.Net-Next` e `Microsoft.AspNetCore.Authentication.JwtBearer`, e corrigidas chamadas estáticas para `BCrypt.Net.BCrypt.HashPassword` e `BCrypt.Net.BCrypt.Verify` com validação explícita de valores nulos (`CS8602`).
3. **Deploy no Swarm & Traefik:** Identificado o certresolver `letsencryptresolver`, o host interno `postgres_postgres`, e movido `server.js` para a raiz de `frontend/` com rebuild `--no-cache`.
4. **Validação Ponta a Ponta:** Primeiro login validado com sucesso em `https://auth.huginn.tec.br/` retornando `Login realizado: Administrador (FE/NI Consulting)`.

---

## 6. Próximos Passos de Desenvolvimento

1. **Hardening de Segurança no Backend (`Program.cs`):**
   - Remover ou proteger a rota auxiliar `POST /api/auth/dev-hash` para não expor geração pública de hashes em produção.
   - Registrar `builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(...)` e `builder.Services.AddAuthorization()` usando `Jwt:Key` e `Jwt:Issuer`.
2. **Endpoints Protegidos por JWT (`AuthService`):**
   - Criar helper/extensão para extrair `id_empresa` e `ClaimTypes.Role` do `ClaimsPrincipal` autenticado.
   - **CRUD de Empresas (`tb_empresas`):** `GET /api/empresas`, `POST /api/empresas`, `PUT /api/empresas/{id}` (restrito a administradores globais/master).
   - **CRUD de Usuários (`tb_usuarios`):** `GET /api/usuarios`, `POST /api/usuarios`, `PUT /api/usuarios/{id}` (sempre filtrando e vinculando ao `id_empresa` do token JWT para garantir isolamento multi-tenant, gerando o hash BCrypt no cadastro/alteração de senha).
3. **Telas de Administração no Frontend (`frontend/`):**
   - Persistir o token JWT e os dados de sessão (`empresa` e `usuario`) no `localStorage`/`sessionStorage` após o login.
   - Enviar o header `Authorization: Bearer <token>` em todas as requisições autenticadas.
   - Construir o painel pós-login com navegação para **Cadastro/Listagem de Empresas** e **Cadastro/Listagem de Usuários**.
4. **Pipeline de Atualização na VPS:**
   - Após cada alteração no VS Code: `git add .` -> `git commit` -> `git push` -> na VPS (`HuginnServer`): `cd /opt/huginn-multitenant-auth && git pull` -> `docker build ...` -> `docker service update --force huginn-auth_auth-api` (e/ou `huginn-auth_auth-web`).

---

## 7. Identidade Visual do Frontend (Regra Permanente)

Todas as páginas atuais e futuras do frontend devem utilizar **fundo branco** e a paleta oficial da marca **Huginn Comunicação** (`frontend/public/assets/huginn-logo.jpg` e `huginn-hero.jpg`), definida em `frontend/public/css/styles.css`:

- **Fundo principal e superfícies:** `#ffffff` (`--bg`, `--surface`), `#f8fafc` (`--surface-alt`) e `#f1f5f9` (`--surface-subtle`).
- **Primária (Vermelho Huginn):** `#d91e2a` (`--primary`) e hover `#b91c26` (`--primary-hover`), com destaque suave `rgba(217, 30, 42, 0.08)`.
- **Tipografia / Preto institucional:** `#0f1419` (`--ink`, `--text`) e `#525b66` (`--text-muted`).
- **Bordas:** `#e5e7eb` (`--border`) e `#d1d5db` (`--border-strong`).