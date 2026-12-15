package io.github.eushullyhub;

import android.app.AlertDialog;
import android.content.Context;
import android.content.Intent;
import android.database.Cursor;
import android.net.Uri;
import android.os.Bundle;
import android.os.Looper;
import android.provider.OpenableColumns;
import android.view.View;
import android.widget.TextView;

import org.json.JSONArray;
import org.json.JSONObject;
import org.junit.After;
import org.junit.Test;
import org.junit.runner.RunWith;
import org.robolectric.Robolectric;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.RuntimeEnvironment;
import org.robolectric.Shadows;
import org.robolectric.android.controller.ActivityController;
import org.robolectric.annotation.Config;
import org.robolectric.shadows.ShadowAlertDialog;
import org.robolectric.shadows.ShadowPackageManager;

import java.io.File;
import java.io.FileNotFoundException;
import java.io.FileOutputStream;
import java.util.Collections;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertTrue;
import static org.junit.Assert.fail;

@RunWith(RobolectricTestRunner.class)
@Config(sdk = 34)
public class UpdateCheckTest {

    @After
    public void tearDown() {
        AppUpdater.INSTANCE.clearPendingForTest$app_debug();
        ShadowAlertDialog.reset();
    }

    @Test
    public void updateCheckDefaultsOnAndCanBeDisabled() {
        Context context = RuntimeEnvironment.getApplication();
        assertTrue(AppSettings.INSTANCE.isUpdateCheckEnabled(context));
        AppSettings.INSTANCE.setUpdateCheckEnabled(context, false);
        assertFalse(AppSettings.INSTANCE.isUpdateCheckEnabled(context));
        AppSettings.INSTANCE.setUpdateCheckEnabled(context, true);
        assertTrue(AppSettings.INSTANCE.isUpdateCheckEnabled(context));
    }

    @Test
    public void updateBannerSurvivesLauncherRecreation() {
        Context context = RuntimeEnvironment.getApplication();
        AppSettings.INSTANCE.completeOnboarding(context, false);
        Bundle state = new Bundle();
        state.putString("STATE_AVAILABLE_RELEASE", "v1.2.3");
        try (ActivityController<LauncherActivity> controller =
                     Robolectric.buildActivity(LauncherActivity.class).setup(state)) {
            assertUpdateBanner(controller.get());
            controller.recreate();
            assertUpdateBanner(controller.get());
        }
    }

    private void assertUpdateBanner(LauncherActivity activity) {
        TextView banner = activity.findViewById(R.id.update_banner);
        assertEquals(View.VISIBLE, banner.getVisibility());
        assertEquals(activity.getString(R.string.update_available_message, "v1.2.3"),
                banner.getText().toString());
    }

    @Test
    public void comparesReleaseTagWithBuildCommitAndSemver() throws Exception {
        String commit = "abcdef0123456789abcdef0123456789abcdef01";
        assertEquals("https://api.github.com/repos/TomorrowX6/EushullyHub/compare/v1.2.3..."
                        + commit + "?per_page=1",
                UpdateCheck.INSTANCE.compareUrl(commit, "v1.2.3"));
        assertNull(UpdateCheck.INSTANCE.compareUrl("unknown", "v1.2.3"));
        assertTrue(UpdateCheck.INSTANCE.isBehind(new JSONObject().put("status", "behind")));
        for (String status : new String[]{"identical", "ahead", "diverged", ""}) {
            assertFalse(UpdateCheck.INSTANCE.isBehind(new JSONObject().put("status", status)));
        }
        assertTrue(UpdateCheck.INSTANCE.isNewerSemver$app_debug("v1.2.4", "1.2.3"));
        assertFalse(UpdateCheck.INSTANCE.isNewerSemver$app_debug("v1.2.3", "1.2.3"));
        assertFalse(UpdateCheck.INSTANCE.isNewerSemver$app_debug("v1.2.2", "1.2.3"));
    }

    @Test
    public void parseGitHubReleaseSelectsArm64ApkAndExtractsSha256() throws Exception {
        String sha = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
        JSONObject gh = new JSONObject()
                .put("tag_name", "v1.3.0")
                .put("name", "EushullyHub v1.3.0")
                .put("body", "Adds WebDAV save sync and ISO9660 extraction.")
                .put("html_url", "https://github.com/TomorrowX6/EushullyHub/releases/tag/v1.3.0")
                .put("assets", new JSONArray()
                        .put(new JSONObject()
                                .put("name", "EushullyHub-v1.3.0-universal.apk")
                                .put("size", 50_000_000L)
                                .put("browser_download_url", "https://github.com/TomorrowX6/EushullyHub/releases/download/v1.3.0/EushullyHub-v1.3.0-universal.apk"))
                        .put(new JSONObject()
                                .put("name", "EushullyHub-arm64-v8a.apk")
                                .put("size", 31_013_917L)
                                .put("digest", "sha256:" + sha)
                                .put("browser_download_url", "https://github.com/TomorrowX6/EushullyHub/releases/download/v1.3.0/EushullyHub-arm64-v8a.apk")));

        UpdateCheck.ReleaseInfo parsed = UpdateCheck.INSTANCE.parseGitHubRelease(gh);
        assertNotNull(parsed);
        assertEquals("v1.3.0", parsed.getTag());
        assertEquals("EushullyHub-arm64-v8a.apk", parsed.getApkName());
        assertEquals(31_013_917L, parsed.getApkSize());
        assertEquals(1, parsed.getDownloadUrls().size());
        assertTrue(parsed.getDownloadUrls().get(0).contains("arm64-v8a.apk"));
        assertEquals(sha, parsed.getSha256());
    }

