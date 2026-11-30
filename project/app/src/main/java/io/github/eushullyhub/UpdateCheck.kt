package io.github.eushullyhub

import org.json.JSONObject
import java.net.HttpURLConnection
import java.net.URL

object UpdateCheck {
    private const val REPO_WEB = "https://github.com/TomorrowX6/EushullyHub"
    private const val API = "https://api.github.com/repos/TomorrowX6/EushullyHub"
    private val releaseTag = Regex("[A-Za-z0-9._-]{1,64}")
    private val buildCommit = Regex("[0-9a-fA-F]{40}")
    private val semverPrefix = Regex("""^[vV]?(\d+)\.(\d+)(?:\.(\d+))?""")

    data class ReleaseInfo(
        val tag: String,
        val title: String,
        val body: String,
        val htmlUrl: String
    )

    sealed class CheckResult {
        data class UpdateAvailable(val release: ReleaseInfo) : CheckResult()
        data class UpToDate(val latestTag: String?) : CheckResult()
        object Failed : CheckResult()
    }

    private data class HttpJsonResult(val code: Int, val json: JSONObject?)

    fun releaseUrl(tag: String): String = "$REPO_WEB/releases/tag/$tag"

    fun compareUrl(commit: String, tag: String): String? =
        if (buildCommit.matches(commit) && isValidTag(tag)) {
            "$API/compare/$tag...$commit?per_page=1"
        } else null

    fun isValidTag(tag: String): Boolean =
        releaseTag.matches(tag) && !tag.contains("..") && tag != "."

    fun isBehind(comparison: JSONObject): Boolean =
        comparison.optString("status") == "behind"

    internal fun parseSemverTriple(raw: String?): Triple<Int, Int, Int>? {
        val m = semverPrefix.find(raw?.trim().orEmpty()) ?: return null
        val major = m.groupValues[1].toIntOrNull() ?: return null
        val minor = m.groupValues[2].toIntOrNull() ?: return null
        val patch = m.groupValues[3].toIntOrNull() ?: 0
        return Triple(major, minor, patch)
    }

    internal fun isNewerSemver(latestTag: String, currentVersion: String): Boolean {
        val latest = parseSemverTriple(latestTag) ?: return false
        val current = parseSemverTriple(currentVersion) ?: return false
        if (latest.first != current.first) return latest.first > current.first
        if (latest.second != current.second) return latest.second > current.second
        return latest.third > current.third
    }

    private fun fetchJson(url: String): HttpJsonResult {
        val connection = URL(url).openConnection() as HttpURLConnection
        try {
            connection.connectTimeout = 6_000
            connection.readTimeout = 6_000
            connection.setRequestProperty("User-Agent", "EushullyHub/${BuildConfig.VERSION_NAME}")
            connection.setRequestProperty("Accept", "application/vnd.github+json")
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

    fun checkForUpdate(
        commit: String = BuildConfig.GIT_COMMIT,
        currentVersion: String = BuildConfig.VERSION_NAME
    ): CheckResult {
        return try {
            val latestResp = fetchJson("$API/releases/latest")
            if (latestResp.code == HttpURLConnection.HTTP_NOT_FOUND) {
                return CheckResult.UpToDate(null)
            }
            val latestJson = latestResp.json ?: return CheckResult.Failed
            val tag = latestJson.optString("tag_name").trim()
            if (!isValidTag(tag)) {
                return CheckResult.Failed
            }
            val rawUrl = latestJson.optString("html_url").trim()
            val safeUrl = if (rawUrl.startsWith("$REPO_WEB/")) rawUrl else releaseUrl(tag)
            val info = ReleaseInfo(
                tag = tag,
                title = latestJson.optString("name").trim().ifEmpty { tag },
                body = latestJson.optString("body").trim(),
                htmlUrl = safeUrl
            )
            val compareUrl = compareUrl(commit, tag)
            val updateAvailable = if (compareUrl != null) {
                val cmp = fetchJson(compareUrl)
                val cmpJson = cmp.json
                if (cmpJson != null) {
                    when (cmpJson.optString("status")) {
                        "behind" -> true
                        "identical", "ahead" -> false
                        else -> isNewerSemver(tag, currentVersion)
                    }
                } else {
                    isNewerSemver(tag, currentVersion)
                }
            } else {
                isNewerSemver(tag, currentVersion)
            }
            if (updateAvailable) {
                CheckResult.UpdateAvailable(info)
            } else {
                CheckResult.UpToDate(tag)
            }
        } catch (_: Exception) {
            CheckResult.Failed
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
