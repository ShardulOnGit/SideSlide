#!/bin/bash
# Build script for SideSlideMac — run on macOS

set -euo pipefail

PROJECT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$PROJECT_DIR"

echo "=== Building SideSlideMac ==="

# Clean previous builds
swift package clean

# Resolve dependencies
swift package resolve

# Build release
swift build -c release

BINARY=".build/release/SideSlideMac"
if [[ ! -f "$BINARY" ]]; then
    echo "❌ Build failed: binary not found"
    exit 1
fi

echo "✅ Build succeeded: $BINARY"

# Optional: create .app bundle
if [[ "${1:-}" == "--bundle" ]]; then
    echo "=== Creating .app bundle ==="
    APP_NAME="SideSlideMac.app"
    CONTENTS="$APP_NAME/Contents"
    MACOS="$CONTENTS/MacOS"
    RESOURCES="$CONTENTS/Resources"

    rm -rf "$APP_NAME"
    mkdir -p "$MACOS" "$RESOURCES"

    # Copy binary
    cp "$BINARY" "$MACOS/SideSlideMac"
    chmod +x "$MACOS/SideSlideMac"

    # Copy Info.plist
    cp Sources/SideSlideMac/Resources/Info.plist "$CONTENTS/Info.plist"

    # Compile icon
    if [[ -d Sources/SideSlideMac/Resources/AppIcon.iconset ]]; then
        iconutil -c icns Sources/SideSlideMac/Resources/AppIcon.iconset -o "$RESOURCES/AppIcon.icns"
    fi

    echo "✅ App bundle created: $APP_NAME"
fi

# Optional: codesign (requires Apple Developer ID)
if [[ "${2:-}" == "--sign" ]]; then
    echo "=== Code signing ==="
    codesign --force --deep --sign "Developer ID Application: Your Name (TEAMID)" "$APP_NAME"
    echo "✅ Signed"
fi

echo "=== Done ==="