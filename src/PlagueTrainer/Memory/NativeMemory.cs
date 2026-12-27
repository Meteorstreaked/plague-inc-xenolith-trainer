#nullable enable
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace PlagueTrainer.Memory;

internal static class NativeMemoryApi
{
    public const uint ProcessVmOperation = 0x0008;
    public const uint ProcessVmRead = 0x0010;
    public const uint ProcessVmWrite = 0x0020;
    public const uint ProcessQueryInformation = 0x0400;
    public const uint ProcessQueryLimitedInformation = 0x1000;

    [StructLayout(LayoutKind.Sequential)]
    public struct MBI
    {
        public ulong BaseAddress, AllocationBase;
        public uint AllocationProtect, align1;
        public ulong RegionSize;
        public uint State, Protect, Type, align2;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WorkingSetEx
    {
        public ulong VirtualAddress, Flags;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool ReadProcessMemory(IntPtr h, IntPtr address, [Out] byte[] buffer, IntPtr size, out IntPtr read);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool WriteProcessMemory(IntPtr h, IntPtr address, byte[] buffer, IntPtr size, out IntPtr written);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool VirtualProtectEx(IntPtr h, IntPtr address, IntPtr size, uint newProtect, out uint oldProtect);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern UIntPtr VirtualQueryEx(IntPtr h, IntPtr address, out MBI mbi, IntPtr len);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool FlushInstructionCache(IntPtr h, IntPtr address, IntPtr size);
    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool QueryWorkingSetEx(IntPtr h, [In, Out] WorkingSetEx[] info, uint size);
}

internal readonly record struct MemoryRegion(ulong Base, ulong Size, uint Protect, uint Type);

/// <summary>Small, self-contained ReadProcessMemory wrapper. One trainer process, one game handle.</summary>
internal sealed class ProcessMemory : IDisposable
{
    private IntPtr _handle;
    public int Pid { get; }
    public IntPtr Handle => _handle;

    public ProcessMemory(int pid)
    {
        Pid = pid;
        _handle = NativeMemoryApi.OpenProcess(
            NativeMemoryApi.ProcessVmRead | NativeMemoryApi.ProcessVmWrite |
            NativeMemoryApi.ProcessVmOperation | NativeMemoryApi.ProcessQueryInformation,
            false, pid);
        if (_handle == IntPtr.Zero)
        {
            int err = Marshal.GetLastWin32Error();
            throw new InvalidOperationException("无法打开游戏进程 (Win32 " + err + ")。请以管理员身份运行修改器，或确认游戏以相同权限启动。");
        }
    }

    public void Dispose()
    {
        if (_handle != IntPtr.Zero) { NativeMemoryApi.CloseHandle(_handle); _handle = IntPtr.Zero; }
    }

    public byte[] ReadBytes(ulong address, int count)
    {
        if (_handle == IntPtr.Zero) throw new ObjectDisposedException(nameof(ProcessMemory));
        var buf = new byte[count];
        if (!NativeMemoryApi.ReadProcessMemory(_handle, (IntPtr)(long)address, buf, (IntPtr)count, out IntPtr got))
            throw new IOException("ReadProcessMemory 0x" + address.ToString("X") + " failed: " + Marshal.GetLastWin32Error());
        if (got.ToInt64() != count) throw new IOException("ReadProcessMemory short read at 0x" + address.ToString("X"));
        return buf;
    }

    public void WriteBytes(ulong address, byte[] data)
    {
        if (_handle == IntPtr.Zero) throw new ObjectDisposedException(nameof(ProcessMemory));
        if (!NativeMemoryApi.WriteProcessMemory(_handle, (IntPtr)(long)address, data, (IntPtr)data.Length, out IntPtr wrote))
            throw new IOException("WriteProcessMemory 0x" + address.ToString("X") + " failed: " + Marshal.GetLastWin32Error());
        if (wrote.ToInt64() != data.Length) throw new IOException("WriteProcessMemory short write at 0x" + address.ToString("X"));
    }

    public bool TryRead(ulong address, out byte[] data, int count = 8)
    {
        try { data = ReadBytes(address, count); return true; }
        catch { data = Array.Empty<byte>(); return false; }
    }

    public ulong ReadU64(ulong a) => BitConverter.ToUInt64(ReadBytes(a, 8), 0);
    public int ReadI32(ulong a) => BitConverter.ToInt32(ReadBytes(a, 4), 0);
    public uint ReadU32(ulong a) => BitConverter.ToUInt32(ReadBytes(a, 4), 0);
    public float ReadF32(ulong a) => BitConverter.ToSingle(ReadBytes(a, 4), 0);
    public void WriteI32(ulong a, int v) => WriteBytes(a, BitConverter.GetBytes(v));
    public void WriteF32(ulong a, float v) => WriteBytes(a, BitConverter.GetBytes(v));

    public string? ReadCString(ulong address, int max = 96)
    {
        try
        {
            var b = ReadBytes(address, max);
            int z = Array.IndexOf(b, (byte)0);
            if (z < 0) z = max;
            if (z == 0) return "";
            return Encoding.UTF8.GetString(b, 0, z);
        }
        catch { return null; }
    }

