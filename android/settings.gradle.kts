// The Android side of Threeward: the vault format (pure Kotlin, tested on any PC), the app, and its play-test.
rootProject.name = "threeward-android"

pluginManagement {
    repositories {
        google()
        mavenCentral()
        gradlePluginPortal()
    }
}

include("format", "sync", "app", "playtest")

dependencyResolutionManagement {
    repositories {
        google()
        mavenCentral()
    }
}
