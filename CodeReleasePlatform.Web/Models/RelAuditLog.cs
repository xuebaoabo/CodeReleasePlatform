using System;
using System.Collections.Generic;

namespace CodeReleasePlatform.Web.Models;

public partial class RelAuditLog
{
    public long Id { get; set; }

    public string Action { get; set; } = null!;

    public string TargetType { get; set; } = null!;

    public long? TargetId { get; set; }

    public string? Operator { get; set; }

    public string? Ip { get; set; }

    public string? DetailJson { get; set; }

    public DateTime CreatedAt { get; set; }
}
