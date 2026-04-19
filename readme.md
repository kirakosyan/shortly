# Shortly

`Shortly` is a URL shortener platform with a web portal for creating short links, generating QR codes, and tracking usage statistics. The system is intended to support predefined short domains, secure user access with SSO, and analytics dashboards for shortened and visited URLs.

## Project Goals

- Shorten long URLs using predefined domains
- Manage the list of predefined domains through the web portal
- Generate QR codes for provided URLs
- Store all shortened URLs for tracking and reporting
- Provide a dedicated portal view for search, statistics, and dashboards
- Support secure sign-in with SSO
- Deliver end-to-end UI coverage with Playwright

## Core Features

### URL Shortening
- Accept a long URL from the user
- Generate a short URL using one of the predefined domains
- Generate a configurable alphanumeric short code with an initial default length of `6`
- Treat short codes as case-sensitive
- Expose shortened navigation URLs in the format `/c/{shortCode}`
- Persist the short URL mapping in the database
- Allow later lookup and redirection

### Predefined Domain Management
- Predefined domains are managed from a dedicated portal management view
- Authenticated users can add, edit, and remove domains
- The domain list drives the UI dropdown and the API `domain` validation
- The API rejects any `domain` value that is not present in the predefined domains list

### Short Code Rules
- Short code length must be configurable through the backend configuration file (`appsettings.json`), with the initial planned value set to `6` characters
- Allowed characters must be alphanumeric only: `A-Z`, `a-z`, `0-9`
- Short codes are case-sensitive
- Case sensitivity is enforced at the SQL level using `COLLATE SQL_Latin1_General_CP1_CS_AS` on short code columns and any index covering short code lookup
- Example valid codes:
  - `Ab12Cd`
  - `X9kP2q`
- Example navigation path:
  - `/c/Ab12Cd`
- The system must reject invalid codes that:
  - do not match the configured length
  - contain non-alphanumeric characters
  - do not match case-sensitive lookup rules

### QR Code Generation
- Generate a QR code for each submitted URL or created short link
- Make QR codes downloadable and easy to share

### Search and Statistics
- Store all created short URLs and usage events
- Provide a dedicated portal view for:
  - searching shortened URLs only after the user explicitly runs a search
  - showing at most `10` matching links per page in the portal search view
  - viewing per-link usage history through a dedicated details drilldown
  - inspecting key metrics
  - displaying dashboards for created and visited links

### Security
- Support SSO-based authentication
- Restrict administrative and reporting capabilities to authenticated users

### Quality
- Cover the UI with end-to-end tests using Playwright
- Cover short code generation with automated API tests, including configured length, alphanumeric-only output, and uniqueness
- Cover short code case sensitivity with automated tests at both API and UI levels, including:
  - lookup of mixed-case codes returns the correct record
  - lookup of the same characters with different casing returns `404 Not Found`
  - creation does not collide across case variants at the database level

## Current Technology Stack

- Frontend: static `HTML`, `CSS`, and `JavaScript` portal served by the API
- Backend: `ASP.NET Core Minimal API` on `.NET 10`
- Database: `Microsoft SQL Server` with `SQL Server LocalDB` for local development
- End-to-end testing: `Playwright` with `xUnit`
- Authentication: `Microsoft Identity Platform (Azure AD)` with development and testing bypass mode

## High-Level Architecture

### Frontend
The portal shell provides:
- URL submission forms
- short link management views
- QR code preview and download
- search and dashboard views
- authenticated user experience through SSO

### Backend
The `ASP.NET Core` API is responsible for:
- validating incoming URLs
- generating unique short codes
- validating short code format and uniqueness
- selecting from predefined domains
- creating QR code data
- exposing analytics and search endpoints
- handling authentication and authorization integration

### Database
`MSSQL` will store:
- original URLs
- shortened URLs and short codes
- selected domains
- creation metadata
- visit events for analytics, including:
  - click timestamp
  - resolved client IP
  - referrer URL
  - accepted language header
  - raw user agent
  - parsed browser name and version
  - parsed operating system
  - parsed device type
  - bot detection flag
- audit and reporting data

## Functional Requirements

