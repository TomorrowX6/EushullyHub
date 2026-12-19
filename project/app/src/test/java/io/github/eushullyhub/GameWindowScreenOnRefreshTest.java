package io.github.eushullyhub;

import android.app.Activity;
import android.app.ActivityManager;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.content.pm.ActivityInfo;
import android.view.Window;
import android.view.WindowManager;
import android.widget.Switch;

import org.junit.After;
import org.junit.Test;
import org.junit.runner.RunWith;
import org.robolectric.Robolectric;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.RuntimeEnvironment;
import org.robolectric.Shadows;
import org.robolectric.android.controller.ActivityController;
import org.robolectric.annotation.Config;
import org.robolectric.shadows.ShadowToast;

import java.io.File;
import java.util.Collections;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertTrue;

@RunWith(RobolectricTestRunner.class)
@Config(sdk = 34)
public class GameWindowScreenOnRefreshTest {

    @After
    public void tearDown() {
        Context ctx = RuntimeEnvironment.getApplication();
        DeveloperConfig.INSTANCE.reset(ctx);
        DeveloperConfig.INSTANCE.save(ctx, DeveloperConfig.INSTANCE.load(ctx).copy(
                false, false, false, false, false,
                DeveloperConfig.VSYNC_AUTO, DeveloperConfig.AUDIO_AUTO, "", true
        ));
        AppSettings.INSTANCE.setRunningGameIdSync(ctx, null);
        ActivityManager am = (ActivityManager) ctx.getSystemService(Context.ACTIVITY_SERVICE);
        Shadows.shadowOf(am).setProcesses(Collections.emptyList());
        ShadowToast.reset();
    }

    @Test
    public void eushullyActivityManifestHasIndependentGameTaskAttributes() throws Exception {
        Context ctx = RuntimeEnvironment.getApplication();
        ActivityInfo info = ctx.getPackageManager()
                .getActivityInfo(new ComponentName(ctx, EushullyActivity.class), 0);
        assertEquals(ctx.getPackageName() + ".game", info.taskAffinity);
        assertTrue((info.flags & ActivityInfo.FLAG_AUTO_REMOVE_FROM_RECENTS) != 0);
        assertEquals(ctx.getPackageName() + ":game", info.processName);
    }

    @Test
    public void gameHubBuildsNewTaskIntentWithClearTaskVsSingleTop() {
        Context ctx = RuntimeEnvironment.getApplication();
        Intent intent = new Intent(ctx, GameHubActivity.class)
                .putExtra(GameHubActivity.EXTRA_GAME_ID, GameCatalog.ID_BG0);
        try (ActivityController<GameHubActivity> controller =
                     Robolectric.buildActivity(GameHubActivity.class, intent).setup()) {
            GameHubActivity hub = controller.get();
            GameDescriptor desc = GameCatalog.INSTANCE.descriptorFor(hub, GameCatalog.ID_BG0);
            File root = new File(hub.getFilesDir(), "fake_bg0");
            File save = new File(hub.getFilesDir(), "fake_save");
            InstalledGame game = new InstalledGame(desc, root, null, false, false, false, null);

            Intent fresh = hub.buildGameLaunchIntent$app_debug(game, root, save, true);
            assertTrue((fresh.getFlags() & Intent.FLAG_ACTIVITY_NEW_TASK) != 0);
            assertTrue((fresh.getFlags() & Intent.FLAG_ACTIVITY_CLEAR_TASK) != 0);
            assertEquals(0, fresh.getFlags() & Intent.FLAG_ACTIVITY_SINGLE_TOP);

            Intent resume = hub.buildGameLaunchIntent$app_debug(game, root, save, false);
            assertTrue((resume.getFlags() & Intent.FLAG_ACTIVITY_NEW_TASK) != 0);
            assertTrue((resume.getFlags() & Intent.FLAG_ACTIVITY_SINGLE_TOP) != 0);
            assertEquals(0, resume.getFlags() & Intent.FLAG_ACTIVITY_CLEAR_TASK);
        }
    }

