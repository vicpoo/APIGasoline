using APIGasoline.Application.Features.Corporativos.DTOs;
using APIGasoline.Domain.Entities;
using AutoMapper;

namespace APIGasoline.Application.Common.Mappings;

internal sealed class CorporativoProfile : Profile
{
    public CorporativoProfile()
    {
        CreateMap<Corporativo, CorporativoDto>();
        CreateMap<CorporativoDivision, CorporativoDivisionDto>();
    }
}
