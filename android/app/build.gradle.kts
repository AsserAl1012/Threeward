// The Android app, version 1: read only. Opens the vault copy with the 12 words or a fingerprint,
// then search, show and copy. The vault format itself is the :format module.
plugins {
    id("com.android.application")
    kotlin("plugin.compose")
}

android {
    namespace = "io.github.asseral1012.threeward"
    compileSdk { version = release(37) { minorApiLevel = 1 } }
    // The one installed on the build PC. Without it the plugin wants its own default (36.0.0).
    buildToolsVersion = "37.0.0"

    defaultConfig {
        applicationId = "io.github.asseral1012.threeward"
        minSdk = 26
        targetSdk = 36
        versionCode = 1
        versionName = "1.0"
    }

    buildTypes {
        release {
            // Leaves out every part of the libraries that the app does not use.
            isMinifyEnabled = true
            isShrinkResources = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"), "keep-names.pro")
            // A throwaway key, for the test download only. The first real version needs one that is kept for good.
            signingConfig = signingConfigs.getByName("debug")
        }
    }

    // Without this the build adds a list of its libraries that only Google can read. F-Droid refuses apps that have it.
    dependenciesInfo {
        includeInApk = false
        includeInBundle = false
    }

    buildFeatures { compose = true }
    testOptions {
        unitTests.all {
            it.useJUnitPlatform()
            // They read tests/vectors.json where it is. Without this, a change in it would not run them again.
            it.inputs.dir("../../tests")
        }
    }
}

// The same Java as :format, which is built for Java 21.
kotlin { jvmToolchain(21) }

dependencies {
    implementation(project(":format"))
    implementation(project(":sync"))

    implementation(platform("androidx.compose:compose-bom:2026.12.00"))
    implementation("androidx.compose.material3:material3")
    implementation("androidx.activity:activity-compose:1.13.1")
    implementation("androidx.biometric:biometric:1.4.0")

    testImplementation(platform("org.junit:junit-bom:6.1.3"))
    testImplementation("org.junit.jupiter:junit-jupiter")
    testImplementation("org.jetbrains.kotlinx:kotlinx-serialization-json:1.13.0") // tests/vectors.json
    testRuntimeOnly("org.junit.platform:junit-platform-launcher")
}