1. Users can submit a long URL for shortening.
2. The system uses predefined domains when creating short links.
3. The system generates a unique alphanumeric short code using a configurable length, with an initial default of `6` characters.
4. The system stores each shortened URL in the database.
5. Users can generate a QR code for a provided URL or short URL.
6. The system tracks visits to shortened URLs.
7. Users can search created links from a dedicated portal view.
8. Users can view statistics and dashboards for shortened and used URLs.
9. Users authenticate through SSO for secured features.
10. The UI flow is covered by Playwright end-to-end tests.
11. Shortened links are resolved through the path format `/c/{shortCode}`.
12. The system validates short code format using the configured length, alphanumeric-only rules, and case-sensitive lookup.
13. External services can call an API to create a shortened URL by providing the target URL and domain.
14. The UI provides a domain dropdown sourced from the predefined domains list, and the first configured domain is selected by default.
15. Authenticated users can manage the predefined domains list (add, edit, remove) from a dedicated portal management view.
16. If the same long URL and domain already exist and the link has not been deleted, the system reuses the existing short code instead of creating a duplicate.
17. Requests for deleted or non-existing short codes return `404 Not Found`, and deleted links are not resurrected on reuse.
18. Links do not expire in the initial version.
19. Links can be deleted, and deleting a link also removes its statistics.

## Non-Functional Requirements

- Secure authentication and authorization
- Reliable redirect performance
- Scalable link and visit storage
- Clear analytics and dashboard experience
- Maintainable API and frontend structure
- Safe error handling with proper logging and user-safe responses
- Deterministic short code validation rules
- Automated coverage for short code generation and short code validation

## API Specification

### Create Short URL

This API is intended for internal consumers, external services, or other applications that need to generate short URLs programmatically.

- Method: `POST`
- Route: `/api/short-urls`
- Authentication: required for protected integrations, depending on environment and security model
- Content-Type: `application/json`

#### Request

```json
{
  "url": "https://example.com/some/very/long/path",
  "domain": "sho.rt"
}
```

#### Request Rules

- `url` is required
- `url` must be a valid absolute URL
- `domain` is required
- `domain` must match one of the predefined supported domains managed through the web portal; any value outside of that list is rejected with `400 Bad Request`

#### Response

```json
{
  "shortCode": "Ab12Cd",
  "shortUrl": "https://sho.rt/c/Ab12Cd",
  "domain": "sho.rt",
  "url": "https://example.com/some/very/long/path"
}
```

#### Response Rules

- `shortCode` must follow the configured length rule, with an initial default length of `6`
- `shortUrl` must always use the `/c/{shortCode}` route format
- The response must return the full shortened URL so other services can use it directly
- If the same `url` and `domain` combination already exists and has not been deleted, the API returns the existing short URL instead of creating a duplicate
- If the matching short URL has been deleted or cannot be found, the system does not resurrect it; subsequent redirect or lookup requests for that short code must return `404 Not Found`, and a new creation request generates a new short code

#### Example Errors

- `400 Bad Request` for invalid URL, missing domain, or unsupported domain
- `409 Conflict` if a generated code collision cannot be resolved within allowed retries
- `401 Unauthorized` or `403 Forbidden` when the caller is not allowed to use the API
- `404 Not Found` when a deleted or non-existing short code is requested

## Implementation Rules Based on `quizportal`

The `quizportal` reference project shows a practical pattern for database migrations and SSO-safe UI testing. The following rules should be adopted for this project.

### SQL Migration Rules

- Keep database migrations in a dedicated backend folder such as `DataLayer/Migrations`.
- Use `Entity Framework Core` migrations and apply them automatically on API startup with `Database.Migrate()`.
- Name each migration using a sortable convention:
  - `YYYYMMDD_XX_Description`
  - example: `20260623_01_EnablePlayerTeamCascadeDelete`
- Match the class name to the migration name with a leading underscore when using the same style as the reference repo:
  - `_20260623_01_EnablePlayerTeamCascadeDelete`
- Add both `Up` and `Down` methods for every migration.
- Prefer explicit SQL for schema changes when the change must be fully controlled or reviewed.
- Keep each migration focused on one schema change only.
- Use forward-only, deterministic migration steps that are safe to run in order.
- Include rollback SQL in `Down` so local development and testing can revert cleanly.

### Suggested Migration Rules for `Shortly`

- Create initial tables through migrations for at least:
  - `Domains`
  - `ShortUrls`
  - `QrCodes` or QR metadata storage
  - `UrlVisits`
  - `Users` or identity mapping tables if needed locally
- Add indexes and constraints through migrations, especially for:
  - unique short code
  - unique domain plus short code combination
  - visit lookup by short URL and timestamp
- Store short codes in a way that preserves case sensitivity for uniqueness and lookup, using `COLLATE SQL_Latin1_General_CP1_CS_AS` on the short code column and any index that covers it
- Keep data model changes out of manual database updates; schema changes should always go through migrations.

### SSO and UI Test Framework Rules

The reference repo uses `Microsoft.Playwright.NUnit` with a dedicated testing environment and authentication bypass for automated tests.

- Use `Playwright` as the end-to-end test framework.
- Run UI tests in a dedicated `Testing` environment.
- Start the API and frontend automatically from the test host before test execution.
- Ignore HTTPS certificate issues in local test runs when using localhost development certificates.
- Do not require real SSO login during automated UI tests.
- Add a testing-only authentication bypass controlled by configuration, for example:
  - `BypassAuthentication=true`
- Ensure the bypass exists only in development or testing environments and is never enabled in production.

### Suggested SSO Test Pattern for `Shortly`

- Frontend tests should replace live SSO configuration with a local test-auth mode.
- API tests should inject a test identity when bypass mode is enabled.
- A test identity header may be used for API-level impersonation in testing only, similar to the reference implementation approach.
- Provide a default authenticated test user for browser-based end-to-end flows.
- Keep security-sensitive tests non-parallel when they mutate shared data.

### Security Test Rules

- Verify protected pages redirect unauthenticated users when bypass mode is off.
- Verify authenticated test users can access admin or reporting pages when bypass mode is on.
- Verify public endpoints never expose admin-only data.
- Verify analytics and management endpoints require authentication.
- Verify DTOs returned from public APIs do not leak internal-only fields.
- Verify `/c/{shortCode}` resolves only valid case-sensitive short codes.
- Verify invalid short codes are rejected safely.

### Test Project Structure Rules

- Keep UI tests in a separate test project.
- Use a common test base for browser setup and auth bypass configuration.
- Use a one-time host bootstrapper to start and stop dependent services.
- Combine UI assertions with direct API assertions where useful for security and contract validation.
- Keep repeatable test data generation isolated and deterministic.
- Add unit tests for short code generation and validation logic.
- Add automation tests for short URL creation and `/c/{shortCode}` navigation flows.

## Clarified Product Decisions

The following decisions are now finalized for the initial version of `Shortly`.

### Domain Rules
- Predefined domains are managed through a dedicated portal management view by authenticated users.
- The UI must provide a domain dropdown populated from the predefined domains list.
- The first configured domain is selected by default in the UI.
- The API requires the caller to specify the domain explicitly.
- The API `domain` value must match one of the predefined domains; any other value is rejected with `400 Bad Request`.
- If `domain` is missing in the API request, the system returns `400 Bad Request`.
- The initial solution assumes one environment and one tenant.
- No inactive or deprecated domain handling is planned for the initial version.

### Link Behavior
- Links do not expire in the initial version.
- Links cannot be disabled in the initial version.
- Links can be deleted.
- Deleting a link also removes its statistics.
- Requests for deleted or non-existing short codes must return `404 Not Found`.
- Deleted short codes are not resurrected; the same long URL and domain submitted again will receive a newly generated short code.
- If the same long URL and domain combination already exists and is not deleted:
  - the UI shows the existing short URL and offers reuse
  - the API returns the existing short URL instead of creating a duplicate
- Short codes are system-generated only in the initial version.
- Custom aliases are not supported in the initial version.

### Analytics Scope
- Required metrics for the initial version:
  - total links created
  - total clicks
  - last visit date
  - top domains
  - top creators
