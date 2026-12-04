# Riesgos aceptados

Hallazgos de las revisiones de seguridad que **no se corrigen por ahora**, con el motivo y cuándo se vuelven a revisar.
Aceptar un riesgo no lo cierra: si cambia la condición que lo justifica, se reabre.

| ID | Riesgo | Severidad | Aceptado el | Revisar |
|---|---|---|---|---|
| A004 | La API y MinIO se sirven sin HTTPS | P2 | 2026-11-19 | En cuanto haya dominio y certificado, antes de operar con una segunda empresa real, y antes de que el refresh token o las fotos de identidad pasen por una red que no controlemos |
| A006 | El correo es único en toda la BD | P3 | 2026-11-19 | Si se agrega login por empresa |
| N006 | `GetAsignacionesQuery` no pagina | P3 | 2026-11-19 | Si una empresa pasa de ~300 carros o empleados |
| H-35f | SQL Server con `TrustServerCertificate=True` y MinIO sin TLS en la red interna | P3 | 2026-12-02 | Junto con A004, o si la BD o MinIO salen de la red interna de Docker |
| H-36 | AutoMapper 15 y MediatR con licencia comercial | P3 | 2026-12-02 | Al confirmar la facturación del cliente, y antes de subir AutoMapper o MediatR de versión mayor |

## A004: sin HTTPS

**Qué pasa:** el despliegue en EC2 publica la API en el puerto 80 y MinIO en el 9000, sin TLS. Viajan en claro las contraseñas del login, los tokens de acceso y refresh, y las URLs prefirmadas de fotos (válidas 60 minutos sin autenticación).

**Por qué se acepta por ahora:** no hay dominio ni certificado disponibles en este momento. Hoy el sistema opera con una sola empresa en fase de pruebas.

**Mitigaciones vigentes:**

- Tokens de acceso de 15 minutos; los privilegios se vuelven a leer cada 30 segundos.
- URLs de fotos con caducidad de 60 minutos y llaves que salen de la BD, nunca del cliente.
- Límite de 30 intentos de login por minuto por IP (`LimiteAuth:LoginPorMinuto`; subió de 10 a 30 en H-15 por los operadores que comparten red). Como no hay proxy delante, la IP es la del cliente real.
- Pausa progresiva por cuenta (H-15, `LimiteAuth:Cuenta`): tras 5 contraseñas incorrectas seguidas la cuenta se pausa 30 s, y cada fallo extra duplica la pausa hasta 15 min. Un atacante con muchas IPs ya no puede probar contraseñas sin freno contra un correo.
- Refresh token de un solo uso con detección de reuso: fuera de la gracia de 30 s, un refresh repetido cierra la sesión.
- `MINIO_PUBLIC_ENDPOINT` y `ALLOWED_HOSTS` fijos en el `.env` del servidor (A003).

**Para cerrarlo:**

1. Dominio apuntando a la IP elástica de EC2.
2. Proxy con TLS (Caddy o nginx en `docker-compose.prod.yml`) delante de la API y de MinIO.
3. `UseForwardedHeaders` en `Program.cs` con el proxy como único conocido, para que el límite de login siga siendo por IP.
4. `Minio__UseSsl: "true"` o MinIO detrás del mismo proxy; `MINIO_PUBLIC_ENDPOINT` y `ALLOWED_HOSTS` con el dominio.
5. App móvil: `BASE_URL` con `https://` y quitar `usesCleartextTraffic` del `AndroidManifest.xml`.
6. Revisar en el mismo paso H-35f (TLS interno de SQL Server y MinIO).

**Cuándo se reabre:** en cuanto haya dominio y certificado; antes de operar con una segunda empresa real; o antes de que el refresh token (30 días) o las fotos de licencia y comprobantes pasen por una red que no controlemos (por ejemplo, Wi-Fi pública o la red de un tercero), aunque siga siendo una sola empresa.

## H-35f: TLS interno de SQL Server y MinIO

