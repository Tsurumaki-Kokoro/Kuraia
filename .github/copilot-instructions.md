# Copilot Instructions

## Build, test, and lint commands

### Backend (.NET)

```bash
dotnet build IllustrationManagerBackend.sln
dotnet run --project IllustrationManagerBackend/IllustrationManagerBackend.csproj
dotnet ef migrations add <Name> --project IllustrationManagerBackend
dotnet ef database update --project IllustrationManagerBackend
```

The API runs on `http://localhost:5194` and `https://localhost:7036` in Development. OpenAPI is exposed at `/openapi/v1.json`, and health checks are at `/health`.

### Frontend (Nuxt 3)

```bash
cd frontend
npm run dev
npm run build
npm run preview
```

`npm run build` currently succeeds even if Nuxt logs temporary Google font metadata fetch warnings during the build.

### Tests and linting

There are currently no `.NET` test projects in the solution and no frontend `test`, `lint`, or `typecheck` npm scripts, so there is no repo-standard full-test or single-test command yet.

## High-level architecture

This repository is a split app:

- `IllustrationManagerBackend/` is an ASP.NET Core API using EF Core with PostgreSQL.
- `frontend/` is a client-rendered Nuxt 3 app (`ssr: false`) that proxies `/api` and `/health` to the backend dev server on port `5194`.

The backend follows a layered structure with thin controllers and service-heavy business logic:

- `Controllers/` map HTTP routes to service calls.
- `Application/` holds DTOs, request/query models, and import orchestration.
- `Services/` contains interface/implementation pairs for business logic.
- `Infrastructure/Persistence/AppDbContext.cs` defines EF Core mappings and indexes.
- `Domain/` contains plain entities and join entities.

There is no repository abstraction. Services inject `AppDbContext` directly and usually project straight to DTOs in the query itself instead of loading entities and mapping later.

The import flow is the most important cross-file subsystem:

1. `POST /api/import/run` enqueues an in-memory import job.
2. `ImportBackgroundService` dequeues jobs and resolves `IllustrationImportService` in a scoped DI container.
3. `IllustrationImportService` scans configured storage roots, computes SHA256 checksums, extracts metadata and thumbnails with NetVips, then persists results through a producer/consumer `Channel` pipeline.
4. Duplicate handling is path-first, then checksum-based: an existing file path updates that record, while a new path with an existing checksum attaches to the existing `Illustration`.

Image serving is filesystem-based rather than blob/object storage based:

- original files are served by `ImagesController` from the configured storage root
- thumbnails are stored separately under `ThumbnailRoot` and resolved through `IThumbnailPathService`

## Key conventions

- `Illustration` uses soft delete (`IsDeleted`, `DeletedAt`, `DeletedBy`). Query services exclude deleted rows by default; trash views use `OnlyDeleted`, and detail endpoints must opt in with `includeDeleted=true`.
- `PagedResult<T>` is the standard list response shape across illustration, tag, and author endpoints. Keep response contracts aligned with the matching TypeScript types in `frontend/types/api.ts`.
- Array query parameters must use repeated keys (`?tagIds=a&tagIds=b`), not `tagIds[]`. Frontend code centralizes this in `frontend/utils/query.ts`.
- Frontend reads usually use `useLazyFetch(...)`; frontend mutations go through `frontend/composables/useApi.ts`, which centralizes `$fetch` calls and toast-based error handling for 400/404/409 responses.
- Tags and authors enforce unique names in the service layer and surface collisions as `409 Conflict` from controllers.
- Illustration list/detail projections consistently choose the "main file" by ordering `Files` by `LastModified` and taking the first item.
- Storage configuration prefers `StorageRoots:Roots[]` for multi-root setups and falls back to the older single-root `Storage` section. The selected root name is stored in `Illustration.Source`.
- Thumbnail paths are content-addressed under the thumbnail root; hard delete removes database rows first and then attempts to delete the related thumbnail files from disk.
- The solution includes `PixivApi/`, but it is currently just a stub and is not wired into the main application.
- The backend currently depends on `NetVips.Native.osx-arm64`, so local image-processing behavior is Apple Silicon specific unless more native packages are added.
