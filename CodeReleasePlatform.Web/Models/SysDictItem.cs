using System;
using System.Collections.Generic;

namespace CodeReleasePlatform.Web.Models;

public partial class SysDictItem
{
    public long Id { get; set; }

    public long TypeId { get; set; }

    public string Code { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string Value { get; set; } = null!;

    public int Sort { get; set; }

    public bool IsEnabled { get; set; }

    public string? Remark { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public byte[] Rv { get; set; } = null!;

    public virtual SysDictType Type { get; set; } = null!;
}
