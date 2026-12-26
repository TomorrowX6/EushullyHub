package io.github.eushullyhub;

import android.Manifest;
import android.app.ActivityManager;
import android.app.AlertDialog;
import android.content.Context;
import android.os.Environment;
import android.os.Looper;

import org.junit.After;
import org.junit.Before;
import org.junit.Rule;
import org.junit.Test;
import org.junit.rules.TemporaryFolder;
import org.junit.runner.RunWith;
import org.robolectric.Robolectric;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.RuntimeEnvironment;
import org.robolectric.Shadows;
import org.robolectric.android.controller.ActivityController;
import org.robolectric.annotation.Config;
import org.robolectric.shadows.ShadowAlertDialog;
import org.robolectric.shadows.ShadowEnvironment;

import java.io.File;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;

import kotlin.Unit;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertTrue;

@RunWith(RobolectricTestRunner.class)
@Config(sdk = 29)
public class ManualStorageMigrationTest {
    @Rule public final TemporaryFolder tmp = new TemporaryFolder();

    private Context context;
    private File originalExtRoot;
    private File volume;

    @Before
    public void setUp() throws Exception {
        context = RuntimeEnvironment.getApplication();
        originalExtRoot = Environment.getExternalStorageDirectory();
        volume = tmp.newFolder("volume");
        ShadowEnvironment.setExternalStorageDirectory(volume.toPath());
        ShadowEnvironment.setExternalStorageState(Environment.MEDIA_MOUNTED);
        grantStoragePermissions();
        SharedStorageMigration.INSTANCE.resetForTesting$app_debug();
        AppSettings.INSTANCE.setPublicStorageDirectory(context, new File(volume, "MyLibrary").getPath());
        AppSettings.INSTANCE.setPublicStorage(context, false);
        deleteTree(AppStorage.INSTANCE.privateRoot(context));
    }

    @After
    public void tearDown() {
        SharedStorageMigration.INSTANCE.resetForTesting$app_debug();
        AppSettings.INSTANCE.setPublicStorageDirectory(context, null);
        AppSettings.INSTANCE.setPublicStorage(context, false);
        ActivityManager am = (ActivityManager) context.getSystemService(Context.ACTIVITY_SERVICE);
        Shadows.shadowOf(am).setProcesses(Collections.emptyList());
        ShadowEnvironment.setExternalStorageDirectory(originalExtRoot.toPath());
    }

    private void grantStoragePermissions() {
        Shadows.shadowOf(RuntimeEnvironment.getApplication()).grantPermissions(
                Manifest.permission.READ_EXTERNAL_STORAGE,
                Manifest.permission.WRITE_EXTERNAL_STORAGE
        );
    }

    private void denyStoragePermissions() {
        Shadows.shadowOf(RuntimeEnvironment.getApplication()).denyPermissions(
                Manifest.permission.READ_EXTERNAL_STORAGE,
                Manifest.permission.WRITE_EXTERNAL_STORAGE
        );
    }

    private static void deleteTree(File f) {
        if (f == null || !f.exists()) return;
        File[] children = f.listFiles();
        if (children != null) {
            for (File c : children) deleteTree(c);
        }
        f.delete();
    }

    private static void write(File file, String content) throws IOException {
        File parent = file.getParentFile();
        if (parent != null) parent.mkdirs();
        Files.write(file.toPath(), content.getBytes(StandardCharsets.UTF_8));
    }

    private static void writeSys4Ini(File dir, String title) throws IOException {
        dir.mkdirs();
        byte[] buf = new byte[264];
        byte[] magic = "S4IC415".getBytes(StandardCharsets.US_ASCII);
        System.arraycopy(magic, 0, buf, 0, magic.length);
        byte[] titleBytes = title.getBytes(StandardCharsets.UTF_8);
        System.arraycopy(titleBytes, 0, buf, 8, Math.min(titleBytes.length, 250));
        Files.write(new File(dir, "SYS4INI.BIN").toPath(), buf);
    }

