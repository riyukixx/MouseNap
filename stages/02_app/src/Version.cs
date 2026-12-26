using System.Reflection;

[assembly: AssemblyTitle("MouseNap")]
[assembly: AssemblyProduct("MouseNap")]
[assembly: AssemblyCompany("riyukixx")]
[assembly: AssemblyCopyright("Copyright (c) 2026 riyukixx. MIT License.")]
[assembly: AssemblyVersion(MouseNap.About.Version)]
[assembly: AssemblyFileVersion(MouseNap.About.Version)]
[assembly: AssemblyInformationalVersion(MouseNap.About.Version)]

namespace MouseNap
{
    /// The only place with the version number. The release tag must be "v" + this.
    static class About { public const string Version = "1.0.0"; }
}