**Qué pasa:** las cadenas de conexión usan `TrustServerCertificate=True` (la API acepta el certificado autofirmado de SQL Server sin validarlo) y MinIO atiende por HTTP.

**Por qué se acepta:** SQL Server solo es accesible por la red interna de Docker y por `127.0.0.1` del servidor; nadie de fuera llega a esa conexión. Mientras la API y las URLs de MinIO viajen por HTTP público (A004), cifrar solo el tramo interno no protege nada relevante.

**Para cerrarlo:** con A004. Certificado para SQL Server (o el del proxy) y `TrustServerCertificate=False`; MinIO detrás del proxy con TLS o con `Minio__UseSsl` y `Minio__PublicUseSsl`.

**Cuándo se reabre:** junto con A004, o si la base de datos o MinIO se mueven fuera de la red interna de Docker (otra máquina, un servicio administrado, un puerto publicado).

## H-36: licencias de AutoMapper y MediatR

**Qué pasa:** AutoMapper 15 y MediatR 13 en adelante se distribuyen con licencia comercial de Lucky Penny Software. La versión libre de AutoMapper (14.x) tiene una vulnerabilidad alta (GHSA-rvv3-g6hj-g44x, DoS por recursión) que no se va a parchar, así que no es opción volver a ella.

**Estado actual:**

- **AutoMapper 15.1.4**, que corrige GHSA-rvv3-g6hj-g44x, GHSA-6vhm-j9h7-f9gh y GHSA-gpwp-5797-mjff. Sin llave solo escribe un aviso en el log; la llave se pone en `AUTOMAPPER_LICENSE_KEY`.
- **MediatR 12.5.0**, la última versión con licencia abierta (Apache 2.0). Va fijada con `[12.5.0]` en `APIGasoline.Application.csproj` y Dependabot ignora la 13 en adelante.

**Por qué se acepta:** las dos bibliotecas se usan en toda la capa Application y reemplazarlas no aporta nada al producto. Lucky Penny ofrece una licencia Community gratuita para organizaciones con menos de 5 000 000 USD de facturación anual. Para trabajo hecho para un cliente, aplica solo si el cliente también califica.

**Pendiente:** confirmar la facturación anual del grupo corporativo.

- Si califica: registrar la licencia Community en https://luckypennysoftware.com/community y configurar `AUTOMAPPER_LICENSE_KEY` en el `.env` del servidor.
- Si no califica: comprar la licencia de AutoMapper o reemplazarlo por Mapperly (gratis, genera el mapeo al compilar).

**Cuándo se reabre:** al tener la respuesta sobre la facturación, o si hace falta una versión mayor de AutoMapper o MediatR (por ejemplo, una corrección de seguridad que solo salga en la 13 de MediatR).

## A006: correo único global

**Qué pasa:** `uq_usuario_email` es único en toda la base. Un administrador de la empresa A que intente crear un usuario con un correo de la empresa B recibe 409, lo que confirma que ese correo existe en otro lado (el mensaje no dice dónde).

**Por qué se acepta:** el inicio de sesión es solo con correo y contraseña. Si el correo se repitiera entre empresas, el login no sabría a qué cuenta entrar. Volverlo único por empresa obligaría a pedir la empresa al iniciar sesión, lo que cambia la app y la experiencia de todos los usuarios.

**Lo que sí se corrigió de A006:** las placas son únicas por empresa (migración `PlacasUnicasPorEmpresa`) y el mensaje de dispositivo ya no dice "de otra empresa".

## N006: asignaciones sin paginar

**Qué pasa:** `GetAsignacionesQuery` carga en una sola respuesta todos los carros, empleados, solicitudes aprobadas y viajes en curso de la empresa.

**Por qué se acepta:** el volumen depende del tamaño de la flota de una empresa, no del historial, y la pantalla necesita la vista completa para asignar. Son 4 consultas sin N+1.

**Cuándo se reabre:** si una empresa pasa de unos 300 carros o empleados, o si el tiempo de respuesta de `GET /api/asignaciones` pasa de 1 segundo.
