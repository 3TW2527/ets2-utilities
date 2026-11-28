using System.Text.Json;
using Ets2u.Core.Mods;

namespace Ets2u.Core.Display;

/// <summary>
/// Pictures made while the game runs (override pictures, text drawn as LEDs). The game reads a mod
/// picture from disk the first time it shows it and caches it after that, so the destination
/// display's folder mod (<paramref name="spec"/>) holds a pool of picture slots, and each slot is
/// used once per game session (measured on 1.62: rewriting a slot already shown has no effect; a
/// slot never shown loads the new file). A packed .scs can't do this: the game reads it once.
/// </summary>
public sealed class LiveFiles(string modDir, ModSpec spec)
{
    public const string Folder = "ets2u_dlive";
    public const int Slots = 64;

    /// <summary>The old separate folder mod (v0.15 builds before the merge), removed on Apply.</summary>
    public const string OldFolderId = "ets2u_busdisplay_live";

    public string Dir => Path.Combine(modDir, spec.FileName);
    string SlotDir => Path.Combine(Dir, "material", "ui", Folder);
    string StatePath => Path.Combine(SlotDir, "used.json");

    /// <summary>The mod folder is there, so slots can be filled (each slot writes all its files).</summary>
    public bool Exists => File.Exists(Path.Combine(Dir, "manifest.sii"));

    /// <summary>Makes the blank slots (an unlit 4 × 4 picture each) in the mod folder.</summary>
    public void Create()
    {
        var blank = new SignBitmap(4, 4);
        for (var n = 0; n < Slots; n++)
            foreach (var (path, bytes) in DisplayFiles.Picture(Folder, Name(n), blank, nearest: true))
                Write(path, bytes);
        File.Delete(StatePath);
    }

    public static string Name(int n) => "s" + n.ToString("00");

    /// <summary>
    /// Puts a picture in a slot this game session hasn't shown yet and returns the markup that shows
    /// it, or null when every slot is used (restart the game to reuse them).
    /// </summary>
    public string? Put(SignBitmap texture, int gameProcess)
    {
        var used = Used(gameProcess);
        var n = Enumerable.Range(0, Slots).FirstOrDefault(i => !used.Contains(i), -1);
        if (n < 0) return null;
        // All three files, so a slot works even if Create never ran (the mod rebuilt on its own after an update).
        foreach (var (path, bytes) in DisplayFiles.Picture(Folder, Name(n), texture, nearest: true)) Write(path, bytes);
        used.Add(n);
        File.WriteAllText(StatePath, JsonSerializer.Serialize(new State(gameProcess, used)));
        return PanelMarkup.FullPanelPicture(DisplayFiles.MatPath(Folder, Name(n)));
    }

    public int Left(int gameProcess) => Slots - Used(gameProcess).Count;

    HashSet<int> Used(int gameProcess)
    {
        try
        {
            var state = File.Exists(StatePath) ? JsonSerializer.Deserialize<State>(File.ReadAllText(StatePath)) : null;
            return state is not null && state.Process == gameProcess ? [.. state.Used] : [];
        }
        catch (JsonException) { return []; }
    }

    void Write(string path, byte[] bytes)
    {
        var full = Path.Combine(Dir, path.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, bytes);
    }

    sealed record State(int Process, HashSet<int> Used);
}
