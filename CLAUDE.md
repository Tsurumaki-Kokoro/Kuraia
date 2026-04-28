# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build and Run

```bash
# Build the solution
dotnet build

# Run the API (Development environment)
dotnet run --project IllustrationManagerBackend/IllustrationManagerBackend.csproj

# EF Core migrations
dotnet ef migrations add <Name> --project IllustrationManagerBackend
dotnet ef database update --project IllustrationManagerBackend
```

Dev server binds to `http://localhost:5194` and `https://localhost:7036`. Swagger UI is available at `/openapi/v1.json` in Development.

There are no test projects in this solution.

## Architecture

Layered architecture with no repository abstraction — services inject `AppDbContext` directly.

```
Controllers/        → Thin HTTP entry points, delegate to services
Application/        → DTOs, query parameter models, import orchestration
Services/           → Interface + implementation pairs (business logic)
Infrastructure/     → AppDbContext (EF Core)
Domain/             → Plain entity classes
Configuration/      → IOptions<T> binding classes
```

### Controllers

- `IllustrationsController` (`api/illustrations`) — paginated list, timeline, detail, soft-delete, restore, trash
- `ImagesController` (`api/images`) — serves full images and thumbnails as `PhysicalFile()` from the filesystem
- `ImportController` (`api/import`) — enqueues import job (`POST /run`), polls status (`GET /status/{id}`)

### Import Pipeline

`IllustrationImportService.ImportAllAsync()` uses a producer-consumer `System.Threading.Channels` pattern:
- **Producer**: `Parallel.ForEachAsync` (CPU-bound parallelism) — scans files, computes SHA256, extracts image metadata, generates thumbnails via NetVips. Never touches `DbContext`.
- **Consumer**: single-threaded reader — bulk-inserts to PostgreSQL in batches of 100 with `AutoDetectChangesEnabled = false`.
- Duplicate detection: skip by file path first, then by checksum (same image bytes → attach to existing `Illustration`).

### Services

| Interface | Implementation | Lifetime |
|---|---|---|
| `IIllustrationQueryService` | `IllustrationQueryService` | Scoped |
| `IIllustrationCommandService` | `IllustrationCommandService` | Scoped |
| `IDirectoryScanner` | `DirectoryScanner` | Scoped |
| `IFileHashService` | `Sha256FileHashService` | Scoped |
| `IImageMetadataService` | `NetVipsImageMetadataService` | Scoped |
| `IThumbnailPathService` | `ThumbnailPathService` | Singleton |
| `IImportJobQueue` | `InMemoryImportJobQueue` | Singleton |
| `ImportBackgroundService` | (hosted service) | Singleton |

### Key Design Decisions

- **CQRS-lite**: query and command services are explicitly separated but no MediatR.
- **Soft delete**: `Illustration` has `IsDeleted`, `DeletedAt`, `DeletedBy`. Query service always filters on `IsDeleted`.
- **Content-addressed thumbnails**: thumbnail path = `{thumbnailsDir}/{rootName}/{2-char-prefix}/{sha256}.jpg`, derived from SHA256 of the file's relative path.
- **Storage roots**: `DirectoryScanner` prefers `StorageRoots:Roots[]` (multi-root) from config; falls back to single `Storage:RootDirectory`.
- **Platform dependency**: `NetVips.Native.osx-arm64` is included — currently only runs on Apple Silicon. Adding other `NetVips.Native.*` packages is needed for cross-platform support.
- **`PixivApi` project**: empty stub in the solution, reserved for future Pixiv integration. Not referenced by the main project.

## Database

PostgreSQL via EF Core + Npgsql. Connection string is in `appsettings.Development.json`.

Key schema facts:
- `IllustrationFiles.FilePath` — unique index (dedup by path)
- `IllustrationFiles.Checksum` — non-unique index (dedup by content)
- `Tags.Name` — unique index
- `IllustrationFiles` → `Illustrations`: cascade delete
- All PKs are `uuid`

## Configuration

`appsettings.Development.json` contains the real values. Two options classes:

- `StorageOptions` (section `"Storage"`) — `RootDirectory`, `ThumbnailRoot`, `DefaultRootName`
- `StorageRootOptions` (section `"StorageRoots"`) — `List<StorageRoot>` for multi-root setups
