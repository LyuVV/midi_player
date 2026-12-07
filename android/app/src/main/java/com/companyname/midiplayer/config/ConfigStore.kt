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

    fun parse(text: String): AppConfig {
        val config = json.decodeFromString<AppConfig>(text)
        return config.copy(
            faders = config.faders.map { it.copy(type = normalize(it.type)) },
            masterFaders = config.masterFaders.map { it.copy(type = normalize(it.type)) },
            noteTriggers = config.noteTriggers.map {
                it.copy(type = normalize(it.type), action = normalize(it.action))
            },
        )
    }

    private fun normalize(value: String): String {
        val map = mapOf(
            'А' to 'A', 'В' to 'B', 'Е' to 'E', 'К' to 'K', 'М' to 'M', 'Н' to 'H',
            'О' to 'O', 'Р' to 'P', 'С' to 'C', 'Т' to 'T', 'У' to 'Y', 'Х' to 'X',
            'а' to 'a', 'в' to 'b', 'е' to 'e', 'к' to 'k', 'м' to 'm', 'н' to 'h',
            'о' to 'o', 'р' to 'p', 'с' to 'c', 'т' to 't', 'у' to 'y', 'х' to 'x',
        )
        return value.map { map[it] ?: it }.joinToString("").trim()
    }

    fun serialize(config: AppConfig): String = json.encodeToString(config)

    fun resetToDefault(): AppConfig {
        profileDir.mkdirs()
        context.assets.open("appsettings.json").use { input ->
            profileFile.outputStream().use { output -> input.copyTo(output) }
        }
        return load()
    }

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
