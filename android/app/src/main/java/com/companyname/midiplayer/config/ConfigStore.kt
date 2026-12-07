package com.companyname.midiplayer.config

import android.content.Context
import kotlinx.serialization.SerializationException
import kotlinx.serialization.json.Json
import java.io.File

class ConfigStore(private val context: Context) {
    private val json = Json { prettyPrint = true; ignoreUnknownKeys = true }
    private val profileDir = File(context.filesDir, "profiles")
    private val profileFile = File(profileDir, "Default.json")

    fun load(): AppConfig {
        if (!profileFile.exists()) {
            profileDir.mkdirs()
            context.assets.open("appsettings.json").use { input ->
                profileFile.outputStream().use { output -> input.copyTo(output) }
            }
        }
        return parse(profileFile.readText())
    }

    fun parse(text: String): AppConfig = json.decodeFromString<AppConfig>(text)

    fun serialize(config: AppConfig): String = json.encodeToString(config)

    fun save(text: String): AppConfig {
        val config = parse(text)
        profileDir.mkdirs()
        profileFile.writeText(json.encodeToString(config))
        return config
    }

    @Throws(SerializationException::class)
    fun isValid(text: String): Boolean = parse(text).tracks.isNotEmpty()

    /** Returns a local file path for a track, copying packaged assets on first use. */
    fun resolveAudio(configuredPath: String): String {
        val direct = File(configuredPath)
        if (direct.exists()) return direct.absolutePath

        val relative = configuredPath.replace('\\', '/').trimStart('/')
        val cached = File(File(context.filesDir, "cache"), relative)
        if (cached.exists()) return cached.absolutePath

        cached.parentFile?.mkdirs()
        context.assets.open(relative).use { input ->
            cached.outputStream().use { output -> input.copyTo(output) }
        }
        return cached.absolutePath
    }
}
