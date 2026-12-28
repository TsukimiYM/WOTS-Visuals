#include <windows.h>
#include <dxgi1_4.h>
#include <stdint.h>
#pragma comment(lib,"dxgi.lib")
// Public DXGI API, current process only; accumulate LOCAL + NON_LOCAL segment groups on the adapter actively used by this Unity process.
extern "C" __declspec(dllexport) int LayerMemory(uint64_t* out) {
  if(!out)return -1;out[0]=out[1]=out[2]=0;
  IDXGIFactory1* factory=0;if(FAILED(CreateDXGIFactory1(__uuidof(IDXGIFactory1),(void**)&factory)))return -2;
  int n=0;for(UINT i=0;;i++){IDXGIAdapter1* base=0;if(factory->EnumAdapters1(i,&base)==DXGI_ERROR_NOT_FOUND)break;
    if(!base)continue;IDXGIAdapter3* a=0;
    if(SUCCEEDED(base->QueryInterface(__uuidof(IDXGIAdapter3),(void**)&a))){
      DXGI_QUERY_VIDEO_MEMORY_INFO loc={},nonloc={};
      if(SUCCEEDED(a->QueryVideoMemoryInfo(0,DXGI_MEMORY_SEGMENT_GROUP_LOCAL,&loc))&&SUCCEEDED(a->QueryVideoMemoryInfo(0,DXGI_MEMORY_SEGMENT_GROUP_NON_LOCAL,&nonloc))){
        if(loc.CurrentUsage>out[0]){out[0]=loc.CurrentUsage;out[1]=nonloc.CurrentUsage;out[2]=loc.Budget;}n++;
      }a->Release();
    }base->Release();
  }factory->Release();return n;
}