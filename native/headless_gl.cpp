// Headless OpenGL bridge for Dalamud's cimgui build.
//
// Dalamud ships cimgui only as a Windows DLL driven by its DX11 backend. This file plus
// gc-cimgui's own sources become a Linux cimgui.so that exports everything
// Dalamud.Bindings.ImGui expects, and adds the preview_* functions below, which render
// ImGui draw data into an offscreen framebuffer through EGL and OpenGL 3.3 Core.
//
// The GL state is process-wide: one EGL context and one framebuffer, created by
// preview_init. ImGui contexts come and go on top of it: every capture creates its own
// context, attaches the OpenGL3 backend to it with preview_attach_context, and detaches
// before destroying it.

#include <epoxy/gl.h>
#include <EGL/egl.h>
#include <EGL/eglext.h>

#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <vector>

#include "imgui.h"
#include "imgui_internal.h" // cimgui.h declares functions taking internal types
#include "cimgui.h"
#include "backends/imgui_impl_opengl3.h"

namespace {
    EGLDisplay g_eglDisplay = EGL_NO_DISPLAY;
    EGLContext g_eglContext = EGL_NO_CONTEXT;
    EGLSurface g_eglSurface = EGL_NO_SURFACE;
    GLuint g_fbo = 0;
    GLuint g_colorTex = 0;
    int g_width = 0;
    int g_height = 0;
    bool g_glInited = false;

    bool CreateFbo(int w, int h)
    {
        if (g_fbo && g_width == w && g_height == h)
            return true;

        if (g_colorTex) { glDeleteTextures(1, &g_colorTex); g_colorTex = 0; }
        if (g_fbo) { glDeleteFramebuffers(1, &g_fbo); g_fbo = 0; }

        glGenFramebuffers(1, &g_fbo);
        glBindFramebuffer(GL_FRAMEBUFFER, g_fbo);

        glGenTextures(1, &g_colorTex);
        glBindTexture(GL_TEXTURE_2D, g_colorTex);
        glTexImage2D(GL_TEXTURE_2D, 0, GL_RGBA8, w, h, 0, GL_RGBA, GL_UNSIGNED_BYTE, nullptr);
        glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MIN_FILTER, GL_LINEAR);
        glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MAG_FILTER, GL_LINEAR);
        glFramebufferTexture2D(GL_FRAMEBUFFER, GL_COLOR_ATTACHMENT0, GL_TEXTURE_2D, g_colorTex, 0);

        GLenum status = glCheckFramebufferStatus(GL_FRAMEBUFFER);
        glBindFramebuffer(GL_FRAMEBUFFER, 0);
        if (status != GL_FRAMEBUFFER_COMPLETE) {
            fprintf(stderr, "[dalamud-ui-preview] FBO incomplete: 0x%x\n", status);
            return false;
        }
        g_width = w;
        g_height = h;
        return true;
    }

    bool TryInitDisplay(EGLDisplay d)
    {
        if (d == EGL_NO_DISPLAY)
            return false;
        EGLint major = 0, minor = 0;
        if (!eglInitialize(d, &major, &minor))
            return false;
        g_eglDisplay = d;
        return true;
    }
}

