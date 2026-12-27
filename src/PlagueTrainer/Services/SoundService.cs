using System.IO;
using System.Media;
using System.Windows;

namespace PlagueTrainer.Services;

public enum SoundCue
{
    /// <summary>轻触：切换开关 / 切换标签。</summary>
    Tap,
    /// <summary>完成：应用成功 / 解锁成功。</summary>
    Success,
    /// <summary>较长和弦：设置页试听。</summary>
    Chime,
    /// <summary>提醒：输入无效 / 操作失败。</summary>
    Warn,
}

public interface ISoundService
{
    bool Enabled { get; set; }
    /// <summary>0.0 – 1.0</summary>
    double Volume { get; set; }
    void Play(SoundCue cue);
}

/// <summary>
/// 柔和提示音：播放嵌入的合成 WAV（44.1kHz / 16-bit PCM）。
/// 通过按音量缩放 PCM 样本实现音量控制，SoundPlayer 失败时静默忽略，绝不影响 UI。
/// </summary>
public sealed class SoundService : ISoundService
{
    private readonly Dictionary<SoundCue, byte[]> _clips = new();
    private readonly List<SoundPlayer> _inflight = new();

    public bool Enabled { get; set; } = true;
    public double Volume { get; set; } = 0.7;
    /// <summary>已载入的嵌入提示音数量（自测用）。</summary>
    public int LoadedClipCount => _clips.Count;

    public SoundService()
    {
        foreach (var cue in Enum.GetValues<SoundCue>())
        {
            var file = cue switch
            {
                SoundCue.Tap => "tap.wav",
                SoundCue.Success => "success.wav",
                SoundCue.Chime => "chime.wav",
                _ => "warn.wav",
            };
            try
            {
                var uri = new Uri($"pack://application:,,,/Assets/Sounds/{file}", UriKind.Absolute);
                var stream = Application.GetResourceStream(uri)?.Stream;
                if (stream is null) continue;
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                _clips[cue] = ms.ToArray();
            }
            catch
            {
                // 嵌入资源缺失时禁用该提示音
            }
        }
    }

    public void Play(SoundCue cue)
    {
        if (!Enabled || Volume <= 0.001) return;
        if (!_clips.TryGetValue(cue, out var wav)) return;
        try
        {
            var scaled = ScaleVolume(wav, Math.Clamp(Volume, 0, 1));
            var player = new SoundPlayer(new MemoryStream(scaled));
            player.Load();
            player.Play();
            _inflight.Add(player);
            if (_inflight.Count > 8) _inflight.RemoveAt(0);
        }
        catch
        {
            // 没有音频设备 / 被占用时忽略
        }
    }

    private static byte[] ScaleVolume(byte[] wav, double volume)
    {
        if (volume >= 0.999) return wav;
        var copy = (byte[])wav.Clone();
        // 我们的 WAV 固定为 44 字节头 + 16-bit LE 单声道 PCM
        for (var i = 44; i + 1 < copy.Length; i += 2)
        {
            var sample = (short)(copy[i] | (copy[i + 1] << 8));
            var scaled = (short)Math.Round(sample * volume);
            copy[i] = (byte)(scaled & 0xFF);
            copy[i + 1] = (byte)((scaled >> 8) & 0xFF);
        }
        return copy;
    }
}
