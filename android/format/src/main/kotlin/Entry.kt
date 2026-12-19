package io.github.asseral1012.threeward.format

import java.util.UUID
import kotlinx.serialization.Serializable

/**
 * One saved credential. The names match the JSON the C# app writes (camelCase). It leaves out
 * a field that is null, so every nullable field defaults to null.
 *
 * A deleted entry stays, with deleted = true (a "tombstone"), so sync can be added later.
 * The defaults for the rest are the C# ones.
 */
@Serializable
data class Entry(
    val id: String = UUID.randomUUID().toString(),
    /** Website or app this belongs to, e.g. "github.com". */
    val name: String = "",
    val username: String? = null,
    val email: String? = null,
    val password: String? = null,
    val notes: String? = null,
    /** Unix time in milliseconds. */
    val updatedAt: Long = System.currentTimeMillis(),
    val deleted: Boolean = false,
) {
    /** The name and login only, as in C#: a data class would print the password. */
    override fun toString() = listOfNotNull(name, username ?: email).joinToString(", ")
}
