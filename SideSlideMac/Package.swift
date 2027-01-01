// swift-tools-version: 5.9
import PackageDescription

let package = Package(
    name: "SideSlideMac",
    platforms: [
        .macOS(.v13)
    ],
    products: [
        .executable(name: "SideSlideMac", targets: ["SideSlideMac"])
    ],
    dependencies: [
        // No external SwiftPM dependencies. MonitorControl is an Xcode-only app
        // (no Package.swift), so external-display DDC support is compiled behind
        // `#if canImport(MonitorControl)` with built-in fallbacks when absent.
    ],
    targets: [
        .executableTarget(
            name: "SideSlideMac",
            path: "Sources/SideSlideMac",
            resources: [
                .process("Resources")
            ]
        )
    ]
)