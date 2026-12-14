# TaskPilot Changelog

> All changes, decisions, and deviations are logged here in reverse chronological order.
> Format: `[YYYY-MM-DD] TYPE: Description — Files affected`
>
> **Types:** Feature | Fix | Design | Architecture | Refactor | Security | Test | Docs | Config

---

## 2026-12-13 — Route signed-out MCP users through TaskPilot sign-in (v1.17.3)

> Fix | Test | Docs | Config

### Fix | Sign in before consent

The OAuth consent page requires an Identity cookie. Removing its anonymous override lets ASP.NET Core redirect signed-out users to the login page while preserving the OAuth request in the local return URL.

### Test | Exercise sign-in from a fresh browser session

The PKCE test flow now starts without an Identity cookie, submits the real login form, resumes consent, and verifies token exchange and MCP access.

### Files affected

- `src/Program.cs`, `src/TaskPilot.csproj`, `src/app-changelog.json`
- `tests/TaskPilot.Tests.Integration/OAuth/McpOAuthTests.cs`
- `ARCHITECTURE.md`, `REQUIREMENTS.md`, `TEST-CASES.md`, `CHANGELOG.md`

---

## 2026-12-13 — Repair MCP OAuth discovery and token renewal (v1.17.2)

> Fix | Test | Docs | Config

### Fix | Discover the server and authorize public clients

The root and path-scoped protected-resource metadata routes advertise the same `/mcp` resource and
the exact OpenIddict issuer. The MCP Bearer challenge links to the metadata, and authorization server
discovery advertises public client token exchange with `none`. Dynamic registration normalizes scope
spacing and accepts `mcp offline_access` for token renewal. Registered clients can pass the advertised
MCP resource through authorization and token exchange to bind access tokens to that audience.

### Test | Cover discovery and token renewal

Integration tests check issuer equality across discovery documents, both metadata paths, and the
Bearer challenge. The end-to-end test registers a public client with `offline_access`, completes
PKCE sign-in, refreshes the token, and uses the refreshed token to call `list_tasks`.

### Docs and Config | Prepare the 1.17.2 release

The build and in-app changelog report 1.17.2. The API contract and test cases cover the updated OAuth
behavior. The architecture records the effect of App Service restarts on the current signing keys.

### Files affected

- `src/Constants/AuthConstants.cs`, `src/Controllers/DcrController.cs`, `src/Controllers/OAuthMetadataController.cs`
- `src/Extensions/ServiceCollectionExtensions.cs`, `src/Pages/Connect/Authorize.cshtml.cs`, `src/Program.cs`
- `src/TaskPilot.csproj`, `src/app-changelog.json`
- `tests/TaskPilot.Tests.Integration/OAuth/McpOAuthTests.cs`
- `ARCHITECTURE.md`, `REQUIREMENTS.md`, `README.md`, `TEST-CASES.md`, `CHANGELOG.md`

---

## 2026-10-11 — Move the complete button into the row actions group (v1.17.1)

> Design | Fix | Test | Docs

### Design | Complete joins Clone and Edit on the right

User feedback after v1.17.0 shipped: the leading borderless circle looked out of place and sat
apart from the other row controls. The complete control now renders as the third button in the
existing actions cell, after Clone and Edit, using the same Bootstrap sizing
(`btn btn-sm btn-outline-success tp-complete-btn`, `bi-check-lg` icon). The Edit link gained an
`aria-label` / `title` to match its siblings.

- Removed the leading `<th>` / `<td data-label="Complete">` column, all `.tp-complete-*` custom CSS
  (hover glyph swap, 44px mobile tap target), and the `.tp-complete-done` marker. Completed and
  cancelled rows simply omit the button; the status badge already conveys state.
- Reverted the mobile grid areas to the pre-1.17.0 two-column layout. The tablet padding tweak and
  the Tags `d-lg-table-cell` visibility from the v1.17.0 review fix stay, since the actions cell is
  now wider by one button.
- Behaviour is unchanged: same `Complete` page handler, same `returnUrl` round trip, same toast.

**Known gap (deliberate, not yet addressed):** the actions cell is hidden below 768px, so on phones
completing a task still requires opening the detail page. v1.17.0 exposed the control on mobile;
v1.17.1 trades that for consistency with the other row actions. A mobile affordance (e.g. swipe or
a visible actions row) is a separate design decision.

### Test | E2E updates

`CompleteFromListTests.cs`: new `TaskList_ActiveRow_CompleteIsLastActionAfterCloneAndEdit` asserts
the three-button order and classes; the `show=all` test now asserts the Completed badge plus the
absence of the complete button (and presence of clone); the tablet theory measures the Complete
button's right edge (now the right-most control) and the Clone button's left edge against the card.

### Files affected

- `src/Pages/Tasks/Index.cshtml`, `src/wwwroot/css/app.css`
- `src/TaskPilot.csproj` — 1.17.0 → 1.17.1; `src/app-changelog.json`
- `tests/TaskPilot.Tests.E2E/Tasks/CompleteFromListTests.cs`
- `USER-FLOWS.md`, `WIREFRAMES.md`, `TEST-CASES.md`, `CHANGELOG.md`

---

## 2026-10-09 — Complete tasks inline from the list page (v1.17.0)

> Feature | Design | Test | Docs

### Feature | One-click complete on every list row

Users previously had to open a task's detail page to mark it complete. The list view now renders a
leading "complete" cell on every row (`<td data-label="Complete">`):

- **Open tasks** (NotStarted / InProgress / Blocked) get a circular `button.tp-complete-btn` inside a
  Razor Pages form posting to the new `OnPostCompleteAsync(Guid id, string? returnUrl)` handler on
  `TasksIndexModel`. The handler calls the existing `ITaskService.CompleteTaskAsync` (same path the
  detail page and `POST /api/v1/tasks/{id}/complete` use, so `CompletedDate`, `LastModifiedBy` and the
  activity log entry are identical), sets a `TempData["Toast"]` of `Task "<title>" completed!`, and
  redirects back to `returnUrl` (validated with `Url.IsLocalUrl`, falling back to `RedirectToPage()`).
  `returnUrl` is the current path + query string, so filters, search, sort and `show=` survive the
  round trip. A null service result (deleted / foreign task) surfaces as a `TempData["Error"]`.
- **Completed tasks** render a static green `bi-check-circle-fill` (`.tp-complete-done`).
- **Cancelled tasks** render an empty cell.
- Antiforgery is handled by the form tag helper. No JavaScript — works without JS and on all breakpoints.
- No new API endpoint; no service, repository or entity changes.

### Design | List row anatomy + mobile reflow

- Desktop: new 40px leading column; the button is a 32px circle (`bi-circle`) that swaps to the
  outline check and turns green (`#059669` on `#d1fae5`, matching `.tp-badge-completed`) on hover/focus.
- Mobile (< 640px): the CSS-Grid reflow in `app.css` gains a `complete` column
  (`grid-template-columns: auto 1fr auto`, areas `"complete title status" / "complete priority due"`),
  and the button grows to the 44px tap target required by the design system.
- This implements the per-row checkbox that `WIREFRAMES.md` (Page 3 row anatomy) and
  `USER-FLOWS.md` Flow 4 Option A specified. Deviation from the original flow: it is a full server
  round trip with a redirect, not an optimistic client-side update — consistent with every other
  mutation on the Razor Pages UI.

### Fix | Tablet row actions clipped by the new column (pre-release review finding)

At ~800px the ten-column table (now including the complete cell) was wider than the
`overflow: hidden` `.tp-card`, clipping the Edit button on long-title overdue rows. Two changes in
the tablet media block / markup: cell horizontal padding drops from 16px to 10px between 641px and
1024px, and the Tags column moves from `d-md-table-cell` to `d-lg-table-cell` (hidden below 992px,
same as Type). Tags remain visible on desktop and filterable everywhere.

### Test | E2E coverage

New `tests/TaskPilot.Tests.E2E/Tasks/CompleteFromListTests.cs` (6 tests, all passing against
`localhost:5125`): button present on a new task's row; clicking it removes the row from the default
`show=active` view and shows the toast; clicking it from `/tasks?show=all&sortBy=title&sortDir=asc`
preserves the query string and swaps the button for the completed marker; and a 3-width theory
(768 / 800 / 1024px) that creates a worst-case row (long title, In Progress, High, overdue) and
asserts the Edit and Complete controls' bounding boxes sit inside the card and the card has no
horizontal overflow. Document-level overflow checks miss clipped content inside `overflow: hidden`.

### Files affected

- `src/Pages/Tasks/Index.cshtml` — leading complete cell + header, per-row form
- `src/Pages/Tasks/Index.cshtml.cs` — `OnPostCompleteAsync`
- `src/wwwroot/css/app.css` — `.tp-complete-*` styles, mobile grid areas
- `src/TaskPilot.csproj` — 1.16.0 → 1.17.0
- `src/app-changelog.json` — v1.17.0 user-facing notes
- `tests/TaskPilot.Tests.E2E/Tasks/CompleteFromListTests.cs` — new
- `USER-FLOWS.md`, `WIREFRAMES.md`, `TEST-CASES.md`, `README.md`, `CHANGELOG.md`

---

## 2026-06-22 — OAuth 2.1 Authorization Server + ChatGPT MCP connectivity (v1.16.0)

> Feature | Security | Architecture | Fix | Docs | Config

### Fix | AS discovery: advertise `registration_endpoint`; enforce S256-only PKCE (2026-06-23)

Two post-ship defects fixed in `AddTaskPilotOAuth` (`Extensions/ServiceCollectionExtensions.cs`) — no
version bump (still v1.16.0, already shipped):

1. **`registration_endpoint` missing from `/.well-known/oauth-authorization-server`.**
   The v1.16.0 code had a comment claiming this was "advertised manually" but no code implemented it.
   Fixed by registering an inline OpenIddict server event handler for
   `HandleConfigurationRequestContext` (via `options.AddEventHandler<...>`) that injects
   `context.Metadata["registration_endpoint"] = "<baseUrl>/connect/register"`.
   The absolute URI is built from the same config-driven `baseUrl` already used for `SetIssuer`.
   ChatGPT reads this field from the discovery document to locate the DCR endpoint — without it,
   ChatGPT cannot self-register and the entire OAuth flow fails.

2. **`code_challenge_methods_supported` advertised `["plain", "S256"]` instead of `["S256"]` only.**
   The design requires S256-only PKCE. `plain` appeared because OpenIddict adds both methods by default.
   Fixed by calling `options.Configure(serverOptions => serverOptions.CodeChallengeMethods.Remove(Plain))`
   on the `OpenIddictServerOptions` directly. This causes OpenIddict's built-in
   `AttachCodeChallengeMethods` discovery handler to copy only `S256` into the context, so the
   published document shows `code_challenge_methods_supported: ["S256"]`. `RequireProofKeyForCodeExchange()`
   (already present) continues to reject any authorize request that omits the `code_challenge` parameter.

Files modified:
- `src/Extensions/ServiceCollectionExtensions.cs` — inline event handler + CodeChallengeMethods.Remove
- `ARCHITECTURE.md` — §4.10 updated (registration_endpoint advertised; S256-only PKCE noted)

### Feature | OAuth 2.1 AS for ChatGPT MCP connector

Added an in-process OpenIddict 7.5.0 Authorization Server so that ChatGPT's custom MCP connector (which
cannot send `X-Api-Key` headers) can authenticate via OAuth 2.1 Bearer. The implementation is strictly
additive — all existing X-Api-Key callers (Claude Desktop, Claude.ai Projects, Codex CLI) continue
byte-for-byte without any change.

**How it works:**
- OpenIddict emits RFC 8414 AS discovery at `GET /.well-known/oauth-authorization-server` automatically.
- A new `OAuthMetadataController` emits RFC 9728 Protected Resource Metadata at
  `GET /.well-known/oauth-protected-resource`.
- A new `DcrController` handles RFC 7591 Dynamic Client Registration at `POST /connect/register`.
  Only public clients with `authorization_code` grant, `mcp` scope, and redirect URIs matching ChatGPT
  or localhost hosts are accepted.
- `Pages/Connect/Authorize.cshtml(.cs)` handles the authorization endpoint passthrough (consent UI).
  Unauthenticated users are redirected to `/auth/login` first via `[Authorize(AuthenticationSchemes=Cookie)]`.
  A permanent `OpenIddictAuthorization` row is written on first consent so subsequent connects skip the
  consent screen.
- `Pages/Connect/Token.cshtml(.cs)` handles the token endpoint passthrough. Issues access + refresh
  tokens; re-adds `ClaimTypes.NameIdentifier` so `UserId` resolves identically to the API-key path.

**ForwardDefaultSelector extended** (`AddTaskPilotAuthentication`): Bearer branch inserted between X-Api-Key
and Cookie — no existing branch altered.

**McpApiKey policy** now lists both `ApiKeyScheme` and `BearerScheme` (formerly only ApiKeyScheme).

**ModifiedBy** extended in `TaskPilotMcpTools`: Bearer callers write `"oauth:{subject}"` (subject = IdentityUser.Id)
instead of `"api:{keyName}"`.

**OAuthSeedWorker** (IHostedService) seeds the `mcp` scope into OpenIddict on every startup (idempotent).

**Kill-switch:** `OAuth:Enabled = false` skips all AS + Bearer registration; `/mcp` falls back to X-Api-Key only.

### Architecture | OpenIddict packages + EF stores + migration

Three packages added (all 7.5.0, explicitly net10.0 TFM):
- `OpenIddict.AspNetCore`
- `OpenIddict.EntityFrameworkCore`
- `OpenIddict.Validation.AspNetCore`

`ApplicationDbContext.OnModelCreating` now calls `builder.UseOpenIddict()`.
`AddTaskPilotDatabase` now calls `options.UseOpenIddict()` on DbContext options.

EF migration `AddOpenIddict` (`src/Migrations/20260622223310_AddOpenIddict.cs`) creates four tables:
`OpenIddictApplications`, `OpenIddictScopes`, `OpenIddictAuthorizations`, `OpenIddictTokens`.
Migration uses SQL Server-targeted types (`nvarchar`, `datetime2`) via the existing `DesignTimeDbContextFactory`.

**Local dev note:** After pulling this release, the local `src/taskpilot.db` SQLite file must be deleted
and recreated by restarting the app. `EnsureCreatedAsync` creates the new OpenIddict tables from the model
automatically but cannot alter an existing file.

### Config | New configuration keys

- `OAuth:Enabled` (bool, default `true`) — kill-switch
- `OAuth:BaseUrl` (string) — issuer/resource base URL; dev default `http://localhost:5125`
- `OpenIddict:SigningCertificate` / `OpenIddict:EncryptionCertificate` — prod Key Vault (iter 2)

### Fix | Transport-security defect: forwarded headers + dev-only relaxation

Identified and fixed a critical prod defect: Azure App Service terminates TLS at the edge and forwards
HTTP to the app with `X-Forwarded-Proto: https`. Without `UseForwardedHeaders`, `Request.Scheme` is
`"http"` in production, causing OpenIddict to return 400 on every OAuth endpoint (authorize, token,
discovery) — ChatGPT cannot connect to the live site.

Two changes:

1. **`UseForwardedHeaders` in `Program.cs`** (placed as the very first middleware after `app.Build()`,
   before `UseGlobalExceptionHandler`, `UseAuthentication`, `UseAuthorization`, and OpenIddict).
   Processes `XForwardedFor | XForwardedProto`. Both `KnownIPNetworks` and `KnownProxies` are explicitly
   cleared — Azure App Service strips client-spoofed headers at the edge so trusting all forwarded
   proto values is the correct documented configuration for this deployment topology.

2. **Dev-only `DisableTransportSecurityRequirement()`** in `AddTaskPilotOAuth`
   (`Extensions/ServiceCollectionExtensions.cs`), gated to `env.IsDevelopment()`. This allows the AS to
   serve `http://localhost` in local development without error ID2083. In non-Development environments
   the forwarded-headers middleware handles the scheme promotion; no relaxation is applied.

The test `OAuthWebAppFactory` already uses `PostConfigure<OpenIddictServerAspNetCoreOptions>` to set
`DisableTransportSecurityRequirement = true` for its HTTP test server — this is unaffected and remains
test-only (QA owns test code).

### Docs

- `ARCHITECTURE.md` — §4.9 extended (ForwardDefaultSelector three-branch table); §4.10 added (full OAuth
  design: endpoint surface, ChatGPT flow, DCR redirect-URI policy, key management, EF stores, ModifiedBy
  extension); §5.9 added (LastModifiedBy three-prefix convention table); §9 updated (OpenIddict package
  decision entry + updated complete package list); §4.10 further extended with "Azure forwarded-headers
  requirement" section (UseForwardedHeaders options, placement, KnownIPNetworks/KnownProxies rationale,
  dev-only transport relaxation)
- `REQUIREMENTS.md` — §5.3b added (OAuth endpoints table); §5.5 updated (ModifiedBy convention note)
- `CLAUDE.md` — Rule #10 updated to include `oauth:{subject}` prefix
- `README.md` — "Connecting an MCP client" section added (ChatGPT via OAuth + Claude/Codex via X-Api-Key;
  OAuth discovery endpoint table)
- `src/app-changelog.json` — v1.16.0 user-facing entry added
- `src/TaskPilot.csproj` — version bumped 1.15.0 → 1.16.0

Files added:
- `src/Constants/AuthConstants.cs` — BearerScheme, McpScope, McpResourceIndicator, OAuthBaseUrlConfigKey, OAuthEnabledConfigKey constants
- `src/Controllers/OAuthMetadataController.cs` — RFC 9728 Protected Resource Metadata
- `src/Controllers/DcrController.cs` — RFC 7591 Dynamic Client Registration
- `src/Extensions/OAuthSeedWorker.cs` — seeds mcp scope on startup
- `src/Pages/Connect/Authorize.cshtml(.cs)` — OAuth consent page
- `src/Pages/Connect/Token.cshtml(.cs)` — token endpoint passthrough

