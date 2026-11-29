// Model signs (ETS2 Utilities 0.16): the Destination display mod's LED sign accessories (128x32, 144x19,
// 160x24) each read one texel per LED from a plain texture, one marker row taller (128x33, 144x20, 160x25).
// The game loads a mod's texture once, so the plugin rewrites it on the graphics card from shared memory
// (Local\Ets2uSigns, written by the app's LiveDisplay), and the signs change at once.
//
// DirectX 11: two entries in d3d11/dxgi's shared vtables (found through a throwaway device) are patched:
//   ID3D11Device::CreateTexture2D  spots our textures by size (the game creates them empty, so the marker
//                                  row is only checked when pixels are passed in) and keeps a reference
//   IDXGISwapChain::Present(1)      on the render thread, copies new pixels in with UpdateSubresource
// OpenGL: no hooks. In the SDK's frame event, if a GL context is current there and no DirectX 11 frame has
//   been presented (the GL renderer loads d3d11.dll too), it scans texture
//   names for our sizes and uploads with glTex(ture)SubImage2D. (Not yet tried in the game.)
// Vulkan: not covered: a plugin loads after the game has set Vulkan up; it would need a Vulkan layer.
// Off while TruckersMP is loaded.

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <d3d11.h>
#include <dxgi1_2.h>
#include <GL/gl.h>

#include <cstdarg>
#include <cstdint>
#include <cstdio>
#include <cstring>

#include "scssdk_telemetry.h"
#include "ets2u_signs.h"

// ---- shared memory (same layout as SharedFrames.cs) ----

static const uint32_t kMagic = 0x314C5345; // "ESL1"
static const int kMaxPixels = 6000;
static const int kSlots = 3;

struct Slot
{
    volatile uint32_t w, h, tex_w, tex_h;
    volatile uint32_t seq, uploaded_seq, caught, uploads, format, errors;
    uint32_t reserved[6];
    uint32_t pixels[kMaxPixels]; // 0xAARRGGBB = bytes B,G,R,A
};

struct SignsShared
{
    volatile uint32_t magic, size, backend, presents, frame_events, gl_scans, flags;
    uint32_t reserved[9];
    Slot slots[kSlots];
};

enum { kBackendNone = 0, kBackendDx11 = 1, kBackendGl = 2 };
enum { kFlagDx11Hooked = 1, kFlagGlContext = 2, kFlagVulkan = 4 };

struct Size { UINT w, h; };
static const Size kSizes[kSlots] = { { 128, 32 }, { 144, 19 }, { 160, 24 } };

// Marker row (row h of the texture), as BGRA bytes in memory: must match SignMod.Marker.
static const uint32_t kMarker[3] = { 0xFF125A3C, 0xFF3C5A12, 0xFFA5C3E1 };

static HANDLE g_mapping;
static SignsShared *g_shared;
static scs_log_t g_log;
static SRWLOCK g_lock = SRWLOCK_INIT;

static void logf(const char *format, ...)
{
    if (!g_log) return;
    char text[512] = "ets2u signs: ";
    va_list args;
    va_start(args, format);
    vsnprintf(text + 13, sizeof(text) - 13, format, args);
    va_end(args);
    g_log(SCS_LOG_TYPE_message, text);
}

static bool open_memory()
{
    // ETS2U_SIGNS_MAP_NAME lets a test host use its own memory.
    wchar_t name[128];
    const DWORD n = GetEnvironmentVariableW(L"ETS2U_SIGNS_MAP_NAME", name, 128);
    g_mapping = CreateFileMappingW(INVALID_HANDLE_VALUE, nullptr, PAGE_READWRITE, 0, sizeof(SignsShared),
                                   n > 0 && n < 128 ? name : L"Local\\Ets2uSigns");
    if (!g_mapping) return false;
    const bool existed = GetLastError() == ERROR_ALREADY_EXISTS;
    g_shared = static_cast<SignsShared *>(MapViewOfFile(g_mapping, FILE_MAP_ALL_ACCESS, 0, 0, sizeof(SignsShared)));
    if (!g_shared) return false;
    if (!existed || g_shared->magic != kMagic)
    {
        memset(g_shared, 0, sizeof(SignsShared));
        g_shared->magic = kMagic;
        g_shared->size = sizeof(SignsShared);
    }
    g_shared->backend = kBackendNone;
    g_shared->presents = g_shared->frame_events = g_shared->gl_scans = g_shared->flags = 0;
    for (int i = 0; i < kSlots; i++)
    {
        Slot &s = g_shared->slots[i];
        s.w = kSizes[i].w; s.h = kSizes[i].h; s.tex_w = kSizes[i].w; s.tex_h = kSizes[i].h + 1;
        s.uploaded_seq = 0; s.caught = 0; s.uploads = 0; s.format = 0; s.errors = 0;
    }
    return true;
}

