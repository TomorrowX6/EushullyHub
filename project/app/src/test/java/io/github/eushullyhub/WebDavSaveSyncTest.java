package io.github.eushullyhub;

import android.content.Context;
import android.content.Intent;
import android.text.method.PasswordTransformationMethod;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.widget.Button;
import android.widget.EditText;
import android.widget.TextView;

import org.junit.After;
import org.junit.Before;
import org.junit.Test;
import org.junit.runner.RunWith;
import org.robolectric.Robolectric;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.RuntimeEnvironment;
import org.robolectric.Shadows;
import org.robolectric.android.controller.ActivityController;
import org.robolectric.annotation.Config;
import org.robolectric.annotation.ConscryptMode;
import org.robolectric.fakes.RoboMenuItem;
import org.robolectric.shadows.ShadowLooper;

import java.io.BufferedInputStream;
import java.io.BufferedOutputStream;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileOutputStream;
import java.net.ServerSocket;
import java.net.Socket;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Base64;
import java.util.Collections;
import java.util.LinkedHashMap;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.Set;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.zip.ZipEntry;
import java.util.zip.ZipFile;

import static org.junit.Assert.assertArrayEquals;
import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertSame;
import static org.junit.Assert.assertTrue;
import static org.robolectric.Shadows.shadowOf;

@RunWith(RobolectricTestRunner.class)
@Config(sdk = 33)
@ConscryptMode(ConscryptMode.Mode.OFF)
public class WebDavSaveSyncTest {
    private Context context;
    private MiniWebDavServer server;

    @Before
    public void setUp() throws Exception {
        context = RuntimeEnvironment.getApplication();
        WebDavSaveSync.INSTANCE.clearConfig(context);
        deleteTree(AppStorage.INSTANCE.savesRootDir(context));
        deleteTree(new File(AppStorage.INSTANCE.rootDir(context), "save_backups"));
        deleteTree(new File(context.getFilesDir(), "webdav_sync_state"));
        server = new MiniWebDavServer("eushully", "s3cr3t");
        server.start();
    }

    @After
    public void tearDown() {
        if (server != null) server.stop();
        WebDavSaveSync.INSTANCE.clearConfig(context);
    }

    private static void deleteTree(File f) {
        if (!f.exists()) return;
        File[] children = f.listFiles();
        if (children != null) {
            for (File c : children) deleteTree(c);
        }
        f.delete();
    }

    private static void writeBytes(File f, byte[] data) throws Exception {
        File parent = f.getParentFile();
        if (parent != null && !parent.isDirectory()) parent.mkdirs();
        try (FileOutputStream fos = new FileOutputStream(f)) {
            fos.write(data);
        }
    }

    private WebDavConfig testConfig(boolean autoSync) {
        return new WebDavConfig(
                true,
                autoSync,
                "http://127.0.0.1:" + server.getPort() + "/dav",
                "eushully",
                "s3cr3t",
                "/EushullyHub/Saves",
                0L,
                true,
                Collections.emptySet()
        );
    }

    @Test
    public void configRoundTripAndClear() {
        Set<String> selected = new LinkedHashSet<>(Arrays.asList("战女神ZERO", "神采炼金名匠"));
        WebDavConfig cfg = new WebDavConfig(
                true,
                false,
                "http://127.0.0.1:" + server.getPort() + "/dav",
                "eushully",
                "s3cr3t",
                "/EushullyHub/Saves",
                0L,
                false,
                selected
        );
        WebDavSaveSync.INSTANCE.saveConfig(context, cfg);
        WebDavConfig loaded = WebDavSaveSync.INSTANCE.loadConfig(context);
        assertTrue(loaded.getEnabled());
        assertFalse(loaded.getAutoSync());
        assertEquals("http://127.0.0.1:" + server.getPort() + "/dav", loaded.getServerUrl());
        assertEquals("eushully", loaded.getUsername());
        assertEquals("s3cr3t", loaded.getPassword());
        assertEquals("/EushullyHub/Saves", loaded.getRemotePath());
        assertFalse(loaded.getSyncAllGames());
        assertEquals(selected, loaded.getSelectedGames());
        assertTrue(loaded.shouldSyncGame("战女神ZERO"));
        assertFalse(loaded.shouldSyncGame("OtherGame"));

        WebDavSaveSync.INSTANCE.clearConfig(context);
        assertFalse(WebDavSaveSync.INSTANCE.loadConfig(context).isConfigured());
    }

    @Test
    public void testConnectionCreatesRemoteRootAndRejectsBadAuth() {
        WebDavSaveSync.INSTANCE.testConnection(testConfig(true));
        assertTrue(server.hasDir("/dav/EushullyHub/Saves"));

        boolean threwAuth = false;
        try {
            WebDavConfig bad = new WebDavConfig(
                    true, true, "http://127.0.0.1:" + server.getPort() + "/dav",
                    "eushully", "wrong", "/EushullyHub/Saves", 0L, true, Collections.emptySet());
            WebDavSaveSync.INSTANCE.testConnection(bad);
        } catch (Exception e) {
            threwAuth = (e instanceof WebDavHttpException && ((WebDavHttpException) e).getStatusCode() == 401);
        }
        assertTrue(threwAuth);
    }

