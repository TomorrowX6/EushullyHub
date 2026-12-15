package io.github.eushullyhub

import org.json.JSONObject
import java.net.HttpURLConnection
import java.net.URL
import java.util.Locale

object UpdateCheck {
    const val REPO_WEB = "https://github.com/TomorrowX6/EushullyHub"
    private const val API = "https://api.github.com/repos/TomorrowX6/EushullyHub"
    private val releaseTag = Regex("[A-Za-z0-9._-]{1,64}")
    private val buildCommit = Regex("[0-9a-fA-F]{40}")
    private val semverPrefix = Regex("""^[vV]?(\d+)\.(\d+)(?:\.(\d+))?(?:-([0-9A-Za-z.-]+))?(?:\+[0-9A-Za-z.-]+)?""")
    private val gitBuildSuffix = Regex("""^(?:[0-9a-fA-F]{4,40}|dev)$""", RegexOption.IGNORE_CASE)
    private val sha256Pattern = Regex("[0-9a-fA-F]{64}")

    data class ReleaseInfo(
        val tag: String,
        val title: String,
        val notes: String,
        val releaseUrl: String,
        val downloadUrls: List<String>,
        val apkName: String,
        val apkSize: Long,
        val sha256: String?
    )

    sealed class CheckResult {
        data class UpdateAvailable(val release: ReleaseInfo) : CheckResult()
        object UpToDate : CheckResult()
        data class Failed(val reason: String?) : CheckResult()
    }

    private data class HttpJsonResult(val code: Int, val json: JSONObject?)

    fun releaseUrl(tag: String): String = "$REPO_WEB/releases/tag/$tag"

    fun latestReleasesWebUrl(): String = "$REPO_WEB/releases/latest"

    fun isValidTag(tag: String): Boolean =
        releaseTag.matches(tag) && !tag.contains("..") && tag != "."

    fun isBehind(comparison: JSONObject): Boolean =
        comparison.optString("status") == "behind"

    fun compareUrl(commit: String, tag: String): String? =
        if (buildCommit.matches(commit) && isValidTag(tag)) {
            "$API/compare/$tag...$commit?per_page=1"
        } else null

    internal data class Semver(
        val major: Int,
        val minor: Int,
        val patch: Int,
        val prerelease: List<String> = emptyList()
    ) : Comparable<Semver> {
        override fun compareTo(other: Semver): Int {
            if (major != other.major) return major.compareTo(other.major)
            if (minor != other.minor) return minor.compareTo(other.minor)
            if (patch != other.patch) return patch.compareTo(other.patch)
            val aPre = prerelease
            val bPre = other.prerelease
            if (aPre.isEmpty() && bPre.isEmpty()) return 0
            if (aPre.isEmpty()) return 1
            if (bPre.isEmpty()) return -1
            val n = minOf(aPre.size, bPre.size)
            for (i in 0 until n) {
                val ai = aPre[i]
                val bi = bPre[i]
                if (ai == bi) continue
                val aNum = ai.toLongOrNull()
                val bNum = bi.toLongOrNull()
                return when {
                    aNum != null && bNum != null -> aNum.compareTo(bNum)
                    aNum != null -> -1
                    bNum != null -> 1
                    else -> ai.compareTo(bi)
                }
            }
            return aPre.size.compareTo(bPre.size)
        }
    }

    internal fun parseSemver(raw: String?): Semver? {
        val beforeBuildMeta = raw?.trim().orEmpty().substringBefore('+')
        val m = semverPrefix.find(beforeBuildMeta) ?: return null
        val major = m.groupValues[1].toIntOrNull() ?: return null
        val minor = m.groupValues[2].toIntOrNull() ?: return null
        val patch = m.groupValues[3].toIntOrNull() ?: 0
        val preRaw = m.groupValues[4]
        val pre = if (preRaw.isNotEmpty() && !gitBuildSuffix.matches(preRaw)) {
            preRaw.split('.').filter { it.isNotEmpty() }
        } else {
            emptyList()
        }
        return Semver(major, minor, patch, pre)
    }

    internal fun parseSemverTriple(raw: String?): Triple<Int, Int, Int>? {
        val v = parseSemver(raw) ?: return null
        return Triple(v.major, v.minor, v.patch)
    }

    internal fun isNewerSemver(candidate: String, baseline: String): Boolean {
        val a = parseSemver(candidate) ?: return false
        val b = parseSemver(baseline) ?: return false
        return a > b
    }

    private fun isSafeApkFilename(name: String): Boolean =
        name.isNotEmpty() &&
            !name.contains('/') &&
            !name.contains('\\') &&
            !name.contains("..") &&
            name.endsWith(".apk", ignoreCase = true)

