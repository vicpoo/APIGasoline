using APIGasoline.Application.Features.Auth.Common;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Application.Tests.Features.Auth;

/// <summary>H-16: el origen de la auditoría sale de la plataforma con la que se abrió la sesión.</summary>
public class OrigenSesionTests
{
    [Theory]
    [InlineData(PlataformaDispositivo.Android, OrigenAuditoria.Movil)]
    [InlineData(PlataformaDispositivo.Ios, OrigenAuditoria.Movil)]
    [InlineData(PlataformaDispositivo.Web, OrigenAuditoria.Web)]
    public void La_plataforma_del_login_decide_el_origen(PlataformaDispositivo plataforma, OrigenAuditoria esperado)
        => Assert.Equal(esperado, EmisionTokens.OrigenDe(plataforma));

    [Fact]
    public void Sin_plataforma_el_token_no_lleva_origen()
        => Assert.Null(EmisionTokens.OrigenDe(null));
}
