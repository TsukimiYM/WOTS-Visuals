#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <d3d11.h>
#include "IUnityGraphics.h"
#include "IUnityGraphicsD3D11.h"

namespace {
enum Status { MissingBegin, MissingEnd, Ok, Unsupported, CreationFailed,
              TimedOut, QueryFailed, Disjoint, Invalid, DeviceChanged, BadSequence };
SRWLOCK gate = SRWLOCK_INIT;
struct Guard {
    Guard() { AcquireSRWLockExclusive(&gate); }
    ~Guard() { ReleaseSRWLockExclusive(&gate); }
};
IUnityInterfaces* unity;
IUnityGraphics* graphics;
ID3D11DeviceContext* context;
ID3D11Query *interval, *start, *finish;
bool active;
int token;
Status status;
double milliseconds;

template<class T> void Drop(T*& obj) {
    if (obj) obj->Release();
    obj = nullptr;
}

// Only the Unity rendering callback touches the immediate context.
// Device shutdown only releases references, never submits work.
void ReleaseObjects() {
    active = false;
    Drop(interval); Drop(start); Drop(finish); Drop(context);
}
void UNITY_INTERFACE_API OnDevice(UnityGfxDeviceEventType eventType) {
    if (eventType == kUnityGfxDeviceEventBeforeReset || eventType == kUnityGfxDeviceEventShutdown) {
        Guard lock;
        ReleaseObjects();
        status = DeviceChanged;
    }
}
bool Prepare() {
    if (context) return true;
    status = Unsupported;
    if (!graphics || graphics->GetRenderer() != kUnityGfxRendererD3D11) return false;
    auto api = unity->Get<IUnityGraphicsD3D11>();
    auto device = api ? api->GetDevice() : nullptr;
    if (!device) return false;
    D3D11_QUERY_DESC d = { D3D11_QUERY_TIMESTAMP_DISJOINT, 0 };
    D3D11_QUERY_DESC t = { D3D11_QUERY_TIMESTAMP, 0 };
    device->GetImmediateContext(&context);
    if (!context || FAILED(device->CreateQuery(&d, &interval)) ||
        FAILED(device->CreateQuery(&t, &start)) || FAILED(device->CreateQuery(&t, &finish))) {
        ReleaseObjects();
        status = CreationFailed;
        return false;
    }
    return true;
}
template<class T> bool Fetch(ID3D11Query* query, T& value, ULONGLONG deadline) {
    for (;;) {
        HRESULT hr = context->GetData(query, &value, sizeof(T), D3D11_ASYNC_GETDATA_DONOTFLUSH);
        if (hr == S_OK) return true;
        if (hr != S_FALSE) { status = QueryFailed; return false; }
        if (GetTickCount64() >= deadline) { status = TimedOut; return false; }
        SwitchToThread();
    }
}
void Finish() {
    context->End(finish);
    context->End(interval);
    active = false;
    context->Flush();
    const auto deadline = GetTickCount64() + 2000;
    D3D11_QUERY_DATA_TIMESTAMP_DISJOINT info = {};
    UINT64 a = 0, b = 0;
    if (!Fetch(interval, info, deadline) || !Fetch(start, a, deadline) || !Fetch(finish, b, deadline)) {
        ReleaseObjects();
        return;
    }
    if (info.Disjoint) { status = Disjoint; return; }
    if (!info.Frequency || b <= a) { status = Invalid; return; }
    milliseconds = double(b - a) * 1000.0 / double(info.Frequency);
    status = Ok;
}
void UNITY_INTERFACE_API Render(int id) {
    Guard lock;
    if (!token || (id & ~1) != token) return;
    if (id == token) {
        if (status != MissingBegin) { status = BadSequence; return; }
        // Close an abandoned sample before recycling the queries.
        if (active) { context->End(interval); active = false; }
        if (!Prepare()) return;
        context->Begin(interval);
        context->End(start);
        active = true;
        status = MissingEnd;
    } else if (status == MissingEnd && active) {
        Finish();
    } else if (status == Ok || status == MissingBegin) {
        status = BadSequence;
    }
}
}

void UNITY_INTERFACE_EXPORT UNITY_INTERFACE_API UnityPluginLoad(IUnityInterfaces* api) {
    unity = api;
    graphics = api->Get<IUnityGraphics>();
    if (graphics) graphics->RegisterDeviceEventCallback(OnDevice);
}
void UNITY_INTERFACE_EXPORT UNITY_INTERFACE_API UnityPluginUnload() {
    if (graphics) graphics->UnregisterDeviceEventCallback(OnDevice);
    Guard lock;
    ReleaseObjects();
    graphics = nullptr;
    unity = nullptr;
    token = 0;
}

extern "C" UNITY_INTERFACE_EXPORT UnityRenderingEvent UNITY_INTERFACE_API NavalRenderEvent() {
    return Render;
}
extern "C" UNITY_INTERFACE_EXPORT int UNITY_INTERFACE_API NavalReserve() {
    Guard lock;
    token = token >= 0x7ffffffe ? 2 : token + 2;
    status = MissingBegin;
    return token;
}
extern "C" UNITY_INTERFACE_EXPORT int UNITY_INTERFACE_API NavalRead(int expected, double* result) {
    Guard lock;
    if (!result || !token || expected != token) return BadSequence;
    *result = status == Ok ? milliseconds : 0;
    return status;
}