    @Test
    public void gameRestartHintOnlyToastsWhenTargetGameProcessIsRunning() {
        Context ctx = RuntimeEnvironment.getApplication();
        ActivityManager am = (ActivityManager) ctx.getSystemService(Context.ACTIVITY_SERVICE);

        // No :game process running -> no toast
        Shadows.shadowOf(am).setProcesses(Collections.emptyList());
        AppSettings.INSTANCE.setRunningGameIdSync(ctx, GameCatalog.ID_BG0);
        assertFalse(GameRestartHint.INSTANCE.showIfGameRunning(ctx));
        assertFalse(GameRestartHint.INSTANCE.showIfSameGameRunning(ctx, GameCatalog.ID_BG0));

        // :game process running for bg0 -> matches bg0, ignores kamidori
        ActivityManager.RunningAppProcessInfo proc = new ActivityManager.RunningAppProcessInfo(
                ctx.getPackageName() + ":game", 4242, new String[]{ctx.getPackageName()}
        );
        Shadows.shadowOf(am).setProcesses(Collections.singletonList(proc));
        assertTrue(GameRestartHint.INSTANCE.showIfGameRunning(ctx));
        assertEquals(ctx.getString(R.string.game_restart_required_toast), ShadowToast.getTextOfLatestToast());

        ShadowToast.reset();
        assertFalse(GameRestartHint.INSTANCE.showIfSameGameRunning(ctx, "kamidori"));
        assertTrue(GameRestartHint.INSTANCE.showIfSameGameRunning(ctx, GameCatalog.ID_BG0));
        assertEquals(ctx.getString(R.string.game_restart_required_toast), ShadowToast.getTextOfLatestToast());
    }

    @Test
    public void gameScreenOnTogglesWindowAndViewFlagsAndSurvivesDevReset() {
        Context ctx = RuntimeEnvironment.getApplication();
        assertTrue("keepScreenOn should default to ON", GameScreenOn.INSTANCE.isEnabled(ctx));

        DeveloperConfig.Config disabled = new DeveloperConfig.Config(
                true, false, false, false, false,
                DeveloperConfig.VSYNC_AUTO, DeveloperConfig.AUDIO_AUTO, "", false
        );
        DeveloperConfig.INSTANCE.save(ctx, disabled);
        assertFalse(GameScreenOn.INSTANCE.isEnabled(ctx));

        DeveloperConfig.INSTANCE.reset(ctx);
        DeveloperConfig.Config afterReset = DeveloperConfig.INSTANCE.load(ctx);
        assertFalse("DeveloperConfig.reset() must preserve user keepScreenOn preference", afterReset.getKeepScreenOn());
        assertFalse("keepScreenOn alone must not flag non-default developer overrides", afterReset.hasAnyNonDefaultOption());

        try (ActivityController<Activity> controller = Robolectric.buildActivity(Activity.class).setup()) {
            Window window = controller.get().getWindow();
            GameScreenOn.INSTANCE.apply(window, true);
            assertTrue((window.getAttributes().flags & WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON) != 0);
            assertTrue(window.getDecorView().getKeepScreenOn());

            GameScreenOn.INSTANCE.apply(window, false);
            assertEquals(0, window.getAttributes().flags & WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
            assertFalse(window.getDecorView().getKeepScreenOn());
        }

        try (ActivityController<SettingsActivity> controller =
                     Robolectric.buildActivity(SettingsActivity.class).setup()) {
            SettingsActivity activity = controller.get();
            Switch sw = activity.findViewById(R.id.switch_settings_keep_screen_on);
            assertNotNull(sw);
            assertFalse(sw.isChecked());
            activity.findViewById(R.id.row_settings_keep_screen_on).performClick();
            assertTrue(sw.isChecked());
            assertTrue(GameScreenOn.INSTANCE.isEnabled(ctx));
        }
    }
}
