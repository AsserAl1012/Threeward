// The vault format from DESIGN.md: read vault.pv, open it with the 12 words, read the entries.
// Plain Kotlin with no Android in it, so the Android app can use it as it is.
plugins {
    kotlin("jvm") version "2.5.0"
    kotlin("plugin.serialization") version "2.5.0"
}

kotlin { jvmToolchain(21) }

dependencies {
    implementation("org.jetbrains.kotlinx:kotlinx-serialization-json:1.13.0")
    // Argon2id. Bouncy Castle's is pure Java, so it runs the same on a phone as on this PC.
    implementation("org.bouncycastle:bcprov-jdk18on:1.87")

    testImplementation(platform("org.junit:junit-bom:6.1.3"))
    testImplementation("org.junit.jupiter:junit-jupiter")
    testRuntimeOnly("org.junit.platform:junit-platform-launcher")
}

// One copy of the BIP-39 word list in the repo: the Windows app's. It is packed in next to Mnemonic.
tasks.processResources {
    from("../../src/PassVault.Core/Resources/english.txt") { into("io/github/asseral1012/threeward/format") }
}

tasks.test {
    useJUnitPlatform()
    // The tests read the shared files in the repo's tests/ folder where they are. Without this, a
    // changed vectors.json would leave the last green result standing.
    inputs.dir("../../tests")
    testLogging { events("passed", "skipped", "failed") }
}