static int slot_for(UINT w, UINT h)
{
    for (int i = 0; i < kSlots; i++)
        if (kSizes[i].w == w && kSizes[i].h + 1 == h) return i;
    return -1;
}

// Pixels of slot i, R and B swapped if the texture is RGBA. Returns false if there is nothing new.
static bool take_pixels(int i, uint32_t *out, bool rgba, uint32_t *seq_out)
{
    Slot &s = g_shared->slots[i];
    const uint32_t seq = s.seq;
    if (seq == 0) return false;
    MemoryBarrier();
    const UINT n = kSizes[i].w * kSizes[i].h;
    memcpy(out, s.pixels, n * 4);
    if (rgba)
        for (UINT k = 0; k < n; k++)
        {
            const uint32_t p = out[k];
            out[k] = (p & 0xFF00FF00) | ((p >> 16) & 0xFF) | ((p & 0xFF) << 16);
        }
    *seq_out = seq;
    return true;
}

static uint32_t g_scratch[kMaxPixels];

// ---- DirectX 11 ----

typedef HRESULT(STDMETHODCALLTYPE *CreateTexture2D_t)(ID3D11Device *, const D3D11_TEXTURE2D_DESC *, const D3D11_SUBRESOURCE_DATA *, ID3D11Texture2D **);
typedef HRESULT(STDMETHODCALLTYPE *Present_t)(IDXGISwapChain *, UINT, UINT);
typedef HRESULT(STDMETHODCALLTYPE *Present1_t)(IDXGISwapChain1 *, UINT, UINT, const DXGI_PRESENT_PARAMETERS *);

static CreateTexture2D_t g_create_texture;
static Present_t g_present;
static Present1_t g_present1;
static void **g_device_vtable, **g_swap_vtable;

struct DxSlot { ID3D11Texture2D *texture; bool rgba; uint32_t seq; };
static DxSlot g_dx[kSlots];

static bool rgba_format(DXGI_FORMAT f)
{
    return f == DXGI_FORMAT_R8G8B8A8_UNORM || f == DXGI_FORMAT_R8G8B8A8_UNORM_SRGB || f == DXGI_FORMAT_R8G8B8A8_TYPELESS;
}
static bool four_byte_format(DXGI_FORMAT f)
{
    return rgba_format(f) || f == DXGI_FORMAT_B8G8R8A8_UNORM || f == DXGI_FORMAT_B8G8R8A8_UNORM_SRGB ||
           f == DXGI_FORMAT_B8G8R8A8_TYPELESS || f == DXGI_FORMAT_B8G8R8X8_UNORM || f == DXGI_FORMAT_B8G8R8X8_UNORM_SRGB;
}

