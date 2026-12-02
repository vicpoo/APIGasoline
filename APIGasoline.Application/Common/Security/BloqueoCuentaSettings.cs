namespace APIGasoline.Application.Common.Security;

/// <summary>
/// Sección "LimiteAuth:Cuenta" (H-15): pausa progresiva por cuenta tras contraseñas incorrectas. Complementa
/// el límite por IP: un atacante con muchas IPs ya no puede probar contraseñas sin freno contra un correo.
/// Tras <see cref="FallosAntesDePausa"/> fallos seguidos, la cuenta se pausa <see cref="PausaInicialSegundos"/>
/// y cada fallo extra duplica la pausa hasta <see cref="PausaMaximaMinutos"/>. Un login correcto la reinicia.
/// </summary>
public sealed class BloqueoCuentaSettings
{
    public const string SectionName = "LimiteAuth:Cuenta";

    public bool Habilitado { get; set; } = true;

    public int FallosAntesDePausa { get; set; } = 5;

    public int PausaInicialSegundos { get; set; } = 30;

    public int PausaMaximaMinutos { get; set; } = 15;

    /// <summary>Después de este tiempo sin intentos, el contador de fallos vuelve a cero.</summary>
    public int OlvidarFallosTrasMinutos { get; set; } = 60;

    public void Validar()
    {
        if (FallosAntesDePausa is < 1 or > 100)
            throw new InvalidOperationException("LimiteAuth:Cuenta:FallosAntesDePausa debe estar entre 1 y 100.");

        if (PausaInicialSegundos is < 1 or > 3600)
            throw new InvalidOperationException("LimiteAuth:Cuenta:PausaInicialSegundos debe estar entre 1 y 3600.");

        if (PausaMaximaMinutos < 1 || PausaMaximaMinutos * 60 < PausaInicialSegundos)
            throw new InvalidOperationException("LimiteAuth:Cuenta:PausaMaximaMinutos debe ser al menos la pausa inicial.");

        if (OlvidarFallosTrasMinutos < 1)
            throw new InvalidOperationException("LimiteAuth:Cuenta:OlvidarFallosTrasMinutos debe ser mayor a cero.");
    }

    /// <summary>Pausa que corresponde al fallo número <paramref name="fallos"/> (cero si aún no toca).</summary>
    public TimeSpan PausaPara(int fallos)
    {
        if (!Habilitado || fallos < FallosAntesDePausa)
            return TimeSpan.Zero;

        var duplicaciones = Math.Min(fallos - FallosAntesDePausa, 20);
        var segundos = PausaInicialSegundos * Math.Pow(2, duplicaciones);
        return TimeSpan.FromSeconds(Math.Min(segundos, PausaMaximaMinutos * 60d));
    }
}