    private fun parseAssetSha256(digest: String): String? {
        val trimmed = digest.trim()
        val hex = if (trimmed.startsWith("sha256:", ignoreCase = true)) {
            trimmed.substring(7).trim()
        } else {
            return null
        }
        return hex.takeIf { sha256Pattern.matches(it) }?.lowercase(Locale.ROOT)
    }

    fun parseGitHubRelease(json: JSONObject): ReleaseInfo? {
        val tag = json.optString("tag_name").trim()
        if (!isValidTag(tag)) return null

        val title = json.optString("name").trim().ifEmpty { "EushullyHub $tag" }
        val notes = json.optString("body").trim()
        val rawUrl = json.optString("html_url").trim()
        val htmlUrl = if (rawUrl.startsWith("$REPO_WEB/")) rawUrl else releaseUrl(tag)

        var chosenName = ""
        var chosenUrl = ""
        var chosenSize = 0L
        var chosenSha256: String? = null
        val assets = json.optJSONArray("assets")
        if (assets != null) {
            for (i in 0 until assets.length()) {
                val asset = assets.optJSONObject(i) ?: continue
                val name = asset.optString("name").trim()
                val url = asset.optString("browser_download_url").trim()
                if (!isSafeApkFilename(name) || !url.startsWith("https://")) continue
                val size = asset.optLong("size", 0L).coerceAtLeast(0L)
                val sha = parseAssetSha256(asset.optString("digest"))
                val isPreferred = name.contains("arm64", ignoreCase = true)
                if (chosenUrl.isEmpty() || isPreferred) {
                    chosenName = name
                    chosenUrl = url
                    chosenSize = size
                    chosenSha256 = sha
                    if (isPreferred) break
                }
            }
        }

        val apkName = chosenName.ifEmpty { "EushullyHub-$tag-arm64-v8a.apk" }
        val urls = if (chosenUrl.isNotEmpty()) listOf(chosenUrl) else emptyList()
        return ReleaseInfo(
            tag = tag,
            title = title,
            notes = notes,
            releaseUrl = htmlUrl,
            downloadUrls = urls,
            apkName = apkName,
            apkSize = chosenSize,
            sha256 = chosenSha256
        )
    }

    private fun fetchJson(url: String, timeoutMs: Int = 6_000): HttpJsonResult {
        val connection = URL(url).openConnection() as HttpURLConnection
        try {
            connection.connectTimeout = timeoutMs
            connection.readTimeout = timeoutMs
            connection.setRequestProperty("User-Agent", "EushullyHub/${BuildConfig.VERSION_NAME}")
            connection.setRequestProperty("Accept", "application/vnd.github+json, application/json")
            val code = connection.responseCode
            if (code != HttpURLConnection.HTTP_OK) {
                return HttpJsonResult(code, null)
            }
            val body = connection.inputStream.bufferedReader().use { it.readText() }
            return HttpJsonResult(code, JSONObject(body))
        } finally {
            connection.disconnect()
        }
    }

    private fun tryFetchJson(url: String, timeoutMs: Int = 6_000): HttpJsonResult = try {
        fetchJson(url, timeoutMs)
    } catch (_: Exception) {
        HttpJsonResult(-1, null)
    }

    fun checkForUpdate(
        currentCommit: String = BuildConfig.GIT_COMMIT,
        currentVersion: String = BuildConfig.VERSION_NAME
    ): CheckResult {
        val latestResp = tryFetchJson("$API/releases/latest", timeoutMs = 6_000)
        if (latestResp.code == HttpURLConnection.HTTP_NOT_FOUND) {
            return CheckResult.UpToDate
        }
        val latestJson = latestResp.json ?: return CheckResult.Failed("network")
        val parsed = parseGitHubRelease(latestJson) ?: return CheckResult.Failed("parse")

        if (isNewerSemver(currentVersion, parsed.tag)) {
            return CheckResult.UpToDate
        }

        val cmpUrl = compareUrl(currentCommit, parsed.tag)
        val updateAvailable = if (cmpUrl != null) {
            val cmpJson = tryFetchJson(cmpUrl, timeoutMs = 5_000).json
            if (cmpJson != null) {
                when (cmpJson.optString("status")) {
                    "behind" -> true
                    "identical", "ahead" -> false
                    else -> isNewerSemver(parsed.tag, currentVersion)
                }
            } else {
                isNewerSemver(parsed.tag, currentVersion)
            }
        } else {
            isNewerSemver(parsed.tag, currentVersion)
        }

        return if (updateAvailable) {
            CheckResult.UpdateAvailable(parsed)
        } else {
            CheckResult.UpToDate
        }
    }

    fun fetchNewRelease(
        commit: String = BuildConfig.GIT_COMMIT,
        currentVersion: String = BuildConfig.VERSION_NAME
    ): String? = when (val res = checkForUpdate(commit, currentVersion)) {
        is CheckResult.UpdateAvailable -> res.release.tag
        else -> null
    }
}