    private static String read(File file) throws IOException {
        return new String(Files.readAllBytes(file.toPath()), StandardCharsets.UTF_8);
    }

    @Test
    public void manualMigrationRoundTripsManagedDataWithoutMovingUnrelatedFiles() throws IOException {
        AppStorage storage = AppStorage.INSTANCE;
        File game = new File(storage.privateGamesPath(context), "ExampleGame");
        File unrelated = new File(game.getParentFile(), "UnrelatedFolder/keep.png");
        File shared = storage.sharedStorageDirectory(context);
        File save = new File(storage.privateSavesPath(context), "bg0/SaveData/slot.sav");
        File backup = new File(storage.privateRoot(context), "save_backups/bg0/SaveData_test.zip");

        writeSys4Ini(game, "Example Eushully Game");
        write(new File(game, "DATA0.ALF"), "alf-data");
        write(unrelated, "keep");
        write(save, "slot-data");
        write(backup, "backup-zip");

        List<Integer> percents = new ArrayList<>();
        AppStorage.ManualResult toPub = storage.migrateManually(context, true, p -> {
            percents.add(p.getPercent());
            return Unit.INSTANCE;
        });
        assertEquals(R.string.manual_storage_done, toPub.getMessage());
        assertEquals(Integer.valueOf(100), percents.get(percents.size() - 1));
        assertEquals(shared, storage.publicRoot(context));
        assertEquals("alf-data", read(new File(shared, "games/ExampleGame/DATA0.ALF")));
        assertEquals("slot-data", read(new File(storage.gameSaveDir(context, "bg0"), "SaveData/slot.sav")));
        assertEquals("backup-zip", read(new File(storage.backupDir(context, "bg0"), "SaveData_test.zip")));
        assertFalse(game.exists());
        assertFalse(save.exists());
        assertFalse(backup.exists());
        assertEquals("keep", read(unrelated));

        File publicGame = new File(shared, "games/ExampleGame");
        assertEquals(publicGame.getAbsolutePath(), storage.resolveGamePath(context, game.getAbsolutePath()));

        AppStorage.ManualResult toPriv = storage.migrateManually(context, false, p -> Unit.INSTANCE);
        assertEquals(R.string.manual_storage_done, toPriv.getMessage());
        assertNull(storage.publicRoot(context));
        assertEquals(game.getAbsolutePath(), storage.resolveGamePath(context, publicGame.getAbsolutePath()));
        assertEquals("alf-data", read(new File(game, "DATA0.ALF")));
        assertEquals("slot-data", read(save));
        assertEquals("backup-zip", read(backup));
        assertFalse(publicGame.exists());
    }

    @Test
    public void manualConflictStopsBatchAndIdenticalRetryDoesNotOverwrite() throws IOException {
        AppStorage storage = AppStorage.INSTANCE;
        File src = new File(storage.privateSavesPath(context), "bg0/slot.sav");
        File target = new File(storage.sharedStorageDirectory(context), "saves/bg0/slot.sav");
        File second = new File(storage.privateSavesPath(context), "kamidori/slot.sav");
        write(src, "left");
        write(target, "diff");
        write(second, "safe");

        assertEquals(R.string.manual_storage_conflict,
                storage.migrateManually(context, true, p -> Unit.INSTANCE).getMessage());
        assertEquals("left", read(src));
        assertEquals("diff", read(target));
        assertEquals("safe", read(second));
        assertFalse(AppSettings.INSTANCE.prefersPublicStorage(context));

        write(target, "left");
        assertEquals(R.string.manual_storage_done,
                storage.migrateManually(context, true, p -> Unit.INSTANCE).getMessage());
        assertFalse(src.exists());
        assertEquals("left", read(target));
        assertEquals(R.string.manual_storage_empty,
                storage.migrateManually(context, true, p -> Unit.INSTANCE).getMessage());
    }

