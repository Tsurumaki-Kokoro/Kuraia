using Kuraia.Backend.Application.Import;
using Kuraia.Backend.Configuration;
using Kuraia.Backend.Infrastructure.Persistence;
using Kuraia.Backend.Services.Authors;
using Kuraia.Backend.Services.Duplicates;
using Kuraia.Backend.Services.FileSystem;
using Kuraia.Backend.Services.Images;
using Kuraia.Backend.Services.Initialization;
using Kuraia.Backend.Services.Jobs;
using Kuraia.Backend.Services.Illustrations;
using Kuraia.Backend.Services.Paths;
using Kuraia.Backend.Services.Pixiv;
using Kuraia.Backend.Services.Settings;
using Kuraia.Backend.Services.Stats;
using Kuraia.Backend.Services.Storage;
using Kuraia.Backend.Services.Tagging;
using Kuraia.Backend.Services.Tags;
using Microsoft.EntityFrameworkCore;
using PixivApi;

namespace Kuraia.Backend;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Add services to the container.
        // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
        builder.Services.AddOpenApi();
        builder.Services.AddControllers();

        // CORS (personal tool — allow any origin)
        builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
            p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

        // Health checks
        builder.Services.AddHealthChecks();
        builder.Services.AddResponseCompression(o =>
        {
            o.EnableForHttps = true;
        });

        // register EF Core + PostgreSQL provider
        builder.Services.AddDbContext<AppDbContext>(options =>
        {
            // PostgreSQL Connection
            var connectionString = builder.Configuration.GetConnectionString("Default");
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery));
        });

        // 存储配置（MediaRoot + ThumbnailRoot）
        builder.Services.Configure<StorageOptions>(
            builder.Configuration.GetSection(StorageOptions.SectionName));

        // 自动打标配置（PixAI ONNX + 预留外部 LLM 容器配置）
        builder.Services.Configure<AutoTaggingOptions>(
            builder.Configuration.GetSection(AutoTaggingOptions.SectionName));

        // Pixiv 元数据同步配置
        builder.Services.Configure<PixivOptions>(
            builder.Configuration.GetSection(PixivOptions.SectionName));

        // 定时增量导入配置
        builder.Services.Configure<AutomationOptions>(
            builder.Configuration.GetSection(AutomationOptions.SectionName));

        // 动态运行时设置（PostgreSQL AppSettings 表覆盖默认配置）
        builder.Services.AddSingleton<IRuntimeSettingsService, RuntimeSettingsService>();

        // 统一路径服务：缩略图写入 ThumbnailRoot，原图根目录统一解析
        builder.Services.AddSingleton<IThumbnailPathService, ThumbnailPathService>();
        builder.Services.AddSingleton<IStoragePathResolver, StoragePathResolver>();

        // 文件系统扫描和哈希服务
        builder.Services.AddScoped<IDirectoryScanner, DirectoryScanner>();
        builder.Services.AddScoped<IFileHashService, Sha256FileHashService>();

        // NetVips 图像元数据和缩略图服务
        builder.Services.AddScoped<IImageMetadataService, NetVipsImageMetadataService>();

        // 导入应用服务
        builder.Services.AddScoped<IllustrationImportService>();

        // 持久化后台任务队列与执行器
        builder.Services.AddSingleton<BackgroundJobCoordinator>();
        builder.Services.AddScoped<IBackgroundJobService, BackgroundJobService>();
        builder.Services.AddHostedService<BackgroundJobWorkerService>();
        builder.Services.AddHostedService<LibraryAutomationHostedService>();

        // 插画查询服务
        builder.Services.AddScoped<IIllustrationQueryService, IllustrationQueryService>();
        builder.Services.AddScoped<IIllustrationCommandService, IllustrationCommandService>();

        // New services
        builder.Services.AddScoped<IAuthorService, AuthorService>();
        builder.Services.AddSingleton<ITagGlossaryService, TagGlossaryService>();
        builder.Services.AddSingleton<ITagUsageCache, TagUsageCache>();
        builder.Services.AddScoped<ITagService, TagService>();
        builder.Services.AddScoped<IDuplicateService, DuplicateService>();
        builder.Services.AddScoped<IStorageService, StorageService>();
        builder.Services.AddSingleton<IStatsService, StatsService>();

        // 自动打标 Provider 与编排服务
        builder.Services.AddHttpClient(HttpAutoTaggerProvider.HttpClientName);
        builder.Services.AddSingleton<IAutoTaggerProvider, PixaiOnnxTaggerProvider>();
        builder.Services.AddSingleton<IAutoTaggerProvider, HttpAutoTaggerProvider>();
        builder.Services.AddSingleton<IAutoTaggerProviderResolver, AutoTaggerProviderResolver>();
        builder.Services.AddScoped<IAutoTaggingService, AutoTaggingService>();

        // Pixiv 元数据同步服务
        builder.Services.AddSingleton<PixivAuthClient>();
        builder.Services.AddSingleton<PixivAppApiClient>();
        builder.Services.AddSingleton<IPixivTokenStore, PixivTokenStore>();
        builder.Services.AddScoped<IPixivSyncService, PixivSyncService>();

        // 图库初始化流水线与全量调度
        builder.Services.AddSingleton<InitializationSignal>();
        builder.Services.AddScoped<IInitializationReconciler, InitializationReconciler>();
        builder.Services.AddScoped<ILibraryInitializationService, LibraryInitializationService>();
        builder.Services.AddHostedService<LibraryInitializationHostedService>();

        var app = builder.Build();

        if (app.Configuration.GetValue<bool>("Database:AutoMigrate"))
        {
            using var scope = app.Services.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Database.MigrateAsync();
        }

        try
        {
            await app.Services.GetRequiredService<IRuntimeSettingsService>().InitializeAsync();
            await app.Services.GetRequiredService<IStoragePathResolver>().ReloadManagedRootsAsync();
        }
        catch (Exception ex)
        {
            app.Logger.LogWarning(ex, "Failed to preload runtime settings or managed storage roots from database on startup.");
        }

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.UseCors();
        if (app.Configuration.GetValue("UseHttpsRedirection", false))
        {
            app.UseHttpsRedirection();
        }

        app.UseResponseCompression();
        app.MapControllers();
        app.MapHealthChecks("/health");

        // 导入 API (kept for compatibility if needed)
        // app.MapImportEndpoints();

        app.Run();
    }
}
