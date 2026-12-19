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
    val fixture: JsonObject = read("fixture.json")
    val fixtureVault: ByteArray = File(folder, "fixture-vault.pv").readBytes()

    private fun read(name: String) = Json.parseToJsonElement(File(folder, name).readText()).jsonObject
}

fun JsonObject.text(name: String): String = getValue(name).jsonPrimitive.content

fun hex(text: String): ByteArray = text.chunked(2).map { it.toInt(16).toByte() }.toByteArray()

fun ByteArray.toHex(): String = joinToString("") { "%02x".format(it) }
