using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace WindowsDynamicIsland
{
    public class MediaStateChangedEventArgs : EventArgs
    {
        public string Title { get; set; } = "Not Playing";
        public string Artist { get; set; } = "Choose an app to start listening";
        public BitmapImage? Thumbnail { get; set; }
        public bool IsPlaying { get; set; }
        public bool HasMedia { get; set; }
        public TimeSpan Position { get; set; }
        public TimeSpan Duration { get; set; }
    }

    public class MediaManager
    {
        private GlobalSystemMediaTransportControlsSessionManager? _sessionManager;
        private GlobalSystemMediaTransportControlsSession? _currentSession;
        private string? _lastTrackKey;
        private BitmapImage? _lastThumb;

        public event EventHandler<MediaStateChangedEventArgs>? MediaStateChanged;

        public async Task InitializeAsync()
        {
            try
            {
                _sessionManager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                if (_sessionManager != null)
                {
                    _sessionManager.CurrentSessionChanged += SessionManager_CurrentSessionChanged;
                    UpdateCurrentSession(_sessionManager.GetCurrentSession());
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"MediaManager Init Error: {ex.Message}");
            }
        }

        private void SessionManager_CurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
        {
            UpdateCurrentSession(sender.GetCurrentSession());
        }

        private void UpdateCurrentSession(GlobalSystemMediaTransportControlsSession? session)
        {
            if (_currentSession != null)
            {
                _currentSession.MediaPropertiesChanged -= CurrentSession_MediaPropertiesChanged;
                _currentSession.PlaybackInfoChanged -= CurrentSession_PlaybackInfoChanged;
                _currentSession.TimelinePropertiesChanged -= CurrentSession_TimelinePropertiesChanged;
            }

            _currentSession = session;

            if (_currentSession != null)
            {
                _currentSession.MediaPropertiesChanged += CurrentSession_MediaPropertiesChanged;
                _currentSession.PlaybackInfoChanged += CurrentSession_PlaybackInfoChanged;
                _currentSession.TimelinePropertiesChanged += CurrentSession_TimelinePropertiesChanged;
            }

            _ = RefreshMediaInfoAsync();
        }

        private void CurrentSession_TimelinePropertiesChanged(GlobalSystemMediaTransportControlsSession sender, TimelinePropertiesChangedEventArgs args)
        {
            _ = RefreshMediaInfoAsync();
        }

        private void CurrentSession_PlaybackInfoChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args)
        {
            _ = RefreshMediaInfoAsync();
        }

        private void CurrentSession_MediaPropertiesChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args)
        {
            _ = RefreshMediaInfoAsync();
        }

        public async Task RefreshMediaInfoAsync()
        {
            if (_currentSession == null)
            {
                MediaStateChanged?.Invoke(this, new MediaStateChangedEventArgs
                {
                    HasMedia = false,
                    Title = "Not Playing",
                    Artist = "Choose an app to start listening",
                    IsPlaying = false,
                    Thumbnail = null
                });
                return;
            }

            try
            {
                var mediaProperties = await _currentSession.TryGetMediaPropertiesAsync();
                var playbackInfo = _currentSession.GetPlaybackInfo();
                var timeline = _currentSession.GetTimelineProperties();

                bool isPlaying = playbackInfo?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                string title = !string.IsNullOrWhiteSpace(mediaProperties?.Title) ? mediaProperties.Title : "Unknown Track";
                string artist = !string.IsNullOrWhiteSpace(mediaProperties?.Artist) ? mediaProperties.Artist : "Unknown Artist";

                // Thumbnail cache: timeline events fire very often, never re-decode the same cover art.
                string trackKey = $"{title}|{artist}|{mediaProperties?.AlbumTitle}";
                BitmapImage? thumbBmp = null;
                if (trackKey == _lastTrackKey && _lastThumb != null)
                {
                    thumbBmp = _lastThumb;
                }
                else if (mediaProperties?.Thumbnail != null)
                {
                    try
                    {
                        using IRandomAccessStreamWithContentType stream = await mediaProperties.Thumbnail.OpenReadAsync();
                        using Stream netStream = stream.AsStreamForRead();
                        using MemoryStream ms = new MemoryStream();
                        await netStream.CopyToAsync(ms);
                        ms.Position = 0;

                        thumbBmp = new BitmapImage();
                        thumbBmp.BeginInit();
                        thumbBmp.CacheOption = BitmapCacheOption.OnLoad;
                        thumbBmp.StreamSource = ms;
                        thumbBmp.EndInit();
                        thumbBmp.Freeze();
                    }
                    catch
                    {
                        thumbBmp = null;
                    }
                }
                _lastTrackKey = trackKey;
                _lastThumb = thumbBmp;

                MediaStateChanged?.Invoke(this, new MediaStateChangedEventArgs
                {
                    HasMedia = true,
                    Title = title,
                    Artist = artist,
                    IsPlaying = isPlaying,
                    Thumbnail = thumbBmp,
                    Position = timeline?.Position ?? TimeSpan.Zero,
                    Duration = timeline?.EndTime ?? TimeSpan.Zero
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"RefreshMediaInfo Error: {ex.Message}");
            }
        }

        public async Task<bool> SeekAsync(TimeSpan position)
        {
            if (_currentSession != null)
            {
                try
                {
                    // TryChangePlaybackPositionAsync takes 100-nanosecond units (TimeSpan.Ticks)
                    return await _currentSession.TryChangePlaybackPositionAsync(position.Ticks);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"SeekAsync failed: {ex.Message}");
                }
            }
            return false;
        }

        public async Task TogglePlayPauseAsync()
        {
            if (_currentSession != null)
            {
                try
                {
                    await _currentSession.TryTogglePlayPauseAsync();
                }
                catch { }
            }
        }

        public async Task NextAsync()
        {
            if (_currentSession != null)
            {
                try
                {
                    await _currentSession.TrySkipNextAsync();
                }
                catch { }
            }
        }

        public async Task PreviousAsync()
        {
            if (_currentSession != null)
            {
                try
                {
                    await _currentSession.TrySkipPreviousAsync();
                }
                catch { }
            }
        }
    }
}

