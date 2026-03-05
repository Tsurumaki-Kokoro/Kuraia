using IllustrationManagerBackend.Application.Import;
using IllustrationManagerBackend.Configuration;
using IllustrationManagerBackend.Infrastructure.Persistence;
using IllustrationManagerBackend.Services.FileSystem;
using IllustrationManagerBackend.Services.Images;
using IllustrationManagerBackend.Services.Import;
using IllustrationManagerBackend.Services.Paths;
using IllustrationManagerBackend.Services.Illustrations;
using Microsoft.EntityFrameworkCore;

namespace IllustrationManagerBackend;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Add services to the container.
        // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
        builder.Services.AddOpenApi();
        builder.Services.AddControllers();

        // register EF Core + PostgreSQL provider
        builder.Services.AddDbContext<AppDbContext>(options =>
        {
            // PostgreSQL Connection
            var connectionString = builder.Configuration.GetConnectionString("Default");
            options.UseNpgsql(connectionString);
        });

        // 单根配置（当前使用）
        builder.Services.Configure<StorageOptions>(
            builder.Configuration.GetSection(StorageOptions.SectionName));

        // 多根配置（预留，后续可用于多目录支持）
        builder.Services.Configure<StorageRootOptions>(
            builder.Configuration.GetSection(StorageRootOptions.SectionName));

        // 统一路径服务：缩略图写入 ThumbnailRoot
        builder.Services.AddSingleton<IThumbnailPathService, ThumbnailPathService>();

        // 文件系统扫描和哈希服务
        builder.Services.AddScoped<IDirectoryScanner, DirectoryScanner>();
        builder.Services.AddScoped<IFileHashService, Sha256FileHashService>();

        // NetVips 图像元数据和缩略图服务
        builder.Services.AddScoped<IImageMetadataService, NetVipsImageMetadataService>();

        // 导入应用服务
        builder.Services.AddScoped<IllustrationImportService>();

        // 导入后台任务队列和服务
        builder.Services.AddSingleton<IImportJobQueue, InMemoryImportJobQueue>();
        builder.Services.AddHostedService<ImportBackgroundService>();

        // 插画查询服务
        builder.Services.AddScoped<IIllustrationQueryService, IllustrationQueryService>();
        builder.Services.AddScoped<IIllustrationCommandService, IllustrationCommandService>();

        var app = builder.Build();

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
        }

        app.UseHttpsRedirection();

        app.MapControllers();

        // 导入 API (kept for compatibility if needed)
        // app.MapImportEndpoints();

        app.Run();
    }
}
