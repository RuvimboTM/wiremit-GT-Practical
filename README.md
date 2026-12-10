# Wiremit Transfers API

## Prerequisites
- .NET 10.0 SDK
- Docker Desktop (with Docker Compose)

## Local Setup with Docker Compose
1. Copy `.env.example` to `.env` and set local database password in `POSTGRES_PASSWORD` and `ConnectionStrings__DefaultConnection`.
2. Stop any other service or container using host port `5433`.
3. Start PostgreSQL and the API:
   ```powershell
   docker compose up -d
   ```
4. The API listens on `http://localhost:8080`, and PostgreSQL (`postgres:17-alpine`) initializes from `./db/schema.sql` and exposes host port `5433`.

## Running Tests
With the database running on `localhost:5433`:

```powershell
$env:ConnectionStrings__DefaultConnection="Host=localhost;Port=5433;Database=wiremit_transfers;Username=wiremit;Password=wiremit_dev_password"
dotnet test tests\Wiremit.Transfers.Api.Tests\Wiremit.Transfers.Api.Tests.csproj
```

## CI/CD
Pushing to GitHub triggers `.github/workflows/ci.yml` to run automated tests.