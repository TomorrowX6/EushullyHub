package io.github.eushullyhub;

import android.content.Context;
import android.net.Uri;
import android.os.Environment;

import org.junit.After;
import org.junit.Before;
import org.junit.Test;
import org.junit.runner.RunWith;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.RuntimeEnvironment;
import org.robolectric.annotation.Config;

import java.io.File;
import java.io.FileOutputStream;
import java.nio.charset.Charset;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.util.Collections;
import java.util.HashMap;
import java.util.List;
import java.util.Map;

import kotlin.Pair;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotEquals;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertTrue;

@RunWith(RobolectricTestRunner.class)
@Config(sdk = {33})
public class LinkedGameStorageTest {
    private static final Charset CP932 = Charset.forName("windows-31j");

    private Context context;
    private File tempRoot;
    private File managedGamesRoot;
    private File sdCardRoot;

    @Before
    public void setUp() throws Exception {
        context = RuntimeEnvironment.getApplication();
        LinkedGameStorage.clearAllForTest(context);
        GameList.INSTANCE.invalidateScanCache(context);
        tempRoot = Files.createTempDirectory("eushullyhub_linked_test").toFile();
        managedGamesRoot = new File(tempRoot, "managed/games");
        assertTrue(managedGamesRoot.mkdirs());
        sdCardRoot = new File(tempRoot, "sd_card_1234");
        assertTrue(sdCardRoot.mkdirs());
    }

    @After
    public void tearDown() {
        LinkedGameStorage.clearAllForTest(context);
        GameList.INSTANCE.invalidateScanCache(context);
        deleteRecursively(tempRoot);
    }

    private static void deleteRecursively(File f) {
        if (f == null || !f.exists()) return;
        File[] children = f.listFiles();
        if (children != null) {
            for (File c : children) {
                if (Files.isSymbolicLink(c.toPath())) {
                    c.delete();
                } else {
                    deleteRecursively(c);
                }
            }
        }
        f.delete();
    }

    private static void writeBytes(File f, byte[] data) throws Exception {
        File p = f.getParentFile();
        if (p != null && !p.isDirectory()) p.mkdirs();
        try (FileOutputStream fos = new FileOutputStream(f)) {
            fos.write(data);
        }
    }

    private static byte[] buildSys3Or4IniBytes(String revision, String title) {
        byte[] buf = new byte[320];
        byte[] revBytes = revision.getBytes(StandardCharsets.US_ASCII);
        System.arraycopy(revBytes, 0, buf, 0, Math.min(revBytes.length, 7));
        if (title != null && !title.isEmpty()) {
            byte[] titleBytes = title.getBytes(CP932);
            System.arraycopy(titleBytes, 0, buf, 8, Math.min(titleBytes.length, 255));
        }
        return buf;
    }

    private static byte[] buildSys5IniBytes(String revision, String title) {
        byte[] buf = new byte[512];
        byte[] revBytes = revision.getBytes(StandardCharsets.UTF_16LE);
        System.arraycopy(revBytes, 0, buf, 0, Math.min(revBytes.length, 14));
        if (title != null && !title.isEmpty()) {
            byte[] titleBytes = title.getBytes(StandardCharsets.UTF_16LE);
            System.arraycopy(titleBytes, 0, buf, 16, Math.min(titleBytes.length, 0x1CE));
        }
        return buf;
    }

    private static void createSys4Game(File dir, String revision, String title, boolean withAlf) throws Exception {
        dir.mkdirs();
        writeBytes(new File(dir, "SYS4INI.BIN"), buildSys3Or4IniBytes(revision, title));
        if (withAlf) {
            writeBytes(new File(dir, "DATA0.ALF"), new byte[64]);
        }
    }

    private static void createSys3Game(File dir, String revision, String title) throws Exception {
        dir.mkdirs();
        writeBytes(new File(dir, "SYS3INI.BIN"), buildSys3Or4IniBytes(revision, title));
        writeBytes(new File(dir, "DATA0.ALF"), new byte[64]);
    }

    private static void createSys5Game(File dir, String revision, String title) throws Exception {
        dir.mkdirs();
        writeBytes(new File(dir, "SYS5INI.BIN"), buildSys5IniBytes(revision, title));
        writeBytes(new File(dir, "DATA0.ALF"), new byte[64]);
    }

    @Test
    public void resolveDocumentId_supportsPrimaryHomeSdCardRawAndBlocksTraversal() {
        File primary = new File(tempRoot, "primary");
        assertTrue(primary.mkdirs());
        Map<String, File> volumes = new HashMap<>();
        volumes.put("1A2B-3C4D", sdCardRoot);
        String auth = "com.android.externalstorage.documents";

        assertEquals(
                new File(primary, "Games/ikusa_megami_zero").getPath(),
                LinkedGameStorage.resolveDocumentIdToFile(context, auth, "primary:Games/ikusa_megami_zero", primary, volumes).getPath()
        );
        assertEquals(
                new File(new File(primary, Environment.DIRECTORY_DOCUMENTS), "Eushully/kamidori").getPath(),
                LinkedGameStorage.resolveDocumentIdToFile(context, auth, "home:Eushully/kamidori", primary, volumes).getPath()
        );
        assertEquals(
                new File(sdCardRoot, "EushullyGames/bg0").getPath(),
                LinkedGameStorage.resolveDocumentIdToFile(context, auth, "1A2B-3C4D:EushullyGames/bg0", primary, volumes).getPath()
        );
        assertEquals(
                "/storage/1A2B-3C4D/Games",
                LinkedGameStorage.resolveDocumentIdToFile(
                        context, "com.android.providers.downloads.documents", "raw:/storage/1A2B-3C4D/Games", primary, volumes
                ).getPath()
        );
        assertEquals(
                "/storage/emulated/0/Games",
                LinkedGameStorage.resolveTreeUriToFile(
                        context, Uri.parse("file:///storage/emulated/0/Games"), primary, volumes
                ).getPath()
        );

        // Security checks: traversal, NUL byte, unknown authority
        assertNull(LinkedGameStorage.resolveDocumentIdToFile(context, auth, "primary:Games/../../etc", primary, volumes));
        assertNull(LinkedGameStorage.resolveDocumentIdToFile(context, auth, "primary:Games/\u0000evil", primary, volumes));
        assertNull(LinkedGameStorage.resolveDocumentIdToFile(context, "com.example.other", "primary:Games/bg0", primary, volumes));
    }

    @Test
    public void resolveManualPath_normalizesQuotesAndSdcardShortcut() {
        File primaryRoot = Environment.getExternalStorageDirectory();
        assertEquals("/storage/1A2B-3C4D/Games", LinkedGameStorage.resolveManualPath("  \"/storage/1A2B-3C4D/Games\"  ").getPath());
        assertEquals(new File(primaryRoot, "Games/bg0").getPath(), LinkedGameStorage.resolveManualPath("sdcard/Games/bg0").getPath());
        assertEquals(new File(primaryRoot, "Games/bg0").getPath(), LinkedGameStorage.resolveManualPath("/sdcard/Games/bg0").getPath());
        assertEquals(primaryRoot.getPath(), LinkedGameStorage.resolveManualPath("sdcard").getPath());
        assertNull(LinkedGameStorage.resolveManualPath("relative/path"));
        assertNull(LinkedGameStorage.resolveManualPath("   "));
        assertNull(LinkedGameStorage.resolveManualPath("/bad/\u0000path"));
    }

    @Test
    public void extractVolumeRootFromAppExternalDir_parsesRemovableVolumeRoot() {
        assertEquals(
                "/storage/1A2B-3C4D",
                LinkedGameStorage.extractVolumeRootFromAppExternalDir(
                        new File("/storage/1A2B-3C4D/Android/data/io.github.eushullyhub/files")
                ).getPath()
        );
        assertNull(LinkedGameStorage.extractVolumeRootFromAppExternalDir(new File("/data/user/0/io.github.eushullyhub/files")));
    }