    public List<MemoryRegion> ReadableRegions(bool includeImages = false)
    {
        var list = new List<MemoryRegion>();
        ulong addr = 0; int msz = Marshal.SizeOf<NativeMemoryApi.MBI>();
        while (true)
        {
            var n = NativeMemoryApi.VirtualQueryEx(_handle, (IntPtr)(long)addr, out var m, (IntPtr)msz);
            if (n == UIntPtr.Zero) break;
            if (m.State == 0x1000 && m.RegionSize > 0 && (m.Protect & 0xEE) != 0 && (m.Protect & 0x100) == 0 &&
                (includeImages || m.Type != 0x1000000))
                list.Add(new MemoryRegion(m.BaseAddress, m.RegionSize, m.Protect, m.Type));
            ulong next = m.BaseAddress + m.RegionSize;
            if (next <= addr) break;
            addr = next;
        }
        return list;
    }

    // ---------- Scanning helpers (resident-pages only via QueryWorkingSetEx) ----------

    private delegate void BlockVisitor(ulong address, byte[] data);

    private void VisitResidentBlocks(bool includeImages, BlockVisitor visit, bool executableOnly = false, bool useWorkingSet = true)
    {
        const int PageCount = 4096; // 16 MB granularity
        var ws = new NativeMemoryApi.WorkingSetEx[PageCount];
        foreach (var r in ReadableRegions(includeImages))
        {
            if (executableOnly && (r.Protect & 0xF0u) == 0) continue;
            ulong end = r.Base + r.Size, pos = r.Base;
            while (pos < end)
            {
                int count = (int)Math.Min((ulong)PageCount, (end - pos) / 4096);
                if (count <= 0) break;
                for (int i = 0; i < count; i++) { ws[i].VirtualAddress = pos + (ulong)i * 4096; ws[i].Flags = 0; }
                bool ok = true;
                if (useWorkingSet) { ok = NativeMemoryApi.QueryWorkingSetEx(_handle, ws, (uint)(count * 16)); }
                if (!ok) for (int i = 0; i < count; i++) ws[i].Flags = 1; // fallback: scan everything
                if (!useWorkingSet) for (int i = 0; i < count; i++) ws[i].Flags = 1;
                int k = 0;
                while (k < count)
                {
                    if ((ws[k].Flags & 1) == 0) { k++; continue; }
                    int j = k; while (j < count && (ws[j].Flags & 1) != 0) j++;
                    int bytes = (j - k) * 4096; ulong addr = pos + (ulong)k * 4096;
                    byte[]? buf = null;
                    try { buf = ReadBytes(addr, bytes); } catch { }
                    if (buf != null) visit(addr, buf);
                    k = j;
                }
                pos += (ulong)count * 4096;
            }
        }
    }

    public List<(ulong Location, ulong Value)> FindQwords(HashSet<ulong> wanted)
    {
        var res = new List<(ulong, ulong)>();
        if (wanted.Count == 0) return res;
        VisitResidentBlocks(false, (addr, buf) =>
        {
            for (int i = 0; i + 8 <= buf.Length; i += 8)
            {
                ulong v = BitConverter.ToUInt64(buf, i);
                if (wanted.Contains(v)) res.Add((addr + (ulong)i, v));
            }
        });
        return res;
    }

    public List<ulong> FindBytes(byte[] pattern)
    {
        var hits = new List<ulong>();
        if (pattern.Length == 0) return hits;
        VisitResidentBlocks(false, (addr, buf) =>
        {
            var span = buf.AsSpan();
            int at = 0;
            while (at <= span.Length - pattern.Length)
            {
                int i = span.Slice(at).IndexOf(pattern);
                if (i < 0) break;
                hits.Add(addr + (ulong)(at + i));
                at += i + 1;
            }
        });
        return hits;
    }

    public void WriteCode(ulong address, byte[] data)
    {
        if (!NativeMemoryApi.VirtualProtectEx(_handle, (IntPtr)(long)address, (IntPtr)data.Length, 0x40, out uint old))
            throw new IOException("VirtualProtectEx(RWX) failed: " + Marshal.GetLastWin32Error());
        try
        {
            WriteBytes(address, data);
            NativeMemoryApi.FlushInstructionCache(_handle, (IntPtr)(long)address, (IntPtr)data.Length);
        }
        finally
        {
            NativeMemoryApi.VirtualProtectEx(_handle, (IntPtr)(long)address, (IntPtr)data.Length, old, out _);
        }
    }

    // Native code scanning (only executable, private pages) for the unlock getter AOBs.
    public List<ulong> FindAob(byte[] bytes, byte[] mask)
    {
        var result = new List<ulong>();
        VisitResidentBlocks(false, (addr, buf) =>
        {
            for (int i = 0; i + bytes.Length <= buf.Length; i++)
            {
                if ((buf[i] & mask[0]) != (bytes[0] & mask[0])) continue;
                bool ok = true;
                for (int j = 1; j < bytes.Length; j++)
                    if ((buf[i + j] & mask[j]) != (bytes[j] & mask[j])) { ok = false; break; }
                if (ok) result.Add(addr + (ulong)i);
            }
        }, executableOnly: true, useWorkingSet: false);
        return result;
    }
}