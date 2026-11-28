using System.Text.RegularExpressions;

namespace Ets2u.Core.Display;

/// <summary>
/// What the game's own log (Documents\Euro Truck Simulator 2\game.log.txt, rewritten at each start)
/// says about the mods it loaded. Each mod turned on in the Mod Manager, packed or a folder, gets
/// <c>[mod_package_manager] Mod "…" has been mounted. (package_name: ets2u_busdisplay_ac092d, …</c>
/// when a profile loads. A mod that's off isn't named, and pictures in it fail to load (the game
/// draws them pink). ("Active local mod" lines name only some mods, so they're no use here.)
/// </summary>
public static class GameLog
{
    public const string FileName = "game.log.txt";

    static readonly Regex Mounted = new(@"\[mod_package_manager\] Mod "".*"" has been mounted\. \(package_name: ([^,)]+)", RegexOptions.Compiled);

    /// <summary>The same mods as devices: <c>[fs] device C:/…/mod/ets2u_busdisplay_live_ac092d mounted to mod pool.</c></summary>
    static readonly Regex Device = new(@"\[fs\] device .*/mod/([^/]+?)(?:\.scs|\.zip)? mounted to mod pool", RegexOptions.Compiled);

    /// <summary>The package names of the mods the game loaded this session.</summary>
    public static HashSet<string> LoadedMods(string log) =>
        Mounted.Matches(log).Concat(Device.Matches(log)).Select(m => m.Groups[1].Value.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>The mod folder's entries the game loaded, as named there: "x.scs", "x.zip", or "x" for a folder mod.</summary>
    static readonly Regex DeviceFile = new(@"\[fs\] device .*/mod/([^/]+) mounted to mod pool", RegexOptions.Compiled);

    public static HashSet<string> LoadedFiles(string log) =>
        DeviceFile.Matches(log).Select(m => m.Groups[1].Value.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Whether the game loaded <paramref name="package"/> (packed or a folder): null when its log
    /// can't tell (missing, or the game hasn't got as far as loading mods).
    /// </summary>
    public static bool? IsActive(string documentsDir, string package) =>
        Read(documentsDir) is { } log && LoadedMods(log) is { Count: > 0 } loaded ? loaded.Contains(package) : null;

    /// <summary>
    /// Whether the game loaded the mod folder's entry <paramref name="fileName"/> exactly ("x" for a
    /// folder mod, not "x.scs"): null when its log can't tell.
    /// </summary>
    public static bool? LoadedFile(string documentsDir, string fileName) =>
        Read(documentsDir) is { } log && LoadedMods(log).Count > 0 ? LoadedFiles(log).Contains(fileName) : null;

    static string? Read(string documentsDir)
    {
        try
        {
            // The game keeps the log open while it runs.
            using var stream = new FileStream(Path.Combine(documentsDir, FileName), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return new StreamReader(stream).ReadToEnd();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }
}