    @Test
    public void apkIntegrityVerificationAndProviderEnforceSafety() throws Exception {
        Context context = RuntimeEnvironment.getApplication();
        File dir = UpdateApkProvider.Companion.updatesDir(context);
        assertTrue(dir.exists() || dir.mkdirs());
        File validApk = new File(dir, "EushullyHub-v1.3.0.apk");
        byte[] zipPayload = new byte[]{0x50, 0x4B, 0x03, 0x04, 0x14, 0x00, 0x00, 0x00};
        try (FileOutputStream fos = new FileOutputStream(validApk)) {
            fos.write(zipPayload);
        }
        String sha = AppUpdater.computeSha256(validApk);

        assertTrue(AppUpdater.verifyApkIntegrity(validApk, zipPayload.length, sha, null));
        assertFalse(AppUpdater.verifyApkIntegrity(validApk, zipPayload.length + 1, sha, null));
        assertFalse(AppUpdater.verifyApkIntegrity(validApk, zipPayload.length,
                "ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff", null));

        File badMagic = new File(dir, "bad.apk");
        try (FileOutputStream fos = new FileOutputStream(badMagic)) {
            fos.write(new byte[]{0x00, 0x01, 0x02, 0x03});
        }
        assertFalse(AppUpdater.verifyApkIntegrity(badMagic, 4, null, null));

        UpdateApkProvider provider = Robolectric.setupContentProvider(
                UpdateApkProvider.class,
                UpdateApkProvider.Companion.authorityFor(context.getPackageName()));
        Uri uri = UpdateApkProvider.Companion.uriFor(context, validApk);
        assertEquals(UpdateApkProvider.APK_MIME_TYPE, provider.getType(uri));
        try (Cursor cursor = provider.query(uri, null, null, null, null)) {
            assertNotNull(cursor);
            assertTrue(cursor.moveToFirst());
            assertEquals("EushullyHub-v1.3.0.apk", cursor.getString(cursor.getColumnIndexOrThrow(OpenableColumns.DISPLAY_NAME)));
            assertEquals(zipPayload.length, cursor.getLong(cursor.getColumnIndexOrThrow(OpenableColumns.SIZE)));
        }

        Uri traversal = Uri.parse("content://" + UpdateApkProvider.Companion.authorityFor(context.getPackageName()) + "/..%2Fsecret.apk");
        try {
            provider.resolveApkFile(traversal);
            fail("Expected traversal URI to be rejected");
        } catch (FileNotFoundException expected) {
            // Expected
        }
        validApk.delete();
        badMagic.delete();
    }

    @Test
    public void settingsRowAndUpdateDialogTriggerInAppUpdateAndInstallIntent() throws Exception {
        UpdateCheck.ReleaseInfo release = new UpdateCheck.ReleaseInfo(
                "v1.3.0",
                "EushullyHub v1.3.0",
                "In-app update release notes",
                UpdateCheck.INSTANCE.releaseUrl("v1.3.0"),
                Collections.singletonList("https://github.com/TomorrowX6/EushullyHub/releases/download/v1.3.0/EushullyHub-arm64-v8a.apk"),
                "EushullyHub-arm64-v8a.apk",
                12_345_678L,
                null
        );
        AppUpdater.INSTANCE.setAvailableRelease(release);

        try (ActivityController<SettingsActivity> controller =
                     Robolectric.buildActivity(SettingsActivity.class).setup()) {
            SettingsActivity activity = controller.get();
            TextView valueTv = activity.findViewById(R.id.value_settings_check_update_now);
            assertNotNull(valueTv);
            assertTrue(valueTv.getText().toString().contains("v1.3.0"));

            activity.findViewById(R.id.row_settings_check_update_now).performClick();
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            AlertDialog dlg = ShadowAlertDialog.getLatestAlertDialog();
            assertNotNull(dlg);
            assertTrue(dlg.isShowing());
            assertEquals(activity.getString(R.string.update_action_now),
                    dlg.getButton(AlertDialog.BUTTON_POSITIVE).getText().toString());
            assertEquals(activity.getString(R.string.update_action_release_page),
                    dlg.getButton(AlertDialog.BUTTON_NEUTRAL).getText().toString());
            dlg.dismiss();

            File dir = UpdateApkProvider.Companion.updatesDir(activity);
            assertTrue(dir.exists() || dir.mkdirs());
            File apk = new File(dir, "EushullyHub-v1.3.0.apk");
            try (FileOutputStream fos = new FileOutputStream(apk)) {
                fos.write(new byte[]{0x50, 0x4B, 0x03, 0x04});
            }
            ShadowPackageManager spm = Shadows.shadowOf(activity.getPackageManager());
            spm.setCanRequestPackageInstalls(false);
            assertFalse(AppUpdater.INSTANCE.installApk(activity, apk, true));
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            AlertDialog permDlg = ShadowAlertDialog.getLatestAlertDialog();
            assertNotNull(permDlg);
            assertTrue(permDlg.isShowing());
            permDlg.dismiss();

            spm.setCanRequestPackageInstalls(true);
            assertTrue(AppUpdater.INSTANCE.installApk(activity, apk, true));
            Intent started = Shadows.shadowOf(activity).getNextStartedActivity();
            assertNotNull(started);
            assertEquals(Intent.ACTION_VIEW, started.getAction());
            assertEquals(UpdateApkProvider.APK_MIME_TYPE, started.getType());
            assertEquals(UpdateApkProvider.Companion.uriFor(activity, apk), started.getData());
            assertTrue((started.getFlags() & Intent.FLAG_GRANT_READ_URI_PERMISSION) != 0);
            apk.delete();
        }
    }
}