    @Test
    public void twoWaySyncWithCjkNamesFastPathSkipBackupAndConflictCopy() throws Exception {
        WebDavConfig cfg = testConfig(true);
        File gameDir = AppStorage.INSTANCE.gameSaveDir(context, "战女神ZERO");
        File saveDataDir = new File(gameDir, "SaveData");
        saveDataDir.mkdirs();
        File slot1 = new File(saveDataDir, "LocalSave1.sav");
        byte[] slot1Data = "initial-save-v1".getBytes(StandardCharsets.UTF_8);
        writeBytes(slot1, slot1Data);
        writeBytes(new File(gameDir, ".nomedia"), new byte[0]);
        writeBytes(new File(gameDir, "crash.log"), "ignored log".getBytes(StandardCharsets.UTF_8));
        writeBytes(new File(saveDataDir, "LocalSave1.sav.hub-edit.bak"), "ignored bak".getBytes(StandardCharsets.UTF_8));

        // 1. Initial push
        WebDavSaveSync.Summary s1 = WebDavSaveSync.INSTANCE.syncGame(context, gameDir, WebDavSaveSync.Mode.TWO_WAY, cfg);
        assertEquals(0, s1.getPulled());
        assertEquals(1, s1.getPushed());
        assertEquals(0, s1.getConflicts());
        assertArrayEquals(slot1Data, server.getFile("/dav/EushullyHub/Saves/战女神ZERO/SaveData/LocalSave1.sav"));
        assertFalse(server.hasFile("/dav/EushullyHub/Saves/战女神ZERO/.nomedia"));
        assertFalse(server.hasFile("/dav/EushullyHub/Saves/战女神ZERO/crash.log"));

        // 2. Second sync with no changes must fast-path skip (0 GETs, 0 PUTs)
        int getsBefore = server.getCount.get();
        int putsBefore = server.putCount.get();
        WebDavSaveSync.Summary s2 = WebDavSaveSync.INSTANCE.syncGame(context, gameDir, WebDavSaveSync.Mode.TWO_WAY, cfg);
        assertEquals(0, s2.getPulled());
        assertEquals(0, s2.getPushed());
        assertEquals(0, s2.getConflicts());
        assertEquals(getsBefore, server.getCount.get());
        assertEquals(putsBefore, server.putCount.get());

        // 3. Remote updates slot1 -> pull must back up local save and overwrite slot1
        byte[] remoteV2 = "remote-save-v2".getBytes(StandardCharsets.UTF_8);
        server.putFile("/dav/EushullyHub/Saves/战女神ZERO/SaveData/LocalSave1.sav", remoteV2);
        WebDavSaveSync.Summary s3 = WebDavSaveSync.INSTANCE.syncGame(context, gameDir, WebDavSaveSync.Mode.TWO_WAY, cfg);
        assertEquals(1, s3.getPulled());
        assertEquals(0, s3.getPushed());
        assertEquals(0, s3.getConflicts());
        assertArrayEquals(remoteV2, Files.readAllBytes(slot1.toPath()));
        File[] backups = AppStorage.INSTANCE.backupDir(context, "战女神ZERO").listFiles();
        File autoBackupZip = null;
        if (backups != null) {
            for (File b : backups) {
                if (b.getName().startsWith("SaveData_") && b.getName().endsWith(".zip")) {
                    autoBackupZip = b;
                }
            }
        }
        assertNotNull("Expected SaveData_*.zip auto-backup before overwrite", autoBackupZip);
        try (ZipFile zf = new ZipFile(autoBackupZip)) {
            ZipEntry nested = zf.getEntry("SaveData/SaveData/LocalSave1.sav");
            assertNotNull("Auto-backup must preserve SaveData/ wrapper for SaveBackupRestore", nested);
        }

        // 4. Both local and remote modify slot1 differently -> conflict preserves both without duplicate on re-sync
        byte[] localV3 = "local-branch-v3".getBytes(StandardCharsets.UTF_8);
        byte[] remoteV3 = "remote-branch-v3".getBytes(StandardCharsets.UTF_8);
        writeBytes(slot1, localV3);
        server.putFile("/dav/EushullyHub/Saves/战女神ZERO/SaveData/LocalSave1.sav", remoteV3);
        WebDavSaveSync.Summary s4 = WebDavSaveSync.INSTANCE.syncGame(context, gameDir, WebDavSaveSync.Mode.TWO_WAY, cfg);
        assertEquals(0, s4.getPulled());
        assertEquals(0, s4.getPushed());
        assertEquals(1, s4.getConflicts());
        assertArrayEquals(localV3, Files.readAllBytes(slot1.toPath()));
        File conflict1 = null;
        int conflictCount1 = 0;
        for (File f : saveDataDir.listFiles()) {
            if (f.getName().contains(".conflict-")) {
                conflict1 = f;
                conflictCount1++;
            }
        }
        assertEquals(1, conflictCount1);
        assertArrayEquals(remoteV3, Files.readAllBytes(conflict1.toPath()));

        WebDavSaveSync.Summary s5 = WebDavSaveSync.INSTANCE.syncGame(context, gameDir, WebDavSaveSync.Mode.TWO_WAY, cfg);
        assertEquals(1, s5.getConflicts());
        int conflictCount2 = 0;
        for (File f : saveDataDir.listFiles()) {
            if (f.getName().contains(".conflict-")) conflictCount2++;
        }
        assertEquals(1, conflictCount2);
    }

