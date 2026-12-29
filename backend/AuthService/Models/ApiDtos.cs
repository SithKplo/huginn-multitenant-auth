using System.Text.Json.Serialization;

namespace AuthService.Models;

public sealed record HashRequest(string Password);

public sealed record LoginRequest(string? DsEmailUsuario, string? DsPasswordUsuario);

public sealed record EmpresaUpsertRequest(
    string? NmEmpresa,
    string? NmApelidoEmpresa,
    string? NmCnpjEmpresa,
    bool IsActiveEmpresa = true,
    string? DsRepositorioArquivos = null
);

public sealed record UsuarioCreateRequest(
    [property: JsonPropertyName("nm_usuario")] string? NmUsuario,
    [property: JsonPropertyName("ds_email_usuario")] string? DsEmailUsuario,
    [property: JsonPropertyName("nr_ddi_usuario")] string? NrDdiUsuario,
    [property: JsonPropertyName("nr_ddd_usuario")] string? NrDddUsuario,
    [property: JsonPropertyName("nr_telefone_movel_usuario")] string? NrTelefoneMovelUsuario,
    [property: JsonPropertyName("ds_password_usuario")] string? DsPasswordUsuario,
    [property: JsonPropertyName("ds_role_usuario")] string? DsRoleUsuario,
    [property: JsonPropertyName("is_active_usuario")] bool IsActiveUsuario = true,
    [property: JsonPropertyName("nm_apelido_empresa")] string? NmApelidoEmpresa = null,
    [property: JsonPropertyName("ids_repositorios")] IReadOnlyList<Guid>? IdsRepositorios = null
);

public sealed record UsuarioUpdateRequest(
    [property: JsonPropertyName("nm_usuario")] string? NmUsuario,
    [property: JsonPropertyName("ds_email_usuario")] string? DsEmailUsuario,
    [property: JsonPropertyName("nr_ddi_usuario")] string? NrDdiUsuario,
    [property: JsonPropertyName("nr_ddd_usuario")] string? NrDddUsuario,
    [property: JsonPropertyName("nr_telefone_movel_usuario")] string? NrTelefoneMovelUsuario,
    [property: JsonPropertyName("ds_password_usuario")] string? DsPasswordUsuario,
    [property: JsonPropertyName("ds_role_usuario")] string? DsRoleUsuario,
    [property: JsonPropertyName("is_active_usuario")] bool IsActiveUsuario = true,
    [property: JsonPropertyName("ids_repositorios")] IReadOnlyList<Guid>? IdsRepositorios = null
);

public sealed record UsuarioAuthRow(
    Guid IdUsuario,
    Guid IdEmpresa,
    string NmEmpresa,
    string NmApelidoEmpresa,
    string NmCnpjEmpresa,
    string NmUsuario,
    string DsEmailUsuario,
    string? NrDdiUsuario,
    string? NrDddUsuario,
    string? NrTelefoneMovelUsuario,
    string DsPasswordUsuario,
    string DsRoleUsuario,
    string? DsRepositorioArquivos = null
);

public sealed record EmpresaResponse(
    [property: JsonPropertyName("id_empresa")] Guid IdEmpresa,
    [property: JsonPropertyName("nm_empresa")] string NmEmpresa,
    [property: JsonPropertyName("nm_apelido_empresa")] string NmApelidoEmpresa,
    [property: JsonPropertyName("nm_cnpj_empresa")] string NmCnpjEmpresa,
    [property: JsonPropertyName("is_active_empresa")] bool IsActiveEmpresa,
    [property: JsonPropertyName("ds_repositorio_arquivos")] string? DsRepositorioArquivos = null
);

public sealed record UsuarioResponse(
    [property: JsonPropertyName("id_usuario")] Guid IdUsuario,
    [property: JsonPropertyName("id_empresa")] Guid IdEmpresa,
    [property: JsonPropertyName("nm_apelido_empresa")] string NmApelidoEmpresa,
    [property: JsonPropertyName("nm_usuario")] string NmUsuario,
    [property: JsonPropertyName("ds_email_usuario")] string DsEmailUsuario,
    [property: JsonPropertyName("nr_ddi_usuario")] string NrDdiUsuario,
    [property: JsonPropertyName("nr_ddd_usuario")] string NrDddUsuario,
    [property: JsonPropertyName("nr_telefone_movel_usuario")] string NrTelefoneMovelUsuario,
    [property: JsonPropertyName("ds_role_usuario")] string DsRoleUsuario,
    [property: JsonPropertyName("is_active_usuario")] bool IsActiveUsuario,
    [property: JsonPropertyName("ids_repositorios")] IReadOnlyList<Guid>? IdsRepositorios = null
);

