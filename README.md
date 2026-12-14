# TaskPilot

A personal task management web app with a REST API for LLM clients (ChatGPT, Claude, Copilot, etc.) and a native MCP server for direct agent integration (Claude Desktop, Claude.ai Projects).

Built on .NET 10 with ASP.NET Core Razor Pages, htmx, Bootstrap 5, Entity Framework Core, and ApexCharts. No SPA framework, no client-side build pipeline — server-rendered by design.

---

## Quick Start

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Windows / macOS / Linux

### 1. Clone and restore

```bash
git clone <repo-url>
cd TaskPilot
dotnet restore
```

### 2. Set the HMAC secret

The server requires an HMAC secret for API key hashing. Set it via `dotnet user-secrets`:

```bash
cd src
dotnet user-secrets set "Hmac:SecretKey" "$(openssl rand -base64 32)"
```

On Windows (PowerShell):

```powershell
cd src
$key = [Convert]::ToBase64String((1..32 | ForEach-Object { Get-Random -Maximum 256 }))
dotnet user-secrets set "Hmac:SecretKey" $key
```

### 3. Run

```bash
dotnet run --project src
```

The app will:
- Create `taskpilot.db` (SQLite) on first run
- Apply the schema automatically (`EnsureCreated`)
- Serve the app at `http://localhost:5125`
- Serve the API at `http://localhost:5125/api/v1/`
- Serve Swagger UI at `http://localhost:5125/swagger` (development only)

### 4. First use

1. Open `https://localhost:5001`
2. Click **Register** to create your account
3. Start adding tasks

---

## Running Tests

```bash
# All tests
dotnet test

# Unit tests only
dotnet test tests/TaskPilot.Tests.Unit

# Integration tests only
dotnet test tests/TaskPilot.Tests.Integration

# With detailed output
dotnet test --logger "console;verbosity=normal"
```

**Test coverage** — 291 unit tests, 211 in-process integration tests, six deployment smoke tests, and a Playwright E2E suite. Deployment smoke tests require a running app at `SMOKE_BASE_URL` (default `http://localhost:5125`). Use `--filter "Category!=Smoke"` for an in-process integration run.

---

## REST API

Base URL: `/api/v1/`
Authentication: `X-Api-Key: <your-key>` header

### Generate an API key

1. Log in to the web UI
2. Go to **Settings → API Keys**
3. Enter a label (e.g., "ChatGPT-Work") and click **Generate**
4. Copy the key — it is shown **once only**

### Endpoints

| Method | Endpoint | Description |
|--------|----------|-------------|
| `GET` | `/tasks` | List tasks (filterable, pageable) |
| `GET` | `/tasks/{id}` | Get a single task |
| `POST` | `/tasks` | Create a task |
| `PUT` | `/tasks/{id}` | Full update |
| `PATCH` | `/tasks/{id}` | Partial update |
| `DELETE` | `/tasks/{id}` | Soft-delete |
| `POST` | `/tasks/{id}/complete` | Mark complete (optional result analysis) |
| `POST` | `/tasks/{id}/clone` | Duplicate a task. Body is optional — empty `{}` is valid. Returns 201 with the new task and a `Location` header. Tags, type, area, priority, recurrence and target date are copied; status resets to `NotStarted`; `CompletedDate` and `ResultAnalysis` reset to null. Optional body fields: `title` (defaults to `"{source.Title} (copy)"`), `targetDate`, and `clearTargetDate: true` to force-null the target date. |
| `GET` | `/tasks/stats` | Aggregated statistics |
| `GET` | `/tags` | List tags (response includes `taskCount` per tag) |
| `POST` | `/tags` | Create a tag |
| `PUT` | `/tags/{id}` | Rename / recolor a tag (returns 409 on duplicate name within the same user) |
| `DELETE` | `/tags/{id}` | Delete a tag |

### Query parameters for `GET /tasks`

