using System.Runtime.Versioning;
using System.Text;

namespace Ets2u.Core.Display;

/// <summary>
/// Changes the destination display while the game runs. How, as measured on ETS2 1.62:
/// <list type="bullet">
/// <item>The mod ships the display template as a fixed-size live slot (<see cref="PanelMarkup.LiveSlot"/>).
/// The game keeps that template as a plain string in its heap; this finds it by its marker and
/// rewrites it in place, always at the same length.</item>
/// <item>Rewriting the template changes nothing on screen until the panel is rebuilt. The game
/// rebuilds it when a job starts or ends, and when the destination it shows changes. So a "nudge"
/// changes one bit of the destination name the game compares, waits a moment, and puts it back:
/// two rebuilds from the new template, and the name (which the HUD also shows) is only off for a
/// fraction of a second.</item>
/// <item>The panel's text element keeps its own copy of the last value (a string object 0x38
/// bytes after its markup). That copy is never changed, or the game sees nothing new.</item>
/// </list>
/// Every write checks the bytes it replaces, and <see cref="Restore"/> puts back what was there.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class LivePanel(GameMemory memory, int slotBytes)
{
    long? _template;
    byte[]? _written;
    byte[]? _original;

    public int ProcessId => memory.ProcessId;
    public bool Found => _template is not null;

    /// <summary>Finds the template slot. False when the mod isn't loaded (or is an older build without a live slot).</summary>
    public bool Find()
    {
        if (_template is { } at && _written is not null && memory.Read(at, slotBytes).AsSpan().SequenceEqual(_written)) return true;
        _template = null;
        foreach (var candidate in memory.Find(Encoding.UTF8.GetBytes(PanelMarkup.Marker)))
        {
            var bytes = memory.Read(candidate - 1, slotBytes + 2);
            if (bytes.Length != slotBytes + 2 || bytes[0] >= 0x20 || bytes[^1] != 0) continue;
            var slot = bytes.AsSpan(1, slotBytes);
            if (slot.IndexOf((byte)0) >= 0 || slot.IndexOf("%0"u8) < 0) continue;
            _template = candidate;
            _written = slot.ToArray();
            _original ??= _written;
            return true;
        }
        return false;
    }

    /// <summary>Puts <paramref name="content"/> in the template. Shows at the next rebuild.</summary>
    public void Write(string content)
    {
        if (!Find()) throw new InvalidOperationException("The display's live slot isn't in the game's memory: is the Destination display mod on, and the game restarted since it was applied?");
        var bytes = Encoding.UTF8.GetBytes(PanelMarkup.LiveSlot(content, slotBytes));
        memory.Write(_template!.Value, _written!, bytes);
        _written = bytes;
    }

    /// <summary>
    /// Makes the game rebuild the panel now. <paramref name="destination"/> is the name the panel
    /// shows (the job's last stop or city, as the game's language spells it). Returns how many copies
    /// of it were nudged; 0 means nothing could trigger a rebuild.
    /// </summary>
    public int Nudge(string destination, int holdMs = 250)
    {
        var name = Encoding.UTF8.GetBytes(destination);
        if (name.Length == 0) return 0;
        var targets = memory.FindStrings(name).Where(a => !IsPanelValue(a)).ToList();
        var flipped = (byte[])name.Clone();
        flipped[^1] ^= 1; // a UTF-8 continuation byte stays one; an ASCII letter stays printable
        var done = new List<long>();
        try
        {
            foreach (var a in targets)
                try { memory.Write(a, name, flipped); done.Add(a); }
                catch (InvalidOperationException) { } // the game changed it meanwhile
            if (done.Count > 0) Thread.Sleep(holdMs);
        }
        finally
        {
            foreach (var a in done)
                try { memory.Write(a, flipped, name); }
                catch (InvalidOperationException) { }
        }
        return done.Count;
    }

    /// <summary>Whether the string at <paramref name="address"/> is a panel element's own copy of its value.</summary>
    bool IsPanelValue(long address)
    {
        foreach (var holder in memory.FindPointers(address, 8))
        {
            var markup = memory.ReadPointer(holder - 0x38);
            if (markup > 0x10000 && memory.Read(markup, PanelMarkup.Marker.Length).AsSpan().SequenceEqual(Encoding.UTF8.GetBytes(PanelMarkup.Marker)))
                return true;
        }
        return false;
    }

    /// <summary>Puts the template back as the mod shipped it.</summary>
    public void Restore()
    {
        if (_template is null || _written is null || _original is null) return;
        try { memory.Write(_template.Value, _written, _original); _written = _original; }
        catch (InvalidOperationException) { }
    }
}
