#!/bin/bash
# Build script for SideSlideMac — run on macOS
# Usage: ./build.sh [--bundle] [--sign] [--dmg] [--universal] [--version VERSION]

set -euo pipefail

PROJECT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$PROJECT_DIR"

# Parse arguments
CREATE_BUNDLE=false
SIGN=false
CREATE_DMG=false
UNIVERSAL=false
VERSION=""

while [[ $# -gt 0 ]]; do
    case $1 in
        --bundle) CREATE_BUNDLE=true ;;
        --sign) SIGN=true ;;
        --dmg) CREATE_DMG=true ;;
        --universal) UNIVERSAL=true ;;
        --version) VERSION="$2"; shift ;;
        *) echo "Unknown option: $1"; exit 1 ;;
    esac
    shift
done

# Get version from argument, exact git tag, or a default (never fail under set -e)
if [[ -z "$VERSION" ]]; then
    TAG="$(git describe --tags --exact-match 2>/dev/null || true)"
    if [[ -n "$TAG" ]]; then
        VERSION="${TAG#v}"
    else
        VERSION="1.0.0"
    fi
fi
VERSION="${VERSION#v}"

echo "=== Building SideSlideMac v$VERSION ==="

# Clean previous builds
swift package clean

# Resolve dependencies
echo "Resolving dependencies..."
swift package resolve

# Build release
if [[ "$UNIVERSAL" == true ]]; then
    echo "Building universal release (arm64 + x86_64)..."
    swift build -c release --arch arm64 --arch x86_64
    # SwiftPM's multi-arch build goes through Xcode's build system and
    # places the universal product under .build/apple/Products/Release.
    BINARY=".build/apple/Products/Release/SideSlideMac"
    if [[ ! -f "$BINARY" ]]; then
        BINARY="$(find .build -type f -name SideSlideMac -path '*Release*' 2>/dev/null | head -n 1 || true)"
    fi
else
    echo "Building release..."
    swift build -c release
    BINARY=".build/release/SideSlideMac"
fi

if [[ ! -f "$BINARY" ]]; then
    echo "❌ Build failed: binary not found"
    exit 1
fi

if [[ "$UNIVERSAL" == true ]]; then
    ARCHS="$(lipo -archs "$BINARY" 2>/dev/null || true)"
    echo "Architectures: $ARCHS"
    if [[ "$ARCHS" != *arm64* || "$ARCHS" != *x86_64* ]]; then
        echo "❌ Universal build is missing a slice (expected arm64 and x86_64)"
        exit 1
    fi
fi

echo "✅ Build succeeded: $BINARY"

# Create .app bundle
if [[ "$CREATE_BUNDLE" == true ]]; then
    echo "=== Creating .app bundle ==="
    APP_NAME="SideSlide.app"
    CONTENTS="$APP_NAME/Contents"
    MACOS="$CONTENTS/MacOS"
    RESOURCES="$CONTENTS/Resources"

    rm -rf "$APP_NAME"
    mkdir -p "$MACOS" "$RESOURCES"

    # Copy binary
    cp "$BINARY" "$MACOS/SideSlide"
    chmod +x "$MACOS/SideSlide"

    # Create Info.plist with proper entitlements
    cat > "$CONTENTS/Info.plist" << EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleDevelopmentRegion</key>
    <string>en</string>
    <key>CFBundleDisplayName</key>
    <string>SideSlide</string>
    <key>CFBundleExecutable</key>
    <string>SideSlide</string>
    <key>CFBundleIdentifier</key>
    <string>com.shardul.sideslide</string>
    <key>CFBundleInfoDictionaryVersion</key>
    <string>6.0</string>
    <key>CFBundleName</key>
    <string>SideSlide</string>
    <key>CFBundlePackageType</key>
    <string>APPL</string>
    <key>CFBundleShortVersionString</key>
    <string>$VERSION</string>
    <key>CFBundleVersion</key>
    <string>1</string>
    <key>LSMinimumSystemVersion</key>
    <string>13.0</string>
    <key>LSUIElement</key>
    <true/>
    <key>NSHumanReadableCopyright</key>
    <string>Copyright © 2024 Shardul Kolekar. All rights reserved.</string>
    <key>NSPrincipalClass</key>
    <string>NSApplication</string>
    <key>CFBundleIconFile</key>
    <string>AppIcon</string>
    <key>NSAppleEventsUsageDescription</key>
    <string>SideSlide needs to control other applications for keyboard shortcuts</string>
    <key>NSSystemAdministrationUsageDescription</key>
    <string>SideSlide needs accessibility access to detect touchpad gestures globally</string>
