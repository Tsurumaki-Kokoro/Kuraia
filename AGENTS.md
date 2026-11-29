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

### Persistent App Data & Content-Addressed Thumbnails
- `Storage:DataRoot` holds persistent application data (`secrets/pixiv-token.json`, `dictionaries/`, `avatars/pixiv/`, and default `thumbnails/`).
- Optional `Storage:ThumbnailRoot` overrides where derived thumbnails are stored (`{EffectiveThumbnailRoot}/{rootName}/{2-char-prefix}/{sha256}.jpg`). Always resolve thumbnail paths through `IThumbnailPathService.GetPhysicalPath(...)` and persistent app data paths through `IThumbnailPathService.GetDataPhysicalPath(...)`.

### Storage Roots & Library Initialization
- Unraid/Docker-style library management: `Storage:MediaRoot` mounts a single parent media directory (e.g., `/media`), and users create/edit/remove libraries (`ManagedStorageRoots` table) from `/storage` with an editable `DisplayName` and immutable path-safe `Name` (`^[a-z0-9][a-z0-9_-]{0,63}$`). `Illustration.Source` stores `Name`. `DirectoryScanner.ScanRootsAsync()` scans all online libraries or a `TargetRoots` subset.
- Full-library import + ONNX tagging + Pixiv sync are unified under `LibraryInitializationService` / `LibraryInitializationHostedService` (`/api/initialization/*`) with per-item checklist reconciliation (`LibraryInitializationItems`) and optional `TargetRoots` scoping. Full-library `POST /api/tagging/jobs` and `POST /api/pixiv/jobs` without `illustrationIds` return `409 Conflict`.

### Main File Convention
All list and detail projections pick the "main file" by ordering `Files` by `LastModified` ascending and taking the first — replicate this ordering in any new projection.

## Frontend Conventions

- **Reads**: `useLazyFetch(...)` with the URL built from `buildQuery()`.
- **Mutations**: always go through `useApi()` composable (`composables/useApi.ts`) for automatic 400/404/409 toast handling.
- **Array query params**: use repeated keys (`?tagIds=a&tagIds=b`), never bracket notation. Use `buildQuery()` from `utils/query.ts`.
- **Type contracts**: all API response shapes and request bodies are typed in `frontend/types/api.ts`. Update this file whenever backend DTOs change.

## Unique Name Enforcement
Tags (`Tag.Name`) and Authors (`Author.Name`) have unique DB indexes. Services check for duplicates and throw, controllers surface the collision as **409 Conflict** with an `{ error: "..." }` body.

## Constraints & Docker Compose Architecture
- `NetVips.Native.osx-arm64` (OSX) and `NetVips.Native.linux-x64` (Linux) are conditioned by OS in `.csproj` so local Apple Silicon dev and Linux Docker builds both work.
- Production deployment uses `docker-compose.yml` (`postgres` + lightweight CPU `backend` + `frontend` nginx + standalone `tagger` container + optional `ollama` profile):
  - **Inference separation (Option B)**: `backend` stays a pure CPU container and calls the standalone `tagger` container over HTTP (`AutoTagging__DefaultProvider=pixai-http`, `AutoTagging__HttpTagger__BaseUrl=http://tagger:8000`) via `HttpAutoTaggerProvider`, uploading image bytes so `tagger` does not require matching host storage mounts.
  - **Tesla P4 (`sm_61`) compatibility**: `tagger/Dockerfile` targets `nvidia/cuda:11.8.0-cudnn8-runtime-ubuntu22.04` + `onnxruntime-gpu==1.18.1` with FP32 weights, `gpu_mem_limit` capped below 8GB, and `/unload` after jobs to share VRAM with `ollama`.
  - **Linux container paths & mounts**: Path comparisons use OS-appropriate case sensitivity (`Ordinal` on Linux). Multi-root configs support optional `ReadOnly` and `SentinelFile` to protect against empty Docker bind mounts and `:ro` physical deletions.
- `PixivApi/` provides the pure .NET 10 Pixiv App API v1 + OAuth PKCE client and flexible filename PID parser (`PixivFilenameParser`), wired into `PixivSyncService` (`ExternalSync` job slot, optional `Pixiv__RefreshToken` / `Pixiv__ProxyUrl` env vars or runtime token store under `{ThumbnailRoot}/secrets/pixiv-token.json`).
- All PKs are `uuid` (Guid); local dev connection string is in `appsettings.Development.json`, while Docker Compose injects `ConnectionStrings__Default` and `Database__AutoMigrate=true`.