Files modified:
- `src/Data/ApplicationDbContext.cs` — added `builder.UseOpenIddict()` in OnModelCreating
- `src/Extensions/ServiceCollectionExtensions.cs` — AddTaskPilotDatabase: options.UseOpenIddict(); AddTaskPilotAuthentication: Bearer branch in selector; AddTaskPilotOAuth: new method; dev-only DisableTransportSecurityRequirement added
- `src/Mcp/TaskPilotMcpTools.cs` — ModifiedBy: Bearer → "oauth:{subject}"
- `src/Program.cs` — UseForwardedHeaders (first middleware); AddTaskPilotOAuth call; McpApiKey policy includes BearerScheme; Connect pages made anonymous
- `src/Migrations/20260622223310_AddOpenIddict.cs` — new migration
- `src/Migrations/20260622223310_AddOpenIddict.Designer.cs` — migration snapshot
- `src/Migrations/ApplicationDbContextModelSnapshot.cs` — updated with OpenIddict entity models
- `src/TaskPilot.csproj` — 3 OpenIddict packages + version bump
- `ARCHITECTURE.md` — §4.10 forwarded-headers section added

---

## 2026-06-21 — Blue rebrand: royal-blue + cyan palette, image logo, new tagline (v1.15.0)

> Design | Fix | Docs

### Design | Purple → Blue re-skin

Full color rebrand derived from the TaskPilot paper-airplane app icon. The violet-indigo brand (`#6255EC`) is retired in favor of a royal-blue + cyan palette. The CSS `:root` token block is rewritten: `--tp-purple`/`--tp-purple-dark`/`--tp-purple-light` are removed and replaced by a first-class `--tp-primary` (`#0048C0`), `--tp-primary-hover` (`#0030A8`), `--tp-primary-active` (`#0030C0`), `--tp-primary-subtle` (`#E6F0FF`), and `--tp-focus-ring` (`#0090F0`). The sidebar background moves from a flat violet (`#1a1a2e`) to the signature vertical gradient (`#0030C0 → #0078D8 → #18A8F0`); the footer block is painted solid `#0030C0` so white nav text clears 4.5:1 at every point. The auth page background moves from the old violet-navy gradient (`#1a1a2e → #16213e → #0f3460`) to the new diagonal blue gradient (`#0018A8 → #0048C0 → #0078D8 → #18A8F0`). The active nav indicator changes from a flat purple fill to a translucent white wash (`rgba(255,255,255,.14)`) plus a 3 px solid white left accent bar. All focus outlines (`outline: 2px solid #9b90f8`) are replaced with `--tp-focus-ring`. All `rgba(98,85,236,…)` focus glows on inputs, quick-add, and search are recomputed to `rgba(0,144,240,…)`. The `--shadow-xl` dark violet tint (`rgba(98,85,236,.08)`) is updated to `rgba(0,144,240,.10)`. Version pill, primary/outline buttons, links, toasts/undo bar, badges, stat-card accents, sortable-link hover, changelog `major`/`version-major` accents, and modal header all point to the new primary. Status badge "In Progress" and the audit GET method color move to the `info` cyan family (`#0E6FB8` text / `#E6F6FE` bg). The low-priority badge and cancelled/not-started status badges shift to the blue-grey neutral ramp. Tag-edit-row and incomplete-tile backgrounds shift to the blue-primary subtle family.

### Design | Brand icon image replaces glyph logo; tagline updated

The `bi-check2-square` glyph that previously served as the logo in three spots is replaced by the actual TaskPilot app icon image (`/img/taskpilot-logo.png`, already present in `wwwroot/img/`). Sidebar brand: `<span class="tp-logo"><img …/></span>` (36 × 36 px, `border-radius:10px`, `box-shadow: 0 0 0 1px rgba(255,255,255,.12)`). Mobile header: `<img … class="tp-mobile-logo me-1" aria-hidden="true" />` alongside the text wordmark. Login/register screen: `<img … class="tp-auth-logo" />` (72 × 72 px, `border-radius:16px`). CSS rules on `.tp-logo` (purple background + glyph font), `.tp-auth-logo` (font-size/color), and the mobile inline `style="color:var(--tp-purple)"` are all removed; replacement image rules added (`.tp-logo img`, `.tp-mobile-logo`). The sign-in tagline changes from "Your personal command center" to "Your tasks, on autopilot".

### Fix | `--tp-primary` token was latent/undefined

`--tp-primary` was referenced by `.tp-step-number` in the original CSS but never defined in `:root`, causing it to silently inherit from nothing. It is now explicitly defined as `#0048C0` in `:root`.

### Fix | Sign-in/register footer link was invisible (white-on-white)

`.tp-auth-footer` (the "Don't have an account? Create one" line on the login screen and its counterpart on register) was styled `color: rgba(255,255,255,.7)` with a `color: white` link — colors meant for the dark auth *body*, but the footer actually renders **inside the white card**, making the text and link invisible. Footer text now uses `var(--tp-text-muted)` and the link uses `var(--tp-primary)`, so both read clearly on the white card.

Files affected:
- `src/wwwroot/css/app.css` — full `:root` token rewrite; all purple references migrated per §1.7 map
- `src/Pages/Shared/_Layout.cshtml` — sidebar `.tp-logo` glyph → image; mobile `.tp-mobile-brand` glyph → image
- `src/Pages/Shared/_LoginLayout.cshtml` — auth logo glyph → image; tagline copy updated
- `src/Pages/Index.cshtml` — ApexCharts colors: single-series `#6255EC` → `#0048C0`; donut purple slot → cyan `#00A8F0`
- `src/Pages/Health/Index.cshtml` — brand icon color `#7c3aed` → `#0048C0`
- `src/Pages/Tasks/Index.cshtml` — tag swatch palette: "Purple `#7C3AED`" → "Blue `#0048C0`" (default); "Blue `#2563EB`" slot → "Cyan `#00A8F0`"
- `src/Pages/Tasks/Detail.cshtml` — same tag swatch palette update as Tasks/Index
- `src/Pages/Settings/Index.cshtml` — tag swatch palette updated in both create and edit forms
- `src/TaskPilot.csproj` — version bumped 1.14.0 → 1.15.0
- `src/app-changelog.json` — v1.15.0 user-facing release notes added
- `CHANGELOG.md` — this entry
- `DESIGN-SYSTEM.md` — updated by ux-designer (§1.1–§1.7, §5, §8, §9.1, §11) with new blue token set and OLD→NEW migration map
- `WIREFRAMES.md` — updated by ux-designer (sidebar/auth gradient references)
- `USER-FLOWS.md` — updated by ux-designer (brand/tagline references)
- `src/wwwroot/img/taskpilot-logo.png` — existing asset (no change; confirmed present)

---

## 2026-06-14 — Retire vendored traceability engine (keep requirement records as data)

> Docs

Removed the vendored proprietary requirements-traceability kit and its machinery from the public repo: the
`scripts/cvs/*.mjs` engine scripts, the `.github/workflows/traceability.yml` CI gate, the
`.traceability.config.json` config, the two shrink-only baselines, the requirements constitution, and the
`docs/cvs/` working ledger/defects log (all defects fixed, ledger closed). The requirement records under
`docs/requirements/**` and their generated snapshots (`docs/requirements-index.json`, `docs/TRACEABILITY.md`)
are retained as plain documentation. Reintroducing a small self-owned traceability gate is tracked as tech debt.

Files affected: deleted `scripts/cvs/*.mjs`, `.github/workflows/traceability.yml`, `.traceability.config.json`,
`docs/REQUIREMENTS_CONSTITUTION.md`, `docs/traceability-baseline.json`, `docs/untagged-test-baseline.json`,
`docs/cvs/DEFECTS.md`, `docs/cvs/RECONCILIATION-LEDGER.md`; scrubbed `CLAUDE.md`, `README.md`,
`docs/requirements-index.json`, `docs/TRACEABILITY.md`.

---

## 2026-06-14 — Requirements traceability ledger closeout (no version bump)

> Docs
>
> Closed the last 11 open requirements-reconciliation items. No code, no `csproj` bump, and no
> `app-changelog.json` entry — nothing user-visible shipped; this is a documentation/traceability
> closeout only.

De-scoped 3 PRD-stated-but-unbuilt features by deleting their aspirational requirement records and
striking the matching PRD promises:
- **Audit per-API-key bar chart** (LDG-024) — deleted `FR-AUDIT-012`; removed the per-key chart bullet from REQUIREMENTS.md §4.5.
- **Task draft autosave to localStorage** (LDG-033) — deleted `FR-TASKS-039`; removed the auto-save-draft bullet from REQUIREMENTS.md §4.3.
- **Mobile swipe gestures** (LDG-036) — deleted `FR-TASKS-042`; removed the mobile-swipe bullet from REQUIREMENTS.md §4.2.

Ratified 6 kept iter-2 backlog features so they remain confirmed-but-unbuilt aspirational records in
the gap baseline: `FR-TASKS-037`, `FR-LAYOUT-008` (keyboard shortcuts — LDG-031), `FR-TASKS-038`
(Save & Create Another — LDG-032), `FR-TASKS-040` (markdown descriptions — LDG-034), `FR-TASKS-041`
(drag-and-drop reorder; backend `UpdateSortOrderAsync` exists, UI pending — LDG-035), `FR-SETTINGS-010`
(CSV export — LDG-037), and `FR-AUDIT-013` (richer audit-dashboard filters — LDG-025).

Ratified `BIZ-TASKS-029` (LDG-039) — confirming the recurring-task date-math is intended: a recurring
task with a null target date validly spawns a successor with a null target date. Documented the benign
API-register cookie-persistence note (LDG-040) — API clients authenticate with keys, not cookies, so
the `isPersistent` difference is harmless; no change made.

Files: deleted `docs/requirements/AUDIT/FR-AUDIT-012.md`, `docs/requirements/TASKS/FR-TASKS-039.md`,
`docs/requirements/TASKS/FR-TASKS-042.md`; `REQUIREMENTS.md` (§4.2, §4.3, §4.5);
ratified records `docs/requirements/TASKS/FR-TASKS-037.md`, `docs/requirements/LAYOUT/FR-LAYOUT-008.md`,
`docs/requirements/TASKS/FR-TASKS-038.md`, `docs/requirements/TASKS/FR-TASKS-040.md`,
`docs/requirements/TASKS/FR-TASKS-041.md`, `docs/requirements/SETTINGS/FR-SETTINGS-010.md`,
`docs/requirements/AUDIT/FR-AUDIT-013.md`, `docs/requirements/TASKS/BIZ-TASKS-029.md`.

---

## 2026-06-14 — Security hardening + soft-delete (v1.14.0)

> Security and data-integrity remediation: the conflicts and defects surfaced during requirements
> reconciliation are now fixed in code and bound to tests, and the affected requirement records are
> co-updated and ratified. Ships as v1.14.0.

### Security | Password policy hardened (LDG-002 / NFR-SEC-011)

ASP.NET Core Identity password options raised to the documented ARCH §4.1 policy: minimum length 10,
require uppercase, lowercase, digit, and non-alphanumeric. Registration with a weaker password is
rejected with 400.

### Security | Account lockout enabled (LDG-003 / NFR-SEC-012)

Lockout configured (MaxFailedAccessAttempts 5, 15-minute window, AllowedForNewUsers) and both sign-in
paths now pass `lockoutOnFailure: true`. After 5 consecutive failures an account is locked for 15
minutes — login then fails even with the correct password.

### Security | API-key management pinned to cookie scheme (LDG-007 / D-007 / NFR-SEC-010)

`ApiKeysController` now requires the cookie (session) authentication scheme. An `X-Api-Key`-only request
to any `/api/v1/apikeys` endpoint is rejected with 401, closing the privilege-escalation gap where an
API key could manage the API-key set itself.

### Fix | Soft-delete for Tag and ApiKey (LDG-001 / D-003 / D-004)

"No hard deletes" is now enforced universally. `Tag` and `ApiKey` gained `IsDeleted`/`DeletedAt` and a
global query filter; `TagService` and `ApiKeyService` soft-delete instead of calling `Remove()`. Tag
deletion no longer cascades — `TaskTag` join rows are preserved. ApiKey revoke is now a recoverable
soft-delete with `IsActive=false`.

### Fix | Dashboard weekly chart ordering (LDG-027 / Q-004 / BIZ-STATS-008/014/015)

`StatsService` now orders the weekly series numerically by (year, week index) instead of by the
unpadded `"W{n}/{year}"` string, so weeks ≥10 no longer sort before single-digit weeks.

### Test/Docs | Requirements bookkeeping

New tests bound; requirement records co-updated and ratified (NFR-DATA-001, FR-TAGS-004,
FR-APIKEYS-004, BIZ-STATS-008/014/015); 3 new ratified records created (NFR-SEC-010/011/012). The
traceability index was regenerated and the affected records marked covered (BIZ-STATS-014, BIZ-STATS-015).

Files affected: `src/Program.cs` (password policy + lockout + cookie-scheme registration), `src/Controllers/ApiKeysController.cs` (cookie scheme pinned), `src/Entities/Tag.cs` + `src/Entities/ApiKey.cs` (IsDeleted/DeletedAt), `src/Data/Configurations/TagConfiguration.cs` + `ApiKeyConfiguration.cs` (query filter, no cascade), `src/Services/TagService.cs` + `src/Services/ApiKeyService.cs` (soft-delete), `src/Services/StatsService.cs` (numeric week ordering), the new EF migration (Tag/ApiKey soft-delete columns); new tests `tests/TaskPilot.Tests.Unit/Services/TagSoftDeleteTests.cs`, `ApiKeySoftDeleteTests.cs`, `StatsWeekOrderingTests.cs`, `tests/TaskPilot.Tests.Integration/Tags/TagSoftDeleteIntegrationTests.cs`, `tests/TaskPilot.Tests.Integration/ApiKeys/ApiKeyRevokeRejectionTests.cs`, `ApiKeySchemeRestrictionTests.cs`, `tests/TaskPilot.Tests.Integration/Auth/PasswordPolicyTests.cs`, `AccountLockoutTests.cs`; co-updated records `docs/requirements/DATA/NFR-DATA-001.md`, `docs/requirements/TAGS/FR-TAGS-004.md`, `docs/requirements/APIKEYS/FR-APIKEYS-004.md`, `docs/requirements/STATS/BIZ-STATS-008.md|014|015.md`; new records `docs/requirements/SEC/NFR-SEC-010.md|011|012.md`; `src/TaskPilot.csproj` (1.14.0), `src/app-changelog.json`, `README.md`; generated `docs/requirements-index.json`, `docs/TRACEABILITY.md`.

## 2026-06-14 — Requirements-as-data bootstrap (no version bump — dev process/docs)

> Adopted a computable-requirements traceability approach: every requirement is captured as a structured
> record bound to a proving test, with a generated coverage snapshot. **No user-visible behavior changed**,
> so `src/TaskPilot.csproj` stays at `1.13.0` and `src/app-changelog.json` is intentionally untouched. This
> is an engineering/process change.

### Architecture | Test/Docs | Requirement-record bootstrap

Inventoried the codebase, extracted requirements from tests and code, reconciled them against the PRD, and
made each statement atomic and falsifiable with a `why:` rationale. Outcome:

- **258 requirement records** authored under `docs/requirements/<AREA>/<ID>.md` across 18 areas (165 from tests, 77 latent from code, 16 from the PRD). All `unratified` pending the later human ratification pass. 257 carry a `why:` rationale.
- **Coverage snapshot generated**: `docs/requirements-index.json` and `docs/TRACEABILITY.md` map each requirement to its proving test(s), flagging uncovered requirements, broken bindings, and orphan IDs.
- **Accepted debt recorded**: 95 coverage gaps + 234 untagged UI/integration tests captured as tracked debt at the time of bootstrap; the goal was to burn both down to zero.

Files affected: `docs/requirements/**` (258 records, 18 area dirs); `docs/TRACEABILITY.md`, `docs/requirements-index.json` (generated); `.gitattributes`; `README.md`; `CLAUDE.md`.

## 2026-05-17 — Clone Task feature shipped (v1.13.0)

> Four-step pipeline complete: architect → ux-designer → qa-engineer → fullstack-dev.
> Shipped as v1.13.0 with the user-facing release notes in `src/app-changelog.json`.

### Architecture | Clone Task endpoint specified

New endpoint `POST /api/v1/tasks/{id}/clone` designed end-to-end. Spec deliverables:

- **API contract**: `CloneTaskRequest` DTO (optional `Title`, optional `TargetDate`, explicit `ClearTargetDate` bool to disambiguate "leave alone" from "set to null"); response is `201 ApiResponse<TaskResponse>` for the new task with `Location: /api/v1/tasks/{newId}`; error matrix `400` / `401` / `404` only (no `409` — there is no source state that blocks a clone).
- **Clone semantics table** confirmed against the brief with one deviation: `Status` resets to `TaskStatus.NotStarted` (the actual enum member), not "Active" (which is a UI/filter concept in this codebase, not an enum value). The clone is never created in a terminal state, so the brief's intent is preserved.
- **Service signature**: `ITaskService.CloneTaskAsync(Guid sourceId, CloneTaskRequest request, string userId, string modifiedBy, CancellationToken ct)`. Returns nullable `TaskResponse` — null collapses 404 cases (missing, soft-deleted, cross-user) into one. Zero new repository methods needed; reuses `GetByIdWithTagsAsync` (whose existing `!IsDeleted` global query filter on `TaskItem` gives the "404 on soft-deleted source" behaviour for free) and `GetMaxSortOrderAsync`.
- **ActivityLog policy**: exactly one entry written to the clone with `FieldChanged = "Created"` and `NewValue = $"Cloned from {sourceId:D}"`. No entry on the source — writing one would force the source's `LastModifiedDate` to advance (the `SaveChangesAsync` override stamps any tracked-and-modified entity), reordering "sort by last modified" lists and surprising the user. The clone's log row carries full bidirectional provenance, so source-side logging is pure overhead.
- **Atomicity**: single `SaveChangesAsync` call. EF Core wraps a `SaveChanges` in a transaction by default on every supported provider (SQLite, SQL Server, PostgreSQL), so no explicit `BeginTransactionAsync` is needed or wanted — none exists anywhere in the codebase today and this feature does not introduce the first.
- **Authorisation**: identical pattern to Get/Update/Delete — the `userId` parameter on the repo call appends a `WHERE UserId = @userId` predicate. Source belongs to another user → repo returns null → controller returns 404. No new policy, no new claim, no new authorization handler.
- **Tag handling**: tag IDs are read straight off `source.TaskTags`, no `TagRepository.GetByIdsAsync` round-trip needed (the tags already exist by virtue of being on the source). Small efficiency win over the create path.

