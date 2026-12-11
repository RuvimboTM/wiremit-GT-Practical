# Wiremit Transfers

A small money-transfer app: a PostgreSQL database, a .NET 10 minimal API, and a plain HTML/JS web UI. Customers send money to their saved recipients; each transfer gets a 3% fee (minimum 2.00) and starts as `PENDING`.

# What i Focused on

- I focused mainly on the data to make sure that the customer records and transactions depend on a clean and relational schema and backend to make sure the endpoints are accurately validated.Moreover, the data part is my strongest area followed by the backend hence the focus. I tried to make sure that those two areas especially the database are well done. However I did spend more time on the DevOps because its not my strongest area and I was eager to understand and learn how everything works. Moreover, I realised how the DevOps wire everything together.
| Part | Where | URL |
|---|---|---|
| Web UI | `Web/` (served by nginx) | http://localhost:5500 |
| API | `src/Wiremit.Transfers.Api/` | http://localhost:8080 |
| Database | PostgreSQL 17, schema and seed data in `db/schema.sql` | `localhost:5433` |

## Prerequisites
- Docker Desktop (with Docker Compose)
- .NET 10.0 SDK, only needed if you want to run the tests

## Run the whole app
1. Copy `.env.example` to `.env`. The defaults work as they are. If you change `POSTGRES_PASSWORD`, change the password inside `ConnectionStrings__DefaultConnection` to match.
2. Make sure nothing else is using ports `5433`, `8080` or `5500`.
3. Start everything (database, API and web UI) from the project folder:
   ```powershell
   docker compose up -d --build
   ```
4. Open the app at **http://localhost:5500**. The badge at the top should read "API :8080 Online".

To open it straight from the terminal on Windows:
```powershell
start http://localhost:5500
```

The first start creates the tables and loads the sample customers and recipients from `db/schema.sql`. Customers and recipients are read from the database, so the names in the page always match it.

### Stop, restart, reset
```powershell
docker compose stop        # pause (data kept)
docker compose start       # resume
docker compose down        # remove containers (data kept)
docker compose down -v     # remove containers AND the database data (fresh start)
```
`schema.sql` only runs when the database is first created, so use `down -v` after changing it.

### Clean slate (recommended before a demo)
Wipes the database back to the seed data, clears any leftover test connection string from the terminal, and rebuilds everything:

```powershell
Remove-Item Env:ConnectionStrings__DefaultConnection -ErrorAction SilentlyContinue
docker compose down -v
docker compose up -d --build
start http://localhost:5500
```

### Rebuilding after code changes
- API changes (`.cs` files): `docker compose up -d --build`
- Web changes (`Web/` files): just refresh the browser. The folder is mounted into the container, so no rebuild is needed.

## API endpoints
| Method | Path | Description |
|---|---|---|
| GET | `/health` | Health check (returns an error if the database can't be reached) |
| GET | `/customers` | List customers |
| GET | `/customers/{id}/recipients` | List a customer's recipients |
| GET | `/customers/{id}/transfers?status=` | List a customer's transfers, newest first, optionally filtered by `PENDING`, `PAID`, `FAILED` or `CANCELLED` |
| POST | `/transfers` | Create a transfer (`customerId`, `recipientId`, `amount` between 10 and 1000). Returns 201, or 400 for invalid input |
| GET | `/transfers/{id}` | Get one transfer (404 if it doesn't exist) |
| PATCH | `/transfers/{id}/cancel` | Cancel a transfer (only `PENDING` ones; otherwise 409) |

## Trying the API
With the stack running, use `curl.exe` (the `.exe` matters in PowerShell). The `-i` flag shows the status code.

```powershell
# Health (200)
curl.exe -i http://localhost:8080/health

# Create a transfer (201): 10 USD gives fee 2.00, total 12.00
curl.exe -i -X POST http://localhost:8080/transfers -H "Content-Type: application/json" -d '{\"customerId\":1,\"recipientId\":1,\"amount\":10}'

# Invalid amount (400)
curl.exe -i -X POST http://localhost:8080/transfers -H "Content-Type: application/json" -d '{\"customerId\":1,\"recipientId\":1,\"amount\":5}'

# Get one transfer (200), and one that doesn't exist (404)
curl.exe -i http://localhost:8080/transfers/1
curl.exe -i http://localhost:8080/transfers/9999

# Cancel a PENDING transfer (200), then again (409). Use a real transfer id.
curl.exe -i -X PATCH http://localhost:8080/transfers/1/cancel

# A customer's transfers, newest first, with and without a filter
curl.exe -i http://localhost:8080/customers/1/transfers
curl.exe -i "http://localhost:8080/customers/1/transfers?status=PENDING"
```

The web UI at http://localhost:5500 uses the same endpoints. The file `src/Wiremit.Transfers.Api/Wiremit.Transfers.Api.http` also holds ready-made requests you can run with the VS Code REST Client extension.

## Running tests
The tests use the real database, so start it first (`docker compose up -d`), then:

```powershell
$env:ConnectionStrings__DefaultConnection="Host=localhost;Port=5433;Database=wiremit_transfers;Username=wiremit;Password=wiremit_dev_password"
dotnet test tests\Wiremit.Transfers.Api.Tests\Wiremit.Transfers.Api.Tests.csproj
```

>

To run queries against the running database:

```powershell
Get-Content db\queries.sql | docker compose exec -T db psql -U wiremit -d wiremit_transfers
```

## CI/CD
Pushing to GitHub triggers `.github/workflows/ci.yml`, which starts a Postgres service and runs the tests.

## Troubleshooting
- **Badge says "API Offline":** run `docker compose ps` and `docker compose logs api`. If the logs show it connecting to `127.0.0.1:5433`, a test connection string is set in your terminal. Run `Remove-Item Env:ConnectionStrings__DefaultConnection`, then `docker compose up -d --force-recreate api`.
- **Dropdowns stuck on "Loading...":** the page must be opened at `http://localhost:5500`, because the API's CORS policy only allows that origin. It also happens when the API is offline.
- **Port already in use:** find the program holding it with `netstat -ano | findstr :5500` (use the port from the error), then stop it. A leftover Live Server or `python -m http.server` is the usual cause. The database port can be changed with `POSTGRES_HOST_PORT` in `.env`. Changing the web port also means updating the CORS origin in `Program.cs`.