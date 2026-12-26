package io.github.asseral1012.threeward.format

import java.io.File
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive

/**
 * The one copy of the shared test files, in the repo's own tests/ folder - the files the C# and
 * Swift tests read too. Never copied in here: a copy would drift, and these tests would stay green
 * against it while the apps no longer agree. Gradle runs the tests in android/format.
 */
object Shared {
    private val folder = File("../../tests")

    val vectors: JsonObject = read("vectors.json")

    /** The real vaults the Windows app wrote, by the name of the JSON file that says what is in each. */
    val fixtures = listOf("fixture.json", "fixture-2.json").associateWith { Fixture(it) }
    val fixture = fixtures.getValue("fixture.json")

    class Fixture(name: String) {
        val info = read(name)
        val vault: ByteArray = File(folder, info.text("file")).readBytes()
        val phrase = info.text("phrase")

        /** Argon2id takes a moment, so the right words are run once per vault for all the tests. */
        val masterKey: ByteArray by lazy { VaultFile.unlockWithPhrase(vault, phrase) }
    }

    private fun read(name: String) = Json.parseToJsonElement(File(folder, name).readText()).jsonObject
}

fun JsonObject.text(name: String): String = getValue(name).jsonPrimitive.content

fun hex(text: String): ByteArray = text.chunked(2).map { it.toInt(16).toByte() }.toByteArray()

fun ByteArray.toHex(): String = joinToString("") { "%02x".format(it) }
