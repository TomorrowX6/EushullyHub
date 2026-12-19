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
        AppUpdater.INSTANCE.clearPendingForTest();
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
        state.putString("STATE_AVAILABLE_RELEASE", "v0.5.15");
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
        assertEquals(activity.getString(R.string.update_available_message, "v0.5.15"),
                banner.getText().toString());
    }

    @Test
    public void comparesReleaseTagWithBuildCommitAndSemver() throws Exception {
        String commit = "abcdef0123456789abcdef0123456789abcdef01";
        assertEquals("https://api.github.com/repos/TomorrowX6/EushullyHub/compare/v0.5.15..."
                        + commit + "?per_page=1",
                UpdateCheck.INSTANCE.compareUrl(commit, "v0.5.15"));
        assertNull(UpdateCheck.INSTANCE.compareUrl("unknown", "v0.5.15"));
        assertTrue(UpdateCheck.INSTANCE.isBehind(new JSONObject().put("status", "behind")));
        for (String status : new String[]{"identical", "ahead", "diverged", ""}) {
            assertFalse(UpdateCheck.INSTANCE.isBehind(new JSONObject().put("status", status)));
        }
        assertTrue(UpdateCheck.INSTANCE.isNewerSemver$app_debug("v0.5.15", "0.5.14"));
        assertFalse(UpdateCheck.INSTANCE.isNewerSemver$app_debug("v0.5.14", "0.5.14"));
        assertFalse(UpdateCheck.INSTANCE.isNewerSemver$app_debug("v0.5.13", "0.5.14"));
    }

    @Test
    public void parseGitHubReleaseSelectsArm64ApkAndMergesEushullyMirror() throws Exception {
        String sha = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
        JSONObject gh = new JSONObject()
                .put("tag_name", "v0.5.15")
                .put("name", "EushullyHub v0.5.15")
                .put("body", "Adds WebDAV save sync and ISO9660 extraction.")
                .put("html_url", "https://github.com/TomorrowX6/EushullyHub/releases/tag/v0.5.15")
                .put("assets", new JSONArray()
                        .put(new JSONObject()
                                .put("name", "EushullyHub-v0.5.15-universal.apk")
                                .put("size", 50_000_000L)
                                .put("browser_download_url", "https://github.com/TomorrowX6/EushullyHub/releases/download/v0.5.15/EushullyHub-v0.5.15-universal.apk"))
                        .put(new JSONObject()
                                .put("name", "EushullyHub-v0.5.15-arm64-v8a.apk")
                                .put("size", 19_732_645L)
                                .put("digest", "sha256:" + sha)
                                .put("browser_download_url", "https://github.com/TomorrowX6/EushullyHub/releases/download/v0.5.15/EushullyHub-v0.5.15-arm64-v8a.apk")));

        UpdateCheck.ReleaseInfo parsed = UpdateCheck.INSTANCE.parseGitHubRelease(gh);
        assertNotNull(parsed);
        assertEquals("v0.5.15", parsed.getTag());
        assertEquals("EushullyHub-v0.5.15-arm64-v8a.apk", parsed.getApkName());
        assertEquals(19_732_645L, parsed.getApkSize());
        assertEquals(1, parsed.getDownloadUrls().size());
        assertTrue(parsed.getDownloadUrls().get(0).contains("arm64-v8a.apk"));
        assertEquals(sha, parsed.getSha256());

        JSONObject fdroid = new JSONObject()
                .put("apps", new JSONArray().put(new JSONObject().put("localized", new JSONObject()
                        .put("zh-CN", new JSONObject().put("whatsNew", "自建源中文更新日志"))
                        .put("en-US", new JSONObject().put("whatsNew", "Self-hosted mirror notes")))))
                .put("packages", new JSONObject().put("io.github.eushullyhub", new JSONArray()
                        .put(new JSONObject()
                                .put("apkName", "EushullyHub-v0.5.15-arm64-v8a.apk")
                                .put("versionName", "0.5.15")
                                .put("versionCode", 515)
                                .put("size", 19_732_645L)
                                .put("hashType", "sha256")
                                .put("hash", sha))));

        UpdateCheck.ReleaseInfo merged = UpdateCheck.INSTANCE.mergeFdroidMirror(parsed, fdroid);
        assertEquals(2, merged.getDownloadUrls().size());
        assertEquals("https://eushully.000.moe/store/files/fdroid/repo/EushullyHub-v0.5.15-arm64-v8a.apk",
                merged.getDownloadUrls().get(0));
        assertTrue(merged.getDownloadUrls().get(1).startsWith("https://github.com/"));
        assertEquals(sha, merged.getSha256());

        // Mismatched mirror SHA must NOT be merged when GitHub digest disagrees
        UpdateCheck.ReleaseInfo mismatched = new UpdateCheck.ReleaseInfo(
                parsed.getTag(), parsed.getTitle(), parsed.getNotes(), parsed.getReleaseUrl(),
                parsed.getDownloadUrls(), parsed.getApkName(), parsed.getApkSize(),
                "ffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff"
        );
        assertEquals(1, UpdateCheck.INSTANCE.mergeFdroidMirror(mismatched, fdroid).getDownloadUrls().size());

        // Fallback via eushully.000.moe index-v1.json when GitHub API is unreachable
        UpdateCheck.ReleaseInfo fromStore = UpdateCheck.INSTANCE.parseFdroidIndex(
                fdroid, 514, "1111111222222233333334444444555555566666", "0.5.14", "zh");
        assertNotNull(fromStore);
        assertEquals("v0.5.15", fromStore.getTag());
        assertEquals("自建源中文更新日志", fromStore.getNotes());
        assertEquals(sha, fromStore.getSha256());
        assertEquals("https://eushully.000.moe/store/files/fdroid/repo/EushullyHub-v0.5.15-arm64-v8a.apk",
                fromStore.getDownloadUrls().get(0));
        assertEquals("https://github.com/TomorrowX6/EushullyHub/releases/download/v0.5.15/EushullyHub-v0.5.15-arm64-v8a.apk",
                fromStore.getDownloadUrls().get(1));

        // Same version or newer local build must NOT trigger an update
        assertNull(UpdateCheck.INSTANCE.parseFdroidIndex(
                fdroid, 515, "1111111222222233333334444444555555566666", "0.5.15", "zh"));
        assertNull(UpdateCheck.INSTANCE.parseFdroidIndex(
                fdroid, 516, "1111111222222233333334444444555555566666", "0.5.16", "zh"));
    }

    @Test
    public void allowedUpdateHostsIncludeEushullyMirrorAndGitHubOnly() throws Exception {
        assertTrue(AppUpdater.isAllowedUpdateHost("eushully.000.moe"));
        assertTrue(AppUpdater.isAllowedUpdateHost("github.com"));
        assertTrue(AppUpdater.isAllowedUpdateHost("objects.githubusercontent.com"));
        assertFalse(AppUpdater.isAllowedUpdateHost("evil.eushully.000.moe"));
        assertFalse(AppUpdater.isAllowedUpdateHost("elf.000.moe"));
        assertFalse(AppUpdater.isAllowedUpdateHost("example.com"));
        assertFalse(AppUpdater.isAllowedUpdateHost(""));
        assertFalse(AppUpdater.isAllowedUpdateHost(null));

        assertTrue(AppUpdater.isAllowedUpdateUrl(
                new java.net.URL("https://github.com/TomorrowX6/EushullyHub/releases/download/v0.5.22/EushullyHub-v0.5.22-arm64-v8a.apk"),
                "github.com"));
        assertTrue(AppUpdater.isAllowedUpdateUrl(
                new java.net.URL("https://objects.githubusercontent.com/github-production-release-asset/foo.apk"),
                "github.com"));
        assertTrue(AppUpdater.isAllowedUpdateUrl(
                new java.net.URL("https://eushully.000.moe/store/files/fdroid/repo/EushullyHub-v0.5.22-arm64-v8a.apk"),
                "eushully.000.moe"));
        // Reject userinfo credentials, plain HTTP, and untrusted hosts
        assertFalse(AppUpdater.isAllowedUpdateUrl(
                new java.net.URL("https://user:pass@github.com/TomorrowX6/EushullyHub/releases/download/v0.5.22/a.apk"),
                "github.com"));
        assertFalse(AppUpdater.isAllowedUpdateUrl(
                new java.net.URL("https://evil@eushully.000.moe/store/files/fdroid/repo/a.apk"),
                "eushully.000.moe"));
        assertFalse(AppUpdater.isAllowedUpdateUrl(
                new java.net.URL("http://eushully.000.moe/store/files/fdroid/repo/a.apk"),
                "eushully.000.moe"));
        assertFalse(AppUpdater.isAllowedUpdateUrl(
                new java.net.URL("https://evil.example.com/a.apk"),
                "github.com"));
    }

    @Test
    public void parseGitHubReleaseExtractsSha256SumsUrlAndParsesSumsFile() throws Exception {
        String sha = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
        String sumsUrl = "https://github.com/TomorrowX6/EushullyHub/releases/download/v0.5.22/SHA256SUMS.txt";
        JSONObject gh = new JSONObject()
                .put("tag_name", "v0.5.22")
                .put("assets", new JSONArray()
                        .put(new JSONObject()
                                .put("name", "EushullyHub-v0.5.22-arm64-v8a.apk")
                                .put("size", 19_000_000L)
                                .put("browser_download_url", "https://github.com/TomorrowX6/EushullyHub/releases/download/v0.5.22/EushullyHub-v0.5.22-arm64-v8a.apk"))
                        .put(new JSONObject()
                                .put("name", "SHA256SUMS.txt")
                                .put("browser_download_url", sumsUrl)));

        UpdateCheck.ReleaseInfo parsed = UpdateCheck.INSTANCE.parseGitHubRelease(gh);
        assertNotNull(parsed);
        assertNull(parsed.getSha256());
        assertEquals(sumsUrl, UpdateCheck.INSTANCE.extractSha256SumsUrl(gh));
        assertEquals(sumsUrl, UpdateCheck.INSTANCE.sha256SumsUrl("v0.5.22"));

        String sumsBody = "# release checksums\n"
                + sha.toUpperCase(java.util.Locale.ROOT) + "  *EushullyHub-v0.5.22-arm64-v8a.apk\n"
                + "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa  ./EushullyHub-v0.5.22-universal.apk\n";
        assertEquals(sha, UpdateCheck.INSTANCE.parseSha256Sums(sumsBody, "EushullyHub-v0.5.22-arm64-v8a.apk"));
        assertEquals("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
                UpdateCheck.INSTANCE.parseSha256Sums(sumsBody, "EushullyHub-v0.5.22-universal.apk"));
        assertNull(UpdateCheck.INSTANCE.parseSha256Sums(sumsBody, "missing.apk"));
        assertNull(UpdateCheck.INSTANCE.parseSha256Sums("not-a-hash  EushullyHub-v0.5.22-arm64-v8a.apk",
                "EushullyHub-v0.5.22-arm64-v8a.apk"));
    }

    @Test
    public void apkIntegrityVerificationAndProviderEnforceSafety() throws Exception {
        Context context = RuntimeEnvironment.getApplication();
        File dir = UpdateApkProvider.Companion.updatesDir(context);
        assertTrue(dir.exists() || dir.mkdirs());
        File validApk = new File(dir, "EushullyHub-v0.5.15.apk");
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
            assertEquals("EushullyHub-v0.5.15.apk", cursor.getString(cursor.getColumnIndexOrThrow(OpenableColumns.DISPLAY_NAME)));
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
                "v0.5.15",
                "EushullyHub v0.5.15",
                "In-app update release notes",
                UpdateCheck.INSTANCE.releaseUrl("v0.5.15"),
                Collections.singletonList("https://eushully.000.moe/store/files/fdroid/repo/EushullyHub-v0.5.15-arm64-v8a.apk"),
                "EushullyHub-v0.5.15-arm64-v8a.apk",
                12_345_678L,
                null
        );
        AppUpdater.INSTANCE.setAvailableRelease(release);

        try (ActivityController<SettingsActivity> controller =
                     Robolectric.buildActivity(SettingsActivity.class).setup()) {
            SettingsActivity activity = controller.get();
            TextView valueTv = activity.findViewById(R.id.value_settings_check_update_now);
            assertNotNull(valueTv);
            assertTrue(valueTv.getText().toString().contains("v0.5.15"));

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
            File apk = new File(dir, "EushullyHub-v0.5.15.apk");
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
