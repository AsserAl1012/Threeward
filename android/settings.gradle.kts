// The Android side of Threeward: the vault format (pure Kotlin, tested on any PC) and the app.
rootProject.name = "threeward-android"

pluginManagement {
    repositories {
        google()
        mavenCentral()
        gradlePluginPortal()
    }
}

include("format", "sync", "app", "phone")

dependencyResolutionManagement {
    repositories {
        google()
        mavenCentral()
    }
}
