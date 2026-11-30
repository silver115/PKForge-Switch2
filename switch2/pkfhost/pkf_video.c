// The screen and input. On the GPU, Skia draws through OpenGL ES 3 on EGL (OunceVK) into the default window and
// the app swaps; on the CPU, Skia draws into the app's own buffer and each frame is copied into a linear
// framebuffer on that window (libounce: "[Switch 2] only linear mode is available"). Input comes from HID.
#include <EGL/egl.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "pkf_host.h"

static Framebuffer g_fb;
static EGLDisplay g_display = EGL_NO_DISPLAY;
static EGLContext g_context = EGL_NO_CONTEXT;
static EGLSurface g_surface = EGL_NO_SURFACE;
static bool g_gpu;
static PadState g_pad;
static s32 g_width, g_height;
static s32 g_raw_max_x, g_raw_max_y;
static bool g_open;

static void gpu_exit(void) {
    if (g_display == EGL_NO_DISPLAY) return;
    eglMakeCurrent(g_display, EGL_NO_SURFACE, EGL_NO_SURFACE, EGL_NO_CONTEXT);
    if (g_context != EGL_NO_CONTEXT) eglDestroyContext(g_display, g_context);
    if (g_surface != EGL_NO_SURFACE) eglDestroySurface(g_display, g_surface);
    eglTerminate(g_display);
    g_display = EGL_NO_DISPLAY;
    g_context = EGL_NO_CONTEXT;
    g_surface = EGL_NO_SURFACE;
}

// An ES 3 context current on the calling thread, made as KaiReader's gfx_gl_switch.c makes one, plus the 8-bit
// stencil Skia's path drawing needs. On failure it frees what it made and names the failing call in why.
// try_gpu 2 fails on purpose right after the window surface exists, to test that the framebuffer can take the
// window back (the app's gpu-fail file).
static bool gpu_init(s32 width, s32 height, s32 try_gpu, char* why, s32 why_len) {
    // Zink compiles each shader the first time it is used; Mesa keeps them here for the next launches.
    setenv("MESA_SHADER_CACHE_DIR", "sdmc:/switch/PKForge/cache/mesa", 1);
    Result rc = nwindowSetDimensions(nwindowGetDefault(), (u32)width, (u32)height);
    if (R_FAILED(rc)) {
        snprintf(why, why_len, "nwindowSetDimensions 0x%x", rc);
        return false;
    }
    const char* failed = NULL;
    const EGLint config_attributes[] = {
        EGL_RENDERABLE_TYPE, EGL_OPENGL_ES3_BIT,
        EGL_RED_SIZE, 8, EGL_GREEN_SIZE, 8, EGL_BLUE_SIZE, 8, EGL_ALPHA_SIZE, 8,
        EGL_STENCIL_SIZE, 8,
        EGL_NONE,
    };
    const EGLint context_attributes[] = { EGL_CONTEXT_MAJOR_VERSION, 3, EGL_NONE };
    EGLConfig config;
    EGLint count = 0;
    g_display = eglGetDisplay(EGL_DEFAULT_DISPLAY);
    if (g_display == EGL_NO_DISPLAY || !eglInitialize(g_display, NULL, NULL))
        failed = "eglInitialize";
    else if (!eglBindAPI(EGL_OPENGL_ES_API))
        failed = "eglBindAPI";
    else if (!eglChooseConfig(g_display, config_attributes, &config, 1, &count) || count == 0)
        failed = "eglChooseConfig";
    else if ((g_surface = eglCreateWindowSurface(g_display, config, nwindowGetDefault(), NULL)) == EGL_NO_SURFACE)
        failed = "eglCreateWindowSurface";
    else if (try_gpu == 2)
        failed = "forced after eglCreateWindowSurface";
    else if ((g_context = eglCreateContext(g_display, config, EGL_NO_CONTEXT, context_attributes)) == EGL_NO_CONTEXT)
        failed = "eglCreateContext";
    else if (!eglMakeCurrent(g_display, g_surface, g_surface, g_context))
        failed = "eglMakeCurrent";
    else if (!eglSwapInterval(g_display, 1))
        failed = "eglSwapInterval";
    if (!failed) return true;
    snprintf(why, why_len, "%s 0x%x", failed, (unsigned)eglGetError());
    gpu_exit();
    return false;
}

