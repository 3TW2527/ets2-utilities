using System.IO.MemoryMappedFiles;
using System.Runtime.Versioning;
using System.Text;

namespace Ets2u.Core.Display;

/// <summary>
/// Model signs: LED destination signs at real sign sizes, added to each coach's upgrade shop by the
/// Destination display mod. Each is a generated model (<see cref="SignModel"/>): one small round LED
/// per pixel on a dark backing box, centred where the stock sign sits (MAN and Scania: seen from the cab too).
/// Every LED shows one texel of a plain texture one row taller than the sign (that row is a marker).
/// The game loads that texture once, so the app's plugin rewrites it on the graphics card from shared
/// memory (<see cref="SignFeed"/>) and the sign changes at once, on any trip or none. DirectX 11
/// only for now (tested in game 1.62).
/// </summary>
public static class ModelSigns
{
    public sealed record Size(int W, int H)
    {
        public int TexH => H + 1;
        public string Tag => $"{W}x{H}";
    }

    /// <summary>Must match kSizes in plugin/ets2u_signs.cpp.</summary>
    public static readonly Size[] Sizes = [new(128, 32), new(144, 19), new(160, 24)];

    /// <summary>The stock sign's price ("standard destination display", MAN and Scania).</summary>
    public const int Price = 1600;

    static readonly (string Def, SignModel.Family Family)[] Coaches =
    [
        ("volvo.9700_23", SignModel.Volvo),
        ("man.lions_24", SignModel.Panel125),
        ("scania.touring_23", SignModel.Panel125),
    ];

    const string Dir = "vehicle/bus/ets2u_signs/";

    /// <summary>Marker pixels in the extra last row (0xAARRGGBB), slot number in the 4th.</summary>
    static uint[] Marker(int slot) => [0xFF125A3C, 0xFF3C5A12, 0xFFA5C3E1, 0xFF000000 | (uint)slot];

    /// <summary>
    /// LED spacing in metres. From the first look in the game: 10 mm suits all three coaches, but the
    /// Volvo's 128×32 at 10 mm (0.32 m tall) was cut off by the body at steep angles, so 9 mm there.
    /// </summary>
    static double Pitch(SignModel.Family family, Size s) => family == SignModel.Volvo && s.H >= 32 ? 0.009 : 0.010;

    /// <summary>How bright the glow between lit LEDs is, against the LEDs themselves.</summary>
    public const double GlowLevel = 0.3;

    /// <summary>
    /// The mod's files for the model signs: models, materials, textures and the accessories. With
    /// <paramref name="glow"/>, the gaps between lit LEDs glow dimly (see <see cref="SignModel.Options.Glow"/>).
    /// </summary>
    public static Dictionary<string, byte[]> Files(bool glow = true)
    {
        var options = new SignModel.Options(0, Dot: 0.8, Square: false, FlipU: false, FlipV: false, Dy: 0, Dz: 0, Glow: glow);
        var files = new Dictionary<string, byte[]>
        {
            // The backing: dark chrome, as the stock Volvo sign's frame.
            [Dir + "back.mat"] = Encoding.ASCII.GetBytes(
                "effect : \"eut2.dif.spec.weight.rfx\" {\n\tadditional_ambient : 0.000000\n" +
                "\tdiffuse : { 0.060000 , 0.060000 , 0.060000 }\n\treflection : 0.000000\n\tshininess : 40.000000\n" +
                "\tspecular : { 0.100000 , 0.100000 , 0.100000 }\n\ttexture : \"texture_base\" {\n" +
                "\t\tsource : \"/material/vehicle/metal/chrome_base_01_tile_difspec.tobj\"\n\t\tsampler : default\n\t}\n}\n"),
        };
        for (var slot = 0; slot < Sizes.Length; slot++)
        {
            var s = Sizes[slot];
            var led = "led_" + s.Tag;
            // The stock sign's LED material (unlit, glows at night), on our texture; the glow is the same, dimmed.
            string Mat(double level) => FormattableString.Invariant(
                $"effect : \"eut2.unlit.tex.rfx\" {{\n\tdiffuse : {{ {level:F6} , {level:F6} , {level:F6} }}\n") +
                "\tluminance_night : 10.000000\n\tluminance_output : 10000.000000\n" +
                $"\ttexture : \"texture_base\" {{\n\t\tsource : \"{led}.tobj\"\n" +
                "\t\tu_address : clamp\n\t\tv_address : clamp\n\t\tmag_filter : nearest\n\t\tmin_filter : nearest\n\t\tmip_filter : none\n\t}\n}\n";
            files[Dir + led + ".mat"] = Encoding.ASCII.GetBytes(Mat(1));
            if (glow) files[Dir + led + "_glow.mat"] = Encoding.ASCII.GetBytes(Mat(GlowLevel));
            files[Dir + led + ".tobj"] = DisplayFiles.Tobj(Dir + led + ".dds");
            var blank = new SignBitmap(s.W, s.TexH, LedDots.Unlit);
            var m = Marker(slot);
            for (var k = 0; k < m.Length; k++) blank[k, s.H] = m[k];
            files[Dir + led + ".dds"] = DisplayFiles.Dds(blank);

            foreach (var (def, family) in Coaches)
            {
                var model = $"{family.Name}_{s.Tag}";
                files[Dir + model + ".pmg"] = SignModel.Pmg(family, s.W, s.H, s.TexH, options with { PitchM = Pitch(family, s) });
                files[Dir + model + ".pmd"] = glow
                    ? SignModel.Pmd("/" + Dir + "back.mat", "/" + Dir + led + ".mat", "/" + Dir + led + "_glow.mat")
                    : SignModel.Pmd("/" + Dir + "back.mat", "/" + Dir + led + ".mat");
                // MAN and Scania show the sign from the cab too: the same model, as the stock interior models
                // share the exterior ones' coordinates. The Volvo's sign sits in a closed box the cab can't see.
                var interior = family == SignModel.Volvo ? "" : $"\tinterior_model: \"/{Dir}{model}.pmd\"\n";
                files[$"def/vehicle/bus/{def}/accessory/bus_panel/ets2u_{s.Tag}.sii"] = Encoding.ASCII.GetBytes(
                    "SiiNunit\n{\n" +
                    $"accessory_addon_bus_panel_data : e2u{s.Tag}.{def}.bus_panel\n{{\n" +
                    $"\tname: \"LED sign {s.W}x{s.H} (ETS2 Utilities)\"\n\tprice: {Price}\n\tunlock: 0\n" +
                    "\ticon: \"bus/upgrade/bus_panel/panel_125\"\n\tpart_type: aftermarket\n\n" +
                    "\telectric_type: vehicle_ignition\n" +
                    interior +
                    $"\texterior_model: \"/{Dir}{model}.pmd\"\n}}\n}}\n");
            }
        }
        return files;
    }
}

/// <summary>
/// The model signs' pictures, for the plugin: shared memory Local\Ets2uSigns, the same layout as
/// SignsShared in plugin/ets2u_signs.cpp. Header (64 bytes): magic, size, backend, presents, frame
/// events, GL scans, flags. Then one slot per sign size (64-byte header + pixels): sign w, h, texture
/// w, h, seq (bumped after the pixels are written), uploaded seq, textures caught, uploads, format, errors.
/// The app holds it open, so a picture survives a game restart.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class SignFeed : IDisposable
{
    public const string Name = "Local\\Ets2uSigns";
    const uint Magic = 0x314C5345;
    const int HeaderSize = 64, SlotHeader = 64, MaxPixels = 6000, SlotSize = SlotHeader + MaxPixels * 4;
    const int Size = HeaderSize + 3 * SlotSize;

    readonly MemoryMappedFile _file;
    readonly MemoryMappedViewAccessor _view;

    public SignFeed()
    {
        _file = MemoryMappedFile.CreateOrOpen(Name, Size);
        _view = _file.CreateViewAccessor(0, Size);
        if (_view.ReadUInt32(0) != Magic)
        {
            _view.Write(0, Magic);
            _view.Write(4, (uint)Size);
        }
        for (var i = 0; i < ModelSigns.Sizes.Length; i++)
        {
            var s = ModelSigns.Sizes[i];
            var at = Slot(i);
            _view.Write(at, (uint)s.W); _view.Write(at + 4, (uint)s.H);
            _view.Write(at + 8, (uint)s.W); _view.Write(at + 12, (uint)s.TexH);
        }
    }

    static int Slot(int i) => HeaderSize + i * SlotSize;

    /// <summary>Puts a picture of exactly the sign's size (one pixel per LED) on every sign of that size.</summary>
    public void Show(int slot, SignBitmap b)
    {
        var s = ModelSigns.Sizes[slot];
        if (b.Width != s.W || b.Height != s.H) throw new ArgumentException($"The {s.Tag} sign needs a {s.Tag} picture.");
        var at = Slot(slot);
        _view.WriteArray(at + SlotHeader, b.Pixels, 0, b.Pixels.Length);
        Thread.MemoryBarrier();
        _view.Write(at + 16, _view.ReadUInt32(at + 16) + 1);
    }

    /// <summary>Whether the plugin is drawing to the signs: it has found at least one sign's texture this game session.</summary>
    public bool Caught => Enumerable.Range(0, ModelSigns.Sizes.Length).Any(i => _view.ReadUInt32(Slot(i) + 24) > 0);

    /// <summary>Whether the plugin is in the running game with DirectX 11 hooks on.</summary>
    public bool Hooked => (_view.ReadUInt32(24) & 1) != 0;

    public void Dispose()
    {
        _view.Dispose();
        _file.Dispose();
    }
}
