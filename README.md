# UrlShortener (MVP)

![CI](https://github.com/dme2002/url-shortener/actions/workflows/ci.yml/badge.svg)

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
| GET | `/{code}` | Redirige con 302 y registra el clic. 404 si no existe, 410 si expiró |
| GET | `/api/v1/urls/{code}/stats?days=30` | Total de clics, último clic, clics por día (UTC) y top 10 de referers |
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
- **Clics asíncronos**: la redirección solo encola el clic en un `Channel` acotado en memoria (10,000) y responde.
  Un `BackgroundService` vacía la cola cada 2 segundos y guarda en lotes de hasta 500.
  Si la cola se llena se descartan clics antes que frenar redirecciones. Si el proceso muere de golpe
  se pierden como máximo unos segundos de clics; para eso más adelante va SQS o Kafka.
- **Solo el host del referer**: se guarda `www.facebook.com` y no la URL completa, que puede traer datos personales.
- **EnsureCreated** para el MVP. Antes de producción, cambiar a migraciones de EF Core.

## Siguientes pasos

1. Migraciones de EF Core en lugar de `EnsureCreated`
2. Cola de clics durable con SQS o Kafka
3. Autenticación con API keys y links por usuario
4. Verificación de URLs contra Google Safe Browsing
5. Pruebas de integración con Testcontainers
6. Filtrar bots y previsualizadores (Slack, WhatsApp, Facebook) de las estadísticas