// Creates the EGL display, OpenGL 3.3 Core context and a placeholder surface. Display
// order: Mesa's surfaceless platform first when LIBGL_ALWAYS_SOFTWARE=1 (llvmpipe, no
// GPU needed), then each EGL device (a real GPU), then surfaceless, then the default
// display.
CIMGUI_API int preview_init()
{
    if (g_glInited)
        return 0;

    PFNEGLGETPLATFORMDISPLAYEXTPROC eglGetPlatformDisplayEXT =
        (PFNEGLGETPLATFORMDISPLAYEXTPROC)eglGetProcAddress("eglGetPlatformDisplayEXT");
    PFNEGLQUERYDEVICESEXTPROC eglQueryDevicesEXT =
        (PFNEGLQUERYDEVICESEXTPROC)eglGetProcAddress("eglQueryDevicesEXT");

    const char* forceSw = getenv("LIBGL_ALWAYS_SOFTWARE");
    bool preferSurfaceless = forceSw && strcmp(forceSw, "1") == 0;
    bool inited = false;

    if (preferSurfaceless && eglGetPlatformDisplayEXT) {
        inited = TryInitDisplay(eglGetPlatformDisplayEXT(EGL_PLATFORM_SURFACELESS_MESA, EGL_DEFAULT_DISPLAY, nullptr));
    }

    if (!inited && eglQueryDevicesEXT && eglGetPlatformDisplayEXT) {
        EGLDeviceEXT devices[8];
        EGLint numDevices = 0;
        if (eglQueryDevicesEXT(8, devices, &numDevices) && numDevices > 0) {
            for (EGLint i = 0; i < numDevices && !inited; ++i) {
                inited = TryInitDisplay(eglGetPlatformDisplayEXT(EGL_PLATFORM_DEVICE_EXT, devices[i], nullptr));
            }
        }
    }

    if (!inited && eglGetPlatformDisplayEXT) {
        inited = TryInitDisplay(eglGetPlatformDisplayEXT(EGL_PLATFORM_SURFACELESS_MESA, EGL_DEFAULT_DISPLAY, nullptr));
    }

    if (!inited) {
        inited = TryInitDisplay(eglGetDisplay(EGL_DEFAULT_DISPLAY));
    }

    if (!inited) {
        fprintf(stderr, "[dalamud-ui-preview] Failed to initialize EGL display: 0x%x\n", eglGetError());
        return -2;
    }

    if (!eglBindAPI(EGL_OPENGL_API)) {
        fprintf(stderr, "[dalamud-ui-preview] eglBindAPI(EGL_OPENGL_API) failed\n");
        return -3;
    }

    const EGLint configAttribs[] = {
        EGL_SURFACE_TYPE, EGL_PBUFFER_BIT,
        EGL_RED_SIZE, 8,
        EGL_GREEN_SIZE, 8,
        EGL_BLUE_SIZE, 8,
        EGL_ALPHA_SIZE, 8,
        EGL_RENDERABLE_TYPE, EGL_OPENGL_BIT,
        EGL_NONE
    };

    EGLConfig config = nullptr;
    EGLint numConfigs = 0;
    if (!eglChooseConfig(g_eglDisplay, configAttribs, &config, 1, &numConfigs) || numConfigs == 0) {
        const EGLint fallbackAttribs[] = {
            EGL_RENDERABLE_TYPE, EGL_OPENGL_BIT,
            EGL_NONE
        };
        if (!eglChooseConfig(g_eglDisplay, fallbackAttribs, &config, 1, &numConfigs) || numConfigs == 0) {
            fprintf(stderr, "[dalamud-ui-preview] eglChooseConfig failed\n");
            return -4;
        }
    }

    const EGLint ctxAttribs[] = {
        EGL_CONTEXT_MAJOR_VERSION, 3,
        EGL_CONTEXT_MINOR_VERSION, 3,
        EGL_CONTEXT_OPENGL_PROFILE_MASK, EGL_CONTEXT_OPENGL_CORE_PROFILE_BIT,
        EGL_NONE
    };
    g_eglContext = eglCreateContext(g_eglDisplay, config, EGL_NO_CONTEXT, ctxAttribs);
    if (g_eglContext == EGL_NO_CONTEXT) {
        fprintf(stderr, "[dalamud-ui-preview] eglCreateContext failed: 0x%x\n", eglGetError());
        return -5;
    }

    // Everything is drawn into g_fbo; the 16x16 pbuffer only exists because some drivers
    // refuse to make a context current without a surface.
    const EGLint pbufAttribs[] = { EGL_WIDTH, 16, EGL_HEIGHT, 16, EGL_NONE };
    g_eglSurface = eglCreatePbufferSurface(g_eglDisplay, config, pbufAttribs);
    if (!eglMakeCurrent(g_eglDisplay, g_eglSurface, g_eglSurface, g_eglContext)) {
        if (!eglMakeCurrent(g_eglDisplay, EGL_NO_SURFACE, EGL_NO_SURFACE, g_eglContext)) {
            fprintf(stderr, "[dalamud-ui-preview] eglMakeCurrent failed: 0x%x\n", eglGetError());
            return -6;
        }
    }

    g_glInited = true;
    return 0;
}

