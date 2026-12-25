// swift-tools-version: 5.9
import PackageDescription

let package = Package(
    name: "MXBridgeCore",
    platforms: [.macOS(.v13), .iOS(.v17)],
    products: [.library(name: "MXBridgeCore", targets: ["MXBridgeCore"])],
    targets: [
        .target(name: "MXBridgeCore"),
        // For the route tests only. No app uses it.
        .executableTarget(name: "RouteHost", dependencies: ["MXBridgeCore"]),
        .testTarget(name: "MXBridgeCoreTests", dependencies: ["MXBridgeCore"]),
    ]
)