static HRESULT STDMETHODCALLTYPE hook_create_texture(ID3D11Device *device, const D3D11_TEXTURE2D_DESC *desc,
                                                      const D3D11_SUBRESOURCE_DATA *init, ID3D11Texture2D **out)
{
    const int slot = desc ? slot_for(desc->Width, desc->Height) : -1;
    if (slot < 0 || !out) return g_create_texture(device, desc, init, out);

    // Our size. Check the marker row if the game passed the pixels in.
    bool marker = false;
    if (init && init[0].pSysMem && four_byte_format(desc->Format))
    {
        const uint32_t *row = reinterpret_cast<const uint32_t *>(static_cast<const uint8_t *>(init[0].pSysMem) + init[0].SysMemPitch * kSizes[slot].h);
        uint32_t m[3];
        for (int k = 0; k < 3; k++)
            m[k] = rgba_format(desc->Format) ? (row[k] & 0xFF00FF00) | ((row[k] >> 16) & 0xFF) | ((row[k] & 0xFF) << 16) : row[k];
        marker = m[0] == kMarker[0] && m[1] == kMarker[1] && m[2] == kMarker[2];
    }
    logf("texture %ux%u: format %u, usage %u, bind 0x%x, cpu 0x%x, misc 0x%x, mips %u, array %u, pixels %s, marker %s, thread %lu",
         desc->Width, desc->Height, desc->Format, desc->Usage, desc->BindFlags, desc->CPUAccessFlags, desc->MiscFlags,
         desc->MipLevels, desc->ArraySize, init ? "given" : "none", marker ? "found" : "no", GetCurrentThreadId());

    // Only a texture the game draws with: not a staging copy, and with the marker whenever we can see the pixels.
    if (!four_byte_format(desc->Format) || (init && !marker) || desc->Usage == D3D11_USAGE_STAGING ||
        !(desc->BindFlags & D3D11_BIND_SHADER_RESOURCE))
        return g_create_texture(device, desc, init, out);

    D3D11_TEXTURE2D_DESC d = *desc;
    if (d.Usage == D3D11_USAGE_IMMUTABLE) d.Usage = D3D11_USAGE_DEFAULT;
    const HRESULT hr = g_create_texture(device, &d, init, out);
    if (FAILED(hr))
    {
        logf("texture %ux%u: creating it as DEFAULT failed (0x%08lx), leaving it to the game", desc->Width, desc->Height, hr);
        g_shared->slots[slot].errors++;
        return g_create_texture(device, desc, init, out);
    }
    AcquireSRWLockExclusive(&g_lock);
    if (g_dx[slot].texture) g_dx[slot].texture->Release();
    g_dx[slot].texture = *out;
    g_dx[slot].texture->AddRef();
    g_dx[slot].rgba = rgba_format(desc->Format);
    g_dx[slot].seq = 0; // upload the current picture again
    ReleaseSRWLockExclusive(&g_lock);
    g_shared->slots[slot].caught++;
    g_shared->slots[slot].format = desc->Format;
    logf("texture %ux%u: caught for slot %d", desc->Width, desc->Height, slot);
    return hr;
}

static void dx_upload(IDXGISwapChain *swap)
{
    g_shared->backend = kBackendDx11;
    g_shared->presents++;
    AcquireSRWLockExclusive(&g_lock);
    for (int i = 0; i < kSlots; i++)
    {
        DxSlot &s = g_dx[i];
        if (!s.texture || g_shared->slots[i].seq == s.seq) continue;
        uint32_t seq;
        if (!take_pixels(i, g_scratch, s.rgba, &seq)) continue;
        ID3D11Device *device = nullptr;
        s.texture->GetDevice(&device);
        if (!device) continue;
        ID3D11DeviceContext *context = nullptr;
        device->GetImmediateContext(&context);
        if (context)
        {
            const D3D11_BOX box = { 0, 0, 0, kSizes[i].w, kSizes[i].h, 1 };
            context->UpdateSubresource(s.texture, 0, &box, g_scratch, kSizes[i].w * 4, 0);
            context->Release();
            s.seq = seq;
            g_shared->slots[i].uploaded_seq = seq;
            if (g_shared->slots[i].uploads++ == 0) logf("slot %d: first upload (render thread %lu)", i, GetCurrentThreadId());
        }
        device->Release();
    }
    ReleaseSRWLockExclusive(&g_lock);
    (void)swap;
}

static HRESULT STDMETHODCALLTYPE hook_present(IDXGISwapChain *swap, UINT sync, UINT flags)
{
    dx_upload(swap);
    return g_present(swap, sync, flags);
}

static HRESULT STDMETHODCALLTYPE hook_present1(IDXGISwapChain1 *swap, UINT sync, UINT flags, const DXGI_PRESENT_PARAMETERS *params)
{
    dx_upload(swap);
    return g_present1(swap, sync, flags, params);
}

static void *patch(void **vtable, int index, void *hook)
{
    DWORD old;
    if (!VirtualProtect(&vtable[index], sizeof(void *), PAGE_EXECUTE_READWRITE, &old)) return nullptr;
    void *original = vtable[index];
    vtable[index] = hook;
    VirtualProtect(&vtable[index], sizeof(void *), old, &old);
    return original;
}

static bool hook_dx11()
{
    if (!GetModuleHandleW(L"d3d11.dll"))
    {
        logf("d3d11.dll not loaded: not the DirectX 11 renderer");
        return false;
    }
    WNDCLASSW wc = {};
    wc.lpfnWndProc = DefWindowProcW;
    wc.hInstance = GetModuleHandleW(nullptr);
    wc.lpszClassName = L"ets2u_signlab_dummy";
    RegisterClassW(&wc);
    HWND window = CreateWindowW(wc.lpszClassName, L"", WS_OVERLAPPEDWINDOW, 0, 0, 64, 64, nullptr, nullptr, wc.hInstance, nullptr);

    DXGI_SWAP_CHAIN_DESC sd = {};
    sd.BufferCount = 1;
    sd.BufferDesc.Width = 64;
    sd.BufferDesc.Height = 64;
    sd.BufferDesc.Format = DXGI_FORMAT_R8G8B8A8_UNORM;
    sd.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
    sd.OutputWindow = window;
    sd.SampleDesc.Count = 1;
    sd.Windowed = TRUE;
    sd.SwapEffect = DXGI_SWAP_EFFECT_DISCARD;

    ID3D11Device *device = nullptr;
    ID3D11DeviceContext *context = nullptr;
    IDXGISwapChain *swap = nullptr;
    const HRESULT hr = D3D11CreateDeviceAndSwapChain(nullptr, D3D_DRIVER_TYPE_HARDWARE, nullptr, 0, nullptr, 0,
                                                     D3D11_SDK_VERSION, &sd, &swap, &device, nullptr, &context);
    bool ok = false;
    if (SUCCEEDED(hr))
    {
        g_device_vtable = *reinterpret_cast<void ***>(device);
        g_swap_vtable = *reinterpret_cast<void ***>(swap);
        g_create_texture = static_cast<CreateTexture2D_t>(patch(g_device_vtable, 5, reinterpret_cast<void *>(hook_create_texture)));
        g_present = static_cast<Present_t>(patch(g_swap_vtable, 8, reinterpret_cast<void *>(hook_present)));
        IDXGISwapChain1 *swap1 = nullptr;
        if (SUCCEEDED(swap->QueryInterface(__uuidof(IDXGISwapChain1), reinterpret_cast<void **>(&swap1))))
        {
            g_present1 = static_cast<Present1_t>(patch(g_swap_vtable, 22, reinterpret_cast<void *>(hook_present1)));
            swap1->Release();
        }
        ok = g_create_texture && g_present;
        logf("DirectX 11 hooks %s (CreateTexture2D, Present%s)", ok ? "on" : "FAILED", g_present1 ? ", Present1" : "");
    }
    else
        logf("throwaway DirectX 11 device failed (0x%08lx)", hr);
    if (context) context->Release();
    if (swap) swap->Release();
    if (device) device->Release();
    DestroyWindow(window);
    UnregisterClassW(wc.lpszClassName, wc.hInstance);
    if (ok) g_shared->flags |= kFlagDx11Hooked;
    return ok;
}

static void unhook_dx11()
{
    if (g_create_texture) patch(g_device_vtable, 5, reinterpret_cast<void *>(g_create_texture));
    if (g_present) patch(g_swap_vtable, 8, reinterpret_cast<void *>(g_present));
    if (g_present1) patch(g_swap_vtable, 22, reinterpret_cast<void *>(g_present1));
    g_create_texture = nullptr; g_present = nullptr; g_present1 = nullptr;
    for (DxSlot &s : g_dx)
        if (s.texture) { s.texture->Release(); s.texture = nullptr; }
}

// ---- OpenGL (no hooks: runs in the SDK frame event, if that thread has the game's GL context) ----

#define GL_TEXTURE_WIDTH 0x1000
#define GL_TEXTURE_HEIGHT 0x1001
#define GL_TEXTURE_INTERNAL_FORMAT 0x1003
#define GL_BGRA 0x80E1
#define GL_PIXEL_UNPACK_BUFFER 0x88EC
#define GL_PIXEL_UNPACK_BUFFER_BINDING 0x88EF
#define GL_UNPACK_ROW_LENGTH 0x0CF2
#define GL_UNPACK_SKIP_ROWS 0x0CF3
#define GL_UNPACK_SKIP_PIXELS 0x0CF4
#define GL_UNPACK_ALIGNMENT 0x0CF5
#define GL_TEXTURE_BINDING_2D 0x8069

typedef void(APIENTRY *glGetTextureLevelParameteriv_t)(GLuint, GLint, GLenum, GLint *);
typedef void(APIENTRY *glTextureSubImage2D_t)(GLuint, GLint, GLint, GLint, GLsizei, GLsizei, GLenum, GLenum, const void *);
typedef void(APIENTRY *glGetTextureSubImage_t)(GLuint, GLint, GLint, GLint, GLint, GLsizei, GLsizei, GLsizei, GLenum, GLenum, GLsizei, void *);
typedef void(APIENTRY *glBindBuffer_t)(GLenum, GLuint);

