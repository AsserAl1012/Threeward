// The Android side of Threeward. For now only the vault format: pure Kotlin on the JVM, so it
// builds and tests on any PC with no Android SDK. The app itself will be a second module here.
rootProject.name = "threeward-android"

include("format")

dependencyResolutionManagement {
    repositories { mavenCentral() }
}