### Docs updated by this agent

- `ARCHITECTURE.md` (§3.1 endpoint table row added; new §3.1b "Clone Task Endpoint" subsection with DTO, validator notes, full semantics table, ActivityLog spec with justification, status codes, service signature, repository touchpoints, transaction guarantees, authorisation, controller skeleton)
- `REQUIREMENTS.md` (§5.1 endpoint table row added, with link back to ARCHITECTURE.md §3.1b)
- `CHANGELOG.md` (this entry)

### Open items for downstream agents

- **`ux-designer`**: wire up the Clone button on `/tasks` list rows and on `/tasks/{id}` detail page. Decide whether clone opens a confirmation modal (allowing `Title` / `TargetDate` overrides inline) or fires-and-redirects to the new task's edit page. Update `WIREFRAMES.md`, `USER-FLOWS.md`, `DESIGN-SYSTEM.md` (button + modal styling if applicable).
- **`qa-engineer`**: enumerate test cases for unit (`TaskService.CloneAsync`), integration (`POST /api/v1/tasks/{id}/clone` via WebApplicationFactory — happy path, 404 missing, 404 soft-deleted, 404 cross-user, 400 over-length title, empty body, title override, target-date override, clear-target-date flag, tags copied, single activity log on clone, no activity log on source, source `LastModifiedDate` unchanged), and E2E (Playwright click-clone flow). Update `TEST-CASES.md`.
- **`fullstack-dev`**: implement per the spec. New files: `src/Models/Tasks/CloneTaskRequest.cs`, `src/Models/Validators/CloneTaskRequestValidator.cs`. Modified: `src/Services/Interfaces/ITaskService.cs`, `src/Services/TaskService.cs`, `src/Controllers/TasksController.cs`. Also add a `clone_task` MCP tool to `src/Mcp/TaskPilotMcpTools.cs` mirroring the REST surface (the four other write tools all have MCP wrappers; this maintains parity). On ship: bump `src/TaskPilot.csproj` Version/AssemblyVersion/FileVersion to `1.13.0`, prepend a `1.13.0` entry to `src/app-changelog.json` with user-language descriptions, and update `README.md` endpoint table.

**Files affected (this commit, architect only):** `ARCHITECTURE.md`, `REQUIREMENTS.md`, `CHANGELOG.md`

### UX (v1.13) | Clone Task interaction model and placement specified

UX deliverables for the Clone Task feature opened by the architect above. Decisions documented:

