using System.Reflection;

namespace Calendar.Web;

/// <summary>
/// The running release, as shown on every page. CI builds a tag vX.Y.Z with -p:Version=X.Y.Z; other builds keep
/// the default 0.0.0-dev from Directory.Build.props.
/// </summary>
public static class AppVersion
{
    public static string Current { get; } = Format(
        typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "0.0.0-dev");

    /// <summary>"0.1.0+commit" becomes "v0.1.0": the SDK appends the commit as build metadata.</summary>
    public static string Format(string informationalVersion) => "v" + informationalVersion.Split('+')[0];
}
