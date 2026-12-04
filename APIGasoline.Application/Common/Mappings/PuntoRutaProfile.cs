using APIGasoline.Application.Features.PuntosRuta.DTOs;
using APIGasoline.Domain.Entities;
using AutoMapper;

namespace APIGasoline.Application.Common.Mappings;

internal sealed class PuntoRutaProfile : Profile
{
    public PuntoRutaProfile()
    {
        CreateMap<PuntoRuta, PuntoRutaDto>();
    }
}
