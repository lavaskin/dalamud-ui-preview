#!/usr/bin/env bash
# Gets everything the preview needs from Dalamud, matched to the Dalamud you build against
# (DALAMUD_HOME, or XIVLauncher.Core's dev Dalamud at ~/.xlcore/dalamud/Hooks/dev):
#
#   1. Dalamud's source, at the commit that Dalamud was built from, for the UI helpers the
#      shims compile as-is (ImRaii, ImGuiComponents, FontAwesomeIcon, ImGuiColors).
#   2. A Linux cimgui.so, built from the gc-cimgui commit that Dalamud's lib/cimgui
#      submodule pins, plus the headless OpenGL bridge in native/headless_gl.cpp.
#
# Re-run it whenever Dalamud updates; the build warns when the two have drifted apart.
# DALAMUD_COMMIT or CIMGUI_COMMIT override what's read from DALAMUD_HOME.
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
CACHE_DIR="$ROOT_DIR/.cache"
DALAMUD_SRC="$CACHE_DIR/dalamud"
CIMGUI_SRC="$CACHE_DIR/gc-cimgui"
OUT_DIR="$ROOT_DIR/native/bin/linux-x64"
OUT_SO="$OUT_DIR/cimgui.so"
STAMP="$CACHE_DIR/dalamud-commit.txt"
DALAMUD_HOME="${DALAMUD_HOME:-$HOME/.xlcore/dalamud/Hooks/dev}"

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

if [ -z "${DALAMUD_COMMIT:-}" ]; then
    if [ ! -f "$DALAMUD_HOME/commit_hash.txt" ]; then
        echo "No Dalamud found at $DALAMUD_HOME (looked for commit_hash.txt)." >&2
        echo "Set DALAMUD_HOME to a Dalamud build, e.g. https://goatcorp.github.io/dalamud-distrib/latest.zip unzipped." >&2
        exit 1
    fi
    DALAMUD_COMMIT="$(tr -d '[:space:]' < "$DALAMUD_HOME/commit_hash.txt")"
fi

# 1. Dalamud's source: a sparse, blobless checkout of just the folders the shims compile.
if [ ! -d "$DALAMUD_SRC/.git" ]; then
    echo "Setting up a sparse checkout of goatcorp/Dalamud..."
    mkdir -p "$DALAMUD_SRC"
    git -C "$DALAMUD_SRC" init --quiet
    git -C "$DALAMUD_SRC" remote add origin https://github.com/goatcorp/Dalamud.git
fi
git -C "$DALAMUD_SRC" sparse-checkout set --no-cone \
    '/Dalamud/Interface/Utility/Raii/' \
    '/Dalamud/Interface/Utility/Rectangle.cs' \
    '/Dalamud/Interface/Utility/LineEvaluator.cs' \
    '/Dalamud/Interface/Components/' \
    '/Dalamud/Interface/FontAwesome/' \
    '/Dalamud/Interface/Colors/' \
    '/Dalamud/Interface/Windowing/WindowSizeConstraints.cs' \
    '/Dalamud/Interface/Windowing/TitleBarButton.cs'
echo "Checking out Dalamud $DALAMUD_COMMIT..."
git -C "$DALAMUD_SRC" fetch --quiet --depth 1 --filter=blob:none origin "$DALAMUD_COMMIT"
git -C "$DALAMUD_SRC" checkout --quiet --detach FETCH_HEAD

if [ -z "${CIMGUI_COMMIT:-}" ]; then
    CIMGUI_COMMIT="$(git -C "$DALAMUD_SRC" ls-tree HEAD lib/cimgui | awk '{print $3}')"
    if [ -z "$CIMGUI_COMMIT" ]; then
        echo "Couldn't read the lib/cimgui submodule pin from Dalamud $DALAMUD_COMMIT." >&2
        exit 1
    fi
fi

# 2. gc-cimgui, Dalamud's cimgui fork, and its gc-imgui submodule.
if [ ! -d "$CIMGUI_SRC/.git" ]; then
    mkdir -p "$CACHE_DIR"
    echo "Cloning goatcorp/gc-cimgui..."
    git clone --quiet --filter=blob:none https://github.com/goatcorp/gc-cimgui.git "$CIMGUI_SRC"
fi

echo "Checking out gc-cimgui $CIMGUI_COMMIT (Dalamud's lib/cimgui pin)..."
git -C "$CIMGUI_SRC" fetch --quiet origin "$CIMGUI_COMMIT" || true
git -C "$CIMGUI_SRC" checkout --quiet "$CIMGUI_COMMIT"
git -C "$CIMGUI_SRC" submodule update --quiet --init --recursive --depth 1

# Dalamud's ImFontAtlas keeps several textures; stock imgui_impl_opengl3 uploads one.
# Reset first so a patch from an older checkout never lingers.
IMGUI_DIR="$CIMGUI_SRC/imgui"
PATCH_FILE="$ROOT_DIR/native/patches/opengl3-multitexture.patch"
git -C "$IMGUI_DIR" checkout --quiet -- backends/imgui_impl_opengl3.cpp
if ! git -C "$IMGUI_DIR" apply --check "$PATCH_FILE" 2>/dev/null; then
    echo "native/patches/opengl3-multitexture.patch no longer applies to gc-imgui at this commit;" >&2
    echo "update it against $IMGUI_DIR/backends/imgui_impl_opengl3.cpp." >&2
    exit 1
fi
git -C "$IMGUI_DIR" apply "$PATCH_FILE"

mkdir -p "$OUT_DIR"
echo "Compiling $OUT_SO..."
# -D__cdecl=: gc-cimgui marks its exports __cdecl, which only exists on Windows.
# cimgui_user.h: Dalamud's IM_ASSERT, which reports through a callback instead of aborting.
# imgui_demo.cpp: cimgui exports ShowDemoWindow, so it has to link.
# cimgui_impl.cpp: Dalamud's igCustom_* exports, which Dalamud.Bindings.ImGui binds.
# shellcheck disable=SC2046
g++ -O2 -shared -fPIC -std=c++17 \
    -D__cdecl= \
    -DCIMGUI_EXPORTS \
    -DIMGUI_DISABLE_OBSOLETE_FUNCTIONS=1 \
    -DIMGUI_USER_CONFIG=\"cimgui_user.h\" \
    -DIMGUI_IMPL_OPENGL_LOADER_CUSTOM \
    -include epoxy/gl.h \
    -I"$CIMGUI_SRC" -I"$IMGUI_DIR" -I"$IMGUI_DIR/backends" \
    $(pkg-config --cflags epoxy egl) \
    "$IMGUI_DIR/imgui.cpp" \
    "$IMGUI_DIR/imgui_demo.cpp" \
    "$IMGUI_DIR/imgui_draw.cpp" \
    "$IMGUI_DIR/imgui_tables.cpp" \
    "$IMGUI_DIR/imgui_widgets.cpp" \
    "$IMGUI_DIR/backends/imgui_impl_opengl3.cpp" \
    "$CIMGUI_SRC/cimgui.cpp" \
    "$CIMGUI_SRC/cimgui_impl.cpp" \
    "$ROOT_DIR/native/headless_gl.cpp" \
    $(pkg-config --libs epoxy egl) \
    -o "$OUT_SO"

echo "$DALAMUD_COMMIT" > "$STAMP"
echo "Built $OUT_SO ($(du -h "$OUT_SO" | cut -f1)) for Dalamud $DALAMUD_COMMIT"