    @Test
    public void uploadOnlyDoesNotPullRemoteOnlyFilesAndSyncAllPullsRemoteGames() throws Exception {
        WebDavConfig cfg = testConfig(true);
        byte[] remoteOnlyData = "from-ios-device".getBytes(StandardCharsets.UTF_8);
        server.putFile("/dav/EushullyHub/Saves/天结神缘/SaveData/GlobalSave.sav", remoteOnlyData);

        File localGame = AppStorage.INSTANCE.gameSaveDir(context, "天结神缘");
        localGame.mkdirs();
        WebDavSaveSync.Summary upOnly = WebDavSaveSync.INSTANCE.syncGame(
                context, localGame, WebDavSaveSync.Mode.UPLOAD_ONLY, cfg);
        assertEquals(0, upOnly.getPulled());
        assertEquals(0, upOnly.getPushed());
        assertFalse(new File(localGame, "SaveData/GlobalSave.sav").exists());

        WebDavSaveSync.Summary all = WebDavSaveSync.INSTANCE.syncAll(context, WebDavSaveSync.Mode.TWO_WAY, cfg);
        assertEquals(1, all.getPulled());
        assertArrayEquals(remoteOnlyData, Files.readAllBytes(new File(localGame, "SaveData/GlobalSave.sav").toPath()));
    }

    @Test
    public void propfindParserHandlesDefaultAndCustomNamespaces() {
        String xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?>"
                + "<multistatus xmlns=\"DAV:\" xmlns:lp1=\"DAV:\">"
                + "<response><href>/dav/EushullyHub/Saves/</href>"
                + "<propstat><prop><resourcetype><collection/></resourcetype></prop><status>HTTP/1.1 200 OK</status></propstat></response>"
                + "<response><href>/dav/EushullyHub/Saves/%E6%88%98%E5%A5%B3%E7%A5%9E/</href>"
                + "<propstat><prop><lp1:resourcetype><lp1:collection/></lp1:resourcetype></prop><status>HTTP/1.1 200 OK</status></propstat></response>"
                + "<response><href>https://example.com/dav/EushullyHub/Saves/save%201%2B2.sav</href>"
                + "<propstat><prop><resourcetype/><getcontentlength>42</getcontentlength>"
                + "<getetag>\"abc-1\"</getetag><getlastmodified>Thu, 10 Dec 2026 10:00:00 GMT</getlastmodified></prop>"
                + "<status>HTTP/1.1 200 OK</status></propstat></response>"
                + "</multistatus>";
        List<WebDavEntry> entries = WebDavClient.parsePropfindXml(
                xml.getBytes(StandardCharsets.UTF_8), "/dav/EushullyHub/Saves/", "");
        assertEquals(2, entries.size());
        WebDavEntry dir = null, file = null;
        for (WebDavEntry e : entries) {
            if (e.isDirectory()) dir = e; else file = e;
        }
        assertEquals("战女神", dir.getName());
        assertEquals("save 1+2.sav", file.getName());
        assertEquals(42L, file.getSize());
        assertEquals("\"abc-1\"", file.getEtag());
    }

    @Test
    public void selectedGamesFilterAndConditionalPut412AndAliasRedirect() throws Exception {
        File gameA = AppStorage.INSTANCE.gameSaveDir(context, "GameA");
        File gameB = AppStorage.INSTANCE.gameSaveDir(context, "GameB");
        writeBytes(new File(gameA, "slot.sav"), "a-v1".getBytes(StandardCharsets.UTF_8));
        writeBytes(new File(gameB, "slot.sav"), "b-v1".getBytes(StandardCharsets.UTF_8));

        WebDavConfig onlyA = new WebDavConfig(
                true, true, "http://127.0.0.1:" + server.getPort() + "/dav",
                "eushully", "s3cr3t", "/EushullyHub/Saves", 0L,
                false, Collections.singleton("GameA")
        );
        WebDavSaveSync.Summary filtered = WebDavSaveSync.INSTANCE.syncAll(context, WebDavSaveSync.Mode.TWO_WAY, onlyA);
        assertEquals(1, filtered.getPushed());
        assertTrue(server.hasFile("/dav/EushullyHub/Saves/GameA/slot.sav"));
        assertFalse(server.hasFile("/dav/EushullyHub/Saves/GameB/slot.sav"));

        byte[] otherDeviceV2 = "other-device-v2".getBytes(StandardCharsets.UTF_8);
        byte[] localV2 = "local-concurrent-v2".getBytes(StandardCharsets.UTF_8);
        writeBytes(new File(gameA, "slot.sav"), localV2);
        server.force412OnNextPut.set(true);
        server.concurrentPayloadOn412 = otherDeviceV2;
        WebDavSaveSync.Summary s412 = WebDavSaveSync.INSTANCE.syncGame(context, gameA, WebDavSaveSync.Mode.TWO_WAY, onlyA);
        assertEquals(0, s412.getPushed());
        assertEquals(1, s412.getConflicts());
        assertArrayEquals(otherDeviceV2, server.getFile("/dav/EushullyHub/Saves/GameA/slot.sav"));
        boolean foundConflict = false;
        for (File f : gameA.listFiles()) {
            if (f.getName().contains(".conflict-")) {
                foundConflict = true;
                assertArrayEquals(otherDeviceV2, Files.readAllBytes(f.toPath()));
            }
        }
        assertTrue("Expected conflict copy after HTTP 412", foundConflict);

        server.putFile("/dav/EushullyHub/Saves/AliasGame/save.sav", "alias-save".getBytes(StandardCharsets.UTF_8));
        WebDavConfig aliasCfg = new WebDavConfig(
                true, true, "http://127.0.0.1:" + server.getPort() + "/alias",
                "eushully", "s3cr3t", "/EushullyHub/Saves", 0L,
                true, Collections.emptySet()
        );
        File aliasLocal = AppStorage.INSTANCE.gameSaveDir(context, "AliasGame");
        WebDavSaveSync.Summary aliasRes = WebDavSaveSync.INSTANCE.syncGame(context, aliasLocal, WebDavSaveSync.Mode.TWO_WAY, aliasCfg);
        assertEquals(1, aliasRes.getPulled());
        assertArrayEquals("alias-save".getBytes(StandardCharsets.UTF_8),
                Files.readAllBytes(new File(aliasLocal, "save.sav").toPath()));

        WebDavCancelHandle handle = new WebDavCancelHandle();
        handle.cancel();
        AtomicBoolean writeRan = new AtomicBoolean(false);
        assertFalse(handle.runWriteIfActive$app_debug(() -> {
            writeRan.set(true);
            return kotlin.Unit.INSTANCE;
        }));
        assertFalse(writeRan.get());
    }

    private ActivityController<SaveSyncProtocolActivity> openProtocol(
            SaveSyncSettingsActivity list, SyncProtocol protocol) {
        ViewGroup picker = list.findViewById(R.id.sync_protocol_picker);
        // Protocol rows alternate with dividers.
        picker.getChildAt(2 * SyncProtocol.UI_ORDER.indexOf(protocol)).performClick();
        Intent launch = shadowOf(list).getNextStartedActivity();
        assertNotNull(launch);
        assertEquals(SaveSyncProtocolActivity.class.getName(), launch.getComponent().getClassName());
        assertEquals(0, launch.getFlags() & Intent.FLAG_ACTIVITY_NO_ANIMATION);
        assertSame(picker, list.findViewById(R.id.sync_protocol_picker));
        assertNull(list.findViewById(R.id.btn_webdav_save));

        ActivityController<SaveSyncProtocolActivity> detail =
                Robolectric.buildActivity(SaveSyncProtocolActivity.class, launch).create().start().resume();
        assertEquals(protocol.getDisplayName() + " · " + list.getString(R.string.settings_webdav_sync),
                detail.get().getTitle());
        assertNull(detail.get().findViewById(R.id.sync_protocol_picker));
        assertNotNull(detail.get().findViewById(R.id.btn_webdav_save));
        return detail;
    }