public sealed record ConfiguracaoEvolutionResponse(
    [property: JsonPropertyName("id_configuracao_evolution")] Guid IdConfiguracaoEvolution,
    [property: JsonPropertyName("id_empresa")] Guid IdEmpresa,
    [property: JsonPropertyName("nm_instancia_evolution")] string NmInstanciaEvolution,
    [property: JsonPropertyName("ds_instance_id")] string? DsInstanceId,
    [property: JsonPropertyName("ds_integracao")] string DsIntegracao,
    [property: JsonPropertyName("ds_status_conexao")] string? DsStatusConexao,
    [property: JsonPropertyName("ds_token_instancia")] string? DsTokenInstancia,
    [property: JsonPropertyName("ds_qrcode_base64")] string? DsQrcodeBase64,
    [property: JsonPropertyName("ds_pairing_code")] string? DsPairingCode,
    [property: JsonPropertyName("nr_tentativas_sync")] int NrTentativasSync,
    [property: JsonPropertyName("is_ativo")] bool IsAtivo,
    [property: JsonPropertyName("dt_criacao")] DateTimeOffset DtCriacao,
    [property: JsonPropertyName("dt_atualizacao")] DateTimeOffset DtAtualizacao
);

public sealed record ConfiguracaoRepositorioUpsertRequest(
    [property: JsonPropertyName("nm_repositorio")] string? NmRepositorio,
    [property: JsonPropertyName("cd_azure_tenant_id")] string? CdAzureTenantId,
    [property: JsonPropertyName("id_azure_client")] string? IdAzureClient,
    [property: JsonPropertyName("id_azure_client_secret")] string? IdAzureClientSecret,
    [property: JsonPropertyName("id_azure_scope")] string? IdAzureScope,
    [property: JsonPropertyName("ds_sharepoint_hostname")] string? DsSharepointHostname,
    [property: JsonPropertyName("ds_sharepoint_site")] string? DsSharepointSite,
    [property: JsonPropertyName("is_ativo")] bool IsAtivo = true,
    [property: JsonPropertyName("ds_sharepoint_drive_id")] string? DsSharepointDriveId = null,
    [property: JsonPropertyName("ds_sharepoint_folder_id")] string? DsSharepointFolderId = null,
    [property: JsonPropertyName("ds_sharepoint_folder_path")] string? DsSharepointFolderPath = null
);

public sealed record ConfiguracaoRepositorioResponse(
    [property: JsonPropertyName("id_configuracao_repositorio")] Guid? IdConfiguracaoRepositorio,
    [property: JsonPropertyName("id_empresa")] Guid IdEmpresa,
    [property: JsonPropertyName("nm_repositorio")] string? NmRepositorio,
    [property: JsonPropertyName("cd_azure_tenant_id")] string? CdAzureTenantId,
    [property: JsonPropertyName("id_azure_client")] string? IdAzureClient,
    [property: JsonPropertyName("id_azure_scope")] string? IdAzureScope,
    [property: JsonPropertyName("has_azure_client_secret")] bool HasAzureClientSecret,
    [property: JsonPropertyName("ds_sharepoint_hostname")] string? DsSharepointHostname,
    [property: JsonPropertyName("ds_sharepoint_site")] string? DsSharepointSite,
    [property: JsonPropertyName("id_dify_knowledge")] string? IdDifyKnowledge,
    [property: JsonPropertyName("is_ativo")] bool IsAtivo,
    [property: JsonPropertyName("dt_criacao")] DateTimeOffset? DtCriacao,
    [property: JsonPropertyName("dt_atualizacao")] DateTimeOffset? DtAtualizacao,
    [property: JsonPropertyName("ds_sharepoint_drive_id")] string? DsSharepointDriveId = null,
    [property: JsonPropertyName("ds_sharepoint_folder_id")] string? DsSharepointFolderId = null,
    [property: JsonPropertyName("ds_sharepoint_folder_path")] string? DsSharepointFolderPath = null
);

public sealed record SharePointTokenRequest(
    [property: JsonPropertyName("id_configuracao_repositorio")] Guid? IdConfiguracaoRepositorio,
    [property: JsonPropertyName("cd_azure_tenant_id")] string? CdAzureTenantId,
    [property: JsonPropertyName("id_azure_client")] string? IdAzureClient,
    [property: JsonPropertyName("id_azure_client_secret")] string? IdAzureClientSecret,
    [property: JsonPropertyName("id_azure_scope")] string? IdAzureScope
);

public sealed record SharePointTokenResponse(
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("token_type")] string TokenType,
    [property: JsonPropertyName("expires_in")] int ExpiresIn,
    [property: JsonPropertyName("tenant_id")] string TenantId,
    [property: JsonPropertyName("scope")] string Scope
);

