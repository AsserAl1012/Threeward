// The sync between a phone and a computer from DESIGN.md, without the Bluetooth: that part is in :app.
// Plain Kotlin with no Android in it, like :format, so it is tested on any PC.
plugins {
    kotlin("jvm")
}

kotlin { jvmToolchain(21) }

dependencies {
    testImplementation(platform("org.junit:junit-bom:6.1.3"))
    testImplementation("org.junit.jupiter:junit-jupiter")
    testRuntimeOnly("org.junit.platform:junit-platform-launcher")
}

tasks.test {
    useJUnitPlatform()
    testLogging { events("passed", "skipped", "failed") }
}
