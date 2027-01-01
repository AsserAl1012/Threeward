// The play-test: taps through the app on a test phone the way a person would (PlayTest.kt). It is an
// app of its own, so it sees only what is on the screen, it tests the very file people install, and
// it can close Threeward in the middle of something.
plugins {
    id("com.android.test")
}

android {
    namespace = "io.github.asseral1012.threeward.playtest"
    compileSdk = 37
    buildToolsVersion = "37.0.0"

    defaultConfig {
        minSdk = 26
        testInstrumentationRunner = "androidx.test.runner.AndroidJUnitRunner"
    }

    targetProjectPath = ":app"
    experimentalProperties["android.experimental.self-instrumenting"] = true

    // The made-up vault it opens.
    sourceSets["main"].assets.srcDir("../../tests")
}

kotlin { jvmToolchain(21) }

dependencies {
    implementation("androidx.test:runner:1.7.0")
    implementation("androidx.test.uiautomator:uiautomator:2.4.1")
}