static glGetTextureLevelParameteriv_t gl_get_level;
static glTextureSubImage2D_t gl_texture_sub_image;
static glGetTextureSubImage_t gl_get_sub_image;
static glBindBuffer_t gl_bind_buffer;
static bool g_gl_ready, g_gl_logged;
static GLuint g_gl[kSlots];
static uint32_t g_gl_seq[kSlots];
static GLuint g_gl_next = 1;
static const GLuint kGlScanEnd = 200000, kGlScanPerFrame = 4000;

static void gl_size(GLuint name, GLint *w, GLint *h)
{
    *w = *h = 0;
    if (gl_get_level)
    {
        gl_get_level(name, 0, GL_TEXTURE_WIDTH, w);
        gl_get_level(name, 0, GL_TEXTURE_HEIGHT, h);
        glGetError(); // a name that isn't a 2D texture just fails
        return;
    }
    GLint old;
    glGetIntegerv(GL_TEXTURE_BINDING_2D, &old);
    glBindTexture(GL_TEXTURE_2D, name);
    if (glGetError() == GL_NO_ERROR)
    {
        glGetTexLevelParameteriv(GL_TEXTURE_2D, 0, GL_TEXTURE_WIDTH, w);
        glGetTexLevelParameteriv(GL_TEXTURE_2D, 0, GL_TEXTURE_HEIGHT, h);
    }
    glBindTexture(GL_TEXTURE_2D, old);
    glGetError();
}

static bool gl_marker(GLuint name, int slot)
{
    if (!gl_get_sub_image) return true; // can't read it back: trust the size
    uint32_t m[3] = {};
    gl_get_sub_image(name, 0, 0, kSizes[slot].h, 0, 3, 1, 1, GL_BGRA, GL_UNSIGNED_BYTE, sizeof(m), m);
    if (glGetError() != GL_NO_ERROR) return true;
    return m[0] == kMarker[0] && m[1] == kMarker[1] && m[2] == kMarker[2];
}

