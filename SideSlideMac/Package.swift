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
        // MonitorControl for DDC/CI external monitor brightness control
        .package(url: "https://github.com/MonitorControl/MonitorControl.git", from: "4.0.0")
    ],
    targets: [
        .executableTarget(
            name: "SideSlideMac",
            dependencies: [
                .product(name: "MonitorControl", package: "MonitorControl")
            ],
            path: "Sources/SideSlideMac",
            resources: [
                .process("Resources")
            ]
        ),
        .testTarget(
            name: "SideSlideMacTests",
            dependencies: ["SideSlideMac"],
            path: "Tests"
        )
    ]
)