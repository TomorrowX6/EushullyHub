package io.github.eushullyhub;

import android.content.Context;
import android.content.Intent;
import android.net.Uri;
import android.view.View;
import android.widget.ListView;

import org.junit.Rule;
import org.junit.Test;
import org.junit.rules.TemporaryFolder;
import org.junit.runner.RunWith;
import org.robolectric.Robolectric;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.RuntimeEnvironment;
import org.robolectric.Shadows;
import org.robolectric.annotation.Config;

import java.io.File;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;

import static org.junit.Assert.assertArrayEquals;
import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertTrue;

@RunWith(RobolectricTestRunner.class)
@Config(sdk = 34)
public class GameFontSettingsTest {
    @Rule
    public final TemporaryFolder tmp = new TemporaryFolder();

    private static void write(File file, String content) throws Exception {
        File parent = file.getParentFile();
        if (parent != null && !parent.exists()) {
            assertTrue(parent.mkdirs());
        }
        Files.write(file.toPath(), content.getBytes(StandardCharsets.UTF_8));
    }

    @Test
    public void acceptsOnlySupportedFontFiles() {
        assertTrue(GameFontSettings.INSTANCE.isSupportedFontName("font.ttf"));
        assertTrue(GameFontSettings.INSTANCE.isSupportedFontName("FONT.OTF"));
        assertTrue(GameFontSettings.INSTANCE.isSupportedFontName("collection.ttc"));
        assertTrue(GameFontSettings.INSTANCE.isSupportedFontName("collection.otc"));
        assertFalse(GameFontSettings.INSTANCE.isSupportedFontName("font.woff"));
        assertFalse(GameFontSettings.INSTANCE.isSupportedFontName("font.zip"));
        assertFalse(GameFontSettings.INSTANCE.isSupportedFontName("font"));
        assertFalse(GameFontSettings.INSTANCE.isSupportedFontName(".ttf"));
        assertFalse(GameFontSettings.INSTANCE.isSupportedFontName(null));
    }

    @Test
    public void sanitizesImportedNamesAgainstPathTraversal() {
        assertEquals("font.ttf", GameFontSettings.INSTANCE.sanitizeFontFileName("font.ttf"));
        assertEquals("font.otf", GameFontSettings.INSTANCE.sanitizeFontFileName("dir/font.otf"));
        assertEquals("font.ttf", GameFontSettings.INSTANCE.sanitizeFontFileName("C:\\fonts\\font.ttf"));
        assertEquals("Font (1).ttf", GameFontSettings.INSTANCE.sanitizeFontFileName("Font (1).ttf"));
        assertEquals("escape.ttf", GameFontSettings.INSTANCE.sanitizeFontFileName("../escape.ttf"));
        assertNull(GameFontSettings.INSTANCE.sanitizeFontFileName("font.txt"));
        assertNull(GameFontSettings.INSTANCE.sanitizeFontFileName(".hidden.ttf"));
        assertNull(GameFontSettings.INSTANCE.sanitizeFontFileName("   "));
        assertNull(GameFontSettings.INSTANCE.sanitizeFontFileName(null));
    }

    @Test
    public void storesSelectionPerGameKey() {
        Context context = RuntimeEnvironment.getApplication();
        GameFontSettings.INSTANCE.setSelectedFont(context, "bg0", "A.ttf");
        GameFontSettings.INSTANCE.setSelectedFont(context, "kamidori", "B.otf");

        assertEquals("A.ttf", GameFontSettings.INSTANCE.getSelectedFontName(context, "bg0"));
        assertEquals("B.otf", GameFontSettings.INSTANCE.getSelectedFontName(context, "kamidori"));
        assertNull(GameFontSettings.INSTANCE.getSelectedFontName(context, "amayui"));

        GameFontSettings.INSTANCE.setSelectedFont(context, "bg0", null);
        assertNull(GameFontSettings.INSTANCE.getSelectedFontName(context, "bg0"));

        GameFontSettings.INSTANCE.setSelectedFont(context, "bg0", "A.ttf");
        GameFontSettings.INSTANCE.setSelectedFont(context, "bg0", "bad.txt");
        assertNull(GameFontSettings.INSTANCE.getSelectedFontName(context, "bg0"));
    }

    @Test
    public void libraryLivesNextToGamesAndSaves() {
        Context context = RuntimeEnvironment.getApplication();
        File root = GameFontSettings.INSTANCE.fontsRoot(context);
        assertNotNull(root);
        assertTrue(root.isDirectory());
        assertEquals(GameFontSettings.FONTS_DIR_NAME, root.getName());
        assertEquals(AppStorage.INSTANCE.rootDir(context), root.getParentFile());
    }

    @Test
    public void importsFontsAndDeduplicatesIdenticalFiles() throws Exception {
        Context context = RuntimeEnvironment.getApplication();
        File source = tmp.newFile("My Font.ttf");
        write(source, "fake-font-data");

        File first = GameFontSettings.INSTANCE.importFont(context, Uri.fromFile(source));
        assertEquals("My Font.ttf", first.getName());
        assertTrue(first.isFile());
        assertEquals(GameFontSettings.INSTANCE.fontsRoot(context), first.getParentFile());

        File second = GameFontSettings.INSTANCE.importFont(context, Uri.fromFile(source));
        assertEquals(first.getAbsolutePath(), second.getAbsolutePath());
        assertEquals(1, GameFontSettings.INSTANCE.listFonts(context).size());

        File sameLenDir = tmp.newFolder("sameLen");
        File sameLen = new File(sameLenDir, "My Font.ttf");
        write(sameLen, "FAKE-FONT-DATA");
        assertEquals(source.length(), sameLen.length());
        File sameLenImported = GameFontSettings.INSTANCE.importFont(context, Uri.fromFile(sameLen));
        assertEquals("My Font (1).ttf", sameLenImported.getName());
        assertEquals("FAKE-FONT-DATA", new String(Files.readAllBytes(sameLenImported.toPath()), StandardCharsets.UTF_8));
        assertEquals("fake-font-data", new String(Files.readAllBytes(first.toPath()), StandardCharsets.UTF_8));
        assertEquals(2, GameFontSettings.INSTANCE.listFonts(context).size());

        File otherDir = tmp.newFolder("other");
        File other = new File(otherDir, "My Font.ttf");
        write(other, "different-font-data-longer");
        File renamed = GameFontSettings.INSTANCE.importFont(context, Uri.fromFile(other));
        assertEquals("My Font (2).ttf", renamed.getName());
        assertEquals(3, GameFontSettings.INSTANCE.listFonts(context).size());
    }

