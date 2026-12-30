// Exercise the same transfer code as the plugin without Unity or game files.
using System;
using System.IO;

static class Frames
{
    static readonly byte[] data = new byte[1024 * 768 * 4];
    static void Check(bool pass, string step)
    {
        if (!pass) throw new Exception(step);
    }

    static void Failure(FrameChannel channel, float now, bool fallback, Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            Check(channel.Retry(now) == fallback, "Wrong fallback decision at " + now);
            Check(channel.RetryAt > now && channel.RetryAt <= now + 1, "Retry interval");
            return;
        }
        throw new Exception("Expected a transfer failure");
    }

    static void Send(FrameChannel channel, float now, byte value)
    {
        Check(channel.CanSend(now), "Slot should be writable");
        data[0] = data[data.Length - 1] = value;
        channel.Publish(data);
        Check(!channel.Recovering, "Successful publish did not clear backoff");
        Check(new FileInfo("frame").Length == 0, "Marker is not empty");
        var received = File.ReadAllBytes("slot");
        Check(received.Length == data.Length && received[0] == value &&
              received[received.Length - 1] == value, "Invalid pixels");
    }

    public static void Main()
    {
        var channel = new FrameChannel(".");
        Failure(channel, 0, false, () => channel.CanSend(0));
        File.WriteAllText("ready", "");
        File.WriteAllText("slot", "");
        File.WriteAllText("part", "untouched");
        Check(!channel.CanSend(.01f), "Ignored startup backoff");
        Send(channel, 1, 10);
        Check(!channel.CanSend(1.1f), "Overwriting a pending frame");
        File.Delete("frame");

        // A failed pixel write must never publish a marker.
        File.Delete("slot");
        Directory.CreateDirectory("slot");
        Check(channel.CanSend(2), "Did not notice acknowledgement");
        Failure(channel, 2, false, () => channel.Publish(data));
        Check(!File.Exists("frame"), "Published a failed write");
        Directory.Delete("slot");
        Send(channel, 2.2f, 20);
        File.Delete("frame");

        // Simulate a failed marker creation following a complete pixel write.
        Directory.CreateDirectory("frame");
        Failure(channel, 4, false, () => channel.Publish(data));
        Failure(channel, 5, false, () => channel.Publish(data));
        Failure(channel, 6, true, () => channel.Publish(data));
        Directory.Delete("frame");
        Send(channel, 7, 30);
        Check(!channel.CanSend(7.1f), "Missing backpressure");
        Check(!channel.CanSend(9f), "Timeout too early");
        Failure(channel, 9.2f, true, () => channel.CanSend(9.2f));
        channel.Blank();
        Check(!channel.CanSend(10), "Overwriting a stalled frame");
        File.Delete("frame");
        Check(!channel.CanSend(10.2f), "Racing the blank signal");
        File.Delete("blank");
        Send(channel, 11, 40);
        Check(File.ReadAllText("part") == "untouched", "Slot mode used legacy move path");
        File.Delete("frame");
        File.Delete("slot");
        File.Delete("part");

        // Reproduce r1's failing File.Move and resume on the same channel.
        var legacy = new FrameChannel(".");
        Directory.CreateDirectory("frame");
        Failure(legacy, 12, false, () => legacy.Publish(data));
        Directory.Delete("frame");
        Check(legacy.CanSend(13), "Legacy sender did not retry");
        legacy.Publish(data);
        Check(!legacy.Recovering && new FileInfo("frame").Length == data.Length, "Legacy publication");
        Console.WriteLine("OK: map transfer, write failures, stall and recovery, r1 compatibility");
    }
}