CIMGUI_API const char* preview_get_renderer_info()
{
    if (!g_glInited)
        return "uninitialized";
    const char* r = (const char*)glGetString(GL_RENDERER);
    return r ? r : "unknown";
}

// Attaches the OpenGL3 backend to the current ImGui context. Font textures are uploaded
// lazily by the first preview_begin_frame.
CIMGUI_API int preview_attach_context()
{
    if (!g_glInited)
        return -1;
    if (!ImGui_ImplOpenGL3_Init("#version 330")) {
        fprintf(stderr, "[dalamud-ui-preview] ImGui_ImplOpenGL3_Init failed\n");
        return -2;
    }
    return 0;
}

// Detaches the OpenGL3 backend from the current ImGui context and frees its GL objects,
// font textures included. Call before destroying the context.
CIMGUI_API void preview_detach_context()
{
    if (g_glInited && ImGui::GetCurrentContext() && ImGui::GetIO().BackendRendererUserData)
        ImGui_ImplOpenGL3_Shutdown();
}

CIMGUI_API int preview_begin_frame(int width, int height)
{
    if (!g_glInited)
        return -1;
    if (!CreateFbo(width, height))
        return -2;

    ImGuiIO& io = ImGui::GetIO();
    io.DisplaySize = ImVec2((float)width, (float)height);
    io.DisplayFramebufferScale = ImVec2(1.0f, 1.0f);
    io.DeltaTime = 1.0f / 60.0f;

    ImGui_ImplOpenGL3_NewFrame();
    ImGui::NewFrame();
    return 0;
}

// Ends the frame and draws it. With outRgba set, also reads the framebuffer back as
// top-down RGBA8 (width * height * 4 bytes); pass null on frames whose pixels aren't kept.
CIMGUI_API int preview_render(unsigned char* outRgba, float bgR, float bgG, float bgB, float bgA)
{
    if (!g_glInited)
        return -1;

    ImGui::Render();

    glBindFramebuffer(GL_FRAMEBUFFER, g_fbo);
    glViewport(0, 0, g_width, g_height);
    glClearColor(bgR, bgG, bgB, bgA);
    glClear(GL_COLOR_BUFFER_BIT);

    ImGui_ImplOpenGL3_RenderDrawData(ImGui::GetDrawData());

    if (outRgba) {
        glFinish();
        glPixelStorei(GL_PACK_ALIGNMENT, 1);
        glReadPixels(0, 0, g_width, g_height, GL_RGBA, GL_UNSIGNED_BYTE, outRgba);

        // OpenGL reads bottom-up; PNG rows go top-down.
        size_t rowBytes = (size_t)g_width * 4;
        std::vector<unsigned char> row(rowBytes);
        for (int top = 0, bottom = g_height - 1; top < bottom; ++top, --bottom) {
            unsigned char* a = outRgba + (size_t)top * rowBytes;
            unsigned char* b = outRgba + (size_t)bottom * rowBytes;
            memcpy(row.data(), a, rowBytes);
            memcpy(a, b, rowBytes);
            memcpy(b, row.data(), rowBytes);
        }
    }

    glBindFramebuffer(GL_FRAMEBUFFER, 0);
    return 0;
}

CIMGUI_API void preview_shutdown()
{
    if (g_colorTex) { glDeleteTextures(1, &g_colorTex); g_colorTex = 0; }
    if (g_fbo) { glDeleteFramebuffers(1, &g_fbo); g_fbo = 0; }
    g_width = 0;
    g_height = 0;
    if (g_eglDisplay != EGL_NO_DISPLAY) {
        eglMakeCurrent(g_eglDisplay, EGL_NO_SURFACE, EGL_NO_SURFACE, EGL_NO_CONTEXT);
        if (g_eglSurface != EGL_NO_SURFACE) eglDestroySurface(g_eglDisplay, g_eglSurface);
        if (g_eglContext != EGL_NO_CONTEXT) eglDestroyContext(g_eglDisplay, g_eglContext);
        eglTerminate(g_eglDisplay);
        g_eglDisplay = EGL_NO_DISPLAY;
    }
    g_eglSurface = EGL_NO_SURFACE;
    g_eglContext = EGL_NO_CONTEXT;
    g_glInited = false;
}