    @Test
    public void inspectAndLink_singleDirectGame_andGenericWrapper() throws Exception {
        File bg0Outer = new File(sdCardRoot, "IkusaMegamiZero");
        File innerGame = new File(bg0Outer, "game");
        createSys4Game(innerGame, "S4IC415", "戦女神ZERO", true);
        List<File> managed = Collections.singletonList(managedGamesRoot);

        LinkInspectResult inspected = LinkedGameStorage.inspectLinkTarget(context, bg0Outer, null, managed);
        assertTrue("Expected SingleGame keeping outer IkusaMegamiZero dir, got " + inspected, inspected instanceof LinkInspectResult.SingleGame);
        assertEquals(
                LinkedGameStorage.normalizePath(bg0Outer),
                LinkedGameStorage.normalizePath(((LinkInspectResult.SingleGame) inspected).getGameDir())
        );

        LinkApplyResult applyRes = LinkedGameStorage.linkDirectory(context, bg0Outer, null, managed);
        assertNull(applyRes.getError());
        assertFalse(applyRes.getAlreadyLinked());
        assertEquals(1, applyRes.getAddedGames().size());

        List<LinkedGameStorage.ResolvedLinkedGame> resolved = LinkedGameStorage.INSTANCE.resolveLinkedGames$app_debug(context, managed);
        assertEquals(1, resolved.size());
        assertEquals(LinkedGameStorage.normalizePath(bg0Outer), LinkedGameStorage.normalizePath(resolved.get(0).getEntryDir()));
        assertEquals(LinkedGameStorage.normalizePath(innerGame), LinkedGameStorage.normalizePath(resolved.get(0).getGameRoot()));
        assertEquals("S4IC415", resolved.get(0).getHeader().getRevision());
    }

    @Test
    public void inspectAndLink_libraryFolder_discoversSys3Sys4Sys5AndUnlinksSingleWithoutDeletingFiles() throws Exception {
        File libDir = new File(sdCardRoot, "EushullyCollection");
        assertTrue(libDir.mkdirs());
        File bg0Dir = new File(libDir, "ikusa_megami_zero");
        File kuuteiDir = new File(libDir, "kuutei_senki");
        File hyakusenDir = new File(libDir, "wayblazer");
        File ignoredDir = new File(libDir, "directx");
        File hiddenDir = new File(libDir, ".hidden");
        File incompleteDir = new File(libDir, "ini_only_stub");

        createSys4Game(bg0Dir, "S4IC415", "戦女神ZERO", true);
        createSys3Game(kuuteiDir, "S3IC321", "空帝戦騎");
        createSys5Game(hyakusenDir, "S5IC502", "万千定数孤注破晓之刻");
        assertTrue(ignoredDir.mkdirs());
        writeBytes(new File(ignoredDir, "DXSETUP.exe"), new byte[8]);
        createSys4Game(hiddenDir, "S4IC433", "神採りアルケミーマイスター", true);
        // Stub with SYS4INI.BIN only and no .ALF / script .BIN must be ignored
        createSys4Game(incompleteDir, "S4IC422", "姫狩りダンジョンマイスター", false);
        List<File> managed = Collections.singletonList(managedGamesRoot);

        LinkApplyResult res = LinkedGameStorage.linkDirectory(context, libDir, null, managed);
        assertNull(res.getError());
        assertTrue(res.getLibraryAdded());
        assertEquals(3, res.getAddedGames().size());

        List<File> resolvedBefore = LinkedGameStorage.resolveLinkedGameDirs(context, managed);
        assertEquals(3, resolvedBefore.size());

        // Unlink ONLY bg0 from library: siblings remain linked, and NO files are deleted.
        assertTrue(LinkedGameStorage.unlinkGamePath(context, bg0Dir));
        assertTrue("Original bg0 directory must NEVER be deleted", bg0Dir.isDirectory());
        assertTrue("Original bg0 SYS4INI.BIN must NEVER be deleted", new File(bg0Dir, "SYS4INI.BIN").isFile());
        assertTrue("Original bg0 DATA0.ALF must NEVER be deleted", new File(bg0Dir, "DATA0.ALF").isFile());

        List<File> resolvedAfter = LinkedGameStorage.resolveLinkedGameDirs(context, managed);
        assertEquals(2, resolvedAfter.size());

        // Re-linking bg0 clears its exclusion cleanly.
        assertTrue(LinkedGameStorage.addGameEntry(context, bg0Dir));
        assertEquals(3, LinkedGameStorage.resolveLinkedGameDirs(context, managed).size());

        // Scoped linking from a library picks ONLY the requested target game!
        LinkedGameStorage.clearAllForTest(context);
        LinkApplyResult scoped = LinkedGameStorage.linkDirectory(context, libDir, "hyakusen", managed);
        assertNull(scoped.getError());
        assertFalse(scoped.getLibraryAdded());
        assertEquals(1, scoped.getAddedGames().size());
        assertEquals(LinkedGameStorage.normalizePath(hyakusenDir), LinkedGameStorage.normalizePath(scoped.getAddedGames().get(0)));
    }

