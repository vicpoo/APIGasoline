using APIGasoline.Application.Features.Dispositivos.DTOs;
using APIGasoline.Domain.Entities;
using AutoMapper;

namespace APIGasoline.Application.Common.Mappings;

internal sealed class DispositivoProfile : Profile
{
    public DispositivoProfile()
    {
        CreateMap<DispositivoEmpleado, DispositivoDto>();
    }
}