static void gl_frame()
{
    if (!wglGetCurrentContext()) return;
    if (!g_gl_ready)
    {
        g_gl_ready = true;
        gl_get_level = reinterpret_cast<glGetTextureLevelParameteriv_t>(wglGetProcAddress("glGetTextureLevelParameteriv"));
        gl_texture_sub_image = reinterpret_cast<glTextureSubImage2D_t>(wglGetProcAddress("glTextureSubImage2D"));
        gl_get_sub_image = reinterpret_cast<glGetTextureSubImage_t>(wglGetProcAddress("glGetTextureSubImage"));
        gl_bind_buffer = reinterpret_cast<glBindBuffer_t>(wglGetProcAddress("glBindBuffer"));
        g_shared->flags |= kFlagGlContext;
        logf("GL context current in frame events (thread %lu), version %s, DSA %s", GetCurrentThreadId(),
             reinterpret_cast<const char *>(glGetString(GL_VERSION)), gl_texture_sub_image ? "yes" : "no");
    }
    if (g_shared->backend == kBackendDx11) return;
    g_shared->backend = kBackendGl;

    // Look for missing textures a few thousand names per frame.
    bool missing = false;
    for (int i = 0; i < kSlots; i++) missing |= g_gl[i] == 0;
    if (missing)
    {
        const GLuint end = g_gl_next + kGlScanPerFrame;
        for (GLuint name = g_gl_next; name < end; name++)
        {
            if (!glIsTexture(name)) continue;
            GLint w, h;
            gl_size(name, &w, &h);
            const int slot = slot_for(UINT(w), UINT(h));
            if (slot < 0 || g_gl[slot]) continue;
            const bool marker = gl_marker(name, slot);
            logf("GL texture %u is %dx%d, marker %s", name, w, h, marker ? "found" : "no");
            if (!marker) continue;
            g_gl[slot] = name;
            g_gl_seq[slot] = 0;
            g_shared->slots[slot].caught++;
        }
        g_gl_next = end >= kGlScanEnd ? 1 : end;
        if (g_gl_next == 1) g_shared->gl_scans++;
    }

    for (int i = 0; i < kSlots; i++)
    {
        if (!g_gl[i] || g_shared->slots[i].seq == g_gl_seq[i]) continue;
        if (!glIsTexture(g_gl[i])) { logf("GL texture %u gone", g_gl[i]); g_gl[i] = 0; continue; }
        uint32_t seq;
        if (!take_pixels(i, g_scratch, false, &seq)) continue;
        GLint pbo = 0, align, row, skip_r, skip_p;
        if (gl_bind_buffer) { glGetIntegerv(GL_PIXEL_UNPACK_BUFFER_BINDING, &pbo); if (pbo) gl_bind_buffer(GL_PIXEL_UNPACK_BUFFER, 0); }
        glGetIntegerv(GL_UNPACK_ALIGNMENT, &align); glGetIntegerv(GL_UNPACK_ROW_LENGTH, &row);
        glGetIntegerv(GL_UNPACK_SKIP_ROWS, &skip_r); glGetIntegerv(GL_UNPACK_SKIP_PIXELS, &skip_p);
        glPixelStorei(GL_UNPACK_ALIGNMENT, 4); glPixelStorei(GL_UNPACK_ROW_LENGTH, 0);
        glPixelStorei(GL_UNPACK_SKIP_ROWS, 0); glPixelStorei(GL_UNPACK_SKIP_PIXELS, 0);
        if (gl_texture_sub_image)
            gl_texture_sub_image(g_gl[i], 0, 0, 0, kSizes[i].w, kSizes[i].h, GL_BGRA, GL_UNSIGNED_BYTE, g_scratch);
        else
        {
            GLint old;
            glGetIntegerv(GL_TEXTURE_BINDING_2D, &old);
            glBindTexture(GL_TEXTURE_2D, g_gl[i]);
            glTexSubImage2D(GL_TEXTURE_2D, 0, 0, 0, kSizes[i].w, kSizes[i].h, GL_BGRA, GL_UNSIGNED_BYTE, g_scratch);
            glBindTexture(GL_TEXTURE_2D, old);
        }
        const GLenum error = glGetError();
        glPixelStorei(GL_UNPACK_ALIGNMENT, align); glPixelStorei(GL_UNPACK_ROW_LENGTH, row);
        glPixelStorei(GL_UNPACK_SKIP_ROWS, skip_r); glPixelStorei(GL_UNPACK_SKIP_PIXELS, skip_p);
        if (pbo) gl_bind_buffer(GL_PIXEL_UNPACK_BUFFER, pbo);
        if (error != GL_NO_ERROR)
        {
            if (g_shared->slots[i].errors++ == 0) logf("slot %d: GL upload error 0x%x", i, error);
            continue;
        }
        g_gl_seq[i] = seq;
        g_shared->slots[i].uploaded_seq = seq;
        if (g_shared->slots[i].uploads++ == 0) logf("slot %d: first GL upload", i);
    }
}

// ---- entry points ----

static bool g_frame_logged;

void signs_init(scs_log_t log)
{
    g_log = log;
    if (GetModuleHandleW(L"core_ets2mp.dll") || GetModuleHandleW(L"core_atsmp.dll"))
    {
        logf("off: TruckersMP is loaded");
        return;
    }
    if (!open_memory()) { logf("no shared memory"); return; }
    const bool d3d11 = GetModuleHandleW(L"d3d11.dll") != nullptr;
    const bool vk = GetModuleHandleW(L"vulkan-1.dll") != nullptr;
    if (vk) g_shared->flags |= kFlagVulkan;
    if (d3d11) hook_dx11();
    else if (vk) logf("Vulkan renderer: model signs can't change live with it (DirectX 11 can)");
}

void signs_frame()
{
    if (!g_shared) return;
    g_shared->frame_events++;
    const bool gl = wglGetCurrentContext() != nullptr;
    if (!g_frame_logged)
    {
        g_frame_logged = true;
        logf("frame event on thread %lu, GL context %s, DirectX 11 hooks %s", GetCurrentThreadId(), gl ? "current" : "none",
             g_create_texture ? "on" : "off");
    }
    // Go by what draws, not by what's loaded: with the OpenGL renderer the game loads d3d11.dll too
    // (seen on 1.62), so the DirectX 11 hooks go on but Present never runs.
    if (gl && g_shared->presents == 0) gl_frame();
}

void signs_shutdown()
{
    unhook_dx11();
    if (g_shared) UnmapViewOfFile(g_shared);
    if (g_mapping) CloseHandle(g_mapping);
    g_shared = nullptr;
    g_mapping = nullptr;
    g_log = nullptr;
    g_frame_logged = false;
}
