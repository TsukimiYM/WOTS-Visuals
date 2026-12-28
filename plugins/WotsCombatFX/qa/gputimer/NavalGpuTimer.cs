using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

// Editor-only, one outstanding sample. Record fresh markers for each measurement.
public static class NavalGpuTimer
{
    const string Native = "NavalGpuTimer";
    [DllImport(Native)] static extern IntPtr NavalRenderEvent();
    [DllImport(Native)] static extern int NavalReserve();
    [DllImport(Native)] static extern int NavalRead(int token, out double ms);

    static readonly string[] Reasons = {
        "missing begin", "missing end", "ok", "D3D11 unavailable",
        "query creation failed", "query timeout", "query failed",
        "disjoint", "invalid timestamps", "device changed", "invalid event sequence"
    };
    static IntPtr callback;
    static int token;
    static string status = "no sample";
    public static string Status { get { return status; } }

    static void Issue(CommandBuffer commands, int id)
    {
        if (commands == null) GL.IssuePluginEvent(callback, id);
        else commands.IssuePluginEvent(callback, id);
    }

    public static void Begin() { Begin(null); }
    public static void Begin(CommandBuffer commands)
    {
        if (callback == IntPtr.Zero) callback = NavalRenderEvent();
        token = NavalReserve();
        status = "pending";
        Issue(commands, token);
    }

    public static void End() { End(null); }
    public static void End(CommandBuffer commands)
    {
        if (token == 0) throw new InvalidOperationException("Call Begin first");
        Issue(commands, token + 1);
    }

    // Call once, after a synchronous ReadPixels ordered after the End marker.
    public static bool TryRead(out double ms)
    {
        ms = double.NaN;
        if (token == 0) { status = "no sample"; return false; }
        double value;
        int code = NavalRead(token, out value);
        token = 0;
        status = code >= 0 && code < Reasons.Length ? Reasons[code] : "unknown";
        if (code != 2) return false;
        ms = value;
        return true;
    }
}
