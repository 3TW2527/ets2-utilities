using System.Text;
using System.Text.RegularExpressions;
using Ets2u.Core.Extract;
using Ets2u.Core.Save;

namespace Ets2u.Core.Display;

/// <summary>
/// The game's translated texts: locale/&lt;language&gt;/*.sui and *.sii in locale.scs, as key[] / val[]
/// pairs. City names are keyed by the city's token, e.g. "klagenfurt" → "Klagenfurt" in en_gb.
/// </summary>
public sealed class GameLocale
{
    public const string English = "en_gb";

    static readonly Regex Pair = new(@"key\[\]\s*:\s*""(?<k>[^""]*)""\s*val\[\]\s*:\s*""(?<v>(?:[^""\\]|\\.)*)""", RegexOptions.Compiled);

    public string Language { get; }
    public IReadOnlyDictionary<string, string> Texts { get; }

    GameLocale(string language, Dictionary<string, string> texts)
    {
        Language = language;
        Texts = texts;
    }

    public string? this[string key] => Texts.GetValueOrDefault(key.Trim('@'));

    public static GameLocale Parse(string language, IEnumerable<string> files)
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in files)
        foreach (Match m in Pair.Matches(file))
            texts[m.Groups["k"].Value] = m.Groups["v"].Value;
        return new GameLocale(language, texts);
    }

    /// <summary>The languages in locale.scs, e.g. "en_gb", "zh_tw".</summary>
    public static IReadOnlyList<string> Languages(HashFsArchive locale) =>
        locale.ListDirectory("locale")?.Where(d => d.StartsWith('/')).Select(d => d.TrimStart('/')).ToList() ?? [];

    public static GameLocale Load(HashFsArchive locale, string language)
    {
        var dir = "locale/" + language;
        var files = (locale.ListDirectory(dir) ?? [])
            .Where(f => !f.StartsWith('/') && (f.EndsWith(".sui") || f.EndsWith(".sii")))
            .Select(f => locale.Read(dir + "/" + f))
            .Where(b => b is not null)
            .Select(b => Encoding.UTF8.GetString(SiiCodec.Decode(b!)));
        return Parse(language, files);
    }

    /// <summary>Keys whose text is exactly <paramref name="text"/>, e.g. "Klagenfurt" → "klagenfurt".</summary>
    public IEnumerable<string> KeysOf(string text) => Texts.Where(kv => kv.Value == text).Select(kv => kv.Key);
}
