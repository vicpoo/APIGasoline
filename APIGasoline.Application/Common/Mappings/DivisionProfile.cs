using APIGasoline.Application.Features.Divisiones.DTOs;
using APIGasoline.Domain.Entities;
using AutoMapper;

namespace APIGasoline.Application.Common.Mappings;

internal sealed class DivisionProfile : Profile
{
    public DivisionProfile()
    {
        CreateMap<Division, DivisionDto>();
    }
}
