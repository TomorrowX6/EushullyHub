package io.github.eushullyhub

import android.os.Bundle
import android.view.MenuItem
import android.widget.TextView
import java.io.BufferedReader

class LicensesActivity : ThemedActivity() {
    companion object {
        const val EXTRA_DISPLAY_NAME = "DISPLAY_NAME"
        const val EXTRA_FILE_NAME = "FILE_NAME"
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_licenses)
        actionBar?.setDisplayHomeAsUpEnabled(true)

        val displayName = intent.getStringExtra(EXTRA_DISPLAY_NAME)
        actionBar?.title = displayName?.takeIf { it.isNotBlank() } ?: getString(R.string.action_licenses)

        val fileName = intent.getStringExtra(EXTRA_FILE_NAME)?.takeIf {
            it.isNotBlank() && !it.contains('/') && !it.contains('\\') && it != "." && it != ".."
        } ?: "eushullyhub"
        val text = try {
            assets.open("licenses/$fileName").bufferedReader().use(BufferedReader::readText)
        } catch (_: Exception) {
            ""
        }
        findViewById<TextView>(R.id.license_text).text = text
    }

    override fun onOptionsItemSelected(item: MenuItem): Boolean {
        if (item.itemId == android.R.id.home) {
            finish()
            return true
        }
        return super.onOptionsItemSelected(item)
    }
}
