using System;
using System.Collections.Generic;

namespace CodeReleasePlatform.Web.Models;

public partial class SysDictType
{
    public long Id { get; set; }

    public string Code { get; set; } = null!;

    public string Name { get; set; } = null!;

    public bool IsEnabled { get; set; }

    public string? Remark { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public byte[] Rv { get; set; } = null!;

    public virtual ICollection<SysDictItem> SysDictItems { get; set; } = new List<SysDictItem>();
}