    @Test
    public void manualMigrationKeepsOriginalEditedAfterPublication() throws IOException {
        AppStorage storage = AppStorage.INSTANCE;
        File original = new File(storage.privateSavesPath(context), "bg0/slot.sav");
        File copy = new File(storage.sharedStorageDirectory(context), "saves/bg0/slot.sav");
        write(original, "old");

        AppStorage.ManualResult result = storage.migrateManually(context, true, progress -> {
            if (progress.getPercent() == 90 && copy.exists()) {
                try {
                    write(original, "new");
                } catch (IOException e) {
                    throw new AssertionError(e);
                }
            }
            return Unit.INSTANCE;
        });
        assertEquals(R.string.manual_storage_retained, result.getMessage());
        assertEquals("new", read(original));
        assertEquals("old", read(copy));
    }

    @Test
    public void manualMoveRejectsSymlinksAndDeniedStorageWithoutDeletingSources() throws IOException {
        AppStorage storage = AppStorage.INSTANCE;
        File src = new File(storage.privateSavesPath(context), "bg0/slot.sav");
        write(src, "slot");

        denyStoragePermissions();
        assertEquals(R.string.manual_storage_unavailable,
                storage.migrateManually(context, true, p -> Unit.INSTANCE).getMessage());

        grantStoragePermissions();
        File outside = tmp.newFolder("outside");
        File shared = storage.sharedStorageDirectory(context);
        assertTrue(shared.mkdirs());
        Files.createSymbolicLink(new File(shared, "saves").toPath(), outside.toPath());
        assertEquals(R.string.manual_storage_unavailable,
                storage.migrateManually(context, true, p -> Unit.INSTANCE).getMessage());
        assertEquals("slot", read(src));
        assertEquals(0, outside.list().length);
    }

    @Test
    public void settingsManualMigrationDialogShowsBothDirectionsAndRespectsBusyGuard() {
        AppSettings.INSTANCE.setPublicStorage(context, true);
        try (ActivityController<SettingsActivity> controller =
                     Robolectric.buildActivity(SettingsActivity.class).setup()) {
            SettingsActivity activity = controller.get();
            activity.findViewById(R.id.row_settings_storage).performClick();
            AlertDialog storageDialog = ShadowAlertDialog.getLatestAlertDialog();
            assertNotNull(storageDialog);
            storageDialog.getButton(AlertDialog.BUTTON_NEUTRAL).performClick();
            Shadows.shadowOf(Looper.getMainLooper()).idle();

            AlertDialog directions = ShadowAlertDialog.getLatestAlertDialog();
            assertNotNull(directions);
            assertEquals(2, directions.getListView().getCount());
            assertEquals(activity.getString(R.string.manual_storage_to_public),
                    directions.getListView().getItemAtPosition(0));
            assertEquals(activity.getString(R.string.manual_storage_to_private),
                    directions.getListView().getItemAtPosition(1));

            Shadows.shadowOf(directions).clickOnItem(1);
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            AlertDialog confirm = ShadowAlertDialog.getLatestAlertDialog();
            assertNotNull(confirm);
            assertTrue(Shadows.shadowOf(confirm).getMessage().toString().contains(
                    AppStorage.INSTANCE.sharedStoragePath(context)));
            confirm.getButton(AlertDialog.BUTTON_NEGATIVE).performClick();
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            assertTrue(AppSettings.INSTANCE.prefersPublicStorage(context));

            // Busy guard blocks starting manual migration when :game process is running
            ActivityManager am = (ActivityManager) context.getSystemService(Context.ACTIVITY_SERVICE);
            Shadows.shadowOf(am).setProcesses(Collections.singletonList(
                    new ActivityManager.RunningAppProcessInfo(
                            context.getPackageName() + ":game", 7777, new String[]{context.getPackageName()}
                    )
            ));
            assertFalse(LauncherActivity.Companion.startVerifiedStorageMigration$app_debug(
                    activity, true, () -> Unit.INSTANCE));
        }
    }
}
