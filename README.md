# UrlShortener (MVP)

Acortador de URLs en .NET 8 con Clean Architecture, SQL Server y Redis.

## Estructura

```
src/
  UrlShortener.Domain          Entidad ShortUrl, Base62 y ShortCodeEncoder (sin dependencias)
  UrlShortener.Application     Casos de uso, validaciones, contratos (repositorio, caché, generador de IDs)
  UrlShortener.Infrastructure  EF Core + SQL Server, generador de IDs por bloques, caché Redis
  UrlShortener.Api             Minimal API, rate limiting, Swagger, health check
tests/
  UrlShortener.UnitTests       Pruebas de dominio y casos de uso con fakes en memoria
```

## Levantar todo con Docker

```bash
docker compose up --build
```

- API y redirecciones: http://localhost:8080
- Swagger: http://localhost:8080/swagger
- Health: http://localhost:8080/health

## Correr el API desde Visual Studio / Rider / dotnet run

Levanta solo la infraestructura y corre el API local:

```bash
docker compose up -d sqlserver redis
dotnet run --project src/UrlShortener.Api
```

## Pruebas

```bash
dotnet test
```

## Endpoints

| Método | Ruta | Descripción |
|---|---|---|
| POST | `/api/v1/urls` | Crea un link. Body: `longUrl`, `alias` opcional, `expiresAt` opcional. Límite de 20/min por IP |
| GET | `/{code}` | Redirige con 302. 404 si no existe, 410 si expiró |
| GET | `/health` | Health check |

Ejemplos listos en `src/UrlShortener.Api/requests.http`.

## Decisiones de diseño

- **IDs por bloques**: una `SEQUENCE` de SQL Server que avanza de 1000 en 1000. Cada instancia del API
  reserva un bloque y lo reparte en memoria, así que solo va a la base una vez cada 1000 links.
- **Códigos no secuenciales**: el ID pasa por una permutación afín módulo 62^7 antes de codificarse en base62,
  así los links consecutivos no se pueden adivinar. Es ofuscación, no criptografía.
- **Collation BIN2** en la columna `Code`: SQL Server por defecto no distingue mayúsculas y en base62 sí importan.
- **Cache-aside con Redis**: si Redis se cae, el sistema sigue funcionando contra SQL.
- **302 en vez de 301**: para no perder visibilidad de los clics cuando se agregue analítica.
- **EnsureCreated** para el MVP. Antes de producción, cambiar a migraciones de EF Core.

## Siguientes pasos

1. Migraciones de EF Core en lugar de `EnsureCreated`
2. Registro de clics asíncrono (Channel en memoria → luego SQS/Kafka) y endpoint de estadísticas
3. Autenticación con API keys y links por usuario
4. Verificación de URLs contra Google Safe Browsing
5. Pruebas de integración con Testcontainers
