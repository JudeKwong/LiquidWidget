using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using Windows.Media;
using Windows.Storage.Streams;

namespace LiquidWidget.Services;

public sealed record MediaSnapshot(
    string Title,
    string Artist,
    string Album,
    string SourceApp,
    bool IsPlaying,
    TimeSpan Position,
    TimeSpan Duration,
    ImageSource? Thumbnail,
    DateTime CapturedAt);

/// <summary>
/// 系统媒体会话（SMTC）：读取当前播放器、封面、进度，并转发播放控制。
/// 任何一步失败都按「没在播放」处理，不影响卡片其余部分。
/// </summary>
public sealed class MediaService : IDisposable
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _session;
    private bool _initialized;
    private bool _refreshing;
    private readonly List<GlobalSystemMediaTransportControlsSession> _known = new();

    public MediaSnapshot? Current { get; private set; }

    public event EventHandler? Updated;

    public bool HasSession => _session is not null;

    /// <summary>当前会话的循环模式：None / Track / List。</summary>
    public string RepeatMode { get; private set; } = "None";

    public sealed record SessionChoice(string App, bool IsPlaying);

    /// <summary>当前系统里所有可控制的媒体会话（播放器一般每开一个就一条）。</summary>
    public IReadOnlyList<SessionChoice> ListSessions()
    {
        var result = new List<SessionChoice>();
        _known.Clear();
        try
        {
            if (_manager is null) return result;
            foreach (var session in _manager.GetSessions())
            {
                bool playing = false;
                try
                {
                    playing = session.GetPlaybackInfo()?.PlaybackStatus ==
                              GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                }
                catch { }
                result.Add(new SessionChoice(ShortAppName(session.SourceAppUserModelId), playing));
                _known.Add(session);
            }
        }
        catch
        {
            return result;
        }
        return result;
    }

    /// <summary>把显示与控制的会话切到第 index 个（不改变系统当前会话，只改本卡片的操作对象）。</summary>
    public void SelectSession(int index)
    {
        if (index < 0 || index >= _known.Count) return;
        Attach(_known[index]);
    }

    public async Task<bool> InitializeAsync()
    {
        if (_initialized) return _manager is not null;
        _initialized = true;
        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _manager.CurrentSessionChanged += (_, _) => AttachCurrent();
            AttachCurrent();
            return true;
        }
        catch
        {
            _manager = null;
            return false;
        }
    }

    private void AttachCurrent()
    {
        try
        {
            Attach(_manager?.GetCurrentSession());
        }
        catch
        {
            _session = null;
            Publish(null);
        }
    }

    private void Attach(GlobalSystemMediaTransportControlsSession? session)
    {
        if (ReferenceEquals(session, _session))
        {
            _ = RefreshAsync();
            return;
        }

        if (_session is not null)
        {
            try
            {
                _session.MediaPropertiesChanged -= OnSessionChanged;
                _session.PlaybackInfoChanged -= OnSessionChanged;
                _session.TimelinePropertiesChanged -= OnSessionChanged;
            }
            catch { }
        }

        _session = session;

        if (_session is not null)
        {
            _session.MediaPropertiesChanged += OnSessionChanged;
            _session.PlaybackInfoChanged += OnSessionChanged;
            _session.TimelinePropertiesChanged += OnSessionChanged;
        }

        _ = RefreshAsync();
    }

    private void OnSessionChanged(GlobalSystemMediaTransportControlsSession sender, object args) => _ = RefreshAsync();

    public async Task RefreshAsync()
    {
        if (_refreshing) return;
        _refreshing = true;
        try
        {
            var session = _session;
            if (session is null)
            {
                Publish(null);
                return;
            }

            var properties = await session.TryGetMediaPropertiesAsync();
            var playback = session.GetPlaybackInfo();
            var timeline = session.GetTimelineProperties();
            RepeatMode = playback?.AutoRepeatMode switch
            {
                MediaPlaybackAutoRepeatMode.Track => "Track",
                MediaPlaybackAutoRepeatMode.List => "List",
                _ => "None",
            };

            string title = properties?.Title ?? "";
            string artist = properties?.Artist ?? "";
            if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(artist))
            {
                Publish(null);
                return;
            }

            var thumbnail = await ReadThumbnailAsync(properties?.Thumbnail);

            var snapshot = new MediaSnapshot(
                title,
                artist,
                properties?.AlbumTitle ?? "",
                ShortAppName(session.SourceAppUserModelId),
                playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                timeline?.Position ?? TimeSpan.Zero,
                timeline?.EndTime ?? TimeSpan.Zero,
                thumbnail,
                DateTime.UtcNow);

            Publish(snapshot);
        }
        catch
        {
            Publish(null);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void Publish(MediaSnapshot? snapshot)
    {
        Current = snapshot;
        Updated?.Invoke(this, EventArgs.Empty);
    }

    private static string ShortAppName(string? appId)
    {
        if (string.IsNullOrWhiteSpace(appId)) return "";
        string name = appId!;
        int bang = name.IndexOf('!');
        if (bang >= 0) name = name[(bang + 1)..];
        int dot = name.LastIndexOf('.');
        if (dot > 0 && dot < name.Length - 1) name = name[..dot];
        return name;
    }

    private static async Task<ImageSource?> ReadThumbnailAsync(IRandomAccessStreamReference? reference)
    {
        if (reference is null) return null;
        try
        {
            using var stream = await reference.OpenReadAsync();
            if (stream.Size == 0) return null;

            var bytes = new byte[stream.Size];
            using var reader = new DataReader(stream);
            await reader.LoadAsync((uint)stream.Size);
            reader.ReadBytes(bytes);

            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = new MemoryStream(bytes);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    public async Task TogglePlayPauseAsync()
    {
        try { if (_session is not null) await _session.TryTogglePlayPauseAsync(); }
        catch { }
        _ = RefreshAsync();
    }

    public async Task SkipNextAsync()
    {
        try { if (_session is not null) await _session.TrySkipNextAsync(); }
        catch { }
        _ = RefreshAsync();
    }

    public async Task SkipPreviousAsync()
    {
        try { if (_session is not null) await _session.TrySkipPreviousAsync(); }
        catch { }
        _ = RefreshAsync();
    }

    /// <summary>按 0–1 的比例跳到曲目位置。</summary>
    public async Task SeekAsync(double fraction)
    {
        try
        {
            var current = Current;
            if (_session is null || current is null || current.Duration <= TimeSpan.Zero) return;
            long ticks = (long)(Math.Clamp(fraction, 0, 1) * current.Duration.Ticks);
            await _session.TryChangePlaybackPositionAsync(ticks);
        }
        catch { }
        _ = RefreshAsync();
    }

    /// <summary>循环模式轮换：不循环 → 单曲 → 列表 → 不循环。</summary>
    public async Task CycleRepeatAsync()
    {
        try
        {
            if (_session is null) return;
            var next = RepeatMode switch
            {
                "None" => MediaPlaybackAutoRepeatMode.Track,
                "Track" => MediaPlaybackAutoRepeatMode.List,
                _ => MediaPlaybackAutoRepeatMode.None,
            };
            await _session.TryChangeAutoRepeatModeAsync(next);
        }
        catch { }
        _ = RefreshAsync();
    }

    public void Dispose()
    {
        try
        {
            if (_session is not null)
            {
                _session.MediaPropertiesChanged -= OnSessionChanged;
                _session.PlaybackInfoChanged -= OnSessionChanged;
                _session.TimelinePropertiesChanged -= OnSessionChanged;
            }
        }
        catch
        {
            // 会话结束时事件已经失效。
        }
        _session = null;
        _manager = null;
    }
}