- `Unique visitors` should be included if feasible.
- Required dashboard filters for the initial version:
  - date range
  - domain

### Security Model
- `Microsoft Identity Platform (Azure AD)` is the SSO provider.
- Tenant-specific settings must be configurable.
- All authenticated users have the same access level in the initial version.
- Role-based access control is not part of the initial version.
- All pages and actions require authentication except the public redirect endpoint `/c/{shortCode}`.

### QR Code Rules
- Supported output format for the initial version is `PNG`.
- The QR code is generated for the exact URL submitted by the user.
- If the user submits a long URL, the QR code points to the long URL.
- If the user submits a short URL, the QR code points to the short URL.
- QR codes are regenerated on request rather than cached.

## Suggested New Features

### Custom Short Aliases
Add support for user-defined short codes in a future phase.

### Link Expiration
Add optional expiration by date or usage limit in a future phase.

### Link Management
Add richer lifecycle management such as metadata editing, deactivation, or archiving in a future phase.

### Advanced Analytics
Add geographic enrichment, trend charts, and richer aggregation beyond the currently stored click metadata.

### Bulk Operations
Support bulk URL shortening through file upload or batch API requests.

### API Access
Expose secured API endpoints or API keys for system-to-system shortening.

### Notifications
Notify owners about unusual traffic spikes, expired links, or failed redirects.

### Custom Branding
Support branded QR codes, branded domains, and organization-specific themes.

### Rate Limiting and Abuse Protection
Protect the platform from spam, malicious URLs, and excessive traffic.

### Audit Trail
Track who created, updated, disabled, or deleted a link.

## Suggested Roadmap

The roadmap below is retained as the original implementation plan. The current repository status is already at the Phase 2 scope described later in `Current Phase 2 Implementation`.

### Phase 1
- URL shortening
- configurable short code generation and validation with an initial default length of `6`
- `/c/{shortCode}` redirect routing
- predefined domain support
- redirect handling
- MSSQL persistence
- basic QR code generation
- create short URL API for other services

### Phase 1.5
- basic UI for generating short URLs
- basic UI for updating predefined domains
- basic UI for generating QR codes
- Playwright end-to-end coverage for the above features, including corner cases and error handling
- foundation for extending the UI in Phase 2

### Phase 2
- SSO integration
- search view
- basic dashboards
- Playwright end-to-end coverage

### Phase 3
- advanced analytics
- link lifecycle management
- custom aliases
- notifications and governance features

## Initial Success Criteria

- Users can create and open shortened URLs successfully
- Generated short codes always follow the configured case-sensitive alphanumeric rule
- Redirects work through `/c/{shortCode}`
- QR code generation works for active links
- All links and usage events are stored in `MSSQL`
- Search and dashboard pages show meaningful data
- SSO protects secured application areas
- Main user journeys are covered by `Playwright` tests
- Unit and automation tests cover short code generation and validation

## Notes

This document can serve as the initial product and technical overview for the repository. As implementation starts, it should be expanded with setup instructions, local development steps, deployment guidance, API contracts, and testing commands.

## Current Implemented Scope

The repository now includes the implemented portal and API scope under `src/Shortly.Api` and the test projects under `tests/*` with the following delivered behavior:

- startup SQL migration execution through `Database.Migrate()` before requests are served
- `.NET 10` API, test, and Playwright projects
- protected portal shell with development and testing auth bypass plus configurable `Microsoft Identity Platform (Azure AD)` settings for real SSO mode
- authenticated portal sections for:
  - short URL creation and reuse
  - predefined domain management
  - QR generation
  - explicit link search that does not preload the full catalog on initial Insights load
  - paged search results limited to `10` links per page in the portal
  - per-link details drilldown with full recorded click history
  - dashboard metrics
- authenticated APIs for:
  - `GET /api/auth/me`
  - `GET|POST|PUT|DELETE /api/domains`
  - `POST /api/short-urls`
  - `GET /api/short-urls/{id}`
  - `GET /api/short-urls/{id}/details`
  - `DELETE /api/short-urls/{id}`
  - `GET /api/search/short-urls`
  - `GET /api/dashboard`
  - `POST /api/qr-codes`
