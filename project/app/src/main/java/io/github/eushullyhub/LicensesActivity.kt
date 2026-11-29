package io.github.eushullyhub

import android.os.Bundle
import android.view.MenuItem
import android.widget.TextView

class LicensesActivity : ThemedActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_licenses)
        actionBar?.setDisplayHomeAsUpEnabled(true)
        title = getString(R.string.action_licenses)

        findViewById<TextView>(R.id.license_text).text = """
EushullyHub
Multi-platform native launcher for Eushully AGE (SYS4) games.
UI design system, Material You palettes, and gamepad stack adapted from TomorrowX6/AliceHub.

Third-Party Components:

1. OpenMaidEngine (https://github.com/OpenMaid/OpenMaidEngine)
   License: MIT License
   Clean-room AGE (SYS4) VM, opcode tables, asset store, graphics compositor, text & save runtime.
   Compiled natively with .NET 10 NativeAOT.

2. SDL2 (Simple DirectMedia Layer)
   License: zlib License

3. FreeType 2
   License: FreeType License (FTL) / GPLv2

4. libogg & libvorbis
   License: BSD-3-Clause

5. libarchive & xz
   License: BSD-2-Clause / 0BSD

6. .NET NativeAOT Runtime
   License: MIT License

EushullyHub ships zero proprietary game data. Users must provide legally owned game installations.
        """.trimIndent()
    }

    override fun onOptionsItemSelected(item: MenuItem): Boolean {
        if (item.itemId == android.R.id.home) {
            finish()
            return true
        }
        return super.onOptionsItemSelected(item)
    }
}