| Param | Type | Description |
|-------|------|-------------|
| `status` | enum | `NotStarted`, `InProgress`, `Blocked`, `Completed`, `Cancelled` |
| `type` | string | `Work`, `Personal`, `Health`, `Finance`, `Learning`, `Other` |
| `priority` | enum | `Critical`, `High`, `Medium`, `Low` |
| `search` | string | Full-text search on title + description |
| `tags` | string | Comma-separated tag names |
| `isRecurring` | bool | Filter recurring tasks only |
| `includeOnlyIncomplete` | bool | When `true`, returns only `NotStarted`/`InProgress`/`Blocked` (excludes `Completed` and `Cancelled`). Default sort becomes priority asc (Critical first), then targetDate asc nulls-last. |
| `overdueOnly` | bool | When `true`, returns only tasks with `targetDate < UtcNow`, `targetDate != null`, AND incomplete status. Composes with all other filters. |
| `page` | int | Page number (default: 1) |
| `pageSize` | int | Results per page (default: 20) |
| `sortBy` | string | `title`, `area`, `type`, `priority`, `status`, `targetDate`, `createdDate`, `lastModifiedDate`. The first six are exposed via clickable column headers in the web UI's list view; the last two are reachable via the desktop `Sort▼` menu. |
| `sortDir` | string | `asc`, `desc` |

#### Web UI-only query parameters (Tasks page, not on the REST API)

| Param | Values | Description |
|-------|--------|-------------|
| `show` | `active` (default), `completed`, `all` | Scopes the task list. `active` = NotStarted/InProgress/Blocked (server default when omitted). `completed` = Completed/Cancelled. `all` = no status restriction. Does NOT affect the REST API — use `includeOnlyIncomplete` there. |
| `view` | `list` (default), `board` | Display mode. Board renders a kanban layout; the columns shown depend on `show`. |
| `overdue` | `true` | Filter to tasks with a past non-null target date that are not complete. Composes with `show`. |

> **v1.11 note**: the web UI previously used `?incomplete=true` as a page-URL alias. This was replaced in v1.12 by `?show=active`. The REST API continues to use `?includeOnlyIncomplete=true` — that parameter is unchanged.

### Response envelope

All responses use a standard envelope:

```json
// Single resource
{ "data": { ... }, "meta": { "timestamp": "...", "requestId": "..." } }

// List
{ "data": [...], "meta": { "timestamp": "...", "requestId": "...", "page": 1, "pageSize": 20, "totalCount": 42, "totalPages": 3 } }

// Error
{ "error": { "code": "VALIDATION_ERROR", "message": "...", "details": [{ "field": "title", "message": "..." }] } }
```

### Example: Create a task

```bash
curl -X POST https://localhost:5001/api/v1/tasks \
  -H "X-Api-Key: <your-key>" \
  -H "Content-Type: application/json" \
  -d '{
    "title": "Review Q2 report",
    "type": "Work",
    "priority": 2,
    "status": 0,
    "targetDateType": 0,
    "targetDate": "2026-04-01T00:00:00Z",
    "isRecurring": false
  }'
```

---

## Project Structure

Single flat ASP.NET Core project — no Server/Client/Shared split. Razor Pages render the UI directly from server state.

```
TaskPilot/
├── src/                       (single project — TaskPilot.csproj)
│   ├── Constants/             Shared constants
│   ├── Controllers/           REST API: Tasks, Tags, ApiKeys, Audit, Health, etc.
│   ├── Data/                  ApplicationDbContext, EF configurations
│   ├── Diagnostics/           Health checks, build/version stamping
│   ├── Entities/              TaskItem, Tag, ApiKey, ApiAuditLog, TaskActivityLog
│   ├── Extensions/            DI registration, middleware registration
│   ├── Mcp/                   Native MCP server (Model Context Protocol)
│   ├── Middleware/            ApiAuditMiddleware, GlobalExceptionMiddleware
│   ├── Migrations/            EF Core migrations (Azure SQL targeted)
│   ├── Models/                DTOs, request/response models, validators
│   ├── Pages/                 Razor Pages — Index (Dashboard), Tasks, Settings,
│   │                          Audit, Integrations, Health, Changelog, Auth
│   ├── Repositories/          Generic + specialized repositories
│   ├── Services/              Task, Tag, ApiKey, Stats, Audit, Changelog services
│   ├── wwwroot/               Static assets — css/app.css, lib/ (Bootstrap, htmx,
│   │                          ApexCharts, Bootstrap Icons), favicon
│   ├── Program.cs             Composition root
│   └── app-changelog.json     User-facing release notes (consumed by /changelog)
└── tests/
    ├── TaskPilot.Tests.Unit/        xUnit + Moq + in-memory EF
    ├── TaskPilot.Tests.Integration/ xUnit + WebApplicationFactory
    └── TaskPilot.Tests.E2E/         Playwright for .NET (live localhost:5125)
```

---

## Tech Stack

| Layer | Technology |
|-------|-----------|
| Runtime | .NET 10, C# 13 |
| Backend | ASP.NET Core 10 Razor Pages + REST controllers (single project) |
| Frontend | Server-rendered Razor + htmx for partial updates — no SPA framework |
| UI Library | Bootstrap 5 (loaded from `wwwroot/lib/`, no npm/build pipeline) |
| Charts | ApexCharts (vanilla JS, loaded from `wwwroot/lib/`) |
| Icons | Bootstrap Icons |
| MCP | Native MCP server at `/mcp` (Claude Desktop, Claude.ai Projects, any MCP client) |
| Auth | ASP.NET Core Identity (cookie) for the web UI + custom API key handler (HMAC-SHA256) for REST/MCP |
| ORM | Entity Framework Core 10 |
| Database | SQLite (development) / Azure SQL (production) |
| Validation | FluentValidation |
| Logging | Serilog |
| Testing | xUnit + Moq + WebApplicationFactory + Playwright for .NET |

---

## Configuration

`appsettings.json` (safe defaults — no secrets):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Data Source=taskpilot.db"
  },
  "Hmac": {
    "SecretKey": ""
  }
}
```

The `Hmac:SecretKey` **must** be set via user-secrets locally or environment variable in production. The app will throw `InvalidOperationException` on startup if it is empty.

---

## Deployment

### Database Migrations

TaskPilot uses a two-path schema strategy:

- **Development (SQLite):** Schema is created automatically via `EnsureCreatedAsync()` on startup. No migrations are applied. Changes to the model are picked up immediately after restart.
- **Production (Azure SQL):** `MigrateAsync()` runs on startup and applies all pending migrations automatically.

#### Adding a new migration (for contributors)

1. Make your entity/configuration changes in `src/`
2. Run from the solution root:
   ```bash
   dotnet ef migrations add YourMigrationName --project src
   ```
   The `DesignTimeDbContextFactory` in `src/Data/` forces SQL Server provider, ensuring Azure SQL-compatible types (`uniqueidentifier`, `nvarchar`, `datetime2`, `bit`).
3. Open the generated migration file and verify SQL Server types (not SQLite types)
4. If the migration includes seed data, use `migrationBuilder.InsertData()` in `Up()` and `migrationBuilder.DeleteData()` in `Down()`

#### Deploying to Azure

After any migration change, the standard manual deployment process is:
```bash
# 1. Publish
dotnet publish src/TaskPilot.csproj -c Release -o ./publish --nologo

# 2. Create Linux-compatible zip (forward-slash paths)
python -c "
import zipfile, os
with zipfile.ZipFile('taskpilot-deploy.zip', 'w', zipfile.ZIP_DEFLATED) as zf:
    for root, dirs, files in os.walk('./publish'):
        for file in files:
            abs_path = os.path.join(root, file)
            arc_name = os.path.relpath(abs_path, './publish').replace(os.sep, '/')
            zf.write(abs_path, arc_name)