- public redirect handling through `GET /c/{shortCode}`
- creator metadata persisted on shortened links for dashboard and search reporting
- redirect telemetry persisted for each recorded click:
  - `VisitedAtUtc`
  - `RemoteIp`
  - `Referrer`
  - `AcceptLanguage`
  - `UserAgent`
  - parsed `BrowserName` and `BrowserVersion`
  - parsed `OperatingSystem`
  - parsed `DeviceType`
  - `IsBot`
- `MSSQL LocalDB` persistence with case-sensitive short-code storage through `SQL_Latin1_General_CP1_CS_AS`
- automated API smoke coverage for:
  - startup migration and domain seeding
  - authenticated identity
  - short URL creation and redirect flow
  - link details with stored visit telemetry
  - search and dashboard responses
  - anonymous protection of secured endpoints
- automated Playwright coverage for:
  - authenticated portal load
  - workbench and insights tab switching, browser history, and legacy hash navigation
  - short URL creation and QR generation
  - shortener and QR validation errors for unsupported URL schemes
  - URL normalization and reuse behavior for case-variant inputs
  - domain CRUD from the browser
  - duplicate-domain and in-use-domain conflict states
  - reuse and validation states
  - search idle-state handling with no preloaded results on Insights load
  - search paging, empty-state handling, details drilldown, and dashboard flows
  - end-to-end short-code case-sensitive redirect behavior

## Local Development

### Prerequisites

- `.NET SDK 10`
- `SQL Server LocalDB`

### Restore, Build, Test

```powershell
dotnet restore Shortly.slnx
dotnet build Shortly.slnx -m:1
dotnet test tests/Shortly.Api.Tests/Shortly.Api.Tests.csproj
pwsh tests/Shortly.Playwright.Tests/bin/Debug/net10.0/playwright.ps1 install chromium
dotnet test tests/Shortly.Playwright.Tests/Shortly.Playwright.Tests.csproj
```

The solution currently builds reliably with `-m:1`, which avoids a parallel-build file lock between the API project and the test project reference chain.

### Run The API

```powershell
dotnet run --project src/Shortly.Api/Shortly.Api.csproj --launch-profile http
```

The default development profile runs on:

- `http://localhost:5036`

In `Development`, authentication bypass is enabled by default so the secured portal can be exercised locally without a live SSO round-trip. In real SSO mode, set the `Authentication:AzureAd:*` values and disable `Authentication:BypassAuthentication`.

### Example Requests

The APIs below require authentication. In local `Development`, the default auth bypass keeps those routes accessible without an external login.

Fetch the predefined domains:

```powershell
Invoke-RestMethod http://localhost:5036/api/domains
```

Create a short URL:

```powershell
Invoke-RestMethod http://localhost:5036/api/short-urls `
  -Method Post `
  -ContentType "application/json" `
  -Body '{"url":"https://example.com/some/very/long/path","domain":"localhost:5036"}'
```

Generate a QR code PNG:

```powershell
Invoke-WebRequest http://localhost:5036/api/qr-codes `
  -Method Post `
  -ContentType "application/json" `
  -Body '{"url":"https://example.com/some/very/long/path"}' `
  -OutFile shortly-qr.png
```

Fetch dashboard metrics:

```powershell
Invoke-RestMethod http://localhost:5036/api/dashboard
```

Search links:

```powershell
Invoke-RestMethod "http://localhost:5036/api/search/short-urls?query=example"
```

Fetch full details and recorded clicks for a link:

```powershell
Invoke-RestMethod "http://localhost:5036/api/short-urls/{id}/details"
```

### Tracked Click Telemetry

Each successful `GET /c/{shortCode}` redirect stores one visit row in `UrlVisits`. The current implementation captures and persists:

- redirect timestamp in UTC
- resolved client IP, preferring forwarded headers when present
- referrer URL
- `Accept-Language`
- raw `User-Agent`
- derived browser name
- derived browser version
- derived operating system
- derived device type
- bot detection flag

The link details view in the portal surfaces this recorded click history. Geographic data such as country is not inferred yet because that would require external enrichment beyond the current local stack.
