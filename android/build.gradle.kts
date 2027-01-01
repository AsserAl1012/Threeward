// Every plugin version in one place. Gradle loads them once for all modules: the Kotlin plugin
// breaks if each module loads its own copy.
plugins {
    id("com.android.application") version "9.5.3" apply false
    id("com.android.test") version "9.5.3" apply false
    kotlin("jvm") version "2.5.0" apply false
    kotlin("plugin.serialization") version "2.5.0" apply false
    kotlin("plugin.compose") version "2.5.0" apply false
}
