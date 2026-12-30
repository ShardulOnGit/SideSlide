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
    dependencies: [],
    targets: [
        .executableTarget(
            name: "SideSlideMac",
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