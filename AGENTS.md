# AGENTS.md

Guidelines for AI coding agents working in this repository.

## Repository Layout

Split application: ASP.NET Core backend (`IllustrationManagerBackend/`) + client-rendered Nuxt 3 frontend (`frontend/`, `ssr: false`).

```
IllustrationManagerBackend/
  Controllers/        ← thin HTTP entry points, delegate to services
  Application/        ← DTOs, query params, import orchestration (IllustrationImportService lives here)
  Services/           ← interface + implementation pairs (business logic, inject AppDbContext directly)
  Infrastructure/Persistence/AppDbContext.cs  ← EF Core mappings and indexes
  Domain/             ← plain entity classes
  Configuration/      ← IOptions<T> binding (StorageOptions, StorageRootOptions)
frontend/
  types/api.ts        ← canonical TypeScript contract types — keep in sync with backend DTOs
  composables/useApi.ts  ← all mutations use $fetch via this composable
  utils/query.ts      ← buildQuery() for array params, readQuery* helpers
```

## Build & Run

```bash
# Backend
dotnet build IllustrationManagerBackend.sln
dotnet run --project IllustrationManagerBackend/IllustrationManagerBackend.csproj
# Runs on http://localhost:5194 | OpenAPI at /openapi/v1.json | health at /health

# EF Core migrations
dotnet ef migrations add <Name> --project IllustrationManagerBackend
dotnet ef database update --project IllustrationManagerBackend

# Frontend
cd frontend && npm run dev   # proxies /api and /health to :5194
```

No test or lint scripts exist yet in either project.

## Key Architectural Patterns

### No Repository Layer
Services inject `AppDbContext` directly and project to DTOs inside the query — they do **not** load entities and map afterward. Follow this approach for all new query code.

### CQRS-lite
Illustration logic is split into `IIllustrationQueryService` / `IIllustrationCommandService`. New entity domains (tags, authors) use a single `IXxxService`. No MediatR.

### Soft Delete
`Illustration` has `IsDeleted`, `DeletedAt`, `DeletedBy`. Query service defaults to `WHERE IsDeleted = false`. Use `OnlyDeleted = true` for trash views and `IncludeDeleted = true` for detail endpoints that must see deleted records.

### Import Pipeline (`Application/Import/IllustrationImportService.cs`)
Producer/consumer `System.Threading.Channels` pattern:
- **Producer** — `Parallel.ForEachAsync` with `MaxDegreeOfParallelism = ProcessorCount`; does only I/O and image processing, **never** touches `DbContext`.
- **Consumer** — single-threaded; bulk-inserts in batches of 100 with `AutoDetectChangesEnabled = false`, calls `ChangeTracker.DetectChanges()` manually before each `SaveChangesAsync`.
- Dedup logic: path match → skip or update; checksum match (new path) → attach to existing `Illustration`; neither → create new `Illustration`.

### Content-Addressed Thumbnails
Thumbnail path = `{ThumbnailRoot}/{rootName}/{2-char-prefix}/{sha256}.jpg`. Always resolve through `IThumbnailPathService`, never construct paths manually.

### Storage Roots
Config prefers `StorageRoots:Roots[]` (multi-root); falls back to `Storage:RootDirectory` (single). `Illustration.Source` stores the root name. `DirectoryScanner.ScanAllRootsAsync()` handles both transparently.

### Main File Convention
All list and detail projections pick the "main file" by ordering `Files` by `LastModified` ascending and taking the first — replicate this ordering in any new projection.

## Frontend Conventions

- **Reads**: `useLazyFetch(...)` with the URL built from `buildQuery()`.
- **Mutations**: always go through `useApi()` composable (`composables/useApi.ts`) for automatic 400/404/409 toast handling.
- **Array query params**: use repeated keys (`?tagIds=a&tagIds=b`), never bracket notation. Use `buildQuery()` from `utils/query.ts`.
- **Type contracts**: all API response shapes and request bodies are typed in `frontend/types/api.ts`. Update this file whenever backend DTOs change.

## Unique Name Enforcement
Tags (`Tag.Name`) and Authors (`Author.Name`) have unique DB indexes. Services check for duplicates and throw, controllers surface the collision as **409 Conflict** with an `{ error: "..." }` body.

## Constraints
- `NetVips.Native.osx-arm64` is the only native package included — image processing only works on Apple Silicon without adding other `NetVips.Native.*` packages.
- `PixivApi/` is a stub — not wired into the main application.
- All PKs are `uuid` (Guid); connection string is in `appsettings.Development.json`.

