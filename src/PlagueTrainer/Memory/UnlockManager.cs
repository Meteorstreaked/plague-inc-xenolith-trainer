#nullable enable
using System.Diagnostics;
using PlagueTrainer.Models;

namespace PlagueTrainer.Memory;

internal sealed class AobPattern
{
    public byte[] Bytes { get; private set; } = Array.Empty<byte>();
    public byte[] Mask { get; private set; } = Array.Empty<byte>();
    public static AobPattern Parse(string text)
    {
        var tok = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var p = new AobPattern { Bytes = new byte[tok.Length], Mask = new byte[tok.Length] };
        for (int i = 0; i < tok.Length; i++)
        {
            if (tok[i] == "??" || tok[i] == "?") { p.Bytes[i] = 0; p.Mask[i] = 0; }
            else { p.Bytes[i] = Convert.ToByte(tok[i], 16); p.Mask[i] = 0xFF; }
        }
        return p;
    }
}

/// <summary>
/// Runtime patches for the three unlock getters (old FLiNG options 6-8) on v1.24.0.9.
/// The 4 JIT bodies are located by AOB (never hard-coded addresses). Only already-JIT-compiled
/// copies are visible: the normal menus have normally compiled them; if not, the backend reports
/// a friendly retry message instead of guessing.
/// </summary>
internal sealed class UnlockManager
{
    private static readonly byte[] OrigBytes = { 0x55, 0x48, 0x8B, 0xEC, 0x48 }; // push rbp; mov rbp,rsp; ...
    private static readonly byte[] PatchBytes = { 0x31, 0xC0, 0xB0, 0x01, 0xC3 }; // xor eax,eax; mov al,1; ret

    private sealed class Site { public ulong Address; public byte[] Original = Array.Empty<byte>(); }

    // The four validated JIT-code signatures (wildcards are imm64 addresses). See analysis/UNLOCK_MAP.md.
    private static readonly AobPattern P_Disease = AobPattern.Parse("55 48 8B EC 48 83 EC 30 48 89 75 F8 48 8B F2 85 F6 75 07 B8 01 00 00 00 EB 11 48 8B CE 90 49 BB ?? ?? ?? ?? ?? ?? ?? ?? 41 FF D3 48 8B 75 F8 48 8D 65 00 5D C3");
    private static readonly AobPattern P_Cure = AobPattern.Parse("55 48 8B EC 48 83 EC 30 48 89 75 F8 48 8B F2 83 FE 01 75 07 B8 01 00 00 00 EB 28 83 FE 08 75 07 B8 01 00 00 00 EB 1C 83 FE 09 75 07 B8 01 00 00 00 EB 10 48 8B CE 49 BB ?? ?? ?? ?? ?? ?? ?? ?? 41 FF D3 48 8B 75 F8 48 8D 65 00 5D C3");
    private static readonly AobPattern P_Gene = AobPattern.Parse("55 48 8B EC 48 83 EC 40 48 89 75 F8 48 8B F2 C7 45 F0 00 00 00 00 49 BB ?? ?? ?? ?? ?? ?? ?? ?? 41 FF D3 85 C0 0F 84 50 00 00 00 C7 45 F0 00 00 00 00 48 8B 56 10 48 B9 ?? ?? ?? ?? ?? ?? ?? ?? 48 8D 64 24 00 90 49 BB ?? ?? ?? ?? ?? ?? ?? ?? 41 FF D3 48 8B C8 48 8B D5 48 83 C2 F0 90 49 BB ?? ?? ?? ?? ?? ?? ?? ?? 41 FF D3 48 63 45 F0 85 C0 40 0F 97 C0 48 0F B6 C0 EB 02 33 C0 48 8B 75 F8 48 8D 65 00 5D C3");
    private static readonly AobPattern P_Scenario = AobPattern.Parse("55 48 8B EC 48 83 EC 30 48 89 75 F0 48 89 7D F8 48 8B F9 48 8B F2 48 B8 ?? ?? ?? ?? ?? ?? ?? ?? 48 8B 00 48 8B C8 48 8B D6 48 8B 00 49 BA ?? ?? ?? ?? ?? ?? ?? ?? FF 50 90 85 C0 75 11 48 8B CF 48 8B D6 48 8B 07 FF 90 98 01 00 00 EB 05 B8 01 00 00 00 48 8B 75 F0 48 8B 7D F8 48 8D 65 00 5D C3");

    private readonly ProcessMemory _mem;
    private readonly Dictionary<UnlockKind, List<Site>> _applied = new();

    public UnlockManager(ProcessMemory mem) { _mem = mem; }
    public bool IsApplied(UnlockKind kind) => _applied.ContainsKey(kind);

    private static bool Eq5(byte[] a, byte[] b)
    {
        if (a.Length < 5 || b.Length < 5) return false;
        for (int i = 0; i < 5; i++) if (a[i] != b[i]) return false;
        return true;
    }

    public string Enable(UnlockKind kind)
    {
        if (_applied.ContainsKey(kind)) return "已启用";
        var targets = new List<Site>();
        var sw = Stopwatch.StartNew();
        foreach (var pat in PatternsFor(kind))
        {
            var hits = _mem.FindAob(pat.Bytes, pat.Mask);
            if (hits.Count == 0)
                throw new InvalidOperationException("未找到解锁代码签名。请先进入单人模式的主菜单/病原体选择界面（让游戏加载解锁检查），然后再试一次。");
            foreach (var addr in hits)
            {
                var cur = _mem.ReadBytes(addr, 5);
                if (!Eq5(cur, OrigBytes) && !Eq5(cur, PatchBytes)) continue; // unrelated match: ignore
                targets.Add(new Site { Address = addr, Original = Eq5(cur, OrigBytes) ? OrigBytes : OrigBytes });
            }
        }
        targets = targets.GroupBy(s => s.Address).Select(g => g.First()).ToList();
        if (targets.Count == 0)
            throw new InvalidOperationException("解锁签名未命中可识别的函数入口，请重启游戏后再试。");

        var changed = new List<Site>();
        try
        {
            foreach (var s in targets)
            {
                if (Eq5(_mem.ReadBytes(s.Address, 5), PatchBytes)) continue;
                _mem.WriteCode(s.Address, PatchBytes);
                changed.Add(s);
            }
            foreach (var s in targets)
                if (!Eq5(_mem.ReadBytes(s.Address, 5), PatchBytes))
                    throw new InvalidOperationException("解锁补丁回读校验失败");
            _applied[kind] = targets;
            return "已启用 · " + targets.Count + " 处补丁 · " + Math.Round(sw.Elapsed.TotalSeconds, 1) + "s";
        }
        catch
        {
            foreach (var s in changed) { try { _mem.WriteCode(s.Address, OrigBytes); } catch { } }
            throw;
        }
    }

    public string Disable(UnlockKind kind)
    {
        if (!_applied.TryGetValue(kind, out var targets)) return "未启用";
        int restored = 0;
        foreach (var s in targets)
        {
            var cur = _mem.ReadBytes(s.Address, 5);
            if (Eq5(cur, OrigBytes)) continue;
            if (!Eq5(cur, PatchBytes))
                throw new InvalidOperationException("解锁补丁字节已被其他程序改动，未强行恢复");
            _mem.WriteCode(s.Address, OrigBytes);
            if (!Eq5(_mem.ReadBytes(s.Address, 5), OrigBytes)) throw new InvalidOperationException("解锁补丁恢复校验失败");
            restored++;
        }
        _applied.Remove(kind);
        return "已恢复原版 · " + restored + " 处";
    }

    public void RestoreAll()
    {
        foreach (var kind in _applied.Keys.ToList())
            try { Disable(kind); } catch { }
    }

    private static IEnumerable<AobPattern> PatternsFor(UnlockKind kind) => kind switch
    {
        UnlockKind.Diseases => new[] { P_Disease, P_Cure },
        UnlockKind.Scenarios => new[] { P_Scenario },
        UnlockKind.Genes => new[] { P_Gene },
        _ => Array.Empty<AobPattern>(),
    };
}
