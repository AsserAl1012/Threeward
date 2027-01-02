// The sync between a phone and a computer from DESIGN.md, without the Bluetooth: that part is in :app.
// Plain Kotlin with no Android in it, like :format, so it is tested on any PC.
plugins {
    kotlin("jvm")
}

kotlin { jvmToolchain(21) }

dependencies {
    // X25519 and HKDF, for the handshake (Noise.kt). :format has it already, for Argon2id.
    implementation("org.bouncycastle:bcprov-jdk18on:1.87")

    testImplementation(platform("org.junit:junit-bom:6.1.3"))
    testImplementation("org.junit.jupiter:junit-jupiter")
    testRuntimeOnly("org.junit.platform:junit-platform-launcher")
    testImplementation("org.jetbrains.kotlinx:kotlinx-serialization-json:1.13.0")
}

tasks.test {
    useJUnitPlatform()
    inputs.dir("../../tests") // as in :format
    testLogging { events("passed", "skipped", "failed") }
}
