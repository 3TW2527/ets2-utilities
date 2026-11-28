using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Ets2u.Core.Display;

/// <summary>
/// Reads and writes the running game's memory (ReadProcessMemory / WriteProcessMemory). Every write
/// checks that the bytes there are still the ones the caller expects, so a string the game has moved
/// or reused is never overwritten. Only the game's private read-write memory (its heap) is searched.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class GameMemory : IDisposable
{
    public const string ProcessName = "eurotrucks2";

    const int VmRead = 0x0010, VmWrite = 0x0020, VmOperation = 0x0008, QueryInformation = 0x0400;
    const uint MemCommit = 0x1000, MemPrivate = 0x20000, PageReadWrite = 0x04;
    const int Chunk = 4 << 20;

    readonly nint _handle;

    public int ProcessId { get; }

    GameMemory(nint handle, int pid)
    {
        _handle = handle;
        ProcessId = pid;
    }

    /// <summary>The running game, or null when it isn't running.</summary>
    public static GameMemory? Open()
    {
        var process = Process.GetProcessesByName(ProcessName).FirstOrDefault();
        if (process is null) return null;
        var handle = OpenProcess(VmRead | VmWrite | VmOperation | QueryInformation, false, process.Id);
        if (handle == 0) throw new InvalidOperationException($"Couldn't open the game's process (error {Marshal.GetLastWin32Error()}).");
        return new GameMemory(handle, process.Id);
    }

    public byte[] Read(long address, int count)
    {
        var buffer = new byte[count];
        ReadProcessMemory(_handle, (nint)address, buffer, count, out var got);
        return got == count ? buffer : buffer[..(int)got];
    }

    /// <summary>Writes <paramref name="bytes"/> only if the memory still holds <paramref name="expected"/>.</summary>
    public void Write(long address, ReadOnlySpan<byte> expected, byte[] bytes)
    {
        if (expected.Length != bytes.Length) throw new ArgumentException("A write must keep the same length.");
        if (!Read(address, expected.Length).AsSpan().SequenceEqual(expected))
            throw new InvalidOperationException($"The game's memory at 0x{address:X} changed: nothing written.");
        if (!WriteProcessMemory(_handle, (nint)address, bytes, bytes.Length, out var wrote) || wrote != bytes.Length)
            throw new InvalidOperationException($"Couldn't write the game's memory at 0x{address:X} (error {Marshal.GetLastWin32Error()}).");
    }

    /// <summary>
    /// Every place <paramref name="text"/> is a whole string: a 0 after it and, before it, a byte that
    /// can't be part of text (below 0x20). That skips longer strings that only contain it.
    /// </summary>
    public List<long> FindStrings(ReadOnlySpan<byte> text, int limit = 64)
    {
        var found = new List<long>();
        foreach (var at in Find(text))
        {
            var around = Read(at - 1, text.Length + 2);
            if (around.Length == text.Length + 2 && around[0] < 0x20 && around[^1] == 0) found.Add(at);
            if (found.Count >= limit) break;
        }
        return found;
    }

    /// <summary>Every address in the game's heap that starts with <paramref name="needle"/>.</summary>
    public IEnumerable<long> Find(ReadOnlySpan<byte> needle) => Find(needle.ToArray());

    IEnumerable<long> Find(byte[] needle)
    {
        long address = 0;
        while (VirtualQueryEx(_handle, (nint)address, out var info, Marshal.SizeOf<MemoryInfo>()) != 0)
        {
            long start = info.BaseAddress, size = info.RegionSize;
            if (info.State == MemCommit && info.Type == MemPrivate && info.Protect == PageReadWrite)
            {
                // Chunks overlap by the needle's length, so a match across a chunk edge is still found.
                for (long at = start; at < start + size; at += Chunk)
                {
                    var buffer = Read(at, (int)Math.Min(Chunk + needle.Length - 1, start + size - at));
                    foreach (var offset in Matches(buffer, needle))
                        yield return at + offset;
                }
            }
            address = start + size;
            if (size <= 0) break;
        }
    }

    /// <summary>Every 8-byte-aligned place in the heap that holds the pointer <paramref name="target"/>.</summary>
    public List<long> FindPointers(long target, int limit = 64) =>
        Find(BitConverter.GetBytes(target)).Where(a => a % 8 == 0).Take(limit).ToList();

    public long ReadPointer(long address) => BitConverter.ToInt64(Read(address, 8).Concat(new byte[8]).ToArray(), 0);

    /// <summary>Offsets of <paramref name="needle"/> that start inside the chunk proper (not in its overlap).</summary>
    static List<int> Matches(byte[] buffer, byte[] needle)
    {
        var found = new List<int>();
        var span = buffer.AsSpan();
        for (int i = 0, j; i < span.Length && (j = span[i..].IndexOf(needle)) >= 0; i += j + 1)
            if (i + j < Chunk) found.Add(i + j);
        return found;
    }

    public void Dispose() => CloseHandle(_handle);

    [StructLayout(LayoutKind.Sequential)]
    struct MemoryInfo
    {
        public long BaseAddress, AllocationBase;
        public uint AllocationProtect;
        public ushort PartitionId;
        public long RegionSize;
        public uint State, Protect, Type;
    }

    [DllImport("kernel32", SetLastError = true)] static extern nint OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32", SetLastError = true)] static extern bool CloseHandle(nint handle);
    [DllImport("kernel32", SetLastError = true)] static extern int VirtualQueryEx(nint handle, nint address, out MemoryInfo info, int length);
    [DllImport("kernel32", SetLastError = true)] static extern bool ReadProcessMemory(nint handle, nint address, byte[] buffer, int count, out nint read);
    [DllImport("kernel32", SetLastError = true)] static extern bool WriteProcessMemory(nint handle, nint address, byte[] buffer, int count, out nint written);
}