    @Test
    public void webDavSettingsDialogButtonsCenteredAndGameRowPresent() {
        SettingsActivity settings = Robolectric.buildActivity(SettingsActivity.class).create().start().resume().get();
        View row = settings.findViewById(R.id.row_settings_webdav);
        assertNotNull(row);
        row.performClick();
        ShadowLooper.idleMainLooper();

        Intent started = Shadows.shadowOf(settings).getNextStartedActivity();
        assertNotNull("Expected SaveSyncSettingsActivity to be launched", started);
        assertEquals(SaveSyncSettingsActivity.class.getName(), started.getComponent().getClassName());

        SaveSyncSettingsActivity list = Robolectric.buildActivity(SaveSyncSettingsActivity.class, started)
                .create().start().resume().get();
        ViewGroup picker = list.findViewById(R.id.sync_protocol_picker);
        assertNotNull("Expected Level 1 5-protocol picker", picker);
        assertNull("Expected Level 2 buttons hidden on Level 1", list.findViewById(R.id.btn_webdav_test));
        SaveSyncProtocolActivity syncActivity = openProtocol(list, SyncProtocol.WEBDAV).get();

        Button btnTest = syncActivity.findViewById(R.id.btn_webdav_test);
        Button btnSync = syncActivity.findViewById(R.id.btn_webdav_sync_now);
        Button btnSave = syncActivity.findViewById(R.id.btn_webdav_save);
        View gamesRow = syncActivity.findViewById(R.id.row_webdav_games);
        assertNotNull(btnTest);
        assertNotNull(btnSync);
        assertNotNull(btnSave);
        assertNotNull(gamesRow);
        assertEquals(Gravity.CENTER, btnTest.getGravity());
        assertEquals(Gravity.CENTER, btnSync.getGravity());
        assertTrue("Expected horizontal padding on Test button", btnTest.getPaddingLeft() > 0 && btnTest.getPaddingRight() > 0);
        assertTrue("Expected horizontal padding on Sync button", btnSync.getPaddingLeft() > 0 && btnSync.getPaddingRight() > 0);
        assertTrue("Expected vertical padding on Test button", btnTest.getPaddingTop() > 0 && btnTest.getPaddingBottom() > 0);

        // Back from Level 2 returns to Level 1 protocol picker
        syncActivity.onBackPressed();
        ShadowLooper.idleMainLooper();
        assertTrue(syncActivity.isFinishing());
        assertFalse(list.isFinishing());
        assertSame(picker, list.findViewById(R.id.sync_protocol_picker));
    }

    @Test
    public void protocolNavigationRejectsDoubleTapAndRestoresDetailAfterRecreation() {
        ActivityController<SaveSyncSettingsActivity> list =
                Robolectric.buildActivity(SaveSyncSettingsActivity.class).create().start().resume();
        ViewGroup picker = list.get().findViewById(R.id.sync_protocol_picker);
        for (SyncProtocol protocol : SyncProtocol.UI_ORDER) {
            ActivityController<SaveSyncProtocolActivity> detail = openProtocol(list.get(), protocol);
            picker.getChildAt(0).performClick();
            assertNull("A second tap must not stack another detail", shadowOf(list.get()).getNextStartedActivity());
            list.pause();
            if (protocol == SyncProtocol.FTP) {
                CharSequence title = detail.get().getTitle();
                detail.recreate();
                assertEquals(title, detail.get().getTitle());
                assertNotNull(detail.get().findViewById(R.id.btn_webdav_save));
            }
            assertTrue(detail.get().onOptionsItemSelected(new RoboMenuItem(android.R.id.home)));
            assertTrue(detail.get().isFinishing());
            detail.pause().stop().destroy();
            list.resume();
            assertSame(picker, list.get().findViewById(R.id.sync_protocol_picker));
        }
        list.pause().stop().destroy();
    }

    @Test
    public void savingAndClearingRefreshStatusWithoutReplacingPicker() {
        ActivityController<SaveSyncSettingsActivity> list =
                Robolectric.buildActivity(SaveSyncSettingsActivity.class).create().start().resume();
        ViewGroup picker = list.get().findViewById(R.id.sync_protocol_picker);
        WebDavSaveSync.INSTANCE.saveConfig(context, testConfig(true));
        ActivityController<SaveSyncProtocolActivity> detail = openProtocol(list.get(), SyncProtocol.WEBDAV);
        list.pause();
        detail.get().findViewById(R.id.btn_webdav_save).performClick();
        assertTrue(detail.get().isFinishing());
        detail.pause().stop().destroy();
        list.resume();

        ArrayList<View> badges = new ArrayList<>();
        picker.findViewsWithText(badges, list.get().getString(R.string.webdav_status_auto), View.FIND_VIEWS_WITH_TEXT);
        assertEquals(1, badges.size());
        assertEquals(View.VISIBLE, badges.get(0).getVisibility());
        detail = openProtocol(list.get(), SyncProtocol.WEBDAV);
        list.pause();
        detail.get().findViewById(R.id.btn_webdav_clear).performClick();
        assertTrue(detail.get().isFinishing());
        detail.pause().stop().destroy();
        list.resume();
        assertSame(picker, list.get().findViewById(R.id.sync_protocol_picker));
        assertEquals(View.GONE, badges.get(0).getVisibility());
        assertFalse(WebDavSaveSync.INSTANCE.loadConfigSummary(context).isConfigured());
        list.pause().stop().destroy();
    }

    @Test
    public void webDavPasswordStartsMaskedAndCanBeShownAndHidden() {
        SaveSyncSettingsActivity list = Robolectric.buildActivity(SaveSyncSettingsActivity.class)
                .create().start().resume().get();
        SaveSyncProtocolActivity syncActivity = openProtocol(list, SyncProtocol.WEBDAV).get();

        ArrayList<View> buttons = new ArrayList<>();
        syncActivity.getWindow().getDecorView().findViewsWithText(
                buttons, syncActivity.getString(R.string.webdav_show_password), View.FIND_VIEWS_WITH_TEXT);
        assertEquals(1, buttons.size());
        View toggle = buttons.get(0);
        EditText password = (EditText) ((ViewGroup) toggle.getParent()).getChildAt(0);
        password.setText("fixture-password");
        assertTrue(password.getTransformationMethod() instanceof PasswordTransformationMethod);
        toggle.performClick();
        assertFalse(password.getTransformationMethod() instanceof PasswordTransformationMethod);
        toggle.performClick();
        assertTrue(password.getTransformationMethod() instanceof PasswordTransformationMethod);
    }

    @Test
    public void multiProtocolConfigPersistenceAndProtocolPickerUi() {
        WebDavConfig smbCfg = new WebDavConfig(
                true, true, "smb://192.168.1.50/Saves/", "eushully", "s3cr3t",
                "/EushullyHub/Saves", 0L, true, Collections.emptySet(),
                SyncProtocol.SMB, "WORKGROUP", "", false
        );
        WebDavSaveSync.INSTANCE.saveConfig(context, smbCfg);
        WebDavConfig loadedSmb = WebDavSaveSync.INSTANCE.loadConfig(context);
        assertEquals(SyncProtocol.SMB, loadedSmb.getProtocol());
        assertEquals("smb://192.168.1.50/Saves", loadedSmb.getServerUrl());
        assertEquals("WORKGROUP", loadedSmb.getSmbDomain());

        SettingsActivity settings = Robolectric.buildActivity(SettingsActivity.class).create().start().resume().get();
        TextView webdavValue = settings.findViewById(R.id.value_settings_webdav);
        assertNotNull(webdavValue);
        assertEquals(
                SyncProtocol.SMB.getDisplayName() + " · " + settings.getString(R.string.webdav_status_auto),
                webdavValue.getText().toString()
        );

        String fakeKey = "-----BEGIN OPENSSH PRIVATE KEY-----\nTEST\n-----END OPENSSH PRIVATE KEY-----";
        WebDavConfig sftpCfg = new WebDavConfig(
                true, false, "sftp://192.168.1.50:22/home/eushully", "eushully", "passphrase",
                "/EushullyHub/Saves", 0L, true, Collections.emptySet(),
                SyncProtocol.SFTP, "", fakeKey, false
        );
        WebDavSaveSync.INSTANCE.saveConfig(context, sftpCfg);
        WebDavConfig loadedSftp = WebDavSaveSync.INSTANCE.loadConfig(context);
        assertEquals(SyncProtocol.SFTP, loadedSftp.getProtocol());
        assertEquals(fakeKey, loadedSftp.getSshPrivateKey());
        // loadConfigSummary must not decrypt SSH private key on the UI thread.
        WebDavConfig summary = WebDavSaveSync.INSTANCE.loadConfigSummary(context);
        assertEquals(SyncProtocol.SFTP, summary.getProtocol());
        assertEquals("", summary.getSshPrivateKey());

        WebDavConfig ftpCfg = new WebDavConfig(
                true, true, "ftpes://nas.local:21", "eushully", "pw",
                "/EushullyHub/Saves", 0L, true, Collections.emptySet(),
                SyncProtocol.FTP, "", "", true
        );
        WebDavSaveSync.INSTANCE.saveConfig(context, ftpCfg);
        WebDavConfig loadedFtp = WebDavSaveSync.INSTANCE.loadConfig(context);
        assertEquals(SyncProtocol.FTP, loadedFtp.getProtocol());
        assertTrue(loadedFtp.getTlsInsecure());

        // Two-level SaveSyncSettingsActivity renders 5-protocol picker on Level 1 (no SMB hint text)
        SaveSyncSettingsActivity syncActivity = Robolectric.buildActivity(SaveSyncSettingsActivity.class)
                .create().start().resume().get();
        View picker = syncActivity.findViewById(R.id.sync_protocol_picker);
        assertNotNull("Expected 5-protocol picker container", picker);
        assertTrue(picker instanceof ViewGroup);
        assertEquals(9, ((ViewGroup) picker).getChildCount()); // 5 rows + 4 dividers
        ArrayList<View> hintMatches = new ArrayList<>();
        syncActivity.getWindow().getDecorView().findViewsWithText(hintMatches, "Not sure?", View.FIND_VIEWS_WITH_TEXT);
        assertTrue("SMB recommendation hint text should be removed", hintMatches.isEmpty());
        openProtocol(syncActivity, SyncProtocol.SMB);
    }

    private static final class MiniWebDavServer {
        private final String expectedUser;
        private final String expectedPass;
        private final Set<String> dirs = ConcurrentHashMap.newKeySet();
        private final ConcurrentHashMap<String, byte[]> files = new ConcurrentHashMap<>();
        private final ConcurrentHashMap<String, String> etags = new ConcurrentHashMap<>();
        private final AtomicInteger etagSeq = new AtomicInteger(1);
        final AtomicInteger getCount = new AtomicInteger(0);
        final AtomicInteger putCount = new AtomicInteger(0);
        final AtomicBoolean force412OnNextPut = new AtomicBoolean(false);
        volatile byte[] concurrentPayloadOn412 = null;
        private final AtomicBoolean running = new AtomicBoolean(false);
        private ServerSocket serverSocket;

