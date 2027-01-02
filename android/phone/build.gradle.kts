// Throwaway, for play-tests only.
plugins {
    kotlin("jvm")
    application
}

kotlin { jvmToolchain(21) }

dependencies { implementation(project(":sync")) }

application { mainClass = "io.github.asseral1012.threeward.sync.PhoneKt" }
