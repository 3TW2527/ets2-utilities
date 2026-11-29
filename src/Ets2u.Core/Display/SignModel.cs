using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace Ets2u.Core.Display;

/// <summary>
/// Writes a sign model as .pmg (geometry, format 0x15) and .pmd (materials), laid out exactly like the
/// game's own Volvo 9700 sign (vehicle/bus/volvo_9700_23/accessory/bus_panel/panel_160.pmg): one part,
/// no bones, each piece with interleaved 36-byte vertices (position, normal, colour, one UV), 16-bit
/// indices. Piece 0 is the dark backing box (material 0); piece 1 is the LEDs (material 1), one small
/// disc per LED whose UVs all point at that LED's texel, so every LED shows exactly one pixel of the texture.
/// </summary>
public static class SignModel
{
    public sealed record Options(double PitchM, double Dot, bool Square, bool FlipU, bool FlipV, double Dy, double Dz);

    /// <summary>Where the stock sign sits in the model's own space (from the game's models).</summary>
    public sealed record Family(string Name, double CentreY, double FrontZ, double StockWidth);

    public static readonly Family Volvo = new("volvo", 0.008, 0.0396, 1.608);
    public static readonly Family Panel125 = new("p125", 0.0, -0.0223, 1.236);

    sealed class Piece
    {
        public readonly List<(Vector3 P, Vector3 N, Vector2 Uv)> V = [];
        public readonly List<ushort> I = [];
        public required uint Colour;
        public required int Material;

        /// <summary>A triangle facing <paramref name="n"/>: the game's front faces wind so their cross product points away from the normal.</summary>
        public void Tri(int a, int b, int c, Vector3 n)
        {
            var cross = Vector3.Cross(V[b].P - V[a].P, V[c].P - V[a].P);
            if (Vector3.Dot(cross, n) > 0) (b, c) = (c, b);
            I.Add((ushort)a); I.Add((ushort)b); I.Add((ushort)c);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
        {
            var s = V.Count;
            foreach (var p in new[] { a, b, c, d }) V.Add((p, n, Vector2.Zero));
            Tri(s, s + 1, s + 2, n);
            Tri(s, s + 2, s + 3, n);
        }
    }

