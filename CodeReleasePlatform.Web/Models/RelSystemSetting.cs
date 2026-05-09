namespace CodeReleasePlatform.Web.Models;

/// <summary>
/// 系统配置实体，用于保存运行期可变配置。
/// </summary>
public partial class RelSystemSetting
{
    public long Id { get; set; }

    public string SettingKey { get; set; } = string.Empty;

    public string? SettingValue { get; set; }

    public string? Description { get; set; }

    public DateTime UpdatedAt { get; set; }

    public string? UpdatedBy { get; set; }

    public byte[] Rv { get; set; } = Array.Empty<byte>();
}