    @Test
    public void runningFontMarkerTracksDefaultAndCustomPaths() {
        assertEquals("default", GameFontSettings.INSTANCE.runningMarkerValue(null));
        assertEquals("default", GameFontSettings.INSTANCE.runningMarkerValue("   "));
        assertEquals("/fonts/a.ttf", GameFontSettings.INSTANCE.runningMarkerValue("/fonts/a.ttf"));
    }

    @Test(expected = IllegalArgumentException.class)
    public void rejectsUnsupportedImport() throws Exception {
        Context context = RuntimeEnvironment.getApplication();
        File source = tmp.newFile("notes.txt");
        write(source, "not a font");
        GameFontSettings.INSTANCE.importFont(context, Uri.fromFile(source));
    }

    @Test
    public void deletesOnlyLibraryFonts() throws Exception {
        Context context = RuntimeEnvironment.getApplication();
        File libraryFont = new File(GameFontSettings.INSTANCE.fontsRoot(context), "Lib.ttf");
        write(libraryFont, "data");
        File outside = tmp.newFile("Outside.ttf");
        write(outside, "data");

        GameFontSettings.INSTANCE.setSelectedFont(context, "bg0", "Lib.ttf");
        assertTrue(GameFontSettings.INSTANCE.deleteFont(context, libraryFont));
        assertFalse(libraryFont.exists());
        assertFalse(GameFontSettings.INSTANCE.deleteFont(context, outside));
        assertTrue(outside.exists());
    }

    @Test
    public void stagesCustomFontIntoActiveFontDirAndCleansUpOnDefault() throws Exception {
        Context context = RuntimeEnvironment.getApplication();
        File customFont = tmp.newFile("CustomSerif.otf");
        byte[] payload = "OTTO-fake-font-bytes".getBytes(StandardCharsets.UTF_8);
        Files.write(customFont.toPath(), payload);

        String baseDir = AppStorage.INSTANCE.fontsDir(context).getAbsolutePath();
        String stagedArg = GameFontSettings.INSTANCE.prepareEngineFontDirArg(
                context, customFont.getAbsolutePath(), baseDir);
        File activeDir = new File(context.getCacheDir(), "active_font");
        assertEquals(activeDir.getAbsolutePath() + ":" + baseDir, stagedArg);

        File sans = new File(activeDir, "NotoSansCJK-Regular.ttc");
        File serif = new File(activeDir, "NotoSerifCJK-Regular.ttc");
        assertTrue(sans.isFile());
        assertTrue(serif.isFile());
        assertArrayEquals(payload, Files.readAllBytes(sans.toPath()));
        assertArrayEquals(payload, Files.readAllBytes(serif.toPath()));

        String defaultArg = GameFontSettings.INSTANCE.prepareEngineFontDirArg(context, "", baseDir);
        assertEquals(baseDir, defaultArg);
        assertFalse(sans.exists());
        assertFalse(serif.exists());
    }

    @Test
    public void fontScreenListsLibraryAndAppliesSelection() throws Exception {
        Context context = RuntimeEnvironment.getApplication();
        File font = new File(GameFontSettings.INSTANCE.fontsRoot(context), "Ui.ttf");
        write(font, "data");
        GameFontSettings.INSTANCE.setSelectedFont(context, "bg0", null);

        Intent intent = new Intent(context, FontSettingsActivity.class);
        intent.putExtra(FontSettingsActivity.EXTRA_GAME_KEY, "bg0");
        intent.putExtra(FontSettingsActivity.EXTRA_GAME_ID, "bg0");
        intent.putExtra(FontSettingsActivity.EXTRA_GAME_TITLE, "Font UI Test");
        FontSettingsActivity activity = Robolectric
                .buildActivity(FontSettingsActivity.class, intent).create().resume().get();
        ListView list = activity.findViewById(R.id.font_file_list);
        assertNotNull(list);
        long deadline = System.nanoTime() + java.util.concurrent.TimeUnit.SECONDS.toNanos(5);
        while (list.getAdapter().getCount() < 3 && System.nanoTime() < deadline) {
            Shadows.shadowOf(android.os.Looper.getMainLooper()).idle();
            Thread.yield();
        }
        assertEquals(3, list.getAdapter().getCount());

        View fontRow = list.getAdapter().getView(2, null, list);
        list.performItemClick(fontRow, 2, list.getAdapter().getItemId(2));
        assertEquals("Ui.ttf", GameFontSettings.INSTANCE.getSelectedFontName(context, "bg0"));

        View defaultRow = list.getAdapter().getView(1, null, list);
        list.performItemClick(defaultRow, 1, list.getAdapter().getItemId(1));
        assertNull(GameFontSettings.INSTANCE.getSelectedFontName(context, "bg0"));
    }
}
