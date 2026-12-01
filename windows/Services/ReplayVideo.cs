using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Core;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

namespace KarimEldamatyWindows;

internal static class ReplayVideo
{
    private const int FramesPerSecond = 10;
    private const long FrameIntervalMs = 100;

    internal static async Task EncodeAsync(string folder, ReplayIndex index)
    {
        string silentPath = Path.Combine(folder, "video-only.mp4");
        string videoPath = Path.Combine(folder, ReplayProject.VideoName);
        string destination = index.HasAudio ? silentPath : videoPath;
        try
        {
            await EncodeFramesAsync(folder, index, destination);
            if (!index.HasAudio) return;

            var video = await StorageFile.GetFileFromPathAsync(silentPath);
            var audio = await StorageFile.GetFileFromPathAsync(Path.Combine(folder, ReplayProject.AudioName));
            var output = await CreateFileAsync(videoPath);
            var composition = new MediaComposition();
            composition.Clips.Add(await MediaClip.CreateFromFileAsync(video));
            var track = await BackgroundAudioTrack.CreateFromFileAsync(audio);
            track.Delay = TimeSpan.FromMilliseconds(index.AudioOffsetMs);
            composition.BackgroundAudioTracks.Add(track);
            var result = await composition.RenderToFileAsync(output, MediaTrimmingPreference.Fast, Preset(index, audio: true));
            if (result != TranscodeFailureReason.None)
                throw new InvalidOperationException($"Windows could not combine the recording with microphone audio ({result}).");
        }
        catch
        {
            File.Delete(videoPath);
            throw;
        }
        finally { File.Delete(silentPath); }
    }

    private static async Task EncodeFramesAsync(string folder, ReplayIndex index, string destination)
    {
        int frame = 0, sample = 0, decodedFrame = -1;
        byte[]? pixels = null;
        Exception? frameError = null;
        var sampleCount = checked((int)((index.DurationMs + FrameIntervalMs - 1) / FrameIntervalMs));
        var properties = VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Bgra8, (uint)index.Width, (uint)index.Height);
        properties.FrameRate.Numerator = FramesPerSecond;
        properties.FrameRate.Denominator = 1;
        var source = new MediaStreamSource(new VideoStreamDescriptor(properties))
        {
            BufferTime = TimeSpan.Zero,
            Duration = TimeSpan.FromMilliseconds(sampleCount * FrameIntervalMs),
            CanSeek = false
        };
        source.Starting += (_, args) =>
        {
            frame = sample = 0;
            args.Request.SetActualStartPosition(TimeSpan.Zero);
        };
        source.SampleRequested += (_, args) =>
        {
            if (sample >= sampleCount || frameError is not null) return;
            try
            {
                long offset = sample * FrameIntervalMs;
                while (frame + 1 < index.FrameTimesMs.Length && index.FrameTimesMs[frame + 1] <= offset) frame++;
                if (frame != decodedFrame)
                {
                    var path = Path.Combine(folder, ReplayProject.FrameName(frame));
                    using var stream = File.OpenRead(path);
                    var bitmap = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                    var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
                    if (converted.PixelWidth != index.Width || converted.PixelHeight != index.Height)
                        throw new InvalidDataException("Replay frame size does not match the recording.");
                    pixels = new byte[index.Width * index.Height * 4];
                    converted.CopyPixels(pixels, index.Width * 4, 0);
                    decodedFrame = frame;
                }
                var data = MediaStreamSample.CreateFromBuffer(pixels!.AsBuffer(), TimeSpan.FromMilliseconds(offset));
                data.Duration = TimeSpan.FromMilliseconds(FrameIntervalMs);
                data.KeyFrame = true;
                args.Request.Sample = data;
                sample++;
            }
            catch (Exception error)
            {
                frameError = error;
                source.NotifyError(Windows.Media.Core.MediaStreamSourceErrorStatus.Other);
            }
        };

        var file = await CreateFileAsync(destination);
        using var output = await file.OpenAsync(FileAccessMode.ReadWrite);
        var transcoder = new MediaTranscoder { HardwareAccelerationEnabled = true };
        var prepared = await transcoder.PrepareMediaStreamSourceTranscodeAsync(source, output, Preset(index, audio: false));
        if (!prepared.CanTranscode)
            throw new InvalidOperationException($"The Windows MP4 encoder is unavailable ({prepared.FailureReason}).");
        await prepared.TranscodeAsync();
        if (frameError is not null) throw new IOException("Failed to read a recording frame.", frameError);
    }

    private static MediaEncodingProfile Preset(ReplayIndex index, bool audio)
    {
        var profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD720p);
        profile.Video.Width = (uint)index.Width;
        profile.Video.Height = (uint)index.Height;
        profile.Video.FrameRate.Numerator = FramesPerSecond;
        profile.Video.FrameRate.Denominator = 1;
        profile.Video.Bitrate = 2_000_000;
        if (!audio) profile.Audio = null;
        return profile;
    }

    private static async Task<StorageFile> CreateFileAsync(string path)
    {
        var folder = await StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(path)!);
        return await folder.CreateFileAsync(Path.GetFileName(path), CreationCollisionOption.ReplaceExisting);
    }
}