public sealed record UsuarioRepositorioItemResponse(
    [property: JsonPropertyName("id_configuracao_repositorio")] Guid IdConfiguracaoRepositorio,
    [property: JsonPropertyName("id_empresa")] Guid IdEmpresa,
    [property: JsonPropertyName("nm_repositorio")] string? NmRepositorio,
    [property: JsonPropertyName("ds_sharepoint_folder_path")] string? DsSharepointFolderPath,
    [property: JsonPropertyName("id_dify_knowledge")] string? IdDifyKnowledge,
    [property: JsonPropertyName("is_ativo")] bool IsAtivo,
    [property: JsonPropertyName("vinculado")] bool Vinculado,
    [property: JsonPropertyName("dt_vinculo")] DateTimeOffset? DtVinculo
);

public sealed record UsuarioRepositoriosSyncRequest(
    [property: JsonPropertyName("ids_repositorios")] List<Guid>? IdsRepositorios
);

public sealed record AgendamentoCargaUpsertRequest(
    [property: JsonPropertyName("id_configuracao_repositorio")] Guid IdConfiguracaoRepositorio,
    [property: JsonPropertyName("nm_agendamento")] string? NmAgendamento,
    [property: JsonPropertyName("ds_tipo_recorrencia")] string DsTipoRecorrencia = "nao_repete",
    [property: JsonPropertyName("ds_expressao_cron")] string? DsExpressaoCron = null,
    [property: JsonPropertyName("nr_intervalo")] int NrIntervalo = 1,
    [property: JsonPropertyName("nr_minuto_hora")] short? NrMinutoHora = null,
    [property: JsonPropertyName("nr_dia_semana")] short? NrDiaSemana = null,
    [property: JsonPropertyName("nr_dia_mes")] short? NrDiaMes = null,
    [property: JsonPropertyName("nr_mes_ano")] short? NrMesAno = null,
    [property: JsonPropertyName("ds_modo_recorrencia_mensal")] string? DsModoRecorrenciaMensal = null,
    [property: JsonPropertyName("dt_inicio_execucao")] string? DtInicioExecucao = null,
    [property: JsonPropertyName("tm_horario_execucao")] string? TmHorarioExecucao = null,
    [property: JsonPropertyName("ds_timezone")] string DsTimezone = "America/Sao_Paulo",
    [property: JsonPropertyName("ds_modo_carga")] string DsModoCarga = "incremental",
    [property: JsonPropertyName("is_ativo")] bool IsAtivo = true
);

public sealed record AgendamentoCargaResponse(
    [property: JsonPropertyName("id_agendamento_carga")] Guid IdAgendamentoCarga,
    [property: JsonPropertyName("id_empresa")] Guid IdEmpresa,
    [property: JsonPropertyName("id_configuracao_repositorio")] Guid IdConfiguracaoRepositorio,
    [property: JsonPropertyName("nm_repositorio")] string? NmRepositorio,
    [property: JsonPropertyName("nm_agendamento")] string NmAgendamento,
    [property: JsonPropertyName("ds_tipo_recorrencia")] string DsTipoRecorrencia,
    [property: JsonPropertyName("ds_expressao_cron")] string? DsExpressaoCron,
    [property: JsonPropertyName("nr_intervalo")] int NrIntervalo,
    [property: JsonPropertyName("nr_minuto_hora")] short? NrMinutoHora,
    [property: JsonPropertyName("nr_dia_semana")] short? NrDiaSemana,
    [property: JsonPropertyName("nr_dia_mes")] short? NrDiaMes,
    [property: JsonPropertyName("nr_mes_ano")] short? NrMesAno,
    [property: JsonPropertyName("ds_modo_recorrencia_mensal")] string? DsModoRecorrenciaMensal,
    [property: JsonPropertyName("dt_inicio_execucao")] DateTimeOffset? DtInicioExecucao,
    [property: JsonPropertyName("tm_horario_execucao")] string? TmHorarioExecucao,
    [property: JsonPropertyName("ds_timezone")] string DsTimezone,
    [property: JsonPropertyName("ds_modo_carga")] string DsModoCarga,
    [property: JsonPropertyName("ds_status_ultima_execucao")] string? DsStatusUltimaExecucao,
    [property: JsonPropertyName("dt_ultima_execucao")] DateTimeOffset? DtUltimaExecucao,
    [property: JsonPropertyName("dt_proxima_execucao")] DateTimeOffset? DtProximaExecucao,
    [property: JsonPropertyName("ds_ultimo_erro")] string? DsUltimoErro,
    [property: JsonPropertyName("nr_tentativas_falha")] int NrTentativasFalha,
    [property: JsonPropertyName("is_ativo")] bool IsAtivo,
    [property: JsonPropertyName("dt_criacao")] DateTimeOffset DtCriacao,
    [property: JsonPropertyName("dt_atualizacao")] DateTimeOffset DtAtualizacao
);