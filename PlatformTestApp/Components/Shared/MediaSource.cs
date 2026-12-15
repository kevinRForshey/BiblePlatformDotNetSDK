using Platform.API.Models;

namespace PlatformTestApp.Components.Shared;

/// <summary>Picks the playback source a browser <c>&lt;video&gt;</c>/<c>&lt;audio&gt;</c> element can play natively.</summary>
internal static class MediaSource
{
    /// <summary>
    /// Prefers a progressive format (MP4/MP3), which every browser plays; HLS (<c>.m3u8</c>) plays
    /// natively only in Safari, so it's the fallback.
    /// </summary>
    public static PlaybackSource? Playable(IReadOnlyList<PlaybackSource> sources)
        => sources.FirstOrDefault(s => s.Format.Equals("mp4", StringComparison.OrdinalIgnoreCase))
           ?? sources.FirstOrDefault(s => s.Format.Equals("mp3", StringComparison.OrdinalIgnoreCase))
           ?? sources.FirstOrDefault(s => !s.Format.Equals("hls", StringComparison.OrdinalIgnoreCase))
           ?? sources.FirstOrDefault();
}
