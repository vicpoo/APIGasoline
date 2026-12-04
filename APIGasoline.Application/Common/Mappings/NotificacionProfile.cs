using APIGasoline.Application.Features.Notificaciones.DTOs;
using APIGasoline.Domain.Entities;
using AutoMapper;

namespace APIGasoline.Application.Common.Mappings;

internal sealed class NotificacionProfile : Profile
{
    public NotificacionProfile()
    {
        CreateMap<Notificacion, NotificacionDto>();
    }
}