        MiniWebDavServer(String user, String pass) {
            this.expectedUser = user;
            this.expectedPass = pass;
            dirs.add("/");
            dirs.add("/dav");
        }

        int getPort() { return serverSocket.getLocalPort(); }
        boolean hasDir(String path) { return dirs.contains(norm(path)); }
        boolean hasFile(String path) { return files.containsKey(norm(path)); }
        byte[] getFile(String path) { return files.get(norm(path)); }

        void putFile(String path, byte[] data) {
            String n = norm(path);
            String cur = n.contains("/") ? n.substring(0, n.lastIndexOf('/')) : "";
            while (!cur.isEmpty()) {
                dirs.add(cur);
                cur = cur.contains("/") ? cur.substring(0, cur.lastIndexOf('/')) : "";
            }
            files.put(n, data.clone());
            etags.put(n, "\"e-" + etagSeq.getAndIncrement() + "\"");
        }

        void start() throws Exception {
            serverSocket = new ServerSocket(0);
            running.set(true);
            Thread t = new Thread(() -> {
                while (running.get()) {
                    try (Socket sock = serverSocket.accept()) {
                        handle(sock);
                    } catch (Throwable ignored) {
                        if (!running.get()) break;
                    }
                }
            });
            t.setDaemon(true);
            t.start();
        }

        void stop() {
            running.set(false);
            try { serverSocket.close(); } catch (Throwable ignored) {}
        }

        private static String norm(String raw) {
            String decoded = WebDavClient.decodePath(raw);
            StringBuilder sb = new StringBuilder();
            for (String p : decoded.split("/")) {
                if (!p.isEmpty()) sb.append('/').append(p);
            }
            return sb.length() == 0 ? "/" : sb.toString();
        }

        private static String encodeHref(String path, boolean isDir) {
            StringBuilder sb = new StringBuilder();
            for (String p : path.split("/")) {
                if (!p.isEmpty()) sb.append('/').append(WebDavClient.encodeSegment(p));
            }
            if (sb.length() == 0) sb.append('/');
            if (isDir && sb.charAt(sb.length() - 1) != '/') sb.append('/');
            return sb.toString();
        }

        private void handle(Socket sock) throws Exception {
            BufferedInputStream in = new BufferedInputStream(sock.getInputStream());
            BufferedOutputStream out = new BufferedOutputStream(sock.getOutputStream());
            String reqLine = readLine(in);
            if (reqLine == null) return;
            String[] parts = reqLine.split(" ");
            if (parts.length < 2) return;
            String method = parts[0];
            String target = parts[1];
            Map<String, String> headers = new LinkedHashMap<>();
            while (true) {
                String line = readLine(in);
                if (line == null || line.isEmpty()) break;
                int colon = line.indexOf(':');
                if (colon > 0) {
                    headers.put(line.substring(0, colon).trim().toLowerCase(Locale.ROOT),
                            line.substring(colon + 1).trim());
                }
            }
            int len = 0;
            if (headers.containsKey("content-length")) {
                len = Integer.parseInt(headers.get("content-length"));
            }
            byte[] body = new byte[len];
            int off = 0;
            while (off < len) {
                int n = in.read(body, off, len - off);
                if (n < 0) break;
                off += n;
            }
            String expectedAuth = "Basic " + Base64.getEncoder().encodeToString(
                    (expectedUser + ":" + expectedPass).getBytes(StandardCharsets.UTF_8));
            if (!expectedAuth.equals(headers.get("authorization"))) {
                Map<String, String> h = new LinkedHashMap<>();
                h.put("WWW-Authenticate", "Basic realm=\"Test\"");
                send(out, 401, "Unauthorized", h, new byte[0]);
                return;
            }
            String path = norm(target);
            if (path.equals("/alias") || path.startsWith("/alias/")) {
                String canonical = "/dav" + path.substring("/alias".length());
                if (target.endsWith("/") && !canonical.endsWith("/")) canonical += "/";
                Map<String, String> h = new LinkedHashMap<>();
                h.put("Location", encodeHref(canonical, target.endsWith("/")));
                send(out, 307, "Temporary Redirect", h, new byte[0]);
                return;
            }
            switch (method) {
                case "OPTIONS":
                    send(out, 200, "OK", new LinkedHashMap<>(), new byte[0]);
                    break;
                case "MKCOL":
                    if (dirs.contains(path)) {
                        send(out, 405, "Method Not Allowed", new LinkedHashMap<>(), new byte[0]);
                    } else {
                        dirs.add(path);
                        send(out, 201, "Created", new LinkedHashMap<>(), new byte[0]);
                    }
                    break;
                case "PUT": {
                    if (force412OnNextPut.compareAndSet(true, false)) {
                        if (concurrentPayloadOn412 != null) {
                            putFile(path, concurrentPayloadOn412);
                        }
                        send(out, 412, "Precondition Failed", new LinkedHashMap<>(), new byte[0]);
                        break;
                    }
                    String ifNoneMatch = headers.get("if-none-match");
                    String ifMatch = headers.get("if-match");
                    if ("*".equals(ifNoneMatch) && files.containsKey(path)) {
                        send(out, 412, "Precondition Failed", new LinkedHashMap<>(), new byte[0]);
                        break;
                    }
                    if (ifMatch != null && !ifMatch.equals(etags.get(path))) {
                        send(out, 412, "Precondition Failed", new LinkedHashMap<>(), new byte[0]);
                        break;
                    }
                    putCount.incrementAndGet();
                    putFile(path, body);
                    Map<String, String> h = new LinkedHashMap<>();
                    h.put("ETag", etags.get(path));
                    send(out, 201, "Created", h, new byte[0]);
                    break;
                }
                case "GET": {
                    getCount.incrementAndGet();
                    byte[] data = files.get(path);
                    if (data == null) {
                        send(out, 404, "Not Found", new LinkedHashMap<>(), new byte[0]);
                    } else {
                        Map<String, String> h = new LinkedHashMap<>();
                        h.put("ETag", etags.get(path));
                        send(out, 200, "OK", h, data);
                    }
                    break;
                }
                case "PROPFIND": {
                    String depth = headers.getOrDefault("depth", "1");
                    if (!dirs.contains(path) && !files.containsKey(path)) {
                        send(out, 404, "Not Found", new LinkedHashMap<>(), new byte[0]);
                        return;
                    }
                    byte[] xml = buildPropfindXml(path, depth);
                    Map<String, String> h = new LinkedHashMap<>();
                    h.put("Content-Type", "application/xml; charset=utf-8");
                    send(out, 207, "Multi-Status", h, xml);
                    break;
                }
                default:
                    send(out, 405, "Method Not Allowed", new LinkedHashMap<>(), new byte[0]);
                    break;
            }
        }

