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
  UrlShortener.IntegrationTests  El API completo contra SQL Server y Redis reales (Testcontainers)
```

## Configuración inicial

Las contraseñas y los parámetros de los códigos no están en el repo. Copia `.env.example` como `.env`
(git lo ignora) y complétalo. Este comando genera los dos valores de los códigos:

```bash
dotnet run --project src/UrlShortener.Api -- codes generate
```

Usa valores distintos en cada despliegue y no los cambies después de crear links.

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

Fuera de Docker el API no lee `.env`. La primera vez, guarda los mismos valores con user-secrets:

```bash
dotnet user-secrets --project src/UrlShortener.Api set "ConnectionStrings:SqlServer" "Server=localhost,1433;Database=UrlShortener;User Id=sa;Password=<SA_PASSWORD>;TrustServerCertificate=True"
dotnet user-secrets --project src/UrlShortener.Api set "Shortener:CodeMultiplier" "<CODE_MULTIPLIER>"
dotnet user-secrets --project src/UrlShortener.Api set "Shortener:CodeOffset" "<CODE_OFFSET>"
```

## Pruebas

```bash
dotnet test                                    # todas; necesita Docker corriendo
dotnet test tests/UrlShortener.UnitTests       # solo unitarias, sin Docker
```

Las de integración levantan sus propios contenedores en puertos libres y los borran al terminar;
no tocan los de `docker compose`.

## Migraciones

```bash
dotnet tool restore
dotnet ef migrations add <Nombre> --project src/UrlShortener.Infrastructure --startup-project src/UrlShortener.Infrastructure --output-dir Persistence/Migrations
```

El API las aplica al arrancar. Si tu base se creó antes de que hubiera migraciones, ejecuta una sola vez
`scripts/baseline-migrations.sql` sobre ella; sin eso el API no arranca porque las tablas ya existen.

## API keys

Crear links y ver estadísticas requiere una clave en el encabezado `X-Api-Key`. Las redirecciones son públicas.

```bash
docker compose exec api dotnet UrlShortener.Api.dll api-keys create <nombre>
docker compose exec api dotnet UrlShortener.Api.dll api-keys revoke <nombre>

# Sin Docker
dotnet run --project src/UrlShortener.Api -- api-keys create <nombre>
```

La clave se muestra una sola vez. La primera que se crea se queda con los links que no tenían dueño.
Al revocar una clave sus links siguen redirigiendo, pero nadie puede ver sus estadísticas, y su nombre no se puede reutilizar.

## Endpoints

| Método | Ruta | Descripción |
|---|---|---|
| POST | `/api/v1/urls` | Crea un link. Body: `longUrl`, `alias` opcional, `expiresAt` opcional. Requiere API key. Límite de 20/min por clave |
| GET | `/{code}` | Redirige con 302 y registra el clic. 404 si no existe, 410 si expiró |
| GET | `/api/v1/urls/{code}/stats?days=30&timeZone=America/Tegucigalpa` | Total de clics, último clic, clics por día y top 10 de referers. `timeZone` es un nombre IANA y define dónde empieza cada día; por defecto, UTC. Requiere la API key dueña del link. Límite de 60/min por clave |
| GET | `/health` | Health check |

Ejemplos listos en `src/UrlShortener.Api/requests.http`.

## Decisiones de diseño

- **IDs por bloques**: una `SEQUENCE` de SQL Server que avanza de 1000 en 1000. Cada instancia del API
  reserva un bloque y lo reparte en memoria, así que solo va a la base una vez cada 1000 links.
- **Códigos no secuenciales**: el ID pasa por una permutación afín módulo 62^7 antes de codificarse en base62,
  así los links consecutivos no se pueden adivinar. Es ofuscación, no criptografía.
  Los parámetros se configuran en cada despliegue, porque con ellos se puede calcular cualquier código.
- **Collation BIN2** en la columna `Code`: SQL Server por defecto no distingue mayúsculas y en base62 sí importan.
- **Cache-aside con Redis**: si Redis se cae, el sistema sigue funcionando contra SQL.
- **302 en vez de 301**: para no perder visibilidad de los clics cuando se agregue analítica.
- **Clics asíncronos**: la redirección solo encola el clic en un `Channel` acotado en memoria (10,000) y responde.
  Un `BackgroundService` vacía la cola cada 2 segundos y guarda en lotes de hasta 500.
  Si la cola se llena se descartan clics antes que frenar redirecciones. Si el proceso muere de golpe
  se pierden como máximo unos segundos de clics; para eso más adelante va SQS o Kafka.
- **Solo el host del referer**: se guarda `www.facebook.com` y no la URL completa, que puede traer datos personales.
- **API keys con SHA-256**: solo se guarda el hash. Las claves tienen 256 bits aleatorios, así que no hace falta un hash lento.
- **404 para links ajenos** en las estadísticas, igual que si no existieran.
- **Migraciones de EF Core**: el API las aplica al arrancar. EF Core 8 no bloquea migraciones simultáneas, así que
  con varias réplicas conviene aplicarlas en un paso aparte del despliegue.
