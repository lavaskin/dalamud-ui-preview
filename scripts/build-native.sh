#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
CIMGUI_COMMIT="${CIMGUI_COMMIT:-ecd32e56fe2f1d9072e01a090bc447b4f932e5d4}"
CACHE_DIR="$ROOT_DIR/.cache/gc-cimgui"
OUT_DIR="$ROOT_DIR/native/bin/linux-x64"
OUT_SO="$OUT_DIR/cimgui.so"

for cmd in git g++ pkg-config; do
    if ! command -v "$cmd" >/dev/null 2>&1; then
        echo "Missing required tool: $cmd" >&2
        exit 1
    fi
done

for pkg in epoxy egl; do
    if ! pkg-config --exists "$pkg"; then
        echo "Missing pkg-config library: $pkg (install libepoxy-dev and libegl-dev / mesa)" >&2
        exit 1
    fi
done

if [ ! -d "$CACHE_DIR/.git" ]; then
    mkdir -p "$(dirname "$CACHE_DIR")"
    echo "Cloning goatcorp/gc-cimgui..."
    git clone --filter=blob:none https://github.com/goatcorp/gc-cimgui.git "$CACHE_DIR"
fi

echo "Checking out gc-cimgui commit $CIMGUI_COMMIT..."
git -C "$CACHE_DIR" fetch --quiet origin "$CIMGUI_COMMIT" || true
git -C "$CACHE_DIR" checkout --quiet "$CIMGUI_COMMIT"
git -C "$CACHE_DIR" submodule update --init --recursive --depth 1

IMGUI_DIR="$CACHE_DIR/imgui"
PATCH_FILE="$ROOT_DIR/native/patches/opengl3-multitexture.patch"
if git -C "$IMGUI_DIR" apply --check "$PATCH_FILE" 2>/dev/null; then
    echo "Applying multi-texture OpenGL3 backend patch..."
    git -C "$IMGUI_DIR" apply "$PATCH_FILE"
fi

mkdir -p "$OUT_DIR"
echo "Compiling $OUT_SO..."
# shellcheck disable=SC2046
g++ -O2 -shared -fPIC -std=c++17 \
    -D__cdecl= \
    -DCIMGUI_EXPORTS \
    -DIMGUI_DISABLE_OBSOLETE_FUNCTIONS=1 \
    -DIMGUI_USER_CONFIG=\"cimgui_user.h\" \
    -DIMGUI_IMPL_OPENGL_LOADER_CUSTOM \
    -include epoxy/gl.h \
    -I"$CACHE_DIR" -I"$IMGUI_DIR" -I"$IMGUI_DIR/backends" \
    $(pkg-config --cflags epoxy egl) \
    "$IMGUI_DIR/imgui.cpp" \
    "$IMGUI_DIR/imgui_demo.cpp" \
    "$IMGUI_DIR/imgui_draw.cpp" \
    "$IMGUI_DIR/imgui_tables.cpp" \
    "$IMGUI_DIR/imgui_widgets.cpp" \
    "$IMGUI_DIR/backends/imgui_impl_opengl3.cpp" \
    "$CACHE_DIR/cimgui.cpp" \
    "$ROOT_DIR/native/headless_gl.cpp" \
    $(pkg-config --libs epoxy egl) \
    -o "$OUT_SO"

echo "Built $OUT_SO ($(du -h "$OUT_SO" | cut -f1))"
