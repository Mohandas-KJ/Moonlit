using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Moonlit.Controls;
using Xunit.Abstractions;

namespace Moonlit.Tests;

public class MediaFoundationVideoPlayerTests(ITestOutputHelper output)
{
    private static string? FindTempMediaFile(string fileName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "temp", fileName);
            if (File.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }
        return null;
    }

    [Theory]
    [InlineData("RB22.mp4")]
    [InlineData("RB22-convert-video.mp4")]
    [InlineData("RB22-convert-video.mkv")]
    public void MediaFoundationVideoPlayer_PlaysTempMedia_WithoutError(string fileName)
    {
        var filePath = FindTempMediaFile(fileName);
        if (filePath == null)
        {
            return;
        }

        bool opened = false;
        string? mediaError = null;
        int width = 0;
        int height = 0;
        Exception? staException = null;
        var logs = new ConcurrentQueue<string>();

        var thread = new Thread(() =>
        {
            Dispatcher? dispatcher = null;
            MediaFoundationVideoPlayer? player = null;
            Window? window = null;

            try
            {
                dispatcher = Dispatcher.CurrentDispatcher;
                var frame = new DispatcherFrame();

                player = new MediaFoundationVideoPlayer
                {
                    IsMuted = true,
                    IsLooping = true,
                    DiagnosticTrace = msg => logs.Enqueue($"[{DateTime.Now:HH:mm:ss.fff}] {msg}")
                };

                window = new Window
                {
                    Width = 320,
                    Height = 180,
                    WindowStyle = WindowStyle.None,
                    ShowInTaskbar = false,
                    ShowActivated = false,
                    Left = 0,
                    Top = 0,
                    Content = player
                };

                var timeoutTimer = new DispatcherTimer(DispatcherPriority.Normal, dispatcher)
                {
                    Interval = TimeSpan.FromSeconds(4)
                };
                timeoutTimer.Tick += (_, _) =>
                {
                    logs.Enqueue("TimeoutTimer fired");
                    timeoutTimer.Stop();
                    frame.Continue = false;
                };

                player.MediaOpened += (_, _) =>
                {
                    logs.Enqueue("MediaOpened fired");
                    opened = true;
                    width = player.NaturalVideoWidth;
                    height = player.NaturalVideoHeight;
                    timeoutTimer.Stop();
                    frame.Continue = false;
                };
                player.MediaFailed += (_, err) =>
                {
                    logs.Enqueue("MediaFailed fired: " + err);
                    mediaError = err;
                    timeoutTimer.Stop();
                    frame.Continue = false;
                };

                logs.Enqueue("Showing window");
                window.Show();
                logs.Enqueue("Setting source");
                player.Source = new Uri(filePath, UriKind.Absolute);
                player.Play();
                timeoutTimer.Start();

                Dispatcher.PushFrame(frame);
                logs.Enqueue("Exited PushFrame");
            }
            catch (Exception ex)
            {
                staException = ex;
                logs.Enqueue("STA Exception: " + ex);
            }
            finally
            {
                logs.Enqueue("Closing player");
                try { player?.Close(); } catch (Exception ex) { logs.Enqueue("Close player ex: " + ex); }
                logs.Enqueue("Closing window");
                try { window?.Close(); } catch (Exception ex) { logs.Enqueue("Close window ex: " + ex); }
                logs.Enqueue("Shutting down dispatcher");
                dispatcher?.InvokeShutdown();
                logs.Enqueue("STA thread done");
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        bool joined = thread.Join(TimeSpan.FromSeconds(8));

        foreach (var line in logs)
        {
            output.WriteLine(line);
        }

        Assert.True(joined, "STA playback test thread did not exit in time.");
        Assert.Null(staException);
        Assert.Null(mediaError);
        Assert.True(opened, $"Expected MediaOpened to fire for '{fileName}'.");
        Assert.True(width > 0 && height > 0, $"Expected valid dimensions for '{fileName}', got {width}x{height}.");
    }
}