</dict>
</plist>
EOF

    # Compile icon
    if [[ -d Sources/SideSlideMac/Resources/AppIcon.iconset ]]; then
        echo "Compiling app icon..."
        iconutil -c icns Sources/SideSlideMac/Resources/AppIcon.iconset -o "$RESOURCES/AppIcon.icns"
    fi

    # Create entitlements file for hardened runtime
    cat > "$PROJECT_DIR/SideSlide.entitlements" << 'EOF'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>com.apple.security.automation.apple-events</key>
    <true/>
    <key>com.apple.security.cs.allow-jit</key>
    <true/>
    <key>com.apple.security.cs.allow-unsigned-executable-memory</key>
    <true/>
    <key>com.apple.security.cs.disable-library-validation</key>
    <true/>
    <key>com.apple.security.device.audio-input</key>
    <false/>
</dict>
</plist>
EOF

    echo "✅ App bundle created: $APP_NAME"
fi

# Code signing
if [[ "$SIGN" == true ]]; then
    if [[ "$CREATE_BUNDLE" != true ]]; then
        echo "❌ --sign requires --bundle"
        exit 1
    fi
    echo "=== Code signing ==="
    if [[ -z "${DEVELOPER_ID:-}" ]]; then
        echo "❌ DEVELOPER_ID environment variable not set"
        echo "   Set it: export DEVELOPER_ID=\"Developer ID Application: Your Name (TEAMID)\""
        exit 1
    fi
    codesign --force --deep --options runtime \
        --entitlements "$PROJECT_DIR/SideSlide.entitlements" \
        --sign "$DEVELOPER_ID" \
        "$APP_NAME"
    echo "✅ Signed with hardened runtime"
fi

# Notarization (requires Apple Developer account)
if [[ "${NOTARIZE:-}" == "true" ]]; then
    if [[ "$SIGN" != true ]]; then
        echo "❌ --notarize requires --sign"
        exit 1
    fi
    echo "=== Notarizing ==="
    # Create zip for notarization
    ditto -c -k --keepParent "$APP_NAME" "SideSlide.zip"
    xcrun notarytool submit "SideSlide.zip" \
        --apple-id "${APPLE_ID:-}" \
        --password "${APPLE_PASSWORD:-}" \
        --team-id "${TEAM_ID:-}" \
        --wait
    xcrun stapler staple "$APP_NAME"
    rm "SideSlide.zip"
    echo "✅ Notarized and stapled"
fi

# Create DMG for distribution
if [[ "$CREATE_DMG" == true ]]; then
    if [[ "$CREATE_BUNDLE" != true ]]; then
        echo "❌ --dmg requires --bundle"
        exit 1
    fi
    echo "=== Creating DMG ==="
    DMG_NAME="SideSlide-${VERSION}.dmg"
    VOLUME_NAME="SideSlide ${VERSION}"
    
    # Stage app + Applications alias so users can drag SideSlide.app into /Applications
    STAGING="$(mktemp -d)"
    cp -R "$APP_NAME" "$STAGING/"
    ln -s /Applications "$STAGING/Applications"

    # Create DMG
    hdiutil create -volname "$VOLUME_NAME" \
        -srcfolder "$STAGING" \
        -ov -format UDZO \
        "$DMG_NAME"
    rm -rf "$STAGING"

    echo "✅ DMG created: $DMG_NAME"
fi

echo "=== Done ==="
echo ""
if [[ "$CREATE_BUNDLE" == true ]]; then
    echo "App bundle: $PROJECT_DIR/$APP_NAME"
    echo "Run: open $PROJECT_DIR/$APP_NAME"
fi
if [[ "$CREATE_DMG" == true ]]; then
    echo "DMG: $PROJECT_DIR/$DMG_NAME"
fi