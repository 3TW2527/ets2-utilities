using System.Buffers.Binary;
using System.Text;

namespace Ets2u.Core.Display;

/// <summary>
/// The three files a picture needs in a mod before the display's markup can show it with
/// &lt;img src=/material/ui/&lt;folder&gt;/&lt;name&gt;.mat&gt;. Proven in the live test on 1.62: the game loads
/// them on demand, the first time a picture is shown.
/// </summary>
public static class DisplayFiles
{
    /// <summary>Header of a game UI .tobj (2D texture, clamp), followed by the .dds path.</summary>
    static readonly byte[] TobjHeader = Convert.FromHexString("010ab170000000000000000000000000000000000100000002000303020002020000000000010000");

    /// <summary>Uncompressed 32-bit BGRA .dds, one level, no mipmaps.</summary>
    public static byte[] Dds(SignBitmap bitmap)
    {
        var o = new byte[128 + bitmap.Width * bitmap.Height * 4];
        void U(int at, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(o.AsSpan(at), v);
        "DDS "u8.CopyTo(o);
        U(4, 124);
        U(8, 0x1 | 0x2 | 0x4 | 0x8 | 0x1000); // caps, height, width, pitch, pixel format
        U(12, (uint)bitmap.Height);
        U(16, (uint)bitmap.Width);
        U(20, (uint)bitmap.Width * 4);
        U(76, 32);
        U(80, 0x41); // RGB + alpha
        U(88, 32);
        U(92, 0x00FF0000);
        U(96, 0x0000FF00);
        U(100, 0x000000FF);
        U(104, 0xFF000000);
        U(108, 0x1000); // texture
        for (var i = 0; i < bitmap.Pixels.Length; i++)
            U(128 + i * 4, bitmap.Pixels[i]); // ARGB as little-endian = B,G,R,A
        return o;
    }

    public static byte[] Tobj(string ddsGamePath)
    {
        var path = Encoding.ASCII.GetBytes("/" + ddsGamePath.TrimStart('/'));
        var o = new byte[TobjHeader.Length + 8 + path.Length];
        TobjHeader.CopyTo(o, 0);
        BinaryPrimitives.WriteUInt64LittleEndian(o.AsSpan(TobjHeader.Length), (ulong)path.Length);
        path.CopyTo(o, TobjHeader.Length + 8);
        return o;
    }

    /// <param name="nearest">Also asks for nearest-pixel filtering: sharper dots, if the game takes it.</param>
    public static byte[] Mat(string tobjName, bool repeat = false, bool nearest = false)
    {
        var address = repeat ? "repeat" : "clamp";
        var filter = nearest ? "\t\tmag_filter : nearest\n\t\tmin_filter : nearest\n" : "";
        return Encoding.ASCII.GetBytes(
            "effect : \"ui.rfx\" {\n\ttexture : \"texture\" {\n" +
            $"\t\tsource : \"{tobjName}\"\n\t\tu_address : {address}\n\t\tv_address : {address}\n" +
            filter + "\t\tmip_filter : none\n\t}\n}\n");
    }

    /// <summary>The .mat, .tobj and .dds for one picture, keyed by their path in the mod.</summary>
    public static Dictionary<string, byte[]> Picture(string folder, string name, SignBitmap bitmap, bool nearest = false)
    {
        var dir = "material/ui/" + folder.Trim('/') + "/";
        return new Dictionary<string, byte[]>
        {
            [dir + name + ".mat"] = Mat(name + ".tobj", nearest: nearest),
            [dir + name + ".tobj"] = Tobj(dir + name + ".dds"),
            [dir + name + ".dds"] = Dds(bitmap),
        };
    }

    /// <summary>What the markup uses to show a picture added with <see cref="Picture"/>.</summary>
    public static string MatPath(string folder, string name) => "/material/ui/" + folder.Trim('/') + "/" + name + ".mat";
}