s64 pkf_video_init(s32 width, s32 height, s32 try_gpu, char* why, s32 why_len) {
    if (why && why_len > 0) why[0] = '\0';
    if (g_open) return g_gpu ? 1 : 0;
    g_gpu = try_gpu && gpu_init(width, height, try_gpu, why, why_len);
    if (!g_gpu) {
        Result rc = framebufferCreate(&g_fb, nwindowGetDefault(), (u32)width, (u32)height, PIXEL_FORMAT_RGBA_8888, 2);
        if (R_FAILED(rc)) return -(s64)rc;
        rc = framebufferMakeLinear(&g_fb);
        if (R_FAILED(rc)) {
            framebufferClose(&g_fb);
            return -(s64)rc;
        }
    }
    padConfigureInput(1, HidNpadStyleSet_NpadStandard);
    padInitializeDefault(&g_pad);
    hidInitializeTouchScreen();
    g_width = width;
    g_height = height;
    g_open = true;
    return g_gpu ? 1 : 0;
}

s64 pkf_gpu_swap(void) {
    if (!g_open || !g_gpu) return PKF_IO_FAILED;
    return eglSwapBuffers(g_display, g_surface) ? 0 : PKF_IO_FAILED;
}

// Time spent in each part of presenting, for the results file: waiting for a free buffer, copying, queueing.
static u64 g_present_ns[3], g_presents;

s64 pkf_present(const void* rgba, s32 stride) {
    if (!g_open || g_gpu) return PKF_IO_FAILED;
    u32 fb_stride = 0;
    u64 begin = armGetSystemTick();
    u8* dst = (u8*)framebufferBegin(&g_fb, &fb_stride);
    if (!dst) return PKF_IO_FAILED;
    u64 copy = armGetSystemTick();
    const u8* src = (const u8*)rgba;
    for (s32 y = 0; y < g_height; y++)
        memcpy(dst + (size_t)y * fb_stride, src + (size_t)y * stride, (size_t)g_width * 4);
    u64 end = armGetSystemTick();
    framebufferEnd(&g_fb);
    g_present_ns[0] += armTicksToNs(copy - begin);
    g_present_ns[1] += armTicksToNs(end - copy);
    g_present_ns[2] += armTicksToNs(armGetSystemTick() - end);
    g_presents++;
    return 0;
}

void pkf_present_times(u64* out) {
    for (int i = 0; i < 3; i++) out[i] = g_present_ns[i];
    out[3] = g_presents;
}

s64 pkf_poll(PkfInput* out) {
    memset(out, 0, sizeof *out);
    // Called every frame, as libnx needs: it handles HOME and suspension, and says when the app must close.
    out->applet_quit = !appletMainLoop();
    padUpdate(&g_pad);
    out->buttons_down = padGetButtonsDown(&g_pad);
    out->buttons_held = padGetButtons(&g_pad);
    out->quit = (out->buttons_down & HidNpadButton_Plus) != 0;
    HidAnalogStickState left = padGetStickPos(&g_pad, 0), right = padGetStickPos(&g_pad, 1);
    out->stick_lx = left.x;
    out->stick_ly = left.y;
    out->stick_rx = right.x;
    out->stick_ry = right.y;
    HidTouchScreenState touch = {0};
    if (hidGetTouchScreenStates(&touch, 1) && touch.count > 0) {
        u32 x = touch.touches[0].x, y = touch.touches[0].y;
        if ((s32)x > g_raw_max_x) g_raw_max_x = (s32)x;
        if ((s32)y > g_raw_max_y) g_raw_max_y = (s32)y;
        // libnx reports touch in 1280x720; shortcut: if the Switch 2 reports its native 1920x1080 instead,
        // raw_max_* shows it and this scale changes.
        out->touch_count = touch.count;
        out->raw_x = (s32)x;
        out->raw_y = (s32)y;
        out->touch_x = (s32)((u64)x * (u64)g_width / 1280);
        out->touch_y = (s32)((u64)y * (u64)g_height / 720);
    }
    out->raw_max_x = g_raw_max_x;
    out->raw_max_y = g_raw_max_y;
    // Every finger, for the Poképark's pinch: memset above left touches at 0 when nothing touches.
    for (u32 i = 0; i < touch.count && i < PKF_MAX_TOUCHES; i++) {
        out->touch[i].id = (s32)touch.touches[i].finger_id;
        out->touch[i].x = (s32)touch.touches[i].x;
        out->touch[i].y = (s32)touch.touches[i].y;
        out->touches = (s32)i + 1;
    }
    return 0;
}

void pkf_video_exit(void) {
    if (!g_open) return;
    if (g_gpu) gpu_exit();
    else framebufferClose(&g_fb);
    g_open = false;
}
