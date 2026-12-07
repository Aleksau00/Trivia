# ADR 0001: Foundations (milestone M0)

- **Status:** accepted
- **Date:** 2026-12-07

## Context

PRD §13 sets the stack (Angular + Ionic + Capacitor, ASP.NET Core on .NET 10, PostgreSQL) and the repository layout. Setting up M0 surfaced a few details the PRD didn't pin down or got slightly wrong.

## Decisions

1. **Capacitor 9, not 8.**
   - Capacitor 9.1 is current (released 30 Nov 2026). It requires Node 24 and generates Android projects with minSdk 26 (Android 8.0) and compile/target SDK 37.
   - This drops Android 7.x support, which the PRD listed (API 24).
2. **Capacitor lives at the Angular workspace root** (`web/capacitor.config.ts`, `web/android`), not inside `projects/mobile`, because the Capacitor CLI must run next to a `package.json`.
3. **Minimal APIs grouped by feature** (`Features/<Area>/<Area>Endpoints.cs`) inside a modular monolith; no controllers.
4. **Contract-first client.**
   - The API build writes its OpenAPI 3.1 document to `api/openapi/` (`Microsoft.Extensions.ApiDescription.Server`).
   - `ng-openapi-gen` generates a functional, tree-shakeable Angular client from it (`inject(Api).invoke(fn)`).
   - Both outputs are committed, and CI fails on drift.
   - JSON number handling is strict, so integer fields are typed as `number`, not `number | string`.
5. **Database conventions:**
   - snake_case names via `EFCore.NamingConventions`
   - server tunables in an `app_config` table (key → jsonb), seeded from PRD Appendix B
   - topics seeded with stable ids
   - Development applies migrations on startup (`Database:MigrateOnStartup`); production will use migration bundles (Phase 2).
6. **Tests:**
   - The API uses xUnit v3 on Microsoft.Testing.Platform (required by `dotnet test` on .NET 10).
   - Integration tests run the real app against PostgreSQL in Testcontainers. They are skipped when Docker is unavailable locally; CI sets `REQUIRE_DOCKER=true` so they can't be skipped there.
   - The web projects use Vitest (Angular default).
7. **Local HTTP on Android:**
   - Debug builds may call `http://10.0.2.2` / `localhost` (debug-only network security config, plus `allowMixedContent` unless `CAP_ENV=production`).
   - Release builds keep the HTTPS-only default.

## Consequences

- PRD §13.1, §13.7 and §14 are updated to match.
- Node must be 24.15 or newer for Angular 22.
