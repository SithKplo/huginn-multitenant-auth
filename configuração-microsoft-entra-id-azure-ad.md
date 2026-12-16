# 1. Configuração Microsoft Entra ID (Azure AD)

1. Acesse o **Microsoft Entra admin center** -> **Applications** -> **App registrations** -> **New registration**.
2. Dê um nome (ex.: `base_docs_comercial`), mantenha **Accounts in this organizational directory only** e conclua.
3. Anote o **Application (client) ID** e o **Directory (tenant) ID**.
4. Vá em **Certificates & secrets** -> **New client secret** e copie o **Value** (não o *Secret ID*).
5. Vá em **API permissions** -> **Add a permission** -> **Microsoft Graph** -> **Application permissions** (não *Delegated*, pois rodará em background via n8n):
   * Adicione `Sites.Read.All` (ou `Sites.Selected` se for restringir a sites específicos).
6. Clique em **Grant admin consent for \[sua organização\]**.