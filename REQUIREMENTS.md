# TaskPilot — Requirements

> This document captures the full feature requirements, data model, and behavioral specs for TaskPilot.
> It is the source of truth for WHAT to build. ARCHITECTURE.md covers HOW to build it.

---

## Table of Contents
1. [Product Overview](#1-product-overview)
2. [Iteration Strategy](#2-iteration-strategy)
3. [Data Model](#3-data-model)
4. [Web UI Features](#4-web-ui-features)
5. [REST API Features](#5-rest-api-features)
6. [Constraints](#6-constraints)

---

## 1. Product Overview

TaskPilot is a personal productivity web application for managing tasks and todos across work and personal life.

**Two access channels:**

| Channel | Users | Purpose |
|---------|-------|---------|
| Web UI | Owner (me) | Create, edit, view, complete, and analyze tasks. Responsive — works on desktop, tablet, mobile. |
| REST API | External LLMs (ChatGPT, Claude, Copilot, etc.) | Read and write tasks on the owner's behalf via API keys. All LLM activity is audited on a dedicated screen. |

---

## 2. Iteration Strategy

### Iteration 1 (this build)
- **Hosting**: Local development on localhost
- **Database**: SQLite
- **Secrets**: `dotnet user-secrets`
- **Run**: `dotnet run`
- **Scope**: Full functionality, ready for testing and verification
- **NOT included**: Rate limiting (will be added in iteration 2)

### Iteration 2 (future)
- Azure App Service (ASP.NET Core Razor Pages + API)
- Azure SQL Database or PostgreSQL Flexible Server
- Azure Key Vault for secrets
- Application Insights for monitoring
- GitHub Actions CI/CD
- Per-API-key rate limiting
- PWA support

**Critical constraint**: Every architectural decision in iteration 1 must be Azure-migration-ready. No shortcuts that create migration debt. Local → Azure must be a configuration change, not a rewrite.

---

## 3. Data Model

### 3.1 Task

| Field | Type | Rules |
|-------|------|-------|
| Id | GUID | Primary key, server-generated |
| Title | string | Required, max 200 chars |
| Description | string? | Optional, supports markdown rendering in UI |
| TaskTypeId | int | FK to `TaskType` lookup table (§3.7); **required**. Non-nullable in the entity, `IsRequired()` in EF config, and the create/update validators enforce `GreaterThan(0)`. A task cannot be created or updated without a valid TaskType. (Default selection in the UI is "Task" = Id 1.) |
| Area | enum | `Personal=0`, `Work=1` — default `Personal`; required |
| Priority | enum | **1-based** numbering: `Critical=1`, `High=2`, `Medium=3`, `Low=4`. NOTE: this enum is 1-based, unlike the other task enums (`Area`, `TaskStatus`, `TargetDateType`, `RecurrencePattern`) which are 0-based. The 1-based ordering is load-bearing: the default task sort is `priority ascending`, which puts `Critical` (1) first. |
| Status | enum | `NotStarted`, `InProgress`, `Blocked`, `Completed`, `Cancelled` |
| TargetDateType | enum | `SpecificDay`, `ThisWeek`, `ThisMonth` |
| TargetDate | DateTime? | Actual target date |
| CompletedDate | DateTime? | Auto-set when Status transitions to `Completed` |
| ResultAnalysis | string? | Post-completion reflection — what went well, what didn't, what I'd do differently |
| IsRecurring | bool | Whether this task auto-creates a successor on completion |
| RecurrencePattern | enum? | `Daily`, `Weekly`, `Monthly` — null if not recurring |
| SortOrder | int | Manual drag-and-drop ordering within views |
| IsDeleted | bool | Soft delete flag — NEVER hard-delete from UI or API |
| DeletedAt | DateTime? | Timestamp of soft-delete, for 30-second undo window |
| CreatedDate | DateTime | Auto-set on creation, never modified |
| LastModifiedDate | DateTime | Auto-updated on every field change |
| LastModifiedBy | string | `"user:{username}"` or `"api:{apiKeyName}"` |
| UserId | string | FK to Identity user (multi-user ready, iteration 1 is single-user) |

### 3.2 Tag

| Field | Type | Rules |
|-------|------|-------|
| Id | GUID | PK |
| Name | string | Unique per user |
| Color | string | Hex value (e.g., `#6255EC`) |
| UserId | string | FK |
| CreatedDate | DateTime | Auto-set |
| LastModifiedDate | DateTime | Auto-updated |
| LastModifiedBy | string | Same format as Task |

> **Note:** `Tag` and `TaskTag` are now fully UI-exposed. Tags are shown as coloured pills on task cards, task detail, and the create/edit form. Previously the data layer existed but tags were not surfaced in the UI.

### 3.3 TaskTag (join table)

| Field | Type |
|-------|------|
| TaskId | GUID (FK) |
| TagId | GUID (FK) |

### 3.4 ApiKey

| Field | Type | Rules |
|-------|------|-------|
| Id | GUID | PK |
| Name | string | Display label, e.g., "ChatGPT-Work" |
| KeyHash | string | HMAC-SHA256 hash — NEVER store plaintext |
| KeyPrefix | string | First 8 chars of the key, for display identification |
| CreatedDate | DateTime | Auto-set |
| LastUsedDate | DateTime? | Updated non-blocking on each use |
| IsActive | bool | Inactive keys are rejected immediately |
| UserId | string | FK |
| LastModifiedDate | DateTime | Auto-updated |
| LastModifiedBy | string | Same format as Task |

### 3.5 ApiAuditLog

| Field | Type | Rules |
|-------|------|-------|
| Id | GUID | PK |
| ApiKeyId | GUID (FK) | FK to ApiKey |
| ApiKeyName | string | Denormalized for query performance (key may be deleted) |
| Timestamp | DateTime | UTC |
| HttpMethod | string | GET, POST, PUT, PATCH, DELETE |
| Endpoint | string | Path without query string |
| RequestBodyHash | string | SHA256 hash of request body — NEVER store full body |
| ResponseStatusCode | int | HTTP status code |
| DurationMs | long | Request duration in milliseconds |
| UserId | string | FK |

### 3.6 TaskActivityLog

| Field | Type | Rules |
|-------|------|-------|
| Id | GUID | PK |
| TaskId | GUID (FK) | FK to TaskItem |
| Timestamp | DateTime | UTC |
| FieldChanged | string | Name of the field that changed |
| OldValue | string? | Previous value as string |
| NewValue | string? | New value as string |
| ChangedBy | string | Same format as LastModifiedBy |

### 3.7 TaskType (lookup table)

| Field | Type | Rules |
|-------|------|-------|
| Id | int | PK, identity |
| Name | string | Display name, unique, required |
| SortOrder | int | Controls sort order in dropdowns |
| IsActive | bool | Inactive types are hidden from dropdowns but retained for existing tasks |

**Seed data (applied at startup):**

| Id | Name | SortOrder | IsActive |
|----|------|-----------|----------|
| 1 | Task | 1 | true |
| 2 | Goal | 2 | true |
| 3 | Habit | 3 | true |
| 4 | Meeting | 4 | true |
| 5 | Note | 5 | true |
| 6 | Event | 6 | true |

TaskType records are read-only in iteration 1 (no UI to add/edit types). Exposed via `GET /api/v1/task-types`.

---

## 4. Web UI Features

### 4.1 Dashboard (Home Page)

**Summary cards (top row):**
- Total Active Tasks
- Completed Today
- **Overdue** (past target date + not completed) — entire card is now a clickable link to `/tasks?show=active&overdue=true`
- In Progress
- Blocked

**Incomplete by Status card (between summary row and Area Split):**
- Single full-width card with header "Incomplete by Status" and a `Total: N` pill
- Three sub-tiles with counts for `Not Started`, `In Progress`, `Blocked`
- Each sub-tile is a click-through to `/tasks?show=active&status=…`
- Empty state when total is zero: "Nothing incomplete — you're caught up." (sub-tiles hidden)
- `aria-live="polite"` on each count for assistive-tech updates after a sibling-tab completion
- Counts are derived in-memory from existing stat fields (`TotalActive − InProgress − Blocked = NotStarted`); no extra DB round-trip

**Charts section:**
| Chart | Type | Data |
|-------|------|------|
| Tasks completed per week | Bar | Last 12 weeks |
| Tasks completed per month | Bar | Last 12 months |
| Tasks completed per year | Bar | All available years |
| Completion rate over time | Line | % completed vs created, by week |
| Breakdown by Type | Donut | All active tasks |
| Breakdown by Priority | Stacked bar | All active tasks |
| Average time-to-completion trend | Line | Time from creation to completion, by week |
| Completions by Area | Bar | Personal vs Work completion count |
| Top 5 tags by task count | Bar | All active tasks |

**Quick-add bar:** Persistent at top of every page.

### 4.2 Task List View

- **Default ordering (list view):** by priority (Critical → Low), then target date ascending nulls-last, then `SortOrder`. The list view is a flat, ungrouped table. *By-status grouping describes the board/kanban view*, where tasks are grouped into status columns; it is not the list default.
- **View toggle (display mode only):** List view (dense table) / Board/Kanban view (columns by status). Two segments — `list` and `board`. The previous three-segment toggle (with "Incomplete" as a third option) was wrong UX (conflated display mode with status filter); the Incomplete behaviour moved to a filter chip in v1.11.
- **Incomplete filter chip (`?incomplete=true`):** boolean toggle in the filter bar. Restricts results to `Status` ∈ {`NotStarted`, `InProgress`, `Blocked`}. Composes with both display modes — on `list`, results are a flat list; on `board`, the kanban renders only the three "open" columns (Completed and Cancelled hidden). Default sort when chip is on: priority asc (Critical → Low), then target date asc nulls-last, then sortOrder. `aria-pressed` reflects chip state.
- **Overdue filter chip (`?overdue=true`):** boolean toggle in the filter bar. Restricts to `TargetDate < UtcNow AND TargetDate IS NOT NULL AND Status incomplete`. Composes with all other filters and chips, including the Incomplete chip and both display modes. `aria-pressed` reflects state.
- **Row-level Overdue indicator:** any task with `Status` not in {`Completed`,`Cancelled`} and a target date in the past gets an "Overdue" pill next to its date (desktop/tablet) or a compact red dot prefix on the title with `<sr-only>Overdue</sr-only>` (mobile). Indicator is never color-alone.
- **Sortable column headers (v1.11):** in list view, each `<th>` is a click target — clicking cycles unsorted → ascending → descending → unsorted. Sortable columns: Title, Area, Type, Priority, Status, Due. Tags is intentionally not sortable (multi-valued). Active column shows a chevron icon (`bi-chevron-up` / `bi-chevron-down`) and reads `aria-sort="ascending|descending"`. Sort and all active filters are preserved across header clicks (URL is the source of truth). On mobile (≤640px) the column-header pattern doesn't apply (no table); a `Sort▼` button + bottom-sheet exposes the same options.
- **Search:** Full-text across title + description (debounced 300ms)
- **Filters (combinable):** Area (Personal / Work / All), TaskType (dropdown, single-select, sourced from `/api/v1/task-types`), Tags (multi-select chip picker, AND logic — task must have ALL selected tags), priority, status, date range (target date), recurring only, **incomplete (boolean chip)**, **overdue (boolean chip)**
- **Sort options:** Title, Area, Type, Priority, Status, Due (target date), Created date, Last modified date (each ascending/descending)
- **Bulk actions toolbar** (when items selected): mark complete, change priority, change status, add/remove tag, soft-delete
- **Drag-and-drop reordering** within groups (persists `SortOrder`)
- **Inline edit:** Click title to rename in place

**Definitions:**
- *Incomplete* = `TaskStatus` ∈ {`NotStarted`, `InProgress`, `Blocked`}. Excludes `Completed` and `Cancelled`.
- *Overdue* = incomplete AND `TargetDate < UtcNow` AND `TargetDate IS NOT NULL`.

### 4.3 Task Create / Edit

- Opens as a **slide-over panel** from the right (not a separate page)
- All task fields with appropriate inputs (text, dropdowns, date pickers, tag multi-select)
- **Area** is a required toggle/select (Personal / Work), defaulting to Personal
- **TaskType** is a **required** dropdown sourced from `GET /api/v1/task-types` (active types only, sorted by `SortOrder`); it defaults to "Task" (Id 1) and must hold a valid value on save (see §3.1)
- Tag selector with inline "create new tag" capability (type name, pick color)
- Tags displayed as coloured pills in the selector and on the saved form
- **"Save & Create Another"** button for rapid batch entry
- Inline validation feedback on each field

### 4.4 Task Detail View

- Full read view of all task fields
- **Tags** displayed as coloured pills beneath the title/description
- **Result Analysis** prominently displayed when status = Completed (prompt to fill in if empty)
- **Activity log:** Chronological list of all field changes (from `TaskActivityLog`)
- Edit button → opens edit slide-over

### 4.5 LLM Audit Dashboard

- Data table: timestamp, API key name, HTTP method, endpoint, status code, duration (ms)
- **Filters:** API key (dropdown), date range, HTTP method, status code range
- **Summary cards:** Total requests, GETs today, writes (POST/PUT/PATCH/DELETE) today, active API keys
- Click an API key name → filters table to that key's activity
- Pagination on audit log table

### 4.6 Settings Page

**API Key Management:**
- Generate new API key: enter name/label → receive key displayed ONCE (copy button + "won't be shown again" warning)
- Keys table: name, prefix (8 chars), created date, last used date, status
- Per-key actions: rename, deactivate/activate, revoke (permanent)

**Tag Management:**
- List existing tags as chips with name, color dot, edit pencil, and delete X.
- **Edit tag (new):** clicking the pencil opens an inline edit row anchored below the chip flex wrap. Form fields: name (required, max 50 chars) and color (8-swatch palette: Violet, Blue, Teal, Green, Amber, Orange, Red, Slate).
- Edit row header: `Editing "{originalName}"  ({TaskCount} tasks use this tag — changes apply everywhere)`. The parenthetical is suppressed when `TaskCount == 0`.
- Save submits via the page handler `OnPostUpdateTag` → `PUT /api/v1/tags/{id}`. Success toast: "Tag updated." Renames are visible immediately on the Tasks page tag chips (same tag IDs, no orphaned assignments).
- Duplicate-name attempt (same user) returns inline error in the edit row; row stays open, focus returns to the Name input. Cross-user attempts return 404 at the API surface.
- Color-only change is allowed (matching the existing record's own name skips the duplicate check).

**Appearance:**
- Light / Dark / System mode selector
- Persists to `localStorage`

**Data Export:**
- Export tasks as CSV

**Account:**
- Change password

### 4.7 Integrations Page (`/integrations`)

**Purpose:** Teach users how to connect LLMs and automation tools to TaskPilot using the REST API.

**Sections:**
- **Quick Start:** 3-step guide (create API key → note base URL → add header), curl example with copy button
- **REST API Reference:** Endpoint table (method, path, description); Swagger link in dev mode only
- **Claude (Anthropic):** Copy-ready `list_tasks` and `create_task` tool definitions in Anthropic tool-use JSON format
- **OpenAI / GPT:** Copy-ready `list_tasks` and `create_task` function definitions in OpenAI function-calling JSON format
- **MCP (Model Context Protocol):** Live in iteration 1. An MCP server is mounted at `/mcp` (SSE/HTTP transport, `ModelContextProtocol` NuGet package) and protected by the same `X-Api-Key` authentication as the REST API. The section documents the endpoint, the available tools, and a copy-ready `claude_desktop_config.json` client config block.

**Access:** Authenticated users only. Unauthenticated users are redirected to login.

**Swagger link visibility:** Link to `/swagger` is shown only in Development environment. In Production a text note is shown instead.

### 4.8 Interaction & UX Behaviors

**Keyboard shortcuts:**
| Key | Action |
|-----|--------|
| `N` | New task (open create panel) |
| `E` | Edit selected task |
| `/` | Focus search |
| `Esc` | Close slide-over/modal |
| `?` | Show keyboard shortcuts overlay |
| `Space` | Toggle selected task complete |

**Quick-add bar:**
- Persistent on every page
- Type title + Enter = create task with defaults
- Type title + Tab = open full create form with title pre-filled

**Toast notifications:**
- Bottom-right, stack upward, max 3 visible
- Auto-dismiss: success/info 5s, error 8s, undo 30s
- Undo toast has a visible countdown progress bar

**Soft-delete with undo:**
- Deleting shows an undo toast for 30 seconds
- After 30 seconds, soft-delete is permanent
- Undo toast persists across navigation within the 30s window

**Empty states:** Illustration + helpful copy + CTA for: no tasks, no filter results, no audit logs, no API keys.

**Skeleton loading:** Every data-fetching view shows a skeleton placeholder matching the real layout.

**Onboarding (first login):**
- Create 3 sample tasks (Work/Personal/Completed with ResultAnalysis)
- Dismissible welcome banner with 3 feature callouts

**Responsive breakpoints:**
| Breakpoint | Behavior |
|------------|----------|
| Mobile ≤640px | Bottom tab navigation, full-width cards, swipe gestures |
| Tablet 641–1024px | Collapsible sidebar (icon rail), 2-column layouts |
| Desktop ≥1025px | Persistent sidebar, dense information layout |

**Animations:** Checkbox spring bounce on completion. Slide-over animate from right. Skeleton pulses. Toasts slide up. Tasteful — no gratuitous animation.

---

### 4.9 Health & Version Surface

A self-describing diagnostic surface so that any deployed instance can be inspected without authentication and without ambiguity.

**Sidebar version pill** (existing, behavior changes):
- Renders `v{Version} · {GitCommitShort}` instead of just the version
- Value comes from a build-time-stamped assembly attribute (`AssemblyMetadataAttribute`) — **not** from `app-changelog.json`
- Pill is a link to `/health`

**Public `/health` page** (new, anonymous):
- Server-rendered Razor Page
- Shows: large status badge (HEALTHY/DEGRADED/UNHEALTHY), version, git commit SHA (deep-linked to GitHub if configured), build timestamp UTC, environment name, machine name, process uptime
- Per-check table: name, colored status dot, duration, message
- Auto-refreshes every 30 seconds
- Renders successfully even when checks fail (does not throw)
- Safe target for Azure Always On and uptime monitors

**Authoritativeness rule:** the binary is the source of truth for "what version is deployed". `app-changelog.json` is for human-readable release notes only and may drift; the version pill and `/health` must never read from it.

---

## 5. REST API Features

**Base path:** `/api/v1/`
**Authentication:** `X-Api-Key` header

### 5.1 Task Endpoints

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | /api/v1/tasks | List tasks (filterable, pageable, sortable) |
| GET | /api/v1/tasks/{id} | Get single task |
| POST | /api/v1/tasks | Create task |
| PUT | /api/v1/tasks/{id} | Full update (all fields) |
| PATCH | /api/v1/tasks/{id} | Partial update (changed fields only) |
| DELETE | /api/v1/tasks/{id} | Soft-delete |
| POST | /api/v1/tasks/{id}/complete | Mark complete. Optional: `{ "resultAnalysis": "..." }` |
| POST | /api/v1/tasks/{id}/clone | Duplicate a task. Body optional (`{}` valid). Allowed overrides: `title`, `targetDate`, `clearTargetDate`. New task starts in `NotStarted` with same tags, same TaskType/Area/Priority/TargetDateType/IsRecurring/RecurrencePattern. `CompletedDate` and `ResultAnalysis` are cleared. One activity log entry written to the clone with `NewValue = "Cloned from {sourceId}"`. Soft-deleted or other users' tasks → 404. See [ARCHITECTURE.md §3.1b](./ARCHITECTURE.md#31b-clone-task-endpoint). |
| GET | /api/v1/tasks/stats | Aggregated stats |

**GET /api/v1/tasks query params:** `status`, `taskTypeId` (int), `area` (enum: `Personal`, `Work`), `priority`, `search`, `tags` (comma-sep tag names, AND logic), `isRecurring`, `incomplete` (bool — restrict to `NotStarted`/`InProgress`/`Blocked`), `overdue` (bool — restrict to incomplete tasks past their target date), `page`, `pageSize`, `sortBy`, `sortDir`

### 5.2 TaskType Endpoints

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | /api/v1/task-types | List all active TaskType records (sorted by SortOrder) |

Read-only in iteration 1. No create/update/delete endpoints.

### 5.3 Tag Endpoints

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | /api/v1/tags | List all tags |
| POST | /api/v1/tags | Create tag |
| PUT | /api/v1/tags/{id} | Update tag (name and/or color) |
| DELETE | /api/v1/tags/{id} | Delete tag (removes from all tasks) |

### 5.3b OAuth 2.1 / MCP Authorization Endpoints (v1.16.0)

These endpoints sit **outside** `/api/v1/` and are served by OpenIddict + the custom controllers below.
Discovery and client registration are public. The consent page requires an Identity cookie.
OpenIddict validates the client and its grant at the token endpoint.

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| GET | `/.well-known/oauth-protected-resource/mcp` and `/.well-known/oauth-protected-resource` | Anonymous | RFC 9728 metadata with the exact AS issuer, canonical `/mcp` resource URL, and `mcp` scope. The `/mcp` Bearer challenge points to the root metadata URL. |
| GET | `/.well-known/oauth-authorization-server` | Anonymous | RFC 8414 discovery advertises the authorization, token, and registration endpoints, PKCE S256, and the public client token authentication method `none`. |
| POST | `/connect/register` | Anonymous | RFC 7591 registration for public authorization code clients with PKCE, allowed redirect URIs, and scope `mcp` with optional `offline_access`. Returns a public `client_id`. |
| GET | `/connect/authorize` | Identity cookie | Signed-out browsers receive a 302 to `/auth/login` with the OAuth request preserved as the local return URL. After sign-in the page shows consent or reuses an existing grant. |
| POST | `/connect/token` | Public client ID and code plus verifier, or refresh token | Exchanges an authorization code for an access token and issues a refresh token when the user grants `offline_access`. Accepts the canonical MCP resource URL. |

**Scope and resource** — `mcp` grants tool access. The production resource indicator is `https://taskpilot.azurewebsites.net/mcp`, derived from `OAuth:BaseUrl`. When requested, the access token audience matches that indicator. `offline_access` allows the OAuth client to renew its token.

**Kill-switch:** Set `OAuth:Enabled = false` to disable the AS and Bearer scheme entirely. `/mcp` continues on X-Api-Key.

### 5.3a Health & Diagnostics Endpoints

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| GET | /api/v1/health/version | Anonymous | Version, full + short git commit SHA, build timestamp UTC, environment, machine name, uptime |
| GET | /api/v1/health/live | Anonymous | Liveness — process is up. Always 200 if host responds. |
| GET | /api/v1/health/ready | Anonymous | Readiness — DB reachable, migrations applied, required config loaded. 503 if any required check fails. Use for Azure App Service Health Check blade. |
| GET | /api/v1/health/full | Anonymous | Deep check — per-component status with durations. Includes optional checks (MCP, temp-writable, assembly-metadata). 503 only if a required check fails. |
| GET | /api/v1/health/assets | Anonymous | Static-asset SHA256 manifest for stale-bundle detection |

**Response headers (all health endpoints):** `Cache-Control: no-store, no-cache, must-revalidate`, `Pragma: no-cache`, `Expires: 0`, plus `X-TaskPilot-Version` and `X-TaskPilot-Commit` for body-less verification.

**Excluded from `ApiAuditLog`** so that Azure / Front Door probes do not flood the audit table.

Full design: see [ARCHITECTURE.md §12](./ARCHITECTURE.md#12-health--diagnostics).

### 5.4 Response Envelope

All API responses use the standard envelope. No exceptions.

**Success (single):** `{ "data": {...}, "meta": { "timestamp": "...", "requestId": "guid" } }`

**Success (list):** `{ "data": [...], "meta": { "timestamp": "...", "requestId": "...", "page": 1, "pageSize": 20, "totalCount": 142, "totalPages": 8 } }`

**Error:** `{ "error": { "code": "VALIDATION_ERROR", "message": "...", "details": [{ "field": "title", "message": "..." }] } }`

### 5.5 API Behaviors

- Write operations set `LastModifiedBy` by auth method: `"user:{username}"` (cookie/UI), `"api:{apiKeyName}"` (X-Api-Key), `"oauth:{subject}"` (OAuth Bearer — v1.16.0)
- **Task** write operations (create / update / patch / complete / clone / soft-delete) create
  `TaskActivityLog` entries. `TaskActivityLog` is task-scoped by design (it is keyed by `TaskId`); Tag
  and ApiKey mutations do NOT write activity-log rows.
- Every `X-Api-Key`-authenticated request to a **non-health** `/api/v1` endpoint is logged to
  `ApiAuditLog` (HTTP method, endpoint, response status code, duration, API key id/name, user id, and a
  hash of the request body). Cookie/UI requests and `/api/v1/health/*` requests are NOT audited.
- API keys stored as HMAC-SHA256 hash — never plaintext. Full key shown ONCE on generation.
- Swagger UI at `/swagger` in Development, disabled in Production
- HTTP status codes: 200, 201, 204, 400, 401, 404, 409, 500
- **No rate limiting in iteration 1.** Middleware insertion point documented in ARCHITECTURE.md §4.8.

---

## 6. Constraints

1. Every **domain entity** (i.e. every `BaseEntity` subclass: `TaskItem`, `Tag`, `ApiKey`) MUST have
   `CreatedDate`, `LastModifiedDate`, `LastModifiedBy` via `BaseEntity`. The append-only **log entities**
   (`TaskActivityLog`, `ApiAuditLog`) are deliberately exempt — they are immutable records that carry
   their own `Timestamp`/`ChangedBy` semantics and do not inherit `BaseEntity`. ASP.NET Core **Identity**
   tables (`AspNetUsers`, etc.) are framework-owned and likewise exempt.
2. `LastModifiedBy` format: `"user:{username}"` for web UI, `"api:{apiKeyName}"` for API. Non-negotiable.
3. All REST endpoints under `/api/v1/`.
4. No business logic in controllers.
5. All secrets via `IConfiguration`: user-secrets locally, Key Vault in production. NEVER hardcode.
6. **Soft delete only.** Never hard-delete from UI or API. `IsDeleted` + `DeletedAt`.
7. No SQLite-specific features. Must work identically on SQLite, Azure SQL, PostgreSQL.
8. Standard response envelope on every API response. No exceptions.
9. DTOs and enums live under `TaskPilot.Models.*` (in `src/Models/`) — e.g. `TaskPilot.Models.Tasks`,
   `TaskPilot.Models.Enums`, `TaskPilot.Models.Common`. There is no separate `TaskPilot.Shared` project
   or namespace; the solution is a single flat `src/` project (the split server/client/shared layout was
   abandoned). Matches CLAUDE.md rule #7.
10. Git initialized. Commit at end of each phase.
11. Target `net10.0` in all `.csproj` files.
12. No rate limiting in iteration 1. Document insertion point only.
13. Windows development environment.
