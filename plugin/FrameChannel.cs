using System;
using System.IO;

// A single outstanding frame. The presenter removes the marker only when it
// has finished reading. Until then Unity must leave the slot untouched.
internal sealed class FrameChannel
{
    const float Timeout = 2f;
    readonly string ready, slot, frame, blank, part;
    bool? useSlot;
    float blockedSince = -1;
    float failedSince = -1;
    float backoff;

    public FrameChannel(string folder)
    {
        ready = folder + "/ready";
        slot = folder + "/slot";
        frame = folder + "/frame";
        blank = folder + "/blank";
        part = folder + "/part";
    }

    public bool Ready => File.Exists(ready);
    public bool Recovering => failedSince >= 0;
    public float RetryAt { get; private set; }

    public bool CanSend(float now)
    {
        if (now < RetryAt) return false;
        if (!Ready) throw new IOException("Lower display unavailable");
        if (!File.Exists(frame) && !File.Exists(blank))
        {
            blockedSince = -1;
            return true;
        }
        if (blockedSince < 0) blockedSince = now;
        if (now - blockedSince >= Timeout)
            throw new IOException("Lower display stopped consuming frames");
        return false;
    }

    public void Publish(byte[] pixels)
    {
        // New presenters create the slot before announcing readiness. Writing
        // the marker last avoids per-frame Wine renames and partial reads.
        if (!useSlot.HasValue) useSlot = File.Exists(slot);
        if (useSlot.Value)
        {
            File.WriteAllBytes(slot, pixels);
            using (File.Open(frame, FileMode.CreateNew, FileAccess.Write)) { }
        }
        else
        {
            // A standalone DLL update can still encounter the r1 helper.
            File.WriteAllBytes(part, pixels);
            File.Move(part, frame);
        }
        failedSince = -1;
        backoff = 0;
        RetryAt = 0;
    }

    // Skip isolated bad frames. Sustained failures restore the stock HUD,
    // but never require a new InGameUI instance to resume publication.
    public bool Retry(float now)
    {
        if (!Recovering) failedSince = now;
        backoff = Math.Min(1f, backoff == 0 ? .05f : backoff * 2);
        RetryAt = now + backoff;
        return blockedSince >= 0 || now - failedSince >= Timeout;
    }

    public void Blank()
    {
        blockedSince = -1;
        File.WriteAllText(blank, "");
    }
}