    /// <summary>The .pmg for a <paramref name="w"/> × <paramref name="h"/> LED sign whose texture is <paramref name="texH"/> rows tall.</summary>
    public static byte[] Pmg(Family f, int w, int h, int texH, Options o)
    {
        var pitch = (float)o.PitchM;
        var cy = (float)(f.CentreY + o.Dy);
        var z = (float)(f.FrontZ + o.Dz);
        var front = new Vector3(0, 0, -1); // the vehicle's forward is -Z

        // LEDs. x = 0 is the viewer's left, which is +X here (as the stock sign's u = 0).
        var leds = new Piece { Colour = 0xFF000000, Material = 1 };
        var r = (float)(pitch * o.Dot / 2);
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var c = new Vector3(((w - 1) / 2f - x) * pitch, cy + ((h - 1) / 2f - y) * pitch, z);
            var u = (o.FlipU ? w - 1 - x : x) + 0.5f;
            var v = (o.FlipV ? h - 1 - y : y) + 0.5f;
            var uv = new Vector2(u / w, v / texH);
            var s = leds.V.Count;
            if (o.Square)
            {
                foreach (var (dx, dy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                    leds.V.Add((c + new Vector3(dx * r, dy * r, 0), front, uv));
                leds.Tri(s, s + 1, s + 2, front);
                leds.Tri(s, s + 2, s + 3, front);
            }
            else
            {
                leds.V.Add((c, front, uv));
                for (var k = 0; k < 8; k++)
                {
                    var a = k * MathF.PI / 4 + MathF.PI / 8;
                    leds.V.Add((c + new Vector3(MathF.Cos(a) * r, MathF.Sin(a) * r, 0), front, uv));
                }
                for (var k = 0; k < 8; k++) leds.Tri(s, s + 1 + k, s + 1 + (k + 1) % 8, front);
            }
        }
        if (leds.V.Count > 65535) throw new InvalidOperationException("Too many LEDs for one piece.");

        // Backing box: a margin of 1.5 LEDs round the dots, 1 mm behind them, 25 mm deep.
        var back = new Piece { Colour = 0xFF808080, Material = 0 };
        float hx = w * pitch / 2 + 1.5f * pitch, hy = h * pitch / 2 + 1.5f * pitch, z0 = z + 0.001f, z1 = z + 0.026f;
        Vector3 P(float x, float y, float zz) => new(x, cy + y, zz);
        back.Quad(P(-hx, -hy, z0), P(hx, -hy, z0), P(hx, hy, z0), P(-hx, hy, z0), new(0, 0, -1));
        back.Quad(P(-hx, -hy, z1), P(hx, -hy, z1), P(hx, hy, z1), P(-hx, hy, z1), new(0, 0, 1));
        back.Quad(P(-hx, hy, z0), P(hx, hy, z0), P(hx, hy, z1), P(-hx, hy, z1), new(0, 1, 0));
        back.Quad(P(-hx, -hy, z0), P(hx, -hy, z0), P(hx, -hy, z1), P(-hx, -hy, z1), new(0, -1, 0));
        back.Quad(P(hx, -hy, z0), P(hx, hy, z0), P(hx, hy, z1), P(hx, -hy, z1), new(1, 0, 0));
        back.Quad(P(-hx, -hy, z0), P(-hx, hy, z0), P(-hx, hy, z1), P(-hx, -hy, z1), new(-1, 0, 0));

        return Write([back, leds]);
    }

    static (Vector3 Min, Vector3 Max) Bounds(IEnumerable<Vector3> points)
    {
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        foreach (var p in points) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
        return (min, max);
    }

    static byte[] Write(Piece[] pieces)
    {
        const int header = 0x70, part = 24, pieceSize = 100, stride = 36;
        var piecesOff = header + part;
        var vertexOff = piecesOff + pieces.Length * pieceSize;
        var vertexSize = pieces.Sum(p => p.V.Count) * stride;
        var indexOff = vertexOff + vertexSize;
        var indexSize = pieces.Sum(p => p.I.Count) * 2;
        var o = new byte[indexOff + indexSize];
        void I32(int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(o.AsSpan(at), v);
        void F(int at, float v) => BinaryPrimitives.WriteSingleLittleEndian(o.AsSpan(at), v);
        void Box(int at, Vector3 min, Vector3 max)
        {
            var c = (min + max) / 2;
            F(at, c.X); F(at + 4, c.Y); F(at + 8, c.Z); F(at + 12, (max - min).Length() / 2);
            F(at + 16, min.X); F(at + 20, min.Y); F(at + 24, min.Z);
            F(at + 28, max.X); F(at + 32, max.Y); F(at + 36, max.Z);
        }

        o[0] = 0x15; o[1] = (byte)'g'; o[2] = (byte)'m'; o[3] = (byte)'P';
        I32(4, pieces.Length); I32(8, 1); // pieces, parts; no bones, weights or locators; no skeleton
        var all = Bounds(pieces.SelectMany(p => p.V.Select(v => v.P)));
        Box(0x20, all.Min, all.Max);
        int[] offsets = [header, header, piecesOff, piecesOff, vertexOff, 0, vertexOff, vertexSize, indexOff, indexSize];
        for (var k = 0; k < offsets.Length; k++) I32(0x48 + k * 4, offsets[k]);

        // The one part, named like the stock sign's ("defaultpart" token copied from it).
        Convert.FromHexString("00f11beeaac1ad02").CopyTo(o, header);
        I32(header + 8, pieces.Length);

        int vAt = vertexOff, iAt = indexOff;
        for (var n = 0; n < pieces.Length; n++)
        {
            var p = pieces[n];
            var at = piecesOff + n * pieceSize;
            I32(at, p.I.Count); I32(at + 4, p.V.Count);
            BinaryPrimitives.WriteUInt32LittleEndian(o.AsSpan(at + 8), 0xFFFFFFF0); // one UV channel, used by texture 0
            I32(at + 12, 1); I32(at + 16, p.Material);
            var b = Bounds(p.V.Select(v => v.P));
            Box(at + 20, b.Min, b.Max);
            I32(at + 60, stride); I32(at + 64, vAt); I32(at + 68, vAt + 12); I32(at + 72, vAt + 28); I32(at + 76, vAt + 24);
            for (var k = 80; k <= 92; k += 4) I32(at + k, -1); // no second UV, tangent or skinning
            I32(at + 96, iAt);
            foreach (var (pos, nrm, uv) in p.V)
            {
                F(vAt, pos.X); F(vAt + 4, pos.Y); F(vAt + 8, pos.Z);
                F(vAt + 12, nrm.X); F(vAt + 16, nrm.Y); F(vAt + 20, nrm.Z);
                BinaryPrimitives.WriteUInt32BigEndian(o.AsSpan(vAt + 24), (p.Colour << 8) | (p.Colour >> 24)); // bytes R,G,B,A
                F(vAt + 28, uv.X); F(vAt + 32, uv.Y);
                vAt += stride;
            }
            foreach (var i in p.I) { BinaryPrimitives.WriteUInt16LittleEndian(o.AsSpan(iAt), i); iAt += 2; }
        }
        return o;
    }

    /// <summary>The .pmd: one look, one variant, one part (visible), and the two materials.</summary>
    public static byte[] Pmd(string backMat, string ledMat)
    {
        var strings = Encoding.ASCII.GetBytes(backMat + "\0" + ledMat + "\0");
        const int fixedEnd = 0x74;
        var o = new byte[fixedEnd + strings.Length];
        void I32(int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(o.AsSpan(at), v);
        int[] head = [4, 2, 1, 0, 1, 1, 1, 4, strings.Length, 0x40, 0x48, 0x50, 0x68, 0x58, 0x6c, 0x74];
        for (var k = 0; k < head.Length; k++) I32(k * 4, head[k]);
        // Look and variant "default", part attribute "visible" = 1: copied from the stock sign's .pmd.
        Convert.FromHexString("00e7c3731500000000e7c37315000000" + "0000000001000000" +
                              "ceb971ed0a000000" + "0000000000000000" + "01000000").CopyTo(o, 0x40);
        I32(0x6c, fixedEnd);
        I32(0x70, fixedEnd + backMat.Length + 1);
        strings.CopyTo(o, fixedEnd);
        return o;
    }
}
