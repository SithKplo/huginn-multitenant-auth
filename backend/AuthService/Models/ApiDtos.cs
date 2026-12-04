using System.Text.Json.Serialization;

namespace AuthService.Models;

public sealed record HashRequest(string Password);

public sealed record LoginRequest(string? DsEmailUsuario, string? DsPasswordUsuario);

public sealed record EmpresaUpsertRequest(
    string? NmEmpresa,
    string? NmApelidoEmpresa,
    string? NmCnpjEmpresa,
    bool IsActiveEmpresa = true
);

public sealed record UsuarioCreateRequest(
    string? NmUsuario,
    string? DsEmailUsuario,
    string? DsPasswordUsuario,
    string? DsRoleUsuario,
    bool IsActiveUsuario = true
);

public sealed record UsuarioUpdateRequest(
    string? NmUsuario,
    string? DsEmailUsuario,
    string? DsPasswordUsuario,
    string? DsRoleUsuario,
    bool IsActiveUsuario = true
);

public sealed record UsuarioAuthRow(
    Guid IdUsuario,
    Guid IdEmpresa,
    string NmEmpresa,
    string NmApelidoEmpresa,
    string NmCnpjEmpresa,
    string NmUsuario,
    string DsEmailUsuario,
    string DsPasswordUsuario,
    string DsRoleUsuario
);

public sealed record EmpresaResponse(
    [property: JsonPropertyName("id_empresa")] Guid IdEmpresa,
    [property: JsonPropertyName("nm_empresa")] string NmEmpresa,
    [property: JsonPropertyName("nm_apelido_empresa")] string NmApelidoEmpresa,
    [property: JsonPropertyName("nm_cnpj_empresa")] string NmCnpjEmpresa,
    [property: JsonPropertyName("is_active_empresa")] bool IsActiveEmpresa
);

public sealed record UsuarioResponse(
    [property: JsonPropertyName("id_usuario")] Guid IdUsuario,
    [property: JsonPropertyName("id_empresa")] Guid IdEmpresa,
    [property: JsonPropertyName("nm_apelido_empresa")] string NmApelidoEmpresa,
    [property: JsonPropertyName("nm_usuario")] string NmUsuario,
    [property: JsonPropertyName("ds_email_usuario")] string DsEmailUsuario,
    [property: JsonPropertyName("ds_role_usuario")] string DsRoleUsuario,
    [property: JsonPropertyName("is_active_usuario")] bool IsActiveUsuario
);
