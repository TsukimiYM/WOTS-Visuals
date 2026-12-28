# NavalGpuTimer

Offline editor QA only. Run build.cmd with VS 18 Community and the local Unity 5.6.6f2
headers. The DLL goes to QAUnity/Assets/Plugins/x86_64. Copy NavalGpuTimer.cs
into QAUnity/Assets/Editor. Use the x64 Unity Editor with D3D11 enabled.
Keep both files out of the shipped mod. Close the editor before rebuilding.

With the camera target active for the readback, take one sample at a time.

    NavalGpuTimer.Begin();
    camera.Render();
    NavalGpuTimer.End();
    RenderTexture.active = camera.targetTexture;
    probe.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
    double ms;
    if (NavalGpuTimer.TryRead(out ms)) samples.Add(ms);
    else Debug.LogWarning(NavalGpuTimer.Status);

Restore the caller's active render target afterward. Alternatively pass a
CommandBuffer to Begin and End. Record fresh events for each sample and
execute each marker exactly once, in order, before the readback. Begin reserves
a new token and invalidates previous samples. TryRead consumes the sample.

All D3D11 commands run on the render thread. End flushes the immediate context
and waits up to two seconds for GPU query completion. Collect CPU timings
separately. The result measures elapsed GPU timestamp time between markers,
including possible idle gaps. Use identical markers and warm-up in both runs.
Discard failures (NaN), report rejected counts, and never replace them with zero.
Missing markers, device loss, disjoint frequency, invalid timestamps and failed
queries invalidate the sample. TryRead does not wait for unexecuted callbacks.
