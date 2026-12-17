using Microsoft.AspNetCore.DataProtection;

namespace AuthService.Services;

public sealed class AzureSecretProtector
{
    private readonly IDataProtector _protector;

    public AzureSecretProtector(IDataProtectionProvider dataProtectionProvider)
    {
        _protector = dataProtectionProvider.CreateProtector("Huginn.Repositorio.AzureClientSecret.v1");
    }

    public string? Protect(string? plainText)
    {
        if (string.IsNullOrWhiteSpace(plainText))
            return null;

        return _protector.Protect(plainText.Trim());
    }

    public string? Unprotect(string? protectedText)
    {
        if (string.IsNullOrWhiteSpace(protectedText))
            return null;

        return _protector.Unprotect(protectedText);
    }
}