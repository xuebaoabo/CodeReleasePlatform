using System.Collections.Generic;

namespace CodeReleasePlatform.Web.Models;

public partial class RelApp
{
    public virtual ICollection<RelInstallerPackage> RelInstallerPackages { get; set; } = new List<RelInstallerPackage>();
}