    @Test
    public void inspectAndLink_rejectsManagedRootMissingEmptyStubAndWrongGame() throws Exception {
        List<File> managed = Collections.singletonList(managedGamesRoot);

        File managedGame = new File(managedGamesRoot, "bg0");
        createSys4Game(managedGame, "S4IC415", "戦女神ZERO", true);
        assertEquals(
                LinkError.ALREADY_MANAGED,
                LinkedGameStorage.linkDirectory(context, managedGame, null, managed).getError()
        );

        assertEquals(
                LinkError.NOT_FOUND,
                LinkedGameStorage.linkDirectory(context, new File(sdCardRoot, "does_not_exist"), null, managed).getError()
        );

        File emptyDir = new File(sdCardRoot, "empty");
        assertTrue(emptyDir.mkdirs());
        assertEquals(
                LinkError.NO_GAME_FOUND,
                LinkedGameStorage.linkDirectory(context, emptyDir, null, managed).getError()
        );

        File iniOnlyStub = new File(sdCardRoot, "stub_no_alf");
        createSys4Game(iniOnlyStub, "S4IC415", "戦女神ZERO", false);
        assertEquals(
                LinkError.NO_GAME_FOUND,
                LinkedGameStorage.linkDirectory(context, iniOnlyStub, null, managed).getError()
        );

        File bg0Dir = new File(sdCardRoot, "bg0_tf");
        createSys4Game(bg0Dir, "S4IC415", "戦女神ZERO", true);
        assertEquals(
                LinkError.WRONG_GAME,
                LinkedGameStorage.linkDirectory(context, bg0Dir, "kamidori", managed).getError()
        );

        // Matching built-in target succeeds
        assertNull(
                LinkedGameStorage.linkDirectory(context, bg0Dir, "bg0", managed).getError()
        );

        // Unrecognized header linked explicitly to a built-in target succeeds and records override
        File customVerita = new File(sdCardRoot, "fan_patched_verita");
        createSys4Game(customVerita, "S4IC499", "UnknownFanTitle", true);
        assertNull(
                LinkedGameStorage.linkDirectory(context, customVerita, "verita", managed).getError()
        );
    }

