package io.github.eushullyhub;

import android.Manifest;
import android.content.Context;
import android.os.Environment;

import org.junit.After;
import org.junit.Before;
import org.junit.Test;
import org.junit.runner.RunWith;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.RuntimeEnvironment;
import org.robolectric.Shadows;
import org.robolectric.annotation.Config;
import org.robolectric.shadows.ShadowEnvironment;

import java.io.File;
import java.nio.file.Files;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertTrue;

@RunWith(RobolectricTestRunner.class)
@Config(sdk = 29)
public class CustomPublicStorageDirectoryTest {

    private Context context;
    private File tempRoot;
    private File originalExtRoot;

    @Before
    public void setUp() throws Exception {
        context = RuntimeEnvironment.getApplication();
        originalExtRoot = Environment.getExternalStorageDirectory();
        tempRoot = Files.createTempDirectory("eushully_custom_storage_test").toFile();
        ShadowEnvironment.setExternalStorageDirectory(tempRoot.toPath());
        ShadowEnvironment.setExternalStorageState(Environment.MEDIA_MOUNTED);
        Shadows.shadowOf(RuntimeEnvironment.getApplication()).grantPermissions(
                Manifest.permission.READ_EXTERNAL_STORAGE,
                Manifest.permission.WRITE_EXTERNAL_STORAGE
        );
        AppSettings.INSTANCE.setPublicStorageDirectory(context, null);
        AppSettings.INSTANCE.setPublicStorage(context, true);
    }

    @After
    public void tearDown() {
        AppSettings.INSTANCE.setPublicStorageDirectory(context, null);
        ShadowEnvironment.setExternalStorageDirectory(originalExtRoot.toPath());
        deleteRecursively(tempRoot);
    }

    private static void deleteRecursively(File f) {
        if (f == null || !f.exists()) return;
        File[] children = f.listFiles();
        if (children != null) {
            for (File c : children) deleteRecursively(c);
        }
        f.delete();
    }

    @Test
    public void defaultSharedStorageDirectoryAndCustomOverrideResolveCleanly() throws Exception {
        assertTrue(AppStorage.INSTANCE.isUsingDefaultSharedStorageDirectory(context));
        File defaultDir = AppStorage.INSTANCE.defaultSharedStorageDirectory();
        assertEquals(defaultDir.getAbsolutePath(), AppStorage.INSTANCE.sharedStoragePath(context));
        assertEquals("EushullyHub", defaultDir.getName());

        File customRoot = new File(tempRoot, "GamesRoot/EushullyHub");
        assertTrue(customRoot.mkdirs());
        AppSettings.INSTANCE.setPublicStorageDirectory(context, customRoot.getAbsolutePath());

        assertFalse(AppStorage.INSTANCE.isUsingDefaultSharedStorageDirectory(context));
        assertEquals(customRoot.getCanonicalPath(), AppStorage.INSTANCE.sharedStorageDirectory(context).getCanonicalPath());
        File publicRoot = AppStorage.INSTANCE.publicRoot(context);
        assertNotNull(publicRoot);
        assertEquals(customRoot.getCanonicalPath(), publicRoot.getCanonicalPath());
        assertEquals(new File(customRoot, "games").getCanonicalPath(), AppStorage.INSTANCE.gamesDir(context).getCanonicalPath());
        assertEquals(new File(customRoot, "saves").getCanonicalPath(), AppStorage.INSTANCE.savesRootDir(context).getCanonicalPath());

        // Setting back to default clears custom override
        AppSettings.INSTANCE.setPublicStorageDirectory(context, defaultDir.getAbsolutePath());
        assertTrue(AppStorage.INSTANCE.isUsingDefaultSharedStorageDirectory(context));
    }

    @Test
    public void manualPathCheckDirectoryStripsTrailingEushullyHubSegment() {
        File withAppDir = new File(tempRoot, "CustomParent/EushullyHub");
        File withoutAppDir = new File(tempRoot, "CustomParent/MyGames");
        assertEquals(
                new File(tempRoot, "CustomParent").toPath().normalize().toFile(),
                PublicStorageDirectoryUi.INSTANCE.manualPathCheckDirectory(withAppDir)
        );
        assertEquals(
                withoutAppDir.toPath().normalize().toFile(),
                PublicStorageDirectoryUi.INSTANCE.manualPathCheckDirectory(withoutAppDir)
        );
    }

    @Test
    public void sdcardAliasResolvesAgainstActiveExternalStorageRoot() {
        File secondaryUserRoot = new File(tempRoot, "emulated-10");
        assertTrue(secondaryUserRoot.mkdirs());
        ShadowEnvironment.setExternalStorageDirectory(secondaryUserRoot.toPath());

        File resolvedRoot = LinkedGameStorage.resolveManualPath("sdcard");
        assertNotNull(resolvedRoot);
        assertEquals(secondaryUserRoot.getAbsoluteFile(), resolvedRoot.getAbsoluteFile());
        assertEquals(
                new File(secondaryUserRoot, "EushullyHub").getAbsoluteFile(),
                LinkedGameStorage.resolveManualPath("sdcard/EushullyHub").getAbsoluteFile()
        );
        assertEquals(
                new File(secondaryUserRoot, "EushullyHub").getAbsoluteFile(),
                LinkedGameStorage.resolveManualPath("/sdcard/EushullyHub").getAbsoluteFile()
        );
    }
}
