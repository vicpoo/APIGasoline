using APIGasoline.Application.Features.Usuarios.Queries;
using APIGasoline.Application.Tests.EnMemoria;
using APIGasoline.Domain.Common;
using APIGasoline.Domain.Entities;

namespace APIGasoline.Application.Tests.Features.Usuarios;

/// <summary>H-24: los catálogos paginan; sin ?tamanoPagina= devuelven hasta 200 para no cortar a las apps.</summary>
public class ListadosPaginadosTests
{
    [Fact]
    public async Task El_listado_de_usuarios_pagina_y_cuenta_el_total()
    {
        var uow = new UnidadDeTrabajoEnMemoria();
        for (var i = 1; i <= 5; i++)
            uow.Usuarios[Id(i)] = Usuario.Crear($"usuario{i}@ejemplo.com", "hash-que-no-debe-salir");

        var pagina = await new GetUsuariosQueryHandler(uow).Handle(new GetUsuariosQuery(Pagina: 2, TamanoPagina: 2), CancellationToken.None);

        Assert.Equal(5, pagina.Total);
        Assert.Equal(2, pagina.Elementos.Count);
        Assert.Equal(2, pagina.Paginacion.Pagina);
    }

    [Theory]
    [InlineData(null, Paginacion.TamanoMaximo)]
    [InlineData(20, 20)]
    [InlineData(5000, Paginacion.TamanoMaximo)]
    public void Los_catalogos_sin_tamano_devuelven_el_maximo(int? pedido, int esperado)
        => Assert.Equal(esperado, Paginacion.Catalogo(null, pedido).TamanoPagina);

    [Fact]
    public void Los_historiales_siguen_con_50_por_defecto()
        => Assert.Equal(Paginacion.TamanoPorDefecto, new Paginacion().TamanoPagina);
}
