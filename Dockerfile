# ============================================================
#  APIGasoline - Imagen de la API (.NET 10)
#  Build:  docker build -t apigasoline-api .
#  Escucha en el puerto 8080 dentro del contenedor.
# ============================================================

# ---------- Etapa 1: compilar ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Primero solo los .csproj para aprovechar la caché del "restore"
COPY APIGasoline/APIGasoline.csproj                               APIGasoline/
COPY APIGasoline.Application/APIGasoline.Application.csproj       APIGasoline.Application/
COPY APIGasoline.Domain/APIGasoline.Domain.csproj                 APIGasoline.Domain/
COPY APIGasoline.Infrastructure/APIGasoline.Infrastructure.csproj APIGasoline.Infrastructure/
RUN dotnet restore APIGasoline/APIGasoline.csproj

# Ahora el código y publicar
COPY APIGasoline/                APIGasoline/
COPY APIGasoline.Application/    APIGasoline.Application/
COPY APIGasoline.Domain/         APIGasoline.Domain/
COPY APIGasoline.Infrastructure/ APIGasoline.Infrastructure/
RUN dotnet publish APIGasoline/APIGasoline.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- Etapa 2: ejecutar ----------
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

# Versión de la imagen (la pone el CI o "docker build --build-arg VERSION=..."); solo informativa
ARG VERSION=dev
LABEL org.opencontainers.image.title="APIGasoline" \
      org.opencontainers.image.version="${VERSION}"

# TZ solo da la hora de México a los logs: desde H-09 la API guarda y compara en UTC y no depende de la zona.
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    TZ=America/Mexico_City \
    Sesiones__DirectorioLlaves=/app/llaves

COPY --from=build /app/publish .

# H-35: la API no corre como root. APP_UID (1654) es el usuario sin privilegios que traen las imágenes de .NET.
# /app/llaves guarda las llaves de Data Protection (refresh cifrado, H-02); en producción va en un volumen.
RUN mkdir -p /app/llaves && chown "$APP_UID" /app/llaves
USER $APP_UID

EXPOSE 8080

# H-35: /salud responde 200 solo si la API alcanza su base de datos. La imagen no trae curl ni wget:
# bash abre el socket y lee la línea de estado. Sin encabezado Host (HTTP/1.0), AllowedHosts lo acepta.
HEALTHCHECK --interval=30s --timeout=5s --start-period=60s --retries=3 \
    CMD ["bash", "-c", "exec 3<>/dev/tcp/127.0.0.1/8080 && printf 'GET /salud HTTP/1.0\\r\\n\\r\\n' >&3 && head -n 1 <&3 | grep -q ' 200 '"]

ENTRYPOINT ["dotnet", "APIGasoline.dll"]