        private byte[] buildPropfindXml(String path, String depth) {
            StringBuilder sb = new StringBuilder();
            sb.append("<?xml version=\"1.0\" encoding=\"utf-8\"?><D:multistatus xmlns:D=\"DAV:\">");
            if (dirs.contains(path)) {
                sb.append("<D:response><D:href>").append(encodeHref(path, true))
                        .append("</D:href><D:propstat><D:prop><D:resourcetype><D:collection/></D:resourcetype></D:prop>")
                        .append("<D:status>HTTP/1.1 200 OK</D:status></D:propstat></D:response>");
                if (!"0".equals(depth)) {
                    String prefix = "/".equals(path) ? "/" : path + "/";
                    for (String d : dirs) {
                        if (!d.equals(path) && d.startsWith(prefix) && !d.substring(prefix.length()).contains("/")) {
                            sb.append("<D:response><D:href>").append(encodeHref(d, true))
                                    .append("</D:href><D:propstat><D:prop><D:resourcetype><D:collection/></D:resourcetype></D:prop>")
                                    .append("<D:status>HTTP/1.1 200 OK</D:status></D:propstat></D:response>");
                        }
                    }
                    for (Map.Entry<String, byte[]> entry : files.entrySet()) {
                        String f = entry.getKey();
                        if (f.startsWith(prefix) && !f.substring(prefix.length()).contains("/")) {
                            sb.append("<D:response><D:href>").append(encodeHref(f, false))
                                    .append("</D:href><D:propstat><D:prop><D:resourcetype/>")
                                    .append("<D:getcontentlength>").append(entry.getValue().length).append("</D:getcontentlength>")
                                    .append("<D:getetag>").append(etags.get(f)).append("</D:getetag>")
                                    .append("</D:prop><D:status>HTTP/1.1 200 OK</D:status></D:propstat></D:response>");
                        }
                    }
                }
            }
            sb.append("</D:multistatus>");
            return sb.toString().getBytes(StandardCharsets.UTF_8);
        }

        private static String readLine(BufferedInputStream in) throws Exception {
            ByteArrayOutputStream buf = new ByteArrayOutputStream();
            boolean any = false;
            while (true) {
                int b = in.read();
                if (b < 0) return any ? buf.toString("ISO-8859-1") : null;
                any = true;
                if (b == '\n') break;
                if (b != '\r') buf.write(b);
            }
            return buf.toString("ISO-8859-1");
        }

        private static void send(BufferedOutputStream out, int code, String reason,
                                 Map<String, String> headers, byte[] body) throws Exception {
            StringBuilder sb = new StringBuilder();
            sb.append("HTTP/1.1 ").append(code).append(' ').append(reason).append("\r\n");
            sb.append("Content-Length: ").append(body.length).append("\r\n");
            sb.append("Connection: close\r\n");
            for (Map.Entry<String, String> e : headers.entrySet()) {
                sb.append(e.getKey()).append(": ").append(e.getValue()).append("\r\n");
            }
            sb.append("\r\n");
            out.write(sb.toString().getBytes(StandardCharsets.ISO_8859_1));
            if (body.length > 0) out.write(body);
            out.flush();
        }
    }
}
