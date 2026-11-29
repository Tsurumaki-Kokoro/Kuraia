using IllustrationManagerBackend.Configuration;

namespace IllustrationManagerBackend.Services.Paths;

/// <summary>
/// 统一负责存储根目录解析、安全相对路径解析与路径穿越边界校验。
/// </summary>
public interface IStoragePathResolver
{
    /// <summary>
    /// 获取当前所有有效的已配置存储根；若未配置多根，则回退为单根配置。
    /// </summary>
    IReadOnlyList<StorageRoot> GetConfiguredRoots();

    /// <summary>
    /// 判断指定存储根当前是否在线（目录存在且若配置了 SentinelFile 则哨兵文件存在）。
    /// </summary>
    bool IsRootOnline(StorageRoot root);

    /// <summary>
    /// 判断指定存储根名称当前是否在线。
    /// </summary>
    bool IsRootOnline(string? rootName);

    /// <summary>
    /// 判断指定存储根是否标记为只读（或底层目录不可写）。
    /// </summary>
    bool IsRootReadOnly(string? rootName);

    /// <summary>
    /// 根据存储根名称解析物理根目录；当未配置多根或根名称为空时按兼容规则回退。
    /// </summary>
    string? ResolveRootDirectory(string? rootName);

    /// <summary>
    /// 在指定物理根目录下安全解析相对路径，防止绝对路径注入或 ../ 路径穿越。
    /// </summary>
    bool TryResolveWithinRoot(string rootDirectory, string relativePath, out string fullPath);

    /// <summary>
    /// 解析文件在磁盘上的物理路径；优先匹配 preferredRootName，必要时回退其余已配置根。
    /// </summary>
    string? ResolvePhysicalFilePath(string relativePath, string? preferredRootName = null, bool fallbackToOtherRoots = false);

    /// <summary>
    /// 安全解析目录浏览的目标物理目录与对应根目录，越界或根未配置时返回 null。
    /// </summary>
    string? ResolveBrowseDirectory(string rootName, string? relativePath, out string? resolvedRootDirectory);

    /// <summary>
    /// 获取统一媒体根目录（Storage:MediaRoot）。
    /// </summary>
    string? GetMediaRoot();

    /// <summary>
    /// 从数据库重新加载动态图库根目录缓存。
    /// </summary>
    Task ReloadManagedRootsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 在 Storage:MediaRoot 内安全解析相对子目录，防止路径穿越。
    /// </summary>
    bool TryResolveWithinMediaRoot(string? relativePath, out string fullPath);
}