    @Test
    public void gameList_integratesLinkedBuiltInAndCustomGames_preservesCacheAndNeverDeletesExternalFiles() throws Exception {
        File customA = new File(sdCardRoot, "vol1/MysteryEushully");
        File customB = new File(sdCardRoot, "vol2/MysteryEushully");
        File bg0Ext = new File(sdCardRoot, "bg0_tf");
        createSys4Game(customA, "S4IC499", "CustomGameA", true);
        createSys4Game(customB, "S4IC498", "CustomGameB", true);
        createSys4Game(bg0Ext, "S4IC415", "戦女神ZERO", true);

        assertNull(LinkedGameStorage.linkDirectory(context, customA).getError());
        assertNull(LinkedGameStorage.linkDirectory(context, customB).getError());
        assertNull(LinkedGameStorage.linkDirectory(context, bg0Ext, "bg0").getError());

        List<InstalledGame> scanned = GameList.INSTANCE.scanAll(context, GameSortMode.CATALOG);
        InstalledGame bg0 = null;
        int customCount = 0;
        String firstCustomId = null;
        String secondCustomId = null;
        for (InstalledGame g : scanned) {
            if ("bg0".equals(g.getDescriptor().getId())) {
                bg0 = g;
            } else if (g.isLinked() && g.getDescriptor().getId().startsWith("custom_")) {
                customCount++;
                if (firstCustomId == null) firstCustomId = g.getDescriptor().getId();
                else secondCustomId = g.getDescriptor().getId();
            }
        }
        assertNotNull(bg0);
        assertTrue(bg0.isInstalled());
        assertTrue(bg0.isLinked());
        assertEquals(LinkedGameStorage.normalizePath(bg0Ext), LinkedGameStorage.normalizePath(bg0.getGameRoot()));

        // Two distinct external folders with identical basenames must receive distinct custom IDs & save dirs
        assertEquals(2, customCount);
        assertNotEquals(firstCustomId, secondCustomId);
        assertNotEquals(
                AppStorage.INSTANCE.gameSaveDir(context, firstCustomId).getAbsolutePath(),
                AppStorage.INSTANCE.gameSaveDir(context, secondCustomId).getAbsolutePath()
        );

        // Zero stray metadata/cache files written into external game directory
        assertFalse(new File(bg0Ext, ".nomedia").exists());

        // Snapshot cache preserves isLinked + linkedEntryPath across cold reload
        Pair<List<InstalledGame>, Boolean> cached = GameList.INSTANCE.loadCachedSnapshot(context, GameSortMode.CATALOG);
        assertTrue(cached.getSecond());
        InstalledGame cachedBg0 = null;
        for (InstalledGame g : cached.getFirst()) {
            if ("bg0".equals(g.getDescriptor().getId())) {
                cachedBg0 = g;
                break;
            }
        }
        assertNotNull(cachedBg0);
        assertTrue(cachedBg0.isLinked());
        assertEquals(LinkedGameStorage.normalizePath(bg0Ext), LinkedGameStorage.normalizePathString(cachedBg0.getLinkedEntryPath()));

        // findInstalledById resolves linked built-in game
        InstalledGame byId = GameList.INSTANCE.findInstalledById(context, "bg0");
        assertNotNull(byId);
        assertTrue(byId.isLinked());

        // Safety invariant: GameList.deleteGame on a linked game ONLY unlinks and preserves all files!
        assertTrue(GameList.INSTANCE.deleteGame(context, bg0));
        assertTrue("bg0 external dir must still exist", bg0Ext.isDirectory());
        assertTrue("bg0 external SYS4INI.BIN must still exist", new File(bg0Ext, "SYS4INI.BIN").isFile());
        assertTrue("bg0 external DATA0.ALF must still exist", new File(bg0Ext, "DATA0.ALF").isFile());
        InstalledGame afterUnlink = GameList.INSTANCE.findInstalledById(context, "bg0");
        assertNotNull(afterUnlink);
        assertFalse(afterUnlink.isInstalled());
    }

    @Test
    public void symlinkChildInLibrary_canonicalizesAndUnlinksCleanly() throws Exception {
        File realGame = new File(sdCardRoot, "real_storage/kamidori");
        createSys4Game(realGame, "S4IC433", "神採りアルケミーマイスター", true);

        File libDir = new File(sdCardRoot, "symlink_lib");
        assertTrue(libDir.mkdirs());
        File linkPath = new File(libDir, "kamidori_link");
        Files.createSymbolicLink(linkPath.toPath(), realGame.toPath());
        List<File> managed = Collections.singletonList(managedGamesRoot);

        LinkApplyResult res = LinkedGameStorage.linkDirectory(context, libDir, null, managed);
        assertNull(res.getError());
        List<File> resolved = LinkedGameStorage.resolveLinkedGameDirs(context, managed);
        assertEquals(1, resolved.size());
        assertEquals(LinkedGameStorage.normalizePath(realGame), LinkedGameStorage.normalizePath(resolved.get(0)));
        assertTrue(LinkedGameStorage.isLinkedPath(context, realGame));

        assertTrue(LinkedGameStorage.unlinkGamePath(context, realGame));
        assertTrue(LinkedGameStorage.resolveLinkedGameDirs(context, managed).isEmpty());
        assertTrue("Symlink target files must remain untouched", new File(realGame, "SYS4INI.BIN").isFile());
    }

    @Test
    public void isDirectoryWritable_detectsWritableAndCleansUpProbeFile() throws Exception {
        File writableDir = new File(sdCardRoot, "writable_game");
        assertTrue(writableDir.mkdirs());
        assertTrue(LinkedGameStorage.isDirectoryWritable(writableDir));
        String[] remaining = writableDir.list();
        assertNotNull(remaining);
        assertEquals("Probe temp file must be cleaned up immediately", 0, remaining.length);
        assertFalse(LinkedGameStorage.isDirectoryWritable(new File(sdCardRoot, "nonexistent")));
    }
}