"

# 3. Deploy
az webapp deploy --name taskpilot --resource-group taskpilot-rg --src-path ./taskpilot-deploy.zip --type zip
```

`MigrateAsync()` runs automatically on first request after deploy, applying any new migrations to Azure SQL.

---

## Connecting an MCP Client

TaskPilot's MCP server at `/mcp` accepts two auth methods per-request — use whichever your client supports:

### ChatGPT (OAuth 2.1 Bearer)

ChatGPT's custom MCP connector uses OAuth 2.1 and cannot send custom headers.

1. In ChatGPT, go to **Settings → Connectors → Add Connector → Custom MCP**
2. Enter the MCP URL: `https://taskpilot.azurewebsites.net/mcp`
3. ChatGPT will auto-discover the OAuth endpoints, register itself (DCR), and redirect you to sign in
4. Sign in with your TaskPilot account and click **Allow Access**
5. Done — ChatGPT can now call all MCP tools on your behalf

The OAuth flow (auth-code + PKCE S256) is handled entirely in-browser. No secrets are shared with ChatGPT.

### Claude Desktop / Claude.ai Projects / Codex CLI (X-Api-Key)

These clients can send custom headers. Use an API key:

1. In TaskPilot, go to **Settings → API Keys** and generate a key
2. Add to your `claude_desktop_config.json`:

```json
{
  "mcpServers": {
    "taskpilot": {
      "command": "curl",
      "args": [
        "--http1.1", "-N", "-s",
        "-H", "X-Api-Key: <your-key>",
        "https://taskpilot.azurewebsites.net/mcp"
      ]
    }
  }
}
```

Or for local dev at `http://localhost:5125/mcp`, replace the URL accordingly.

### OAuth discovery endpoints

| Endpoint | Purpose |
|----------|---------|
| `GET /.well-known/oauth-protected-resource/mcp` | RFC 9728 protected resource metadata for `/mcp`, also available at `/.well-known/oauth-protected-resource` |
| `GET /.well-known/oauth-authorization-server` | RFC 8414 authorization server discovery, including public token exchange (`none`) |
| `POST /connect/register` | RFC 7591 dynamic registration of public PKCE clients with `mcp` and optional `offline_access` |

OAuth clients can send the advertised resource URL during authorization and token exchange. A 401
Bearer challenge on `/mcp` includes the metadata URL under `resource_metadata`.

---

## Roadmap

Still planned (none currently shipped):

| Feature | Notes |
|---------|-------|
| Azure Key Vault | Replace `dotnet user-secrets` / app settings for `Hmac:SecretKey` in production |
| Application Insights | Add Serilog sink for production telemetry |
| GitHub Actions CI/CD | Build → test → deploy pipeline (currently manual `dotnet publish` + `az webapp deploy`) |
| Per-API-key rate limiting | Insertion point documented in ARCHITECTURE.md §4.8 |

Already shipped (kept here as a record of recent milestones):

- Azure App Service deployment (production at https://taskpilot.azurewebsites.net)
- Azure SQL in production (SQLite remains for local development)
- Playwright E2E suite — 95 tests against a live `localhost:5125`
- Native MCP server at `/mcp` (v1.6) — connect Claude Desktop directly
- Health & diagnostics page + post-deploy smoke script (`scripts/smoke.ps1`) (v1.8)
- Mobile-responsive layout across all pages (v1.7) and the Tasks list specifically (v1.11)

---

## Security Notes

- API keys are hashed with **HMAC-SHA256** before storage. The plaintext key is shown once on generation and never stored.
- All task deletes are **soft deletes** — `IsDeleted = true` + `DeletedAt`. Data is never hard-deleted via the UI or API.
- Every API key request is logged to `ApiAuditLog` (request body hashed with SHA256 — full body never stored).
- Every task field change is logged to `TaskActivityLog`.
- See `SECURITY-VALIDATION.md` for the full security checklist (37/37 checks pass).
