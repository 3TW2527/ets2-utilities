using Ets2u.Core.Extract;
using Ets2u.Core.Mods;

namespace Ets2u.Core.Features;

/// <summary>Builds every generated mod from the game's own files and the user's settings.</summary>
public static class GeneratedMods
{
    /// <summary>Mods built from the game's own files and the user's settings (the livery pack is built from other mods).</summary>
    public static IReadOnlyList<ModSpec> All => [NoDamage.Mod, Earnings.Mod, CoachComfort.Mod, HudMod.Mod, SpeedLimiter.Mod, BusDisplay.Mod];

    /// <summary>
    /// Files in a folder mod that a new build (<paramref name="built"/>, from <see cref="Build"/>) no
    /// longer has: a removed picture, the panel window once nothing needs it. The live picture slots
    /// stay: the app fills them while the game runs. A folder mod that wasn't built is left alone.
    /// </summary>
    public static IEnumerable<string> StaleFolderFiles(string modDir, AppSettings s, IReadOnlyDictionary<string, byte[]> built)
    {
        foreach (var mod in All.Where(m => m.Folder).Select(m => ForPlayer(m, s)))
        {
            var dir = Path.Combine(modDir, mod.FileName);
            if (!Directory.Exists(dir) || !built.Keys.Any(k => k.StartsWith(mod.FileName + "/", StringComparison.OrdinalIgnoreCase))) continue;
            foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
            {
                var inMod = Path.GetRelativePath(dir, file).Replace(Path.DirectorySeparatorChar, '/');
                if (!built.ContainsKey($"{mod.FileName}/{inMod}") && !BusDisplay.IsLiveFile(inMod)) yield return file;
            }
        }
    }

    /// <summary>The limits to write, or null to keep the game's.</summary>
    public static CoachGLimits? CoachLimits(AppSettings s) => s.CoachLimits is { IsStock: false } l ? l : null;

    /// <summary>The mod as this player's files are named (see <see cref="ModSpec.PlayerTag"/>).</summary>
    public static ModSpec ForPlayer(ModSpec mod, AppSettings s) => mod.ForPlayer(s.ModTag ?? "");

    /// <summary>
    /// The mod files to write, keyed by file name. A mod the user never switched on is left out,
    /// so the app doesn't create mods nobody asked for; once created, "off" ships stock files.
    /// <paramref name="exists"/> is asked about the untagged mod and should also count an old-named file.
    /// </summary>
    public static Dictionary<string, byte[]> Build(IGameFiles game, AppSettings s, Func<ModSpec, bool> exists)
    {
        var mods = new Dictionary<string, byte[]>();
        string Name(ModSpec mod) => ForPlayer(mod, s).FileName;
        if (s.NoDamage || exists(NoDamage.Mod))
            mods[Name(NoDamage.Mod)] = NoDamage.BuildMod(game.Read(NoDamage.GamePath), s.NoDamage);
        if (s.IncomeMultiplier != 1 || s.XpMultiplier != 1 || exists(Earnings.Mod))
            mods[Name(Earnings.Mod)] = Earnings.BuildMod(game.Read(Earnings.GamePath), s.IncomeMultiplier, s.XpMultiplier);
        var limits = CoachLimits(s);
        if (s.CoachIgnored != CoachFactor.None || s.CoachFullSatisfaction || limits is not null || exists(CoachComfort.Mod))
            mods[Name(CoachComfort.Mod)] = CoachComfort.BuildMod(game.Read(CoachComfort.GamePath), s.CoachIgnored, s.CoachFullSatisfaction, limits);
        if (s.MapPositionEnabled || exists(HudMod.Mod))
            mods[Name(HudMod.Mod)] = HudMod.BuildMod(game, s);
        if (s.SpeedLimiter.Wanted || exists(SpeedLimiter.Mod))
            mods[Name(SpeedLimiter.Mod)] = SpeedLimiter.BuildMod(game, s.SpeedLimiter);
        // The display template is in dlc_bus.scs, so this needs the coaches DLC.
        // A folder mod: one entry per file, "<folder>/<path in mod>".
        BusDisplay.Normalize(s.BusDisplay);
        if ((BusDisplay.Wanted(s.BusDisplay) || exists(BusDisplay.Mod)) && game.TryRead(BusDisplay.GamePath) is not null)
            foreach (var (path, bytes) in ScsModBuilder.FolderFiles(ForPlayer(BusDisplay.Mod, s), BusDisplay.ModFiles(game, s.BusDisplay)))
                mods[$"{Name(BusDisplay.Mod)}/{path}"] = bytes;
        return mods;
    }
}
