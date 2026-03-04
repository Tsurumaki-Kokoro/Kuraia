namespace IllustrationManagerBackend.Services.FileSystem;

public record FileInfoModel(
    string RootName,
    string RootDirectory,
    string RelativePath,
    string FileName,
    string Extension,
    long Length
);

