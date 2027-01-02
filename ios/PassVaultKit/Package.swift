// swift-tools-version: 5.9
import PackageDescription

// The iPhone half of PassVault's vault format. Everything in here must produce the exact
// same bytes as the C# side in src/PassVault.Core - DESIGN.md is the contract, and the
// tests read the same tests/vectors.json the C# tests read.
let package = Package(
    name: "PassVaultKit",
    platforms: [.iOS(.v16), .macOS(.v13)],
    products: [
        .library(name: "PassVaultKit", targets: ["PassVaultKit"])
    ],
    dependencies: [
        // libsodium, for Argon2id. Apple has no Argon2 of its own. This is version 0.12.0, by the name that nobody
        // can give to another one. If it changes, look at its licence too: ../App/NOTICES.txt.
        .package(url: "https://github.com/jedisct1/swift-sodium.git", revision: "19d6edbb70bce36891993518cd399a043153007a")
    ],
    targets: [
        .target(
            name: "PassVaultKit",
            // Only libsodium itself (Kdf.swift does `import Clibsodium`), not the Sodium wrapper.
            dependencies: [.product(name: "Clibsodium", package: "swift-sodium")],
            resources: [.process("Resources/english.txt")]
        ),
        // The shared vectors and the fixture vault are NOT copied in here. The tests read
        // ../../../../tests directly, so there is exactly one copy of each in the repo and
        // editing one on the Windows side breaks these tests loudly instead of quietly.
        .testTarget(
            name: "PassVaultKitTests",
            dependencies: ["PassVaultKit"]
        )
    ]
)
