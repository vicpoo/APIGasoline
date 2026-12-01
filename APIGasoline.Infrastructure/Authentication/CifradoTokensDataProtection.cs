using System.Security.Cryptography;
using APIGasoline.Application.Common.Interfaces;
using Microsoft.AspNetCore.DataProtection;

namespace APIGasoline.Infrastructure.Authentication;

/// <summary>
/// <see cref="ICifradoTokens"/> con ASP.NET Core Data Protection (AES-256-CBC + HMAC-SHA256, llaves que rotan).
/// Si las llaves no se conservan entre reinicios (Sesiones:DirectorioLlaves sin configurar), un token cifrado
/// antes del reinicio ya no se descifra: el reintento responde 401 SESION_YA_RENOVADA, como antes de H-02.
/// </summary>
internal sealed class CifradoTokensDataProtection : ICifradoTokens
{
    /// <summary>Propósito del cifrado: un texto cifrado para otro propósito no se puede descifrar aquí.</summary>
    private const string Proposito = "APIGasoline.Sesiones.RefreshVigente.v1";

    private readonly IDataProtector _protector;

    public CifradoTokensDataProtection(IDataProtectionProvider proveedor)
    {
        _protector = proveedor.CreateProtector(Proposito);
    }

    public string Cifrar(string token) => _protector.Protect(token);

    public string? Descifrar(string tokenCifrado)
    {
        try
        {
            return _protector.Unprotect(tokenCifrado);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
