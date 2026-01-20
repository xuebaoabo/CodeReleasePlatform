namespace CodeReleasePlatform.Web;

public class InstallerBuildOptions
{
    public string ProjectPath { get; set; } = "";

    public string? AssemblyName { get; set; }

    public string? MsbuildPath { get; set; }
}
