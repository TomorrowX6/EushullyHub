package io.github.eushullyhub

import android.content.Intent
import android.os.Bundle
import android.view.MenuItem
import android.widget.ListView
import android.widget.SimpleAdapter

class LicensesMenuActivity : ThemedActivity() {
    class Entry(val displayName: String, val fileName: String, val url: String)

    private val entries: ArrayList<Entry> = arrayListOf(
        Entry("EushullyHub", "eushullyhub", "https://github.com/TomorrowX6/EushullyHub"),
        Entry("OpenMaidEngine", "openmaidengine", "https://github.com/OpenMaid/OpenMaidEngine"),
        Entry("AliceHub", "alicehub", "https://github.com/TomorrowX6/AliceHub"),
        Entry("SDL2", "SDL", "https://www.libsdl.org/"),
        Entry("FreeType", "freetype", "https://freetype.org/"),
        Entry("libogg", "libogg", "https://xiph.org/ogg/"),
        Entry("libvorbis", "libvorbis", "https://xiph.org/vorbis/"),
        Entry("FFmpeg", "ffmpeg", "https://ffmpeg.org/"),
        Entry("libarchive", "libarchive", "https://www.libarchive.org/"),
        Entry("mbedTLS", "mbedtls", "https://www.trustedfirmware.org/projects/mbed-tls/"),
        Entry("libsmb2", "libsmb2", "https://github.com/sahlberg/libsmb2"),
        Entry("libnfs", "libnfs", "https://github.com/sahlberg/libnfs"),
        Entry("libssh2", "libssh2", "https://libssh2.org/"),
        Entry("XZ Utils (liblzma)", "xz", "https://tukaani.org/xz/"),
        Entry(".NET Runtime (NativeAOT)", "dotnet", "https://github.com/dotnet/runtime"),
        Entry("GARbro (AGF Decoder)", "garbro", "https://github.com/morkt/GARbro"),
        Entry("Noto Sans JP", "noto-sans-jp", "https://fonts.google.com/noto/specimen/Noto+Sans+JP"),
    )

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_licenses_menu)
        actionBar?.setDisplayHomeAsUpEnabled(true)

        val items = entries.map { mapOf("name" to it.displayName, "url" to it.url) }
        val listView = findViewById<ListView>(R.id.list)
        listView.adapter = SimpleAdapter(
            this, items, R.layout.list_item_entry,
            arrayOf("name", "url"), intArrayOf(R.id.title, R.id.meta)
        )
        listView.setOnItemClickListener { _, _, pos, _ ->
            val intent = Intent(this, LicensesActivity::class.java).apply {
                putExtra(LicensesActivity.EXTRA_DISPLAY_NAME, entries[pos].displayName)
                putExtra(LicensesActivity.EXTRA_FILE_NAME, entries[pos].fileName)
            }
            startActivity(intent)
        }
    }

    override fun onOptionsItemSelected(item: MenuItem): Boolean {
        if (item.itemId == android.R.id.home) {
            finish()
            return true
        }
        return super.onOptionsItemSelected(item)
    }
}