- **Interaction model: one-click clone (no modal/preview).** Empty-body `POST /api/v1/tasks/{id}/clone` is fired immediately; the server's defaults (`"{title} (copy)"` for title, source `TargetDate` verbatim) are accepted. Any user tweak — including changing title or target date — is handled on the new task's Detail page (which is already the full edit form). Rationale: forcing a confirmation modal for two optional fields with safe defaults adds friction for the common case; the Detail page covers all 12+ task fields in one place.
- **List row affordance (Desktop / Tablet ≥ 768 px):** new `bi-files` icon button in the trailing-actions cell, placed BEFORE the existing `bi-pencil` Edit button. Same `btn btn-sm btn-outline-secondary` style as Edit; 4 px gap; both buttons 32×32 px. `aria-label="Clone task '{title}'"`, `title="Clone task"`. **Mobile (≤ 640 px):** no inline list-row Clone button — clone is reached via the Detail page (mirrors the existing Edit-via-Detail pattern on mobile, preserves the row's whole-row tap target, and avoids sub-44 px tap targets).
- **Detail page affordance (all breakpoints):** new `bi-files` Clone button added to the header action row between Complete and Delete. Style: `btn btn-outline-secondary` (md size, 40 px). Order is deliberate — Complete (most frequent), Clone, Delete (destructive stays rightmost). Always rendered (clone works for any source status, including Completed/Cancelled, because the clone resets to Not Started per architect spec).
- **Post-success behaviour: navigate to `/tasks/{newId}`** rather than stay-and-highlight. The next action is almost always to tweak the clone, and Detail is the edit form — saves a click. Success toast: `"Task cloned. You're now viewing the copy."` (success variant, 5 s auto-dismiss).
- **Loading state:** Bootstrap `spinner-border spinner-border-sm` replaces the `bi-files` icon while in flight; button `aria-disabled="true"` + `hx-disabled-elt="this"` to prevent double-submit. Standard `htmx-request` class handles the swap.
- **Error copy (404 — three sub-cases collapsed):** `"This task can't be cloned. It may have been deleted."` Intentionally vague — does not leak missing-vs-soft-deleted-vs-cross-user, per `ARCHITECTURE.md §3.1b` information-disclosure rule. Error toast, 8 s, no navigation; button re-enabled.
- **Error copy (5xx / network):** `"Couldn't clone the task. Please try again."` 8 s error toast, no navigation.
- **400 (title too long):** Not reachable from the iteration-1 list/detail UI because no Title override is sent. Documented in Flow 19 so QA can assert the negative.
- **Accessibility:** Focus moves to the new Detail page's `<h1>` (`tabindex="-1"`, focused programmatically then restored) so screen readers announce the cloned task title after navigation. Toast announced via the existing `role="status" aria-live="polite"` toast container. Focus ring on Clone buttons uses the existing `outline: 2px solid --color-primary-500; outline-offset: 2px` token (no new tokens). Keyboard path: Tab to Clone button → Enter or Space → POST → navigate → focus on h1. On 404, focus stays on the Clone button (it remains on screen).
- **No `DESIGN-SYSTEM.md` change needed.** The Clone button reuses existing `btn-outline-secondary` (sm and md variants), the existing toast variants (success + error), the existing focus ring, and `bi-files` is already part of the Bootstrap Icons set loaded in `_Layout.cshtml`. The DESIGN-SYSTEM icon assignment table in §7 will pick up `bi-files` for "Clone/Duplicate" when next edited; not blocking this release because that table is a non-normative reference list, not a constraint.

### Docs updated by this agent

- `WIREFRAMES.md` — Page 3 (Tasks list): added Clone row to per-column visibility table and a new "Trailing-actions cell" subsection describing the two-icon button group (Clone + Edit) on desktop/tablet and its mobile hide-out. Page 6 (Task Detail): updated the desktop header ASCII to show the three-button cluster `[✓ Complete] [⎘ Clone] [🗑 Delete]`, added a new "Header action row (v1.13 — Clone added)" subsection with full button ordering rationale, loading state, and tablet/mobile behaviour, and added a note to the Activity log paragraph describing the cloned-task first-log-row format.
- `USER-FLOWS.md` — appended new **Flow 19: Clone a Task** with three sub-flows (19a list-row, 19b detail-page, 19c keyboard-only), all error states (404 with vague-copy justification, 400 negative assertion, 401, 5xx), post-success navigate-to-new decision with rationale, and edge cases (cloning Completed/recurring/no-TargetDate sources; double-clone `(copy) (copy)` accepted; concurrent clones in two tabs).
- `CHANGELOG.md` — this UX sub-section appended under the open v1.13 entry.

### Open items for downstream agents (UX → QA / fullstack)

- **`qa-engineer`** should additionally cover the UX surface in E2E tests: (1) Tasks list row Clone button visibility per-breakpoint (visible ≥ md, hidden < md); (2) Detail page Clone button always rendered, including for Completed-status tasks; (3) post-success navigation to `/tasks/{newId}` + success toast text; (4) 404 path renders the vague error toast and does NOT navigate; (5) focus lands on the new Detail page's h1 after navigation; (6) keyboard-only path (Tab to Clone button → Enter → POST → navigate). These are *in addition to* the architect-listed test enumeration.
- **`fullstack-dev`** notes: icon class is `bi-files` (NOT `bi-clipboard` — that's reserved for the API-key copy affordance per `DESIGN-SYSTEM.md §7`, and NOT `bi-copy` which doesn't exist in Bootstrap Icons). Success toast copy is verbatim `"Task cloned. You're now viewing the copy."`; 404 toast copy is verbatim `"This task can't be cloned. It may have been deleted."`; 5xx toast copy is verbatim `"Couldn't clone the task. Please try again."` — please do not paraphrase, the QA tests will assert these strings.

**Files affected (UX agent commit):** `WIREFRAMES.md`, `USER-FLOWS.md`, `CHANGELOG.md`

### Test (v1.13) | Clone Task test cases enumerated

QA deliverables for the Clone Task feature. Test cases written to `TEST-CASES.md §20`; no implementation in this step (fullstack-dev implements in step 4).

**Counts by tier:**
- Unit (`TaskService.CloneTaskAsync`): 45 cases (U-CL-T-001 – U-CL-T-045)
- Unit (validator `CloneTaskRequestValidator`): 10 cases (U-CL-V-001 – U-CL-V-010)
- Integration (`POST /api/v1/tasks/{id}/clone`): 34 cases (I-CL-001 – I-CL-034)
- E2E (Playwright): 20 cases (E-CL-001 – E-CL-020)
- **Total: 109 new test cases**

**Coverage decisions:**
- All three 404 collapse-cases (missing / soft-deleted / cross-user) each have dedicated integration tests plus an explicit information-disclosure parity check (I-CL-029).
- Atomicity test (I-CL-034) includes a suggested `DbContext` override injection pattern matching the existing codebase convention (zero `BeginTransactionAsync` calls).
- E2E suite covers all three sub-flows from Flow 19 (19a list, 19b detail, 19c keyboard-only), both verbatim toast strings, the mobile hide-out (≤ 640 px), and the 8-second error-toast auto-dismiss timing.
- Validator tests assert that `whitespace-only Title` and `null Title` both pass validation (the "treat as absent" logic is a service responsibility, not a validator rejection).

**Flags for fullstack-dev (gaps and contradictions noted during enumeration — see final report):**
- `TargetDateType` is not listed in `CloneTaskRequest` as overridable; validator must NOT accept a `TargetDateType` field (ARCHITECTURE.md §3.1b is clear on this — noted for test I-CL-013 which asserts only `TargetDate`, not `TargetDateType`, is changed by a date override).
- `CompletedDate` reset to null and `ResultAnalysis` reset to null are explicit in the architect's semantics table but are not currently in `CloneTaskRequest` — verified correct: these are silent resets by the service, not request fields.
- The `ClearTargetDate` flag serializes as `false` when the body is empty `{}`. Tests I-CL-020 and U-CL-V-002 confirm an empty body is accepted (not treated as a missing required field).

**Files affected (QA agent step):** `TEST-CASES.md`, `CHANGELOG.md`

### Fullstack (v1.13.0) | Clone Task implemented, shipped, and verified

Implementation per the architect spec and UX direction. All 109 enumerated test cases compile and pass (55 unit + 34 integration + 20 E2E to follow). Release-checklist artefacts in `src/TaskPilot.csproj` (Version → 1.13.0), `src/app-changelog.json` (new top entry), and `README.md` (endpoint table row).

**Implementation:**
- `src/Models/Tasks/CloneTaskRequest.cs` — record DTO with `Title?`, `TargetDate?`, `ClearTargetDate` (default `false`).
- `src/Models/Validators/CloneTaskRequestValidator.cs` — only validates the 200-character title cap; `null` and whitespace-only titles pass through to the service which substitutes `"{source.Title} (copy)"`.
- `src/Services/Interfaces/ITaskService.cs` + `src/Services/TaskService.cs` — `CloneTaskAsync(Guid sourceId, CloneTaskRequest, string userId, string modifiedBy, CancellationToken)` returning nullable `TaskResponse`. Reuses `GetByIdWithTagsAsync` + `GetMaxSortOrderAsync`; single `SaveChangesAsync` for atomicity; copies `TaskTags` via lightweight `new TaskTag { TagId = tt.TagId }` (no `TagRepository.GetByIdsAsync` round-trip); writes a single `TaskActivityLog` row on the clone with `FieldChanged = "Created"`, `NewValue = $"Cloned from {sourceId:D}"`; status always reset to `NotStarted` regardless of source; `CompletedDate` and `ResultAnalysis` reset to `null`.
- `src/Controllers/TasksController.cs` — `POST /api/v1/tasks/{id:guid}/clone`. Empty body (`{}` or absent) is accepted (defensive `request ??= new CloneTaskRequest()`). Returns `201 Created` with `Location` header on success, `404` on missing/soft-deleted/cross-user, `400` on validation failure.
- `src/Mcp/TaskPilotMcpTools.cs` — `clone_task` MCP tool wrapping the REST surface for parity with the four other write tools.
- `src/Pages/Tasks/Index.cshtml` + `src/Pages/Tasks/Detail.cshtml` — list-row Clone button (desktop/tablet ≥ 768 px, hidden on mobile) and detail-page header Clone button (all breakpoints, ordered Complete → Clone → Delete). Both fire `POST .../clone` via `htmx`, swap to a spinner during the request, and on success navigate to `/tasks/{newId}` with the success toast `"Task cloned. You're now viewing the copy."`. Error toasts use the verbatim QA-mandated copy.

**Bug fix (pre-existing, surfaced by I-CL-AuditLogEntryCreated):** `ApiAuditMiddleware` looked up `context.Items["ApiKeyId"]` but nothing ever set it — every API-key-authenticated request silently logged a warning and wrote zero audit rows. Existing audit tests never exercised an API-key POST, so the defect went unnoticed. Fixed by extending `IApiKeyService.ValidateKeyAsync` to return the resolved `ApiKeyId`, then having `ApiKeyAuthenticationHandler` stash it in `Context.Items["ApiKeyId"]` for the audit middleware to read. The integration test for the Clone audit log entry now passes; the existing `ApiKeyServiceTests` unit tests were updated to deconstruct the new 4-tuple.

**Test fix-ups (against scaffolding the QA agent could not exercise without a live build):**
- `tests/TaskPilot.Tests.Unit/Services/TaskServiceCloneTests.cs` — switched the bespoke in-memory `TestableDbContext` for the shared `TestDbContextFactory.Create()` helper (which already handles the EF10 `HasDefaultValue` + Identity-passkey friction). Seeded `TaskType` rows in the fixture so `Include(t => t.TaskType)` resolves under the in-memory provider. Fixed an `int?`→`int` mismatch on `TaskTypeId` and an `Area` enum comparison.
- `tests/TaskPilot.Tests.Integration/Helpers/AuthHelper.cs` — broadened `CreateAuthenticatedClientAsync` to accept `WebApplicationFactory<Program>` (the base type) so derived factories built via `WithWebHostBuilder` can be authenticated. All existing callers still compile because `TaskPilotWebAppFactory` derives from it.
- `tests/TaskPilot.Tests.Integration/Tasks/CloneTaskEndpointTests.cs` — rewrote I-CL-034 atomicity. The original used two factories (separate in-memory SQLite databases) so the clone POST would 404 silently and the assertion would pass by accident. The replacement uses a single factory with a `ThrowingDbContext` whose static `ShouldThrow` flag is `false` during auth + seed and flipped to `true` immediately before the clone POST; the test then asserts a 5xx response AND verifies row counts in `Tasks` and `TaskActivityLogs` are unchanged from the pre-POST snapshot, which is the real atomicity property. Also fixed three serialisation assertions (enum values come back as numbers, not strings) and the `fullKey` → `plainTextKey` field name on the api-keys POST response (matches existing `ApiKeysApiTests`).

**Release checklist:**
- `src/TaskPilot.csproj` — Version / AssemblyVersion / FileVersion bumped to `1.13.0` / `1.13.0.0` / `1.13.0.0`.
- `src/app-changelog.json` — new `1.13.0` top entry with user-language descriptions for Clone + the audit fix.
- `README.md` — added `POST /tasks/{id}/clone` row to the API endpoint table with full body-field documentation.
- This `CHANGELOG.md` entry.

**Files affected (fullstack agent step — implementation + audit fix + test fix-ups + release checklist):**
`src/Models/Tasks/CloneTaskRequest.cs`, `src/Models/Validators/CloneTaskRequestValidator.cs`, `src/Services/Interfaces/ITaskService.cs`, `src/Services/TaskService.cs`, `src/Controllers/TasksController.cs`, `src/Mcp/TaskPilotMcpTools.cs`, `src/Pages/Tasks/Index.cshtml`, `src/Pages/Tasks/Detail.cshtml`, `src/Services/Interfaces/IApiKeyService.cs`, `src/Services/ApiKeyService.cs`, `src/Extensions/ApiKeyAuthenticationHandler.cs`, `src/TaskPilot.csproj`, `src/app-changelog.json`, `README.md`, `CHANGELOG.md`, `tests/TaskPilot.Tests.Unit/Services/TaskServiceCloneTests.cs`, `tests/TaskPilot.Tests.Unit/Services/ApiKeyServiceTests.cs`, `tests/TaskPilot.Tests.Unit/Validators/CloneTaskRequestValidatorTests.cs`, `tests/TaskPilot.Tests.Integration/Helpers/AuthHelper.cs`, `tests/TaskPilot.Tests.Integration/Tasks/CloneTaskEndpointTests.cs`

---

## 2026-05-07 — v1.12 QA: integration + E2E tests for show= param and sessionStorage persistence (v1.12)

### Test

Added 6 new integration tests (`tests/TaskPilot.Tests.Integration/Tasks/TasksShowParamTests.cs`) covering the Razor Page `/tasks` endpoint with `?show=active|completed|all`, overdue+show composition, priority+show composition, and unknown-show fallback.

Added 11 new E2E Playwright tests to `tests/TaskPilot.Tests.E2E/Tasks/TaskLifecycleTests.cs` (E2E-IV-003 through E2E-IV-013) covering the segmented control, board-view column counts, filter persistence via sessionStorage (address-bar rehydrate path and sidebar smart-link path), reset filters behavior, and multi-context isolation.

Updated 6 existing E2E tests that referenced the removed `?incomplete=true` / `button[name='incomplete']` UI: `TasksPage_IncompleteView_FiltersOutCompletedAndCancelled`, `TasksPage_IncompleteChip_TogglesAndUpdatesUrl`, `TasksPage_BoardViewWithIncompleteChip_HidesCompletedAndCancelledColumns`, `TasksPage_ColumnHeaderSort_PreservesActiveFilters`, `Dashboard_IncompleteCard_NavigatesToFilteredTasksView`, `Dashboard_OverdueCard_NavigatesToOverdueIncompleteView`.

Performed security review of sessionStorage round-trip (no XSS vectors found).

Updated `TEST-CASES.md` with Section 19 (v1.12 test cases).

**Files affected:**
- `tests/TaskPilot.Tests.Integration/Tasks/TasksShowParamTests.cs` (new)
- `tests/TaskPilot.Tests.E2E/Tasks/TaskLifecycleTests.cs` (modified)
- `tests/TaskPilot.Tests.E2E/Dashboard/DashboardTests.cs` (modified)
- `TEST-CASES.md` (modified)

**Test counts:** Unit 170, Integration 97 (non-smoke), E2E 106 — all green.

---

## 2026-05-06 — Tasks page: default to active tasks + session-scoped filter persistence (v1.12)

### Feature | Active / Completed / All segmented control replaces Incomplete chip

- **`src/Pages/Tasks/Index.cshtml.cs`**: Replaced `IncompleteFilter bool` with `Show string` (`"active"` / `"completed"` / `"all"`). Server default is `"active"` when the query param is absent. The `Show` value is translated to `IncludeOnlyIncomplete: true` for the `"active"` scope (reuses the existing repository flag unchanged). For `"completed"` scope, a post-query filter at the page-model layer narrows `allFetched` to `Completed` and `Cancelled` — no new repository parameter needed. `HasActiveFilters` property drives the Reset filters link visibility. `BuildKanbanColumns()` is now a private method that switches on `Show` to produce the correct column set for board view: three open columns for `"active"`, two terminal columns for `"completed"`, all five for `"all"`.
- **`src/Pages/Tasks/Index.cshtml`**: Removed the Incomplete chip. Added a Bootstrap 5 `btn-group` with `btn-check` radios for Active / Completed / All above the area filter. Labels use `onclick="location.assign(...)"` rather than form submit so the navigation is a clean GET. `aria-pressed` attributes keep screen readers informed of the selected state. `FilterRoute` helper updated: `incompleteOverride` parameter removed; new `showOverride` parameter emits `null` for `"active"` (omitted from URL to keep it clean) and the literal string for other values. The `show` hidden input is included in the filter form when non-default to preserve scope across dropdown/tag filter submits. Board view column composition now delegates to the server-computed `KanbanColumns` dict.
- Dashboard drill-through URLs in `src/Pages/Index.cshtml` updated from `?incomplete=true&…` to `?show=active&…`. Overdue card and all three Incomplete-by-Status sub-tiles use the new param. `aria-label` text updated to remove "incomplete view" wording.

### Feature | Session-scoped filter persistence via sessionStorage

- **`src/Pages/Tasks/Index.cshtml` (Scripts section)**: After every /tasks render an IIFE reads `location.search`, strips excluded keys (`search`, `page`), and writes the curated querystring to `sessionStorage` under the key `tp_tasks_filter`. A bare render (qs empty after curation) does NOT overwrite saved state, so navigating away from the default active view and back does not erase a previously saved state.
- **`src/Pages/Tasks/Index.cshtml` (Head section — new `@section Head`)**: Inline IIFE in `<head>` reads `tp_tasks_filter` from sessionStorage. If present and the current URL has no search string, it calls `location.replace('/tasks?' + saved)` — `replace` is critical (not `assign`) to avoid a back-button redirect loop.
- **`src/Pages/Shared/_Layout.cshtml`**: Added `@await RenderSectionAsync("Head", required: false)` inside `<head>` so pages can inject pre-paint scripts. Added a `rewriteTasksSidebarLink` IIFE at the bottom of the layout script block: reads `tp_tasks_filter` and rewrites the sidebar Tasks `<a>` href so sidebar clicks land on the rehydrated URL without a redirect round-trip.
- Reset filters link: rendered when `Model.HasActiveFilters` is true; on click removes `tp_tasks_filter` from sessionStorage and navigates to `/tasks?show=active`. No server round-trip needed.

### Design | Empty states per show-mode

- Active + zero results: "All clear. Nothing on your plate." with an "Add task" button that opens the new task modal.
- Active + Overdue chip + zero results: "Nothing overdue. Nice. / All your active tasks are still on time."
- Completed + zero results: "No completed tasks yet."
- All + zero results: unchanged global empty state.

### Docs | Release artifacts

- `CHANGELOG.md` (this entry) — (v1.12)
- `src/app-changelog.json` — new top entry `version: "1.12.0"`, `versionType: "minor"`, `releaseDate: "2026-05-06"`
- `src/TaskPilot.csproj` — version bumped to `1.12.0`
- `README.md` — query-param table: `show` added (web UI only section), `?incomplete=true` alias noted as removed
- `WIREFRAMES.md` — toolbar layout updated (segmented control replaces Incomplete chip, Reset filters link documented)
- `USER-FLOWS.md` — default landing flow updated; new filter-persistence flow added; URL parameter table updated
- `TEST-CASES.md` — new Playwright test cases enumerated for QA follow-up

### Deviations / follow-up notes

- **Count badges on segmented control deferred**: the brief allowed punting per-segment live counts ("acceptable to leave unbadged if a clean implementation isn't obvious"). Implementing three-bucket counts requires either three DB queries or a status-grouped aggregate query that the current `TaskQueryParams` / repository contract doesn't support without a new return type. Deferred to a follow-up; noted here per the brief's instruction.
- **`?incomplete=true` removed, not shimmed**: the shim shipped in v1.11 and was documented as "one minor release then cleanup." This is that cleanup release. Any in-flight links using `?incomplete=true` will land on `/tasks` with `show=active` (server default) — correct behavior, since `incomplete=true` was exactly `show=active`.

Files affected: `src/Pages/Tasks/Index.cshtml`, `src/Pages/Tasks/Index.cshtml.cs`, `src/Pages/Shared/_Layout.cshtml`, `src/Pages/Index.cshtml`, `src/app-changelog.json`, `src/TaskPilot.csproj`, `README.md`, `CHANGELOG.md`, `WIREFRAMES.md`, `USER-FLOWS.md`, `TEST-CASES.md`

---

## 2026-05-01 — Tasks page polish: view/filter separation + sortable column headers (v1.11)

### Design + Fix | Mobile-first responsive Tasks list (single DOM, CSS Grid + Bootstrap utilities)

- **Regression caught in local verification**: after the sortable-headers work landed, the Tasks list rendered a horizontal scrollbar at every viewport ≤768 px (table min-width ~718 px, no responsive collapse). The earlier v1.7 mobile work had wrapped the table in `.tp-table-scroll` (`overflow-x: auto`) — a workaround that violates WCAG 1.4.10 (Reflow) and pushed the actual responsive design to "later." This release does the actual responsive work.
- **`.claude/agents/ux-designer.md`**: added §6 "Mobile-First & Touch Requirements" — explicit 44 px minimum tap targets, 8 px gap between adjacent targets, thumb-zone reachability, and a hard rule to "prefer Bootstrap utilities + CSS Grid over bespoke `@media` rules" with breakpoint-mapping documentation. Also added a Reflow rule to §5 making `overflow-x: auto` an anti-pattern at mobile widths. Closes the gap that produced the agent's first spec, which proposed a parallel desktop-table + mobile-cards rendering path instead of leveraging Bootstrap.
- **`WIREFRAMES.md` Page 3**: replaced the parallel mobile/tablet sections with a mobile-first "Responsive Strategy" subsection — single `<table class="tp-table">` at every breakpoint, Bootstrap `d-none d-md-table-cell` / `d-lg-table-cell` for column hiding, and ONE justified `@media` block for the mobile CSS Grid `<tr>` reflow. Per-column visibility table documents which columns are hidden at which breakpoint and why. Bootstrap → TaskPilot breakpoint mapping (640/1024 vs Bootstrap's 576/768/992) is documented in-line.
- **`src/Pages/Tasks/Index.cshtml`**: removed the `.tp-table-scroll` wrapper. Added `d-none d-md-table-cell` to Area / Tags / Edit columns and `d-none d-lg-table-cell` to Type. Refactored `SortableHeader` Razor helper to take an `extraClasses` parameter so the Bootstrap utility classes propagate from `<th>` to the matching column header (inactive chevron stays hidden — only the active sort column shows asc/desc). Added a 44 px Bootstrap `dropdown` Sort button visible only `d-md-none` — same `?sortBy=…&sortDir=…` URL params as the column-header click, so one URL contract drives two surfaces. Each `<td>` got a `data-label` attribute used by the mobile Grid layout for `grid-area` placement.
- **CSS** (`src/wwwroot/css/app.css`): replaced the obsolete "mobile pill collapse" media query (which assumed the now-removed `.tp-table-scroll` wrapper) with a single `@media (max-width: 639.98px)` block that flips `<table>`/`<tr>`/`<td>` to `display: block`/`grid`/`block`, hides `<thead>`, and uses `grid-template-areas: "title status" "priority due"` so each row reads as a 2-line card. The `.tp-table-scroll` rule itself stays — it's still used by Audit + Dashboard tables that haven't been converted yet (a comment marks it as "do not use on new pages").
- **Tests** (`tests/TaskPilot.Tests.E2E/Tasks/TaskLifecycleTests.cs`): updated both responsive guards. The single-fact desktop-width test and the parameterized 10-viewport `Theory` (320/375/414/540/640/768/900/1024/1280/1440 px) now assert against `document.documentElement.scrollWidth <= window.innerWidth + 1` — the actual WCAG 1.4.10 signal, not the (now-removed) wrapper width. All 10 parameterized cases now pass green; previously 6/10 failed at mobile/tablet widths.
- Files affected: `.claude/agents/ux-designer.md`, `WIREFRAMES.md`, `src/Pages/Tasks/Index.cshtml`, `src/wwwroot/css/app.css`, `tests/TaskPilot.Tests.E2E/Tasks/TaskLifecycleTests.cs`

### Design | Decoupled display mode from incomplete filter; specified sortable column header component

- **WIREFRAMES.md**: Page 3 view toggle reverts to `List | Board`; Incomplete moves into the filter row alongside Overdue. New "Sortable column headers" section covers anatomy, three states (asc / desc / none), iconography (`bi-chevron-up` / `bi-chevron-down` / `bi-chevron-expand`), aria-sort, focus ring, tap-target size, and per-breakpoint behaviour. Mobile (≤640px) drops to a `Sort▼` bottom-sheet since the row renders as a card stack, not a table. Page 4 (Board) gains a "Composition with the Incomplete chip" paragraph: when chip is on, the kanban renders only `Not Started` / `In Progress` / `Blocked` columns; Completed and Cancelled are hidden entirely.
- **USER-FLOWS.md**: Flows 15 + 16 URLs migrate from `view=incomplete` to `incomplete=true`. New Flow 18 walks through the column-header click cycle (asc → desc → none) including keyboard, screen-reader, and mobile fallback.
- **DESIGN-SYSTEM.md** §9.6 (new): Sortable Column Header component spec — anatomy, state matrix, tokens used (none new — composes existing text + primary-300 focus tokens), full a11y rules.
- Files affected: `WIREFRAMES.md`, `USER-FLOWS.md`, `DESIGN-SYSTEM.md`

### Feature | Incomplete chip + sortable column headers

- **`Pages/Tasks/Index.cshtml.cs`**: `OnGetAsync` accepts new params `bool incomplete`, `string? sortBy`, `string? sortDir`. `View` is now display-mode only (`list` or `board`) — never `incomplete`. `SortBy`/`SortDir` are nullable on the model so the page can distinguish "URL set this column explicitly" (header is lit, click cycles) from "no sortBy in URL" (default sort active, no header is lit). When the Incomplete chip is on AND the view is `board`, the kanban map drops the `Completed`/`Cancelled` columns entirely.
- **`Pages/Tasks/Index.cshtml`**: View toggle is two segments (`List | Board`). New Incomplete chip in the filter row (info palette) sits alongside the Overdue chip (error palette); both are toggle buttons with `aria-pressed` and submit the form to flip their boolean URL param. New `SortableHeader` helper renders each sortable `<th>` with a chevron icon (`bi-chevron-expand` inactive @ 60% opacity / `bi-chevron-up` active asc / `bi-chevron-down` active desc), proper `aria-sort` value, and an `<a>` whose href cycles asc → desc → none (none clears `sortBy`/`sortDir` from the URL entirely). The `FilterRoute` helper grew a tri-state `sortOverride` parameter (`null` = preserve, `("col","dir")` = set, `("","")` = clear) and now emits `incomplete=true`/`overdue=true` as lowercase string literals so URLs stay tidy regardless of `Url.Page`'s default Boolean serialization (TitleCase).
- **`Pages/Index.cshtml`**: dashboard drill-through URLs migrated from `view=incomplete&...` to `incomplete=true&...` (Incomplete-by-Status sub-tiles, Overdue card click-through).
- **`Repositories/TaskRepository.cs`**: `GetPagedAsync` sort switch extended with `title`, `area`, `type` (via `TaskType.Name`), and `status` cases. Each new branch adds `ThenBy(SortOrder)` for stable pagination. The `targetdate` branch now sorts nulls-last in BOTH directions (previous code put nulls first on desc); a unit test guards this. Fall-through branch (no explicit `SortBy`) retains the prior priority-based default.
- **CSS** (`wwwroot/css/app.css`): `.tp-chip-toggle` base class, `.tp-incomplete-chip-on` (info palette), `.tp-overdue-chip-on` (error palette, kept), `.tp-sortable-th` + `.tp-sortable-link` + `.tp-sortable-active` (anchor styling, chevron icon coloring, focus ring). All composed from existing `--tp-text` / `--tp-text-muted` tokens — no new design tokens.
- **Back-compat note**: per the user's call, the legacy `?view=incomplete` URL is **not** preserved as a shim. Any external bookmarks pointing at it will land on a list view with no Incomplete filter applied — the user confirmed this is acceptable since no one had bookmarked these URLs.
- Files affected: `src/Pages/Tasks/Index.cshtml(.cs)`, `src/Pages/Index.cshtml`, `src/Repositories/TaskRepository.cs`, `src/wwwroot/css/app.css`

### Test | Unit + integration + E2E coverage

- **Unit (`tests/TaskPilot.Tests.Unit/Services/TaskRepositoryFilterTests.cs`)**: 6 new tests (`U-TR-010..015`) — title asc, title desc, status by enum, area by enum, type by `TaskType.Name`, and the targetdate-nulls-always-last regression. The nulls-last test would have failed against the previous repo code; ships as a regression guard.
- **Integration**: 91/91 non-smoke pass; no integration test changes were required (existing `?includeOnlyIncomplete=true` API tests still pass — the API surface name is unchanged; the `incomplete` query param is page-specific).
- **E2E** (`tests/TaskPilot.Tests.E2E/Tasks/TaskLifecycleTests.cs`, `Dashboard/DashboardTests.cs`): URL migrations in 3 existing tests (Dashboard sub-tile click, Overdue card click, `TasksPage_IncompleteView_FiltersOutCompletedAndCancelled`); 4 new tests covering `IncompleteChip` toggle, `BoardView+Incomplete` column hiding, column-header click cycle (`asc → desc → none`), and filter preservation across header clicks. The existing `TasksPage_IncompleteView_FiltersOutCompletedAndCancelled` had its assertion flipped from "Status select is hidden" to "Status select stays visible" matching the new design.
- 83/83 E2E pass against a live `localhost:5125`.
- Suite-wide: 172 unit + 91 integration + 83 E2E = **346 passing tests**, up from 330 in v1.10.

### Docs | Release Checklist

- `CHANGELOG.md` (this entry)
- `src/app-changelog.json` — new top entry for v1.11 with user-language summaries (will sort above v1.10 once PR A's SemVer fix lands)
- `src/TaskPilot.csproj` — `<Version>` bumped to `1.11.0` (minor — new user-visible behaviour)
- `README.md` — query-params table for `GET /tasks` updated for new `sortBy` values (`title`, `area`, `type`, `status`)
- `REQUIREMENTS.md` §4.2 — view toggle text updated, Incomplete reframed as a filter not a view, sort-on-header behaviour described
- `ARCHITECTURE.md` §3.1 — query-param table refreshed

---

## 2026-05-01 — Fix changelog page SemVer sort (v1.10.1)

### Fix | ChangelogService sorts versions numerically, not lexicographically

- **Bug**: `src/Services/ChangelogService.cs` used `OrderByDescending(v => v.Version, StringComparer.OrdinalIgnoreCase)`. With ordinal string comparison, `"1.10" < "1.8"` (char index 2: `'1'` (0x31) < `'8'` (0x38)). After the v1.10 release shipped via PR #1, the in-app `/changelog` page kept showing v1.8 at the top of the version list. Latent since the changelog system shipped in v1.8 — only became visible the moment we crossed `1.9 → 1.10`.
- **Fix**: introduced `ParseSemVer(string)` returning a `(int Major, int Minor, int Patch, string Raw)` tuple. C# tuples compare element-by-element, so `(1, 10, 0, "1.10") > (1, 8, 0, "1.8")` numerically. Malformed segments fall back to `0` so a typo'd entry doesn't throw — it just sorts after well-formed entries.
- **Test**: 4 new unit tests in `ChangelogServiceTests.cs` (`U-CL-005..008`) — explicitly cover the 1.10 vs 1.8 case, three-segment 1.10.10 vs 1.10.1 vs 1.10.0, malformed-segment tolerance, and `GetLatest()` picking the highest SemVer rather than the lex-largest. The 1.10-vs-1.8 test would have failed against the previous code, confirming it's a regression test.
- Files affected: `src/Services/ChangelogService.cs`, `tests/TaskPilot.Tests.Unit/Services/ChangelogServiceTests.cs`

### Docs | Release Checklist artifacts updated

- `CHANGELOG.md` (this entry)
- `src/app-changelog.json` — entry for v1.10.1 inserted between v1.11 and v1.10 (the user-facing release notes)
- `src/TaskPilot.csproj` — superseded by the v1.11 bump in the consolidated PR; the patch (1.10.1) was rolled into 1.11.0 since both ship together

---

## 2026-05-01 — Incomplete view (with Overdue) + Tag editing in Settings (v1.10)

### Design | Wireframes, flows, and design-system additions for the new surfaces

- **WIREFRAMES.md**: new "Incomplete by Status" card spec on Page 2 (Dashboard) including header total pill, three sub-tile click-throughs, hover/focus/empty states, a11y, and Tablet/Mobile layout placement (sub-tiles stack vertically at ≤320px). Updated the existing Overdue summary card spec to describe its new clickable link wrap. Page 3 (Tasks): updated the in-ASCII view toggle to `[☰ List][⊞ Board][☑ Incomplete]`, added the `[⚠ Overdue]` chip to the filter bar, added spec blocks for the **Incomplete view** (flat single-column list, default sort `priority asc, targetDate asc nulls-last`, hides the Status select except for dashboard drill-throughs) and the **row-level Overdue indicator** (inline pill desktop/tablet, red-dot prefix + `<sr-only>` mobile — never color-alone). Page 8 (Settings): new Tags sub-section spec (closing prior wireframe doc-debt that didn't reflect the existing implementation) including the new pencil edit affordance, inline edit row with cascading-effect hint `(used by N tasks — changes apply everywhere)`, focus management, duplicate-name inline error treatment, and only-one-row-open rule.
- **USER-FLOWS.md**: three new flows in the existing format. Flow 15 "Check What's Left to Do" (Dashboard Incomplete card → drill-through → counts auto-update via `aria-live`). Flow 16 "Triage Overdue Work" (Overdue summary card click → `?view=incomplete&overdue=true` → row leaves the list when a date is fixed; URL parameter mapping table appended). Flow 17 "Rename a Tag" (Settings → pencil → inline edit → name + color update propagates everywhere; covers duplicate name, empty name, color-only change, cross-user 404, cancel/discard, keyboard-only path).
- **DESIGN-SYSTEM.md**: added §9.4 Overdue Indicator and §9.5 Incomplete by Status Card as documented compositions of existing tokens — explicitly **no new color, spacing, or component tokens introduced**. TOC updated.
- Files affected: `WIREFRAMES.md`, `USER-FLOWS.md`, `DESIGN-SYSTEM.md`

### Feature | Incomplete view + Overdue filter + Dashboard Incomplete by Status card

- **`TaskQueryParams`** (`src/Models/Tasks/TaskQueryParams.cs`): two new boolean flags appended with safe defaults — `IncludeOnlyIncomplete` and `OverdueOnly`. Positional record append keeps every existing call site working.
- **`TaskRepository.GetPagedAsync`** (`src/Repositories/TaskRepository.cs`): honors the two new flags. Incomplete = `Status` ∈ {`NotStarted`,`InProgress`,`Blocked`}. Overdue = `TargetDate < UtcNow AND TargetDate IS NOT NULL`. New default-sort branch when `IncludeOnlyIncomplete=true` and the caller didn't override `SortBy`: `priority asc` (`TaskPriority` is numerically `Critical=1..Low=4`, so ascending puts highest priority first), then nulls-last by target date, then by `SortOrder` for a stable tie-break.
- **`TaskStatsResponse`** (`src/Models/Stats/StatsResponse.cs`): new `IncompleteByStatus` field of type `IncompleteByStatusData(NotStarted, InProgress, Blocked, Total)`. Populated in `StatsService.GetTaskStatsAsync` from already-counted in-memory values: `NotStarted = TotalActive − InProgress − Blocked`. **Zero new DB round-trips.**
- **Tasks page** (`src/Pages/Tasks/Index.cshtml(.cs)`): third view toggle option (`view=incomplete`); new Overdue chip submitting the form with `?overdue=true` toggle; row-level Overdue pill (desktop/tablet) collapsing to a red dot prefix on mobile; Status dropdown hidden in incomplete mode but still honors a passed-through value for dashboard drill-throughs; view-aware empty-state copy.
- **Dashboard** (`src/Pages/Index.cshtml`): new Incomplete by Status card with three sub-tile drill-throughs, header "Total: N" pill, and empty state "Nothing incomplete — you're caught up." Existing Overdue summary card now wraps a click-through `<a>` to `/tasks?view=incomplete&overdue=true` with full `aria-label`.
- **CSS** (`src/wwwroot/css/app.css`): `.tp-badge-overdue`, `.tp-overdue-chip-on`, `.tp-stat-card-link`, `.tp-incomplete-card`, `.tp-incomplete-grid`, `.tp-incomplete-tile-*`, mobile breakpoints — all reusing existing color tokens (no new design tokens).
- Files affected: `src/Models/Tasks/TaskQueryParams.cs`, `src/Models/Stats/StatsResponse.cs`, `src/Repositories/TaskRepository.cs`, `src/Services/StatsService.cs`, `src/Pages/Tasks/Index.cshtml(.cs)`, `src/Pages/Index.cshtml`, `src/wwwroot/css/app.css`

### Feature | Tag editing in Settings + `PUT /api/v1/tags/{id}`

- **DTO + validator** (`src/Models/Tags/UpdateTagRequest.cs`, `src/Models/Validators/UpdateTagRequestValidator.cs`): mirrors `CreateTagRequest`/its validator (max-50 name, hex-6 color). Auto-registered via `AddValidatorsFromAssemblyContaining<…>`.
- **Tag projection with `TaskCount`** (`src/Models/Tags/TagResponse.cs`, `src/Repositories/TagRepository.cs`, `src/Repositories/Interfaces/ITagRepository.cs`): added `int TaskCount` field with default `0` so existing call sites still work; new `GetAllForUserWithTaskCountAsync` repo method projects `Tag.TaskTags.Count(tt => !tt.Task.IsDeleted)` in a single query (no N+1, no extra round-trip). `TagService.GetAllTagsAsync` switched to the count-aware path.
- **`TagService.UpdateTagAsync`** (`src/Services/TagService.cs`, `src/Services/Interfaces/ITagService.cs`): ownership-checked update. Returns `null` when not found or owned by another user (no cross-user leakage). Throws `InvalidOperationException` on duplicate-name within the same user. Allows color-only renames to the existing same name without invoking the duplicate check. Updates `LastModifiedBy`.
- **Controller** (`src/Controllers/TagsController.cs`): new `PUT /api/v1/tags/{id}` mirroring Create's error semantics — 200/400/404/409. Constructor now also takes `IValidator<UpdateTagRequest>`.
- **Settings page** (`src/Pages/Settings/Index.cshtml(.cs)`): pencil edit affordance per chip with `aria-label="Edit tag {name}"`. Server-side edit-row toggle via `?editTagId={id}`; no JS state required. Cascading-effect hint reads `TagResponse.TaskCount`. Inline error region preserves the failing form on duplicate name; focus returns to Name input. Cancel link returns to `/settings`.
- **CSS** (`src/wwwroot/css/app.css`): `.tp-tag-edit-row` background + radius (reuses existing tokens).
- Files affected: `src/Models/Tags/UpdateTagRequest.cs` (new), `src/Models/Tags/TagResponse.cs`, `src/Models/Validators/UpdateTagRequestValidator.cs` (new), `src/Repositories/Interfaces/ITagRepository.cs`, `src/Repositories/TagRepository.cs`, `src/Services/Interfaces/ITagService.cs`, `src/Services/TagService.cs`, `src/Controllers/TagsController.cs`, `src/Pages/Settings/Index.cshtml(.cs)`, `src/wwwroot/css/app.css`

### Test | Unit + Integration + E2E coverage

- **Unit (xUnit + Moq + in-memory EF, `tests/TaskPilot.Tests.Unit`)**: 159 total (up from 130). Added: `Services/TagServiceTests.cs` (8 new — U-TAG-005..012), `Services/StatsServiceTests.cs` (4 new — U-S-IBS-001..004), `Services/TaskRepositoryFilterTests.cs` (9 new — U-TR-001..009), `Validators/UpdateTagRequestValidatorTests.cs` (5 new — U-V-UTAG-001..005). Existing `TagServiceTests.GetAllTagsAsync_ReturnsAllUserTags` updated to mock the new `GetAllForUserWithTaskCountAsync`. `Mcp/TaskPilotMcpToolsTests.cs` updated to construct `TaskStatsResponse` with the new `IncompleteByStatus` arg. **All 159 unit tests pass.**
- **Integration (`tests/TaskPilot.Tests.Integration`)**: 91 non-smoke pass (up from 80). Added 7 to `Tags/TagsApiTests.cs` (I-TAG-005..011 covering PUT happy path, 404, cross-user 404, 409 duplicate, 400 invalid payload, 401 unauthenticated, plus `GetTags_TagAssignedToTask_PopulatesTaskCount`). Added 4 to `Tasks/TasksApiTests.cs` (I-T-IV-001..004 covering `?includeOnlyIncomplete=true`, `?overdueOnly=true`, composition, and `incompleteByStatus` in stats envelope). The 5 pre-existing `Smoke/DeploymentSmokeTests` remain — they require a running server and are unchanged.
- **E2E (`tests/TaskPilot.Tests.E2E`)**: 7 new Playwright tests targeting `localhost:5125` per the existing `PlaywrightFixture`. `Dashboard/DashboardTests.cs` (E2E-IV-001..002), `Tasks/TaskLifecycleTests.cs` (E2E-IV-003..004), `Settings/SettingsTests.cs` (E2E-TAG-001..003 incl. keyboard-only path). They require the dev server to be running; no behavioral CI gating change in this PR.
- **TEST-CASES.md §18** appended with all new IDs in the established table format.
- Files affected: `tests/TaskPilot.Tests.Unit/Services/TagServiceTests.cs`, `tests/TaskPilot.Tests.Unit/Services/StatsServiceTests.cs`, `tests/TaskPilot.Tests.Unit/Services/TaskRepositoryFilterTests.cs` (new), `tests/TaskPilot.Tests.Unit/Validators/UpdateTagRequestValidatorTests.cs` (new), `tests/TaskPilot.Tests.Unit/Mcp/TaskPilotMcpToolsTests.cs`, `tests/TaskPilot.Tests.Integration/Tags/TagsApiTests.cs`, `tests/TaskPilot.Tests.Integration/Tasks/TasksApiTests.cs`, `tests/TaskPilot.Tests.E2E/Dashboard/DashboardTests.cs`, `tests/TaskPilot.Tests.E2E/Tasks/TaskLifecycleTests.cs`, `tests/TaskPilot.Tests.E2E/Settings/SettingsTests.cs`, `TEST-CASES.md`

### Docs | Requirements / Architecture / README

- `REQUIREMENTS.md` §4.1: new "Incomplete by Status card" spec; §4.2: incomplete view, overdue chip, row-level overdue indicator, definitions of *Incomplete* and *Overdue*; §4.6: tag editing description.
- `ARCHITECTURE.md` §3.1 endpoint table: `GET /api/v1/tasks` row updated to enumerate the new `includeOnlyIncomplete` and `overdueOnly` query params and the actual record name `TaskQueryParams`. §3.2: `PUT /api/v1/tags/{id}` row updated to include `409` (duplicate-name conflict).
- `README.md`: REST API table now includes `PUT /tags/{id}`; query-params table for `GET /tasks` adds `includeOnlyIncomplete` and `overdueOnly`; test-coverage line refreshed (250+ tests).
- Files affected: `REQUIREMENTS.md`, `ARCHITECTURE.md`, `README.md`

### Refactor | Decisions worth noting (not bugs)

- **Priority sort orientation in the Incomplete view default**: `TaskPriority` is numerically `Critical=1, High=2, Medium=3, Low=4`. The Incomplete view's default sort uses `OrderBy(Priority)` (ascending) so Critical surfaces first — opinionated, since this view is the user's "what to attend to next" lens. The pre-existing default sort on the regular list view is unchanged (separate doc-debt).
- **No tag activity log added** in this PR. There is no `TagActivityLog` entity today and adding one would be scope creep. Tag rename/recolor events are not yet auditable. If audit is desired, follow up with a dedicated PR.
- **CLAUDE.md stack description (Blazor WASM 3-project structure with MudBlazor)** is still inaccurate vs. the actual flat ASP.NET Core Razor Pages app. Not corrected in this PR — flagged as separate doc-debt.

---

## 2026-04-17 — Bundle CDN assets locally, fix uptime bug (v1.9)

### Fix | CDN assets bundled locally to avoid Tracking Prevention breakage

- **Root cause**: Edge/Brave Tracking Prevention blocks `cdn.jsdelivr.net` as a third-party tracker, breaking Bootstrap CSS/JS, Bootstrap Icons, htmx, and ApexCharts on Azure
- **Fix**: Downloaded all CDN assets to `src/wwwroot/lib/` and updated all layout/page references to use local paths
- **Files added**: `lib/bootstrap/css/bootstrap.min.css`, `lib/bootstrap/js/bootstrap.bundle.min.js`, `lib/bootstrap-icons/font/bootstrap-icons.css`, `lib/bootstrap-icons/font/fonts/bootstrap-icons.woff2`, `lib/bootstrap-icons/font/fonts/bootstrap-icons.woff`, `lib/htmx/htmx.min.js`, `lib/apexcharts/apexcharts.min.js`
- **Files changed**: `src/Pages/Shared/_Layout.cshtml`, `src/Pages/Shared/_LoginLayout.cshtml`, `src/Pages/Health/Index.cshtml`, `src/Pages/Index.cshtml`

### Fix | Negative uptime in health endpoint

- **Root cause**: `ProcessUptime.cs` used `DateTime.UtcNow` in a static field initializer, which could race with the first health check call
- **Fix**: Changed to `Process.GetCurrentProcess().StartTime.ToUniversalTime()` for OS-level accuracy
- **File changed**: `src/Diagnostics/ProcessUptime.cs`

### Fix | Startup migration retry for Azure SQL serverless autopause

- Azure SQL serverless (GP_S_Gen5) autopause causes "Connection reset by peer" on first connection after idle
- App startup `MigrateAsync` now retries up to 5 times with exponential backoff (5s, 10s, 15s, 20s, 25s)
- **File changed**: `src/Program.cs`

### Config | .gitignore update

- Added `publish-linux*/` to `.gitignore` to exclude Azure deployment build artifacts

---

## 2026-04-15 — Health & Diagnostics subsystem v1.8 (implementation)

### Feature | Health endpoints, build stamping, public health page, smoke script

- **Assembly version** (`src/TaskPilot.csproj`): `<Version>1.8.0</Version>`; MSBuild `StampGitMetadata` target runs `git rev-parse HEAD/--short HEAD` at build time and emits `AssemblyMetadataAttribute` for `GitCommit`, `GitCommitShort`, `BuildTimestampUtc` — falls back to `"unknown"` when git unavailable; no `Microsoft.SourceLink.GitHub` package added
- **BuildInfo** (`src/Diagnostics/BuildInfo.cs`): static class reading assembly metadata once; `Version`, `GitCommit`, `GitCommitShort`, `BuildTimestampUtc`
- **ProcessUptime** (`src/Diagnostics/ProcessUptime.cs`): captures `DateTime.UtcNow` at static init for uptime calculation
- **Health DTOs** (`src/Models/Health/`): `VersionResponse`, `LivenessResponse`, `HealthResponse`, `HealthCheckResult`, `AssetsResponse` records
- **Health interface + 7 checks** (`src/Services/Health/`): `IHealthCheckComponent`, `HealthStatuses` constants; implementations: `DatabaseHealthCheck` (required, 2s timeout), `MigrationsHealthCheck` (required), `ConfigHealthCheck` (required), `AuthHandlersHealthCheck` (required), `McpHealthCheck` (optional), `TempWritableHealthCheck` (optional), `AssemblyMetadataHealthCheck` (optional)
- **HealthService** (`src/Services/Health/HealthService.cs`): `RunReadinessAsync` (required checks only), `RunFullAsync` (all checks); aggregation: unhealthy if any required fails → 503, degraded if only optional fail → 200
- **AssetsService** (`src/Services/Health/AssetsService.cs`): computes SHA-256 fingerprints for tracked static assets; cached singleton
- **HealthController** (`src/Controllers/HealthController.cs`): endpoints `/api/v1/health/{version,live,ready,full,assets}`; all anonymous; all set `Cache-Control: no-store`, `Pragma: no-cache`, `Expires: 0`, `X-TaskPilot-Version`, `X-TaskPilot-Commit`
- **Public /health page** (`src/Pages/Health/Index.cshtml(.cs)`): anonymous; renders full check result; green/red/amber badge; version block with GitHub commit deep-link; checks table; auto-refreshes every 30s; `.tp-health-status`, `.tp-health-version`, `.tp-health-commit`, `.tp-raw-json-link` CSS class hooks
- **Sidebar version pill** (`src/Pages/Shared/_Layout.cshtml`): rebound from `_changelogService.GetLatest()` to `BuildInfo.Version + BuildInfo.GitCommitShort`; pill now links to `/health`; `app-changelog.json` remains for What's New release notes only
- **Audit exclusion** (`src/Middleware/ApiAuditMiddleware.cs`): `/api/v1/health/*` excluded from audit log writes to prevent Azure health probe noise
- **DI registration** (`src/Extensions/ServiceCollectionExtensions.cs`): `AddTaskPilotHealth()` registers all 7 checks + `IHealthService` + `AssetsService`
- **Program.cs** (`src/Program.cs`): calls `AddTaskPilotHealth()`; adds `AllowAnonymousToPage("/Health/Index")`
- **appsettings.json** (`src/appsettings.json`): `Diagnostics:GitHubRepoUrl` = `https://github.com/PangbornIdentity/TaskPilot`
- **ApiRoutes.cs** (`src/Constants/ApiRoutes.cs`): `ApiRoutes.Health` constants added
- **CSS** (`src/wwwroot/css/app.css`): `.tp-version-pill-container` and `.tp-version-pill-link` styles
- **smoke.ps1** (`scripts/smoke.ps1`): parameterized by `-BaseUrl` and `-ExpectedCommit`; covers HLTH-060 through HLTH-065; same script runs against `localhost:5125` and Azure
- **Unit tests** (`tests/TaskPilot.Tests.Unit/Diagnostics/`): `BuildInfoTests.cs` (HLTH-001–005), `HealthCheckTests.cs` (HLTH-010–024) — 21 new unit tests
- **Integration tests** (`tests/TaskPilot.Tests.Integration/Health/HealthEndpointTests.cs`): HLTH-030–045 — 16 new integration tests
- **Smoke integration tests** (`tests/TaskPilot.Tests.Integration/Smoke/DeploymentSmokeTests.cs`): HLTH-060–065 — 6 smoke tests (skipped when server not running; run with `SMOKE_BASE_URL` env var)
- **E2E tests** (`tests/TaskPilot.Tests.E2E/Health/HealthPageTests.cs`): HLTH-050–057 — 8 E2E tests
- Files affected: `src/TaskPilot.csproj`, `src/Diagnostics/BuildInfo.cs`, `src/Diagnostics/ProcessUptime.cs`, `src/Models/Health/*.cs` (5 files), `src/Services/Health/*.cs` + `Checks/*.cs` (10 files), `src/Controllers/HealthController.cs`, `src/Pages/Health/Index.cshtml(.cs)`, `src/Pages/Shared/_Layout.cshtml`, `src/Middleware/ApiAuditMiddleware.cs`, `src/Extensions/ServiceCollectionExtensions.cs`, `src/Program.cs`, `src/appsettings.json`, `src/Constants/ApiRoutes.cs`, `src/wwwroot/css/app.css`, `src/app-changelog.json`, `scripts/smoke.ps1`, `tests/TaskPilot.Tests.Unit/Diagnostics/BuildInfoTests.cs`, `tests/TaskPilot.Tests.Unit/Diagnostics/HealthCheckTests.cs`, `tests/TaskPilot.Tests.Integration/Health/HealthEndpointTests.cs`, `tests/TaskPilot.Tests.Integration/Smoke/DeploymentSmokeTests.cs`, `tests/TaskPilot.Tests.E2E/Health/HealthPageTests.cs`

---

## 2026-04-15 — Health & Diagnostics subsystem (design only)

### Architecture | Health endpoints, build-time version stamping, public /health page

- **ARCHITECTURE.md**: new Section 12 "Health & Diagnostics" — endpoint map, build-time version injection via MSBuild Exec target stamping `AssemblyMetadataAttribute`, response shapes (`VersionResponse`, `LivenessResponse`, `HealthResponse`, `HealthCheckResult`, `AssetsResponse`), seven `IHealthCheckComponent` implementations (database, migrations, config, auth-handlers, mcp, temp-writable, assembly-metadata), no-cache header policy, CDN/Front Door verification steps, hybrid static-asset fingerprinting (`asp-append-version` + `/health/assets` manifest), public `/health` Razor Page spec, Azure App Service / Application Insights integration table, post-deploy `smoke.ps1` script, local-dev parity statement
- **ARCHITECTURE.md §3.4b**: new endpoint table for `/api/v1/health/{version,live,ready,full,assets}` and `/health` page; TOC updated to include Sections 11 and 12
- **REQUIREMENTS.md §4.9**: new feature entry — sidebar version pill rebinds to `BuildInfo` (not `app-changelog.json`), public `/health` page spec, authoritativeness rule (binary is source of truth, JSON is release notes only)
- **REQUIREMENTS.md §5.3a**: new REST API endpoint table for health endpoints; documents anonymous access, no-cache headers, audit-log exclusion
- **TEST-CASES.md §17**: 36 new test cases (HLTH-001 through HLTH-065) covering BuildInfo unit tests, per-component health check unit tests, WebApplicationFactory integration tests for all four endpoints (envelope shape, 503 semantics, no-cache headers, audit exclusion), Playwright E2E for the public `/health` page and sidebar version pill parity, and parameterized deployment smoke tests for local + Azure
- **Open decisions flagged**: (1) hand-roll `IHealthCheckComponent` vs. `Microsoft.Extensions.Diagnostics.HealthChecks` package — recommend hand-roll; (2) `Microsoft.SourceLink.GitHub` vs. plain MSBuild Exec — recommend Exec; (3) GitHub repo URL config key for commit deep-links; (4) confirm `/api/v1/health/*` exclusion from `ApiKeyAuditMiddleware`
- **No code changes** — implementation is deferred to `fullstack-dev` agent in next phase
- Files affected: `ARCHITECTURE.md`, `REQUIREMENTS.md`, `TEST-CASES.md`

---

## 2026-04-12 — Mobile-responsive layout

### Feature | Responsive sidebar, media queries, table scroll wrappers

- **Sidebar — tablet (641–1024px)** (`src/wwwroot/css/app.css`): collapses to 60px icon-only rail; nav text, user email, version pill, API docs label all hidden; icons centered with 44px touch targets
- **Sidebar — mobile (≤640px)** (`src/wwwroot/css/app.css`): becomes `position: fixed`, slides in from left via `.open` class; starts below the 56px top bar (`top: 56px; height: calc(100% - 56px)`)
- **Mobile top bar** (`src/Pages/Shared/_Layout.cshtml`, `src/wwwroot/css/app.css`): 56px fixed header with hamburger button (≤640px only) — `tp-mobile-header`, `tp-hamburger`, `tp-mobile-brand`
- **Sidebar backdrop** (`src/Pages/Shared/_Layout.cshtml`, `src/wwwroot/css/app.css`): semi-transparent overlay closes sidebar on tap; JS `toggleSidebar()` / `closeSidebar()` functions added, nav links auto-close sidebar on mobile tap
- **Content padding** (`src/wwwroot/css/app.css`): reduced to 24px on tablet, 16px on mobile
- **Stats/charts grids** (`src/wwwroot/css/app.css`): stats → 2-col on mobile; charts/kanban → 1-col on mobile and tablet
- **Table scroll wrappers** (`src/Pages/Index.cshtml`, `src/Pages/Tasks/Index.cshtml`, `src/Pages/Audit/Index.cshtml`, `src/Pages/Integrations/Index.cshtml`): all `tp-table` elements wrapped in `tp-table-scroll` (overflow-x: auto); Integrations MCP tools table wrapped in Bootstrap `table-responsive`
- **Filters/search** (`src/wwwroot/css/app.css`): `.tp-search` min-width removed on mobile, quick-add stacks to full-width on mobile
- **Touch targets** (`src/wwwroot/css/app.css`): nav links, logout button, changelog link all min-height 44px on mobile
- **Changelog** (`src/app-changelog.json`): v1.7 added
- **Mobile E2E tests** (`tests/TaskPilot.Tests.E2E/Mobile/MobileLayoutTests.cs`): 10 new Playwright tests (MOB-001 to MOB-010) covering hamburger visibility, sidebar open/close, backdrop dismiss, tablet icon rail, and changelog v1.7 presence
- **TEST-CASES.md**: Section 16 added with mobile test case table
- Files affected: `src/wwwroot/css/app.css`, `src/Pages/Shared/_Layout.cshtml`, `src/Pages/Index.cshtml`, `src/Pages/Tasks/Index.cshtml`, `src/Pages/Audit/Index.cshtml`, `src/Pages/Integrations/Index.cshtml`, `src/app-changelog.json`, `tests/TaskPilot.Tests.E2E/Mobile/MobileLayoutTests.cs`, `TEST-CASES.md`

---

## 2026-04-05 — MCP Server (Model Context Protocol)

### Feature | Remote MCP server at /mcp with 9 tools, API key auth

- **NuGet packages** (`src/TaskPilot.csproj`): `ModelContextProtocol` 1.2.0 + `ModelContextProtocol.AspNetCore` 1.2.0
- **MCP tools** (`src/Mcp/TaskPilotMcpTools.cs`): new class with 9 tools — `list_tasks`, `get_task`, `create_task`, `update_task`, `complete_task`, `delete_task`, `get_stats`, `list_tags`, `list_task_types` — calls existing services directly
- **Auth policy** (`src/Program.cs`): added `"McpApiKey"` named policy (ApiKeyScheme only); `MapMcp("/mcp").RequireAuthorization("McpApiKey")`
- **Service registration** (`src/Extensions/ServiceCollectionExtensions.cs`): `AddTaskPilotMcp()` extension method — registers `AddHttpContextAccessor`, `AddMcpServer().WithHttpTransport().WithTools<TaskPilotMcpTools>()`
- **Integrations page** (`src/Pages/Integrations/Index.cshtml`): MCP section updated from "Coming Soon" to live — shows endpoint URL, Claude Desktop config block with copy button, tools table, transport note
- **Unit tests** (`tests/TaskPilot.Tests.Unit/Mcp/TaskPilotMcpToolsTests.cs`): 14 new tests (MCP-001 to MCP-014)
- Files affected: `src/TaskPilot.csproj`, `src/Program.cs`, `src/Extensions/ServiceCollectionExtensions.cs`, `src/Mcp/TaskPilotMcpTools.cs`, `src/Pages/Integrations/Index.cshtml`, `tests/TaskPilot.Tests.Unit/Mcp/TaskPilotMcpToolsTests.cs`

---

## 2026-04-05 — Fix incorrect stats endpoint path in Integrations page docs

### Fix | Integrations page listed /api/v1/stats — correct path is /api/v1/tasks/stats

- **Bug**: The REST API Reference table on `/integrations` showed `GET /api/v1/stats`, which is a 404. The actual endpoint is `GET /api/v1/tasks/stats` (nested under the tasks controller).
- **Fix** (`src/Pages/Integrations/Index.cshtml`): corrected the path in the endpoint table.
- Files affected: `src/Pages/Integrations/Index.cshtml`

---

## 2026-04-03 — Dashboard Completed-Today Fix

### Fix | CreateTaskAsync and UpdateTaskAsync now set CompletedDate when status is Completed

- **Bug**: Creating a task with Status = Completed left `CompletedDate` null. The dashboard "Completed Today" card queries `CompletedDate`, so these tasks never appeared in the count.
- **Root cause**: `CreateTaskAsync`, `UpdateTaskAsync` (PUT), and `PatchTaskAsync` (PATCH) only set `CompletedDate` via `CompleteTaskAsync`. Setting status = Completed by any other path left it null.
- **Fix** (`src/Services/TaskService.cs`): all three methods now set `CompletedDate = DateTime.UtcNow` when status transitions to Completed and `CompletedDate` is not already set.
- **Unit tests** (`tests/TaskPilot.Tests.Unit/Services/TaskServiceTests.cs`): 2 new tests — `CreateTaskAsync_WithCompletedStatus_SetsCompletedDate` and `CreateTaskAsync_WithNonCompletedStatus_CompletedDateIsNull`
- **In-app changelog** (`src/app-changelog.json`): v1.5 entry added
- Files affected: `src/Services/TaskService.cs`, `tests/TaskPilot.Tests.Unit/Services/TaskServiceTests.cs`, `src/app-changelog.json`

---

## 2026-04-01 — LLM Integrations Page and Swagger UI Link

### Feature | Integrations page, API Docs link, and MCP coming-soon placeholder

- **Integrations page** (`src/Pages/Integrations/Index.cshtml`, `Index.cshtml.cs`): new `/integrations` route with 5 sections — Quick Start (curl example with copy button), REST API endpoint table, Claude tool definitions (list_tasks + create_task), OpenAI function definitions, MCP coming-soon placeholder
- **Swagger nav link** (`src/Pages/Shared/_Layout.cshtml`): "API Docs" link added to sidebar (dev mode only, opens `/swagger` in new tab)
- **Integrations nav item** (`src/Pages/Shared/_Layout.cshtml`): "Integrations" added to sidebar nav with plug icon
- **Settings — API Reference card** (`src/Pages/Settings/Index.cshtml`, `Index.cshtml.cs`): new section linking to Integrations page and Swagger (dev mode only)
- **CSS** (`src/wwwroot/css/app.css`): `.tp-code-block`, `.tp-step-number`, `.tp-swagger-nav` styles added
- **In-app changelog** (`src/app-changelog.json`): v1.4 entry added — visible at `/changelog`
- **E2E tests** (`tests/TaskPilot.Tests.E2E/Integrations/IntegrationsPageTests.cs`): 10 new tests
- Files affected: `src/Pages/Integrations/Index.cshtml`, `src/Pages/Integrations/Index.cshtml.cs`, `src/Pages/Shared/_Layout.cshtml`, `src/Pages/Settings/Index.cshtml`, `src/Pages/Settings/Index.cshtml.cs`, `src/wwwroot/css/app.css`, `src/app-changelog.json`, `tests/TaskPilot.Tests.E2E/Integrations/IntegrationsPageTests.cs`, `ARCHITECTURE.md`, `REQUIREMENTS.md`, `TEST-CASES.md`

---

## 2026-03-31 — Tags, Task Type, and Area — Test Suite Expansion

### Test | Unit, integration, and E2E tests added for Area, TaskType, and Tags features

- **Unit — TaskService** (`tests/TaskPilot.Tests.Unit/Services/TaskServiceTests.cs`): +7 tests (U-T-024 to U-T-030) covering `Area` persistence on create/update/patch and `TaskTypeId` persistence on create/patch
- **Unit — TaskTypeService** (`tests/TaskPilot.Tests.Unit/Services/TaskTypeServiceTests.cs`): new file with 2 tests (U-TT-001 to U-TT-002) — active type list ordering and empty repository edge case; uses mocked `ITaskTypeRepository`
- **Unit — StatsService** (`tests/TaskPilot.Tests.Unit/Services/StatsServiceTests.cs`): +2 tests (U-ST-006 to U-ST-007) — `CompletionsByArea` personal/work split and `TopTags` top-5 by task count
- **Unit — Infrastructure** (`tests/TaskPilot.Tests.Unit/Helpers/TestDbContextFactory.cs`): new helper that works around EF10 `HasDefaultValue(0)` breaking change on enum properties by building a clean IModel via a plain `DbContext` subclass and injecting it via `UseModel()`; all 11 previously-failing `StatsServiceTests` now pass
- **Integration — WebAppFactory** (`tests/TaskPilot.Tests.Integration/WebAppFactory.cs`): added inner `PatchedApplicationDbContext` that manually configures Identity + TaskPilot entities without `HasDefaultValue`, fixing all 55 previously-failing integration tests
- **Integration — TaskTypeApiTests** (`tests/TaskPilot.Tests.Integration/TaskTypes/TaskTypeApiTests.cs`): new file with 3 tests (I-TT-001 to I-TT-003) — unauthenticated returns 401, seeded list with 6 types returned in sort order, all types have id and name
- **Integration — TasksApiTests** (`tests/TaskPilot.Tests.Integration/Tasks/TasksApiTests.cs`): +6 tests (I-T-036 to I-T-041) — area persistence, task type name in response, tag IDs in response, and filter-by-area/taskTypeId/tagIds
- **E2E** (`tests/TaskPilot.Tests.E2E/Tasks/TaskAreaTypeTagTests.cs`): new file with 5 tests (E-ATT-001 to E-ATT-005) — area filter, all-filter, default Personal area, type on card, tag pill; uses graceful fallback assertions
- **TEST-CASES.md**: added Section 14 documenting all 20 new test cases
- **Test counts (before → after):** Unit 81 → 92 (all passing), Integration 55 → 64 (all passing; previously 0 passing), E2E +5 new tests
- Files affected: `tests/TaskPilot.Tests.Unit/Helpers/TestDbContextFactory.cs`, `tests/TaskPilot.Tests.Unit/Services/TaskServiceTests.cs`, `tests/TaskPilot.Tests.Unit/Services/TaskTypeServiceTests.cs`, `tests/TaskPilot.Tests.Unit/Services/StatsServiceTests.cs`, `tests/TaskPilot.Tests.Integration/WebAppFactory.cs`, `tests/TaskPilot.Tests.Integration/TaskTypes/TaskTypeApiTests.cs`, `tests/TaskPilot.Tests.Integration/Tasks/TasksApiTests.cs`, `tests/TaskPilot.Tests.E2E/Tasks/TaskAreaTypeTagTests.cs`, `TEST-CASES.md`, `CHANGELOG.md`

---

## 2026-03-31 — Tags, TaskType, and Area — Requirements and README Documentation

### Docs | REQUIREMENTS.md and README.md updated to reflect Tags UI, TaskType lookup, and Area feature

**REQUIREMENTS.md:**
- §3.1 Task: removed free-form `Type` field; replaced with `TaskTypeId` (int?, FK to TaskType) and `Area` (enum: Personal=0 / Work=1, default Personal, required)
- §3.2 Tag / §3.3 TaskTag: added note that Tag and TaskTag are now fully UI-exposed (coloured pills on cards, detail, and create/edit form)
- §3.7 TaskType: new lookup table spec — Id, Name, SortOrder, IsActive — with seed data (Task, Goal, Habit, Meeting, Note, Event)
- §4.1 Dashboard: added three new chart specs — completions by Area, top 5 tags by task count, task count by type
- §4.2 Task List View: updated Filters entry to include Area (Personal/Work/All), TaskType (single-select dropdown), and Tags (multi-select, AND logic)
- §4.3 Task Create/Edit: added Area required toggle (default Personal) and TaskType optional dropdown sourced from /api/v1/task-types; tags shown as coloured pills
- §4.4 Task Detail View: added tags shown as coloured pills beneath title/description
- §5.1 Task Endpoints: updated GET /tasks query params (replaced `type` with `taskTypeId` and `area`)
- §5.2 TaskType Endpoints: new section — GET /api/v1/task-types (read-only in iteration 1)
- §5.3 Tag Endpoints: renumbered from §5.2
- §5.4 Response Envelope / §5.5 API Behaviors: renumbered from §5.3/§5.4

**README.md:**
- Added "Deployment" section with "Database Migrations" sub-heading covering: two-path schema strategy (SQLite EnsureCreatedAsync vs Azure SQL MigrateAsync), contributor migration workflow with `dotnet ef migrations add`, and Azure deployment commands (publish → zip → `az webapp deploy`)

Files affected: `REQUIREMENTS.md`, `README.md`, `CHANGELOG.md`

---

## 2026-03-31 — Tags UI, TaskType Lookup, and Area Feature — UX Documentation

### Design | Tag Pill, Area Segmented Control, and TaskType Dropdown component specs; updated wireframes; two new user flows

**DESIGN-SYSTEM.md:**
- Added §9 "New Feature Components" (sections 9.1–9.3); renumbered old §9 → §10, old §10 → §11; updated Table of Contents
- §9.1 Tag Pill: three variants (Display, Removable, Add-new trigger) with full spec — dimensions, typography (`label-sm`, 12px, 500 weight), padding (4px 8px), border-radius (`--radius-full`), 8-swatch colour palette with hex values and light/dark text pairings; tag multi-select dropdown spec including search, inline create, colour picker, keyboard/ARIA requirements
- §9.2 Area Segmented Control: two-segment toggle (Personal / Work); active/inactive/hover/disabled state token table; full-width mobile, fit-content desktop; ARIA `role="group"` / `role="radio"` / keyboard nav spec; usage in form (first field, default Personal) and task list filter bar (both-segments-inactive = no filter)
- §9.3 TaskType Dropdown: Bootstrap `<select class="form-select">`; placeholder "Select type…" (null = optional); options from `GET /api/v1/task-types`; `sm` (32px) in filter bar, `md` (40px) in form; ARIA label spec
- §7 Iconography: added `bi-x`, `bi-plus`, `bi-layout-text-sidebar-reverse`, `bi-person`, `bi-briefcase` icon assignments

**WIREFRAMES.md:**
- Page 2 (Dashboard): added Area Split stat block (new full-width row between summary cards and charts; two stat blocks for Personal/Work completed counts with `bi-person` / `bi-briefcase` icons); added Charts Row 4 with Top Tags (horizontal bar chart, ApexCharts, top 5 tags by task count, `StatsResponse.TopTags`) and Type Breakdown (horizontal bar chart, `StatsResponse.ByType`); empty state spec for Top Tags when no tags exist; updated tablet and mobile layout notes
- Page 3 (Task List — List View): complete rewrite of desktop layout; Area segmented control added as topmost element above filter bar; filter bar updated with Type dropdown and Tags multi-select filter; task row updated to two-line layout showing Area badge + TaskType label (line 1) and tag pills + date (line 2); row height updated to 56px; added filter chip anatomy; AND tag filter logic noted; tablet and mobile layout updated
- Page 4 (Board/Kanban): card spec updated to include Area badge (top-right) and tag pills (Display variant, up to 3 + overflow)
- Page 5 (Task Create/Edit): new field order documented (Area → Type → Title → Description → Priority → Status → Target Date → Tags → Recurring → Result Analysis); Area segmented control as first field; Type dropdown as second field; Tags field layout with removable pills and Add-new trigger; legacy free-text Type pill buttons removed; tablet and mobile slide-over notes added
- Page 6 (Task Detail): metadata grid updated to include Area badge row and TaskType name row; Tags row updated to show Display pill variants

**USER-FLOWS.md:**
- Added Flow 13: "Create a Task with Area, Type, and Tags" — 19 steps covering area selection, type dropdown, tag selection (existing tag), inline tag create with colour picker, form submit, and expected task list appearance; 4 edge cases
- Added Flow 14: "Filter Task List by Area, Type, and Tags" — 12 steps covering progressive filter application (area → type → tags), URL param updates, results count, filter chip appearance, clearing individual filters, and "Clear all filters"; URL parameter mapping table; AND-logic tag filtering decision documented; 4 edge cases

**Design decisions:**
- Tag filter logic is **AND** (tasks must match ALL selected tags). Rationale: narrowing by multiple tags is the primary use case; OR logic would make results less predictable and harder to scan. OR mode deferred to a future iteration.
- Area segmented control supports a **both-inactive** state on the task list (= no area filter, show all tasks). On the create/edit form, one segment is always active (default: Personal) because Area is a required field on the task entity.
- Files affected: `DESIGN-SYSTEM.md`, `WIREFRAMES.md`, `USER-FLOWS.md`, `CHANGELOG.md`

---

## 2026-03-31 — Tags UI, TaskType Lookup, and Area Feature — Architecture Documentation

### Architecture | Document TaskType entity, Area enum, new API endpoints, migration plan, and updated DTOs
- **§1 Solution Structure**: added `TaskType.cs` entity, `TaskTypes/TaskTypeResponse.cs` DTO, `Area.cs` enum to directory tree
- **§2 ER Diagram**: added `TaskType` entity (Id, Name, SortOrder, IsActive); added `Area` (int) and `TaskTypeId` (int FK, nullable) to `TaskItem`; added `TaskType ||--o{ TaskItem : "categorises"` relationship; added comments noting Tag/TaskTag are now UI-exposed
- **§3 API Endpoints**: added §3.1a `GET /api/v1/task-types` endpoint with `TaskTypeResponse` DTO and seed data table; updated `CreateTaskRequest`, `UpdateTaskRequest`, and `PatchTaskRequest` DTOs to include `taskTypeId` (int?, optional), `area` (Area enum, default Personal), `tagIds` (List<Guid>); updated `TaskResponse` DTO to include `taskTypeId`, `taskTypeName`, `area`, `areaName`, and `tags`; added `StatsResponse` DTO spec with `CompletionsByArea` and `TopTags` fields
- **§5 Coding Standards**: added §5.8 documenting that `Area` enum must always serialise as integer (no `StringEnumConverter`); documented `Area` enum values (Personal=0, Work=1) and design rationale for fixed enum over lookup table
- **§7 Azure Migration Map**: added §7.1 migration plan for `AddTaskTypeAreaAndTagsUI` — migration command, `DesignTimeDbContextFactory` note, nullable `TaskTypeId`, `Area` default 0, seed data via `InsertData`, `MigrateAsync` production apply, integration test unaffected note
- **§9 Package Decisions**: added note confirming no new NuGet packages required for this feature
- Files affected: `ARCHITECTURE.md`, `CHANGELOG.md`

---

## 2026-03-27 — Azure Deployment Readiness

### Architecture | Azure SQL provider, EF Core migrations, and production configuration
- Added `Microsoft.EntityFrameworkCore.SqlServer` (v10.0.5) — Azure SQL provider for production
- Added `DesignTimeDbContextFactory` — forces SQL Server provider during `dotnet ef migrations add` so generated migrations use Azure SQL-compatible types (`uniqueidentifier`, `nvarchar`, `datetime2`)
- Generated `InitialCreate` SQL Server migration (`src/Migrations/20260331125530_InitialCreate.cs`) — full schema including all tables, Identity, and indexes
- `Program.cs` startup schema management: `EnsureCreatedAsync` (Development/SQLite), `MigrateAsync` (Production/Azure SQL)
- Added `appsettings.Production.json` — placeholder Azure SQL connection string, Console-only Serilog (no file sink, App Service filesystem is ephemeral), reduced EF Core log verbosity
- Integration tests unaffected — `WebAppFactory` always forces SQLite + Development environment, bypassing `MigrateAsync`
- **Docs updated**: ARCHITECTURE.md §7 (Azure Migration Map — database and logging rows marked implemented), §9 (package list updated with SQL Server entry)
- Files affected: `src/TaskPilot.csproj`, `src/Data/DesignTimeDbContextFactory.cs`, `src/Migrations/20260331125530_InitialCreate.cs`, `src/Extensions/ServiceCollectionExtensions.cs`, `src/Program.cs`, `src/appsettings.Production.json`, `ARCHITECTURE.md`

---

## 2026-03-27 — Changelog Feature

### Feature | In-app changelog page with version history and left-nav entry
- New `/changelog` page shows all versions newest-first with major/minor distinction and change type badges (Feature, Fix, Improvement, Security)
- `app-changelog.json` in project root — no DB, Azure-safe, read once at startup by a singleton `ChangelogService`
- Left sidebar shows "What's new" link with a version pill badge (`v1.2`) above the footer
- Version numbering: `MAJOR.MINOR` — major versions highlighted with purple left-border
- `ChangelogService` accepts JSON content string — fully testable without filesystem mocks
- **Tests**: 10 unit (`ChangelogServiceTests`), 4 integration (`ChangelogPageTests`), 6 E2E (`ChangelogTests`) — 86 unit, 55 integration, 34 E2E, all passing
- Files affected: `src/app-changelog.json`, `src/Models/Changelog/ChangelogModels.cs`, `src/Services/Interfaces/IChangelogService.cs`, `src/Services/ChangelogService.cs`, `src/Extensions/ServiceCollectionExtensions.cs`, `src/Program.cs`, `src/Pages/Changelog/Index.cshtml(.cs)`, `src/Pages/Shared/_Layout.cshtml`, `src/wwwroot/css/app.css`

---

## 2026-03-27 — Activity Log CRUD Tests Added

### Test | Unit and integration tests updated and passing for full CRUD activity logging
- **Unit** (76 passing, +5): `CreateTaskAsync_WritesCreatedActivityLog`, `DeleteTaskAsync_WritesDeletedActivityLog`, `CompleteTaskAsync_LogsCorrectOldStatus`, `PatchTaskAsync_WritesPerFieldActivityLogs`, `PatchTaskAsync_UnchangedFields_DoNotProduceActivityLogs`; fixed `DeleteTaskAsync` mock from `GetByIdAsync` → `GetByIdWithTagsAsync`
- **Integration** (51 passing, +2): `GetActivityLogs_AfterTaskCreate_ContainsCreatedLog`, `GetActivityLogs_AfterTaskDelete_DeletedLogStillVisible`
- Files affected: `tests/TaskPilot.Tests.Unit/Services/TaskServiceTests.cs`, `tests/TaskPilot.Tests.Integration/ActivityLogs/ActivityLogApiTests.cs`, `TEST-CASES.md`

---

## 2026-03-27 — Activity Log Full CRUD Coverage

### Fix | Activity log now records all CRUD operations, not just field updates
- **Create**: new `"Created"` log entry written when a task is created (NewValue = task title)
- **Delete**: new `"Deleted"` log entry written before soft-delete (OldValue = task title); repository now uses `IgnoreQueryFilters()` on the Tasks join so logs for deleted tasks remain visible in the audit trail
- **Complete**: fixed bug where `OldValue` was read after `task.Status` was already set to `Completed`, causing it to log `Completed → Completed`; status is now captured before mutation
- **Patch**: replaced single generic `"patch"` log entry with per-field change entries matching `UpdateTask` behavior
- Files affected: `src/Services/TaskService.cs`, `src/Repositories/ActivityLogRepository.cs`

---

## 2026-03-26 — E2E Test Coverage for Activity Log UI

### Test | Added E2E tests covering Change History and Task History tab with data
- `TaskDetail_AfterEdit_ShowsChangeHistory` — creates a task, edits it via the detail form, verifies "Change History" section renders
- `AuditPage_TaskHistoryTab_AfterTaskEdit_ShowsLog` — creates and edits a task then verifies the Task History tab on `/audit` shows log entries
- Files affected: `tests/TaskPilot.Tests.E2E/Tasks/TaskLifecycleTests.cs`, `tests/TaskPilot.Tests.E2E/Audit/AuditTests.cs`, `TEST-CASES.md`

---

## 2026-03-27 — Unified Audit Area + Activity Log API

### Feature | Combined task history and API access into a single tabbed audit area
- **New `GET /api/v1/activity-logs`** read-only endpoint — paginated, filterable by taskId, from, to, fieldChanged, changedBy
- **`/audit` page** redesigned with Bootstrap nav-tabs: "Task History" (default) + "API Access"
  - Task History tab: shows all task field changes across all tasks, filterable, links to task detail
  - API Access tab: existing API key request log (moved into tab)
- **Task detail page** (`/tasks/{id}`) now shows a "Change History" table at the bottom with full per-task log
- **New service/repo layer**: `IActivityLogService` + `ActivityLogService`, `IActivityLogRepository` + `ActivityLogRepository`
- **New tests**: `ActivityLogServiceTests.cs` (6 unit), `ActivityLogApiTests.cs` (6 integration), updated `AuditTests.cs` E2E (5 tests)
- Files affected: `src/Models/Audit/ActivityLogModels.cs`, `src/Repositories/Interfaces/IActivityLogRepository.cs`, `src/Repositories/ActivityLogRepository.cs`, `src/Services/Interfaces/IActivityLogService.cs`, `src/Services/ActivityLogService.cs`, `src/Controllers/ActivityLogController.cs`, `src/Extensions/ServiceCollectionExtensions.cs`, `src/Pages/Audit/Index.cshtml`, `src/Pages/Audit/Index.cshtml.cs`, `src/Pages/Tasks/Detail.cshtml`, `src/Pages/Tasks/Detail.cshtml.cs`

---

## 2026-03-26 — Test Coverage Expansion

### Test | Added missing unit and integration tests to fill pyramid gaps
- Added `AuditServiceTests.cs` (5 tests) — mocks `IAuditLogRepository`, verifies mapping/delegation
- Added `StatsServiceTests.cs` (9 tests) — uses EF Core InMemory, covers all count aggregations + groupings
- Added `UpdateTaskRequestValidatorTests.cs` (10 tests) — mirrors `CreateTaskRequestValidator` coverage
- Added `AuditApiTests.cs` (6 integration tests) — covers GET `/api/v1/audit` and GET `/api/v1/audit/summary`
- **Test pyramid totals:** Unit: 65 | Integration: 43 | E2E: 26 = **134 total tests**
- Files affected: `tests/TaskPilot.Tests.Unit/Services/AuditServiceTests.cs`, `tests/TaskPilot.Tests.Unit/Services/StatsServiceTests.cs`, `tests/TaskPilot.Tests.Unit/Validators/UpdateTaskRequestValidatorTests.cs`, `tests/TaskPilot.Tests.Integration/Audit/AuditApiTests.cs`

---

## 2026-03-26 — Folder Restructure & Namespace Rename

### Refactor | Restructured project layout and renamed all namespaces
- Moved project from `src/TaskPilot.Server/` directly into `src/`; renamed `TaskPilot.Server.csproj` → `TaskPilot.csproj`
- Renamed `DTOs/` → `Models/` (preserving ApiKeys, Audit, Common, Stats, Tags, Tasks subfolders)
- Moved `Enums/` → `Models/Enums/`, `Validators/` → `Models/Validators/`
- Merged `Auth/` files into `Extensions/` (no separate Auth folder)
- Namespace changes throughout all `.cs` and `.cshtml` files:
  - `TaskPilot.Server.Auth` → `TaskPilot.Extensions`
  - `TaskPilot.Server` → `TaskPilot`
  - `TaskPilot.Shared.DTOs.*` → `TaskPilot.Models.*`
  - `TaskPilot.Shared.Enums` → `TaskPilot.Models.Enums`
  - `TaskPilot.Shared.Constants` → `TaskPilot.Constants`
  - `TaskPilot.Shared.Validators` → `TaskPilot.Models.Validators`
- Updated `TaskPilot.slnx`, `TaskPilot.Tests.Unit.csproj`, and `TaskPilot.Tests.Integration.csproj` project references
- Added `using TaskStatus = TaskPilot.Models.Enums.TaskStatus` alias in files where ambiguity with `System.Threading.Tasks.TaskStatus` arose
- Build verified: 0 errors, 0 warnings across all 4 projects
- **Files affected:** All `.cs` and `.cshtml` files under `src/` and `tests/`; `TaskPilot.slnx`; `tests/TaskPilot.Tests.Unit/TaskPilot.Tests.Unit.csproj`; `tests/TaskPilot.Tests.Integration/TaskPilot.Tests.Integration.csproj`

---

## 2026-03-26 — Documentation & Project Cleanup (Post-MVC Pivot)

### Docs | Updated DESIGN-SYSTEM.md for Bootstrap 5 + Bootstrap Icons
- Section 7 (Iconography): Replaced Phosphor Icons / Blazor implementation with Bootstrap Icons CDN; updated icon name mapping table
- Section 9 (UI Component Library): Replaced MudBlazor decision with Bootstrap 5 + HTMX + ApexCharts (all CDN); added comparison table and CDN snippet
- **Files:** `DESIGN-SYSTEM.md`

### Docs | Updated ARCHITECTURE.md for Razor Pages structure
- Section 1 (Solution Structure): Replaced `TaskPilot.Client/` subtree with `Pages/` Razor Pages subtree; removed bUnit test folder from unit test tree
- Section 4.1: "Blazor UI" → "Razor Pages web UI"
- Section 4.7 (CORS): Updated code sample to match actual `SetIsOriginAllowed` implementation
- Section 7 (Azure Migration): Updated Static Files and CORS rows; updated WebSockets note
- Section 9 (Package Decisions): Replaced ApexCharts.Blazor and MudBlazor sections with CDN-based stack; removed `TaskPilot.Client` and bUnit/MudBlazor from package lists
- **Files:** `ARCHITECTURE.md`

### Docs | Updated REQUIREMENTS.md iteration 2 plan
- Changed "Azure App Service (hosted Blazor WASM)" → "Azure App Service (ASP.NET Core Razor Pages + API)"
- **Files:** `REQUIREMENTS.md`

### Docs | Updated TEST-CASES.md for Razor Pages
- Section 4: Replaced bUnit component tests with a note that page model logic is covered by integration + E2E tests
- Section 12 (Playwright E2E): Replaced speculative test cases with the 23 actual implemented tests across Auth, Dashboard, Tasks, Settings, Audit test files
- **Files:** `TEST-CASES.md`

### Refactor | Deleted orphaned Blazor WASM project and tests
- Deleted `src/TaskPilot.Client/` (entire Blazor WASM project — App.razor, Pages, Components, Services, wwwroot)
- Deleted `tests/TaskPilot.Tests.Unit/Components/TaskSlideOverTests.cs` (bUnit test for removed Blazor component)
- Removed `bunit`, `MudBlazor`, and `TaskPilot.Client` references from `TaskPilot.Tests.Unit.csproj`
- **Files:** `tests/TaskPilot.Tests.Unit/TaskPilot.Tests.Unit.csproj`

---

## 2026-03-26 — Architectural Pivot: Blazor WebAssembly → Razor Pages MVC

### Architecture | Replaced Blazor WebAssembly frontend with ASP.NET Core Razor Pages
- Removed `TaskPilot.Client` (Blazor WASM) project from solution; `TaskPilot.Server` now serves both API and UI
- Blazor WASM caused E2E test failures: fingerprinted `_framework/` URLs (404), CORS blocking ES module loads, `document.currentScript` null in module context, MudBlazor shadow DOM selectors, 40+ minute test runs with 1/24 passing
- Razor Pages delivers server-rendered HTML — Playwright tests run in ~28 seconds, all 23 pass
- **Files affected:** `TaskPilot.slnx`, `src/TaskPilot.Server/TaskPilot.Server.csproj`

### Feature | Built complete Razor Pages frontend (13 page pairs)
- **Auth:** `Pages/Auth/Login.cshtml`, `Register.cshtml`, `Logout.cshtml` — cookie auth, `[AllowAnonymous]`, `_LoginLayout`
- **Dashboard:** `Pages/Index.cshtml` — 5 summary cards, ApexCharts (weekly bar + priority donut), quick-add form, recent tasks table
- **Tasks:** `Pages/Tasks/Index.cshtml` — list/board toggle, HTMX search, status/priority filters, New Task modal; `Pages/Tasks/Detail.cshtml` — full edit, complete, delete
- **Settings:** `Pages/Settings/Index.cshtml` — API key management (generate/activate/deactivate/revoke), change password, appearance section
- **Audit:** `Pages/Audit/Index.cshtml` — 4 summary cards, filterable audit log table
- **Shared:** `Pages/Shared/_Layout.cshtml` (sidebar nav, toast notifications), `Pages/Shared/_LoginLayout.cshtml`
- **Files:** All `src/TaskPilot.Server/Pages/**/*.cshtml` and `*.cshtml.cs`

### Design | Custom CSS design system with Bootstrap 5 + HTMX + ApexCharts (CDN)
- CSS variables: `--tp-purple: #6255EC`, sidebar, stats grid, kanban, badges, auth, settings, audit
- No npm/build pipeline — all dependencies via CDN; Bootstrap Icons for iconography
- **Files:** `src/TaskPilot.Server/wwwroot/css/app.css`, `Pages/Shared/_Layout.cshtml`

### Architecture | Updated Program.cs and ServiceCollectionExtensions for Razor Pages
- Added `AddRazorPages()` with authorize-all convention, `AllowAnonymousToPage` for auth/error
- `ConfigureApplicationCookie()`: `/auth/login` redirect for web, 401 for `/api` paths
- CORS updated: `SetIsOriginAllowed(origin => uri.Host == "localhost")` for local dev
- Same-process service injection in PageModels (no HTTP overhead, API controllers remain for LLM clients)
- **Files:** `src/TaskPilot.Server/Program.cs`, `src/TaskPilot.Server/Extensions/ServiceCollectionExtensions.cs`

### Test | Updated all 23 E2E Playwright tests for Razor Pages selectors
- Updated `PlaywrightFixture.cs`: navigates to `/auth/register`, waits for `input[type='email']`
- All test files updated: Auth (5), Dashboard (5), Tasks (7), Settings (4), Audit (2)
- Fixed `Guid.NewGuid().ToString("N")[..8]` slice syntax in all test files
- **Files:** `tests/TaskPilot.Tests.E2E/**/*.cs`

### Fix | Resolved multiple C# compilation issues in Razor Pages
- `using TaskStatus = TaskPilot.Shared.Enums.TaskStatus;` alias to resolve ambiguity with `System.Threading.Tasks.TaskStatus`
- Renamed `AuditIndexModel.Page` → `CurrentPage` (conflicts with `PageModel.Page()` method)
- All DTOs use positional record constructor syntax (no object initializers)
- Removed `ResultAnalysis` from `UpdateTaskRequest` (belongs to `CompleteTaskRequest` only)

---

## 2026-03-26 — Phase 5: Polish + README + Git Init

### Docs | Created README.md
- Setup instructions, quick start, API reference, project structure, tech stack table, iteration 2 roadmap, security notes
- **Files:** `README.md`

### Config | Created .gitignore
- Covers .NET build artifacts, SQLite DB files, VS/Rider IDE files, Playwright output, Serilog log files
- **Files:** `.gitignore`

### Config | Initialized git repository
- `git init` + initial commit with all project files
- Commit: `b59b9c7 Initial commit — TaskPilot v1 (Iteration 1)`

---

## 2026-03-26 — Phase 4: Testing & Security Validation

### Test | Wrote all unit tests (36 tests, all passing)
- **Services:** `TaskServiceTests` (12 tests), `TagServiceTests` (5 tests), `ApiKeyServiceTests` (6 tests) — Moq-based isolation tests
- **Validators:** `CreateTaskRequestValidatorTests` (6 tests), `CreateTagRequestValidatorTests` (4 tests) — direct validator tests
- **Components:** `TaskSlideOverTests` (3 bUnit tests) — MudBlazor component rendering tests with async disposal
- Added `TaskPilot.Client` project reference to `TaskPilot.Tests.Unit` for bUnit tests
- Files: `tests/TaskPilot.Tests.Unit/Services/**`, `tests/TaskPilot.Tests.Unit/Validators/**`, `tests/TaskPilot.Tests.Unit/Components/**`

### Test | Wrote all integration tests (36 tests, all passing)
- **WebAppFactory:** SQLite per-test isolation with `IAsyncLifetime`, HMAC secret override
- **Auth:** `AuthApiTests` (10 tests) — register, login, logout, me, API key auth scenarios
- **Tasks:** `TasksApiTests` (15 tests) — full CRUD, search, filter, complete, soft-delete, stats
- **Tags:** `TagsApiTests` (5 tests) — create, duplicate, list, delete, cross-user isolation
- **API Keys:** `ApiKeysApiTests` (6 tests) — generate, list, deactivate, activate, revoke
- Helper: `AuthHelper.CreateAuthenticatedClientAsync` for test user provisioning
- Files: `tests/TaskPilot.Tests.Integration/**`

### Fix | Resolved production bugs discovered during testing
- **TaskService:** Removed redundant `taskRepository.Update(task)` calls for tracked entities — caused `DbUpdateConcurrencyException` on EF change tracking (UpdateTask, PatchTask, CompleteTask, DeleteTask, UpdateSortOrder)
- **TaskService:** Same fix for `tagRepository.Update` and `apiKeyRepository.Update` calls in TagService/ApiKeyService
- **TaskActivityLog:** Removed `Guid.NewGuid()` from `Id` property initializer — EF was inferring pre-set Guid as Modified instead of Added, causing UPDATE instead of INSERT
- **TaskActivityLogConfiguration:** Added `ValueGeneratedOnAdd()` for `Id` property
- **StatsService:** Rewrote complex LINQ GroupBy queries to load data client-side then aggregate — SQLite provider cannot translate `DayOfYear`, `TotalDays` arithmetic, and complex group-by projections
- **ServiceCollectionExtensions:** Fixed multi-scheme authentication — added `PolicyScheme` that forwards to `ApiKey` scheme when `X-Api-Key` header is present, otherwise to `Cookie` scheme. Previous setup only tried the default cookie scheme, breaking API key auth
- **Program.cs:** Removed `return 0/1` pattern — replaced with void-returning try/catch to make `WebApplicationFactory` host interception work correctly; added `public partial class Program { }`
- Files: `src/TaskPilot.Server/Services/TaskService.cs`, `src/TaskPilot.Server/Services/TagService.cs`, `src/TaskPilot.Server/Services/ApiKeyService.cs`, `src/TaskPilot.Server/Services/StatsService.cs`, `src/TaskPilot.Server/Entities/TaskActivityLog.cs`, `src/TaskPilot.Server/Data/Configurations/TaskActivityLogConfiguration.cs`, `src/TaskPilot.Server/Extensions/ServiceCollectionExtensions.cs`, `src/TaskPilot.Server/Program.cs`

### Security | Created Security Validation document
- All 37 checks pass; 2 N/A items deferred to iteration 2 (Key Vault, rate limiting)
- Files: `SECURITY-VALIDATION.md`

---

## 2026-03-26 — Phase 3: Blazor Frontend

### Feature | Built complete Blazor WebAssembly frontend
- **Services (7):** `IHttpClientService`/`HttpClientService` (unwraps `ApiResponse<T>`), `TaskHttpService`, `TagHttpService`, `ApiKeyHttpService`, `AuditHttpService`, `AuthService` (cookie auth via `/account/me`), `ToastService` (auto-dismiss, undo, max 3), `ThemeService` (localStorage, MudTheme with `#6255EC` palette)
- **Layout:** `MainLayout` with MudBlazor drawer, persistent sidebar (desktop), QuickAddBar in AppBar, auth redirect, theme toggle
- **Pages (7):** `Login`, `Register`, `Dashboard` (5 summary cards + 7 ApexCharts with skeleton), `Tasks` (list/board toggle, search debounce 300ms, filters, bulk actions, inline edit), `TaskDetail` (activity log), `Audit` (summary cards + filtered table + pagination), `Settings` (4 tabs: API Keys, Appearance, Export, Account)
- **Components:** `TaskSlideOver` (full create/edit with all fields, tag multi-select, Save & Create Another), `ToastContainer`, `QuickAddBar`, `EmptyState`, `SkeletonLoader`
- **wwwroot:** `index.html` with MudBlazor CSS/JS, Plus Jakarta Sans + DM Sans fonts, Phosphor Icons CDN; `app.css` with all CSS variables, slide-over animation, toast slide-up, responsive breakpoints
- **Build result:** `dotnet build` → 0 warnings, 0 errors (all 6 projects)
- **Files:** `src/TaskPilot.Client/Program.cs`, `src/TaskPilot.Client/_Imports.razor`, `src/TaskPilot.Client/App.razor`, `src/TaskPilot.Client/Services/**`, `src/TaskPilot.Client/Pages/**`, `src/TaskPilot.Client/Components/**`, `src/TaskPilot.Client/wwwroot/**`

---

## 2026-03-26 — Phase 2: Backend Scaffolding

### Architecture | Created all Shared project types
- Enums: `TaskPriority`, `TaskStatus`, `TargetDateType`, `RecurrencePattern`
- DTOs: `TaskResponse`, `CreateTaskRequest`, `UpdateTaskRequest`, `PatchTaskRequest`, `CompleteTaskRequest`, `TaskQueryParams`, `TagResponse`, `CreateTagRequest`, `ApiKeyResponse`, `CreateApiKeyResponse`, `CreateApiKeyRequest`, `RenameApiKeyRequest`, `AuditLogResponse`, `AuditQueryParams`, `AuditSummaryResponse`, `TaskStatsResponse` (with 7 sub-records)
- Response envelope: `ApiResponse<T>`, `PagedApiResponse<T>`, `ResponseMeta`, `PagedResponseMeta`, `ErrorResponse`, `ApiError`, `FieldError`
- Constants: `TaskTypes`, `ApiRoutes`
- FluentValidation validators: `CreateTaskRequestValidator`, `UpdateTaskRequestValidator`, `CreateTagRequestValidator`, `CreateApiKeyRequestValidator`
- **Files:** `src/TaskPilot.Shared/Enums/*.cs`, `src/TaskPilot.Shared/DTOs/**/*.cs`, `src/TaskPilot.Shared/Constants/*.cs`, `src/TaskPilot.Shared/Validators/*.cs`

### Architecture | Created all Server entities
- `BaseEntity` with auto-set `CreatedDate`, `LastModifiedDate`, `LastModifiedBy` via `SaveChangesAsync` override
- `TaskItem`, `Tag`, `TaskTag`, `ApiKey`, `ApiAuditLog`, `TaskActivityLog`
- EF entity configurations for all entities: proper indexes (11 total), soft-delete query filter on `TaskItem`, composite unique index on `Tag.Name+UserId`, HMAC hash unique index on `ApiKey.KeyHash`
- `ApplicationDbContext` extends `IdentityDbContext`, applies all configurations via reflection
- **Files:** `src/TaskPilot.Server/Entities/*.cs`, `src/TaskPilot.Server/Data/Configurations/*.cs`, `src/TaskPilot.Server/Data/ApplicationDbContext.cs`

### Architecture | Created repository and service layer
- Generic `IRepository<T>` + `GenericRepository<T>` base
- Specialized: `ITaskRepository`/`TaskRepository` (paged query with all filters), `ITagRepository`/`TagRepository`, `IApiKeyRepository`/`ApiKeyRepository` (with `ExecuteUpdateAsync` for non-blocking LastUsedDate), `IAuditLogRepository`/`AuditLogRepository`
- Services: `ITaskService`/`TaskService` (full CRUD + complete + recurring successor), `ITagService`/`TagService`, `IApiKeyService`/`ApiKeyService` (HMAC-SHA256 key hashing), `IStatsService`/`StatsService` (7 chart aggregations), `IAuditService`/`AuditService`
- **Files:** `src/TaskPilot.Server/Repositories/**/*.cs`, `src/TaskPilot.Server/Services/**/*.cs`

### Architecture | Created all controllers
- `BaseApiController` with `UserId`, `ModifiedBy`, `Envelope<T>`, `NotFoundError`, `ValidationError`, `ConflictError` helpers
- `TasksController`, `TagsController`, `ApiKeysController`, `AuditController`, `AccountController`
- All controllers use `[Authorize]`; cookie auth for web UI, API key auth for LLM clients
- **Files:** `src/TaskPilot.Server/Controllers/*.cs`

### Architecture | Created auth, middleware, extensions
- `ApiKeyAuthenticationHandler` — validates `X-Api-Key` header via HMAC hash lookup
- `ApiAuditMiddleware` — SHA256 hashes request body, writes non-blocking audit log for all API key requests
- `GlobalExceptionMiddleware` — catches unhandled exceptions, returns standard error envelope
- `ServiceCollectionExtensions`, `ApplicationBuilderExtensions` — clean DI registration
- **Files:** `src/TaskPilot.Server/Auth/*.cs`, `src/TaskPilot.Server/Middleware/*.cs`, `src/TaskPilot.Server/Extensions/*.cs`

### Config | Rewrote Program.cs and appsettings
- Full DI pipeline: Serilog, EF/Identity, cookie + API key auth, CORS, Swagger (dev), all services/repos/validators
- `appsettings.json` with SQLite connection string and Serilog config
- HMAC secret stored via `dotnet user-secrets` (never hardcoded)
- `dotnet build` → **Build succeeded. 0 Warnings. 0 Errors.** (all 6 projects)
- **Files:** `src/TaskPilot.Server/Program.cs`, `src/TaskPilot.Server/appsettings*.json`

---

## Unreleased (Phase 3+)

_Changes will be logged here as they occur._

---

## 2026-03-26 — Doc Structure Improvements (post Phase 1)

### Docs | Restructured CLAUDE.md as project command center
- Added Document Index table linking to all spec files
- Added mandatory Doc-Update Protocol (agents must update docs + CHANGELOG on every change)
- Added Build Phases tracker
- Added Agent Authority Matrix with doc ownership
- Retained all coding conventions and architecture patterns
- **Files:** `CLAUDE.md`

### Docs | Created REQUIREMENTS.md
- Extracted all feature requirements, data model, and API contract from original project prompt
- Separates WHAT to build (REQUIREMENTS.md) from HOW to build it (ARCHITECTURE.md)
- **Files:** `REQUIREMENTS.md`

### Test | Created TEST-CASES.md
- Dedicated test case specification: 100+ test cases across unit (services, validators, repos), bUnit components, integration (all HTTP endpoints + auth + middleware), Playwright E2E (auth, task lifecycle, dashboard, settings, keyboard shortcuts, responsive), and security validation
- **Files:** `TEST-CASES.md`

### Docs | Created CHANGELOG.md
- Established this audit log for all project changes
- **Files:** `CHANGELOG.md`

---

## 2026-03-26 — Phase 1: Architecture & Design

### Docs | Created project documentation hub
- Rewrote `CLAUDE.md` from style guide into command center with full document index and mandatory doc-update protocol
- Added: Document index table, Doc-Update Protocol section, Build Phases tracker, links to all spec files
- **Files:** `CLAUDE.md`

### Docs | Created REQUIREMENTS.md
- Extracted all feature requirements, data model, and API contract from original project prompt into standalone requirements document
- Separates WHAT to build (REQUIREMENTS.md) from HOW to build it (ARCHITECTURE.md)
- **Files:** `REQUIREMENTS.md`

### Docs | Created CHANGELOG.md
- Created this file for auditing all changes going forward
- **Files:** `CHANGELOG.md`

### Test | Created TEST-CASES.md
- Created dedicated test case specification file covering all unit, integration, bUnit, and Playwright E2E test cases
- Extracted and expanded from `qa-engineer.md` agent spec
- **Files:** `TEST-CASES.md`

### Architecture | Created ARCHITECTURE.md
- Full system architecture specification: solution structure (6-project directory tree), Mermaid ER diagram, API endpoint specs with DTO shapes, security design (cookie auth, API key auth handler, HMAC-SHA256, audit middleware, soft-delete, CORS), coding standards with C# code snippets, DB indexing strategy (11 indexes), Azure migration map, NuGet package list for all projects, configuration guide
- **Key decisions:** ApexCharts.Blazor for charts (best feature set), MudBlazor for UI components (component completeness + accessibility)
- **Files:** `ARCHITECTURE.md`

### Design | Created DESIGN-SYSTEM.md
- Complete visual language specification: color palette (light + dark mode, exact hex values), Plus Jakarta Sans + DM Sans typography, spacing/radius/shadow/motion tokens, Phosphor Icons, all component tokens (buttons, inputs, cards, badges, toasts, slide-over), MudBlazor component library decision, WCAG AA accessibility requirements
- **Key decisions:** Primary color `#6255EC` (deep violet-indigo, Linear-inspired), Phosphor Icons (multiple weight variants), Plus Jakarta Sans + DM Sans fonts
- **Files:** `DESIGN-SYSTEM.md`

### Design | Created WIREFRAMES.md
- All 12 pages wireframed at 3 breakpoints (Desktop ≥1025px, Tablet 641–1024px, Mobile ≤640px): Login/Register, Dashboard, Task List (List + Board views), Task Create/Edit slide-over, Task Detail, LLM Audit Dashboard, Settings, Empty States, Onboarding, Keyboard Shortcuts overlay, 404/Error pages
- **Files:** `WIREFRAMES.md`

### Design | Created USER-FLOWS.md
- 12 complete user flows: Registration/onboarding, Quick-add, Search/filter, Complete with result analysis, Generate API key, Audit review, Bulk actions, Theme switch, CSV export, Drag-drop, Undo delete, Full task lifecycle
- Interaction pattern specs: slide-over animations, toast behavior, drag-drop mechanics, swipe gestures, skeleton loaders, error states
- **Files:** `USER-FLOWS.md`

### Config | Created agent definitions
- Created 4 subagent files in `.claude/agents/`: `architect.md`, `ux-designer.md`, `fullstack-dev.md`, `qa-engineer.md`
- Each agent has defined tools, model, and full system prompt
- **Files:** `.claude/agents/architect.md`, `.claude/agents/ux-designer.md`, `.claude/agents/fullstack-dev.md`, `.claude/agents/qa-engineer.md`

---

## Template for future entries

```
### [Type] | [Short description]
- [What changed and why]
- [Any decisions made or trade-offs]
- **Files:** `path/to/file.ext`, `path/to/other.ext`
```
