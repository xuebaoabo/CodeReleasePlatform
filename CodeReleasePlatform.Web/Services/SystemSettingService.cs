using CodeReleasePlatform.Web.Data;
using CodeReleasePlatform.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CodeReleasePlatform.Web.Services;

/// <summary>
/// 系统配置服务，负责读取和保存运行期可变配置。
/// </summary>
public class SystemSettingService
{
    private readonly ReleaseDbContext _db;

    /// <summary>
    /// 初始化系统配置服务依赖。
    /// </summary>
    public SystemSettingService(ReleaseDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// 按配置键读取配置值。
    /// </summary>
    public async Task<string?> GetValueAsync(string key)
    {
        return await _db.RelSystemSettings
            .AsNoTracking()
            .Where(x => x.SettingKey == key)
            .Select(x => x.SettingValue)
            .FirstOrDefaultAsync();
    }

    /// <summary>
    /// 保存或更新配置值。
    /// </summary>
    public async Task SetValueAsync(string key, string? value, string? description, string? updatedBy)
    {
        var setting = await _db.RelSystemSettings.FirstOrDefaultAsync(x => x.SettingKey == key);
        if (setting == null)
        {
            setting = new RelSystemSetting
            {
                SettingKey = key,
                SettingValue = value,
                Description = description,
                UpdatedAt = DateTime.Now,
                UpdatedBy = updatedBy
            };
            _db.RelSystemSettings.Add(setting);
        }
        else
        {
            setting.SettingValue = value;
            setting.Description = description;
            setting.UpdatedAt = DateTime.Now;
            setting.UpdatedBy = updatedBy;
        }

        await _db.SaveChangesAsync();
    }
}
