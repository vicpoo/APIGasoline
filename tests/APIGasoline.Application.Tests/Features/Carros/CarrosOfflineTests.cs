using APIGasoline.Application.Common.Exceptions;
using APIGasoline.Application.Features.Carros.Commands;
using APIGasoline.Application.Features.Carros.DTOs;
using APIGasoline.Application.Tests.EnMemoria;
using APIGasoline.Application.Tests.Features.Auth;
using APIGasoline.Domain.Entities;
using APIGasoline.Domain.Enums;

namespace APIGasoline.Application.Tests.Features.Carros;

/// <summary>
/// H-06: crear un carro con el UUID del teléfono es idempotente. H-10: editar un carro con el odómetro de una
/// copia vieja no lo regresa ni rechaza toda la edición.
/// </summary>
public class CarrosOfflineTests
{
    private static readonly DateTime Ahora = new(2026, 11, 20, 10, 0, 0);

    private readonly UnidadDeTrabajoEnMemoria _uow = new();
    private readonly RelojFijo _reloj = new(Ahora);
    private readonly Empresa _empresa = Empresa.Crear("Empresa de prueba");

    public CarrosOfflineTests()
    {
        _uow.Empresas.Empresas.Add(_empresa);
    }

    [Fact]
    public async Task Crear_dos_veces_con_el_mismo_id_regresa_el_mismo_carro()
    {
        var primera = await Crear("dfg-123-a", Id(55));
        var reintento = await Crear("DFG-123-A", Id(55));

        Assert.Equal(Id(55), primera.CarroId);
        Assert.Equal(primera.CarroId, reintento.CarroId);
        Assert.Single(_uow.Carros.Carros);
        Assert.Equal(1, _uow.Guardados);
    }

    [Fact]
    public async Task Crear_con_un_id_que_ya_es_de_otro_carro_es_409_ID_DUPLICADO()
    {
        await Crear("DFG-123-A", Id(55));

        var ex = await Assert.ThrowsAsync<ConflictException>(() => Crear("XYZ-999-B", Id(55)));

        Assert.Equal(CodigosConflicto.IdDuplicado, ex.Codigo);
    }

    [Fact]
    public async Task Placas_repetidas_con_otro_id_es_409_PLACAS_DUPLICADAS_con_el_carro_que_las_tiene()
    {
        var existente = await Crear("DFG-123-A", Id(55));

        var ex = await Assert.ThrowsAsync<ConflictException>(() => Crear("DFG-123-A", Id(56)));

        Assert.Equal(CodigosConflicto.PlacasDuplicadas, ex.Codigo);
        Assert.Equal(existente.CarroId, ex.Datos!["carroId"]);
    }

    [Fact]
    public async Task Editar_con_un_kilometraje_menor_conserva_el_actual_y_aplica_lo_demas()
    {
        var carro = await Crear("DFG-123-A", Id(55));
        _uow.Carros.Carros[0].AvanzarKilometraje(15300m); // un viaje cerró mientras tanto

        var editado = await new UpdateCarroCommandHandler(_uow, MapeadorReal.Crear(), new AlmacenamientoEnMemoria(), _reloj)
            .Handle(new UpdateCarroCommand(carro.CarroId, _empresa.EmpresaId, "Nissan", "NP300", 2023, "Rojo", "DFG-123-A", 80m, 15000m,
                FechaEdicion: Ahora.AddMinutes(1)), CancellationToken.None);

        Assert.Equal("Rojo", editado.Color);
        Assert.Equal(15300m, editado.KilometrajeActual);
    }

    private Task<CarroDto> Crear(string placas, Guid carroId)
        => new CreateCarroCommandHandler(_uow, MapeadorReal.Crear(), _reloj, new AlmacenamientoEnMemoria())
            .Handle(new CreateCarroCommand(_empresa.EmpresaId, "Nissan", "NP300", 2023, "Blanco", placas, 80m, 15000m,
                EstadoCarro.Disponible, CarroId: carroId), CancellationToken.None);
}
