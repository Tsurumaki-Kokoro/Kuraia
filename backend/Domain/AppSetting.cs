using System;

namespace Kuraia.Backend.Domain;

public class AppSetting
{
    public string Key { get; set; } = null!;
    public string ValueJson { get; set; } = "{}";
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
