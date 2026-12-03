using APIGasoline.Application.Common.Interfaces;
using APIGasoline.Application.Common.Security;
using Microsoft.Extensions.Caching.Memory;

namespace APIGasoline.Infrastructure.Security;

/// <summary>
/// H-15: contraseñas incorrectas por correo, en memoria (la API corre en una sola instancia). Un reinicio
/// borra las pausas: es un freno contra fuerza bruta, no un bloqueo permanente de la cuenta.
/// </summary>
internal sealed class IntentosLoginEnMemoria : IIntentosLogin
{
    private const string Prefijo = "login-fallos:";

    private readonly IMemoryCache _cache;
    private readonly BloqueoCuentaSettings _settings;
    private readonly IDateTimeProvider _reloj;
    private readonly object _candado = new();

    public IntentosLoginEnMemoria(IMemoryCache cache, BloqueoCuentaSettings settings, IDateTimeProvider reloj)
    {
        _cache = cache;
        _settings = settings;
        _reloj = reloj;
    }

    public TimeSpan? PausaRestante(string email)
    {
        if (!_settings.Habilitado || !_cache.TryGetValue(Llave(email), out Registro? registro) || registro!.PausaHasta is not { } hasta)
            return null;

        var restante = hasta - _reloj.UtcNow;
        return restante > TimeSpan.Zero ? restante : null;
    }

    public void RegistrarFallo(string email)
    {
        if (!_settings.Habilitado)
            return;

        lock (_candado)
        {
            var anterior = _cache.TryGetValue(Llave(email), out Registro? registro) ? registro!.Fallos : 0;
            var fallos = anterior + 1;
            var pausa = _settings.PausaPara(fallos);

            _cache.Set(
                Llave(email),
                new Registro(fallos, pausa > TimeSpan.Zero ? _reloj.UtcNow + pausa : null),
                new MemoryCacheEntryOptions
                {
                    SlidingExpiration = TimeSpan.FromMinutes(_settings.OlvidarFallosTrasMinutos),
                    Size = 1
                });
        }
    }

    public void RegistrarExito(string email) => _cache.Remove(Llave(email));

    private static string Llave(string email) => Prefijo + email.Trim().ToLowerInvariant();

    private sealed record Registro(int Fallos, DateTime? PausaHasta);
}
