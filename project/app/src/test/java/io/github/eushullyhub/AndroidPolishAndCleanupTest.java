package io.github.eushullyhub;

import android.app.Activity;
import android.app.ActivityManager;
import android.content.Context;
import android.content.Intent;
import android.graphics.Bitmap;
import android.graphics.drawable.BitmapDrawable;
import android.os.Looper;
import android.view.LayoutInflater;
import android.view.View;
import android.view.ViewGroup;
import android.widget.AbsListView;
import android.widget.BaseAdapter;
import android.widget.EditText;
import android.widget.FrameLayout;
import android.widget.ImageView;
import android.widget.ListView;
import android.widget.TextView;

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
import org.robolectric.shadows.ShadowProcess;

import java.io.File;
import java.lang.reflect.Field;
import java.lang.reflect.Method;
import java.util.Collections;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.TimeUnit;

import kotlin.Unit;
import kotlinx.coroutines.Job;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotEquals;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertSame;
import static org.junit.Assert.assertTrue;

@RunWith(RobolectricTestRunner.class)
@Config(sdk = 34)
public class AndroidPolishAndCleanupTest {
    @Rule public final TemporaryFolder tmp = new TemporaryFolder();

    @Before
    public void setUp() {
        Context ctx = RuntimeEnvironment.getApplication();
        AppSettings.INSTANCE.completeOnboarding(ctx, false);
        AppSettings.INSTANCE.setUpdateCheckEnabled(ctx, false);
        AppSettings.INSTANCE.setOnlineInstallEnabled(ctx, false);
        AppSettings.INSTANCE.clearRunningGameIdSync(ctx);
        ActivityManager am = (ActivityManager) ctx.getSystemService(Context.ACTIVITY_SERVICE);
        Shadows.shadowOf(am).setProcesses(Collections.emptyList());
        UiKit.INSTANCE.clearIconCaches();
    }

    @After
    public void tearDown() {
        Context ctx = RuntimeEnvironment.getApplication();
        AppSettings.INSTANCE.setOnlineInstallEnabled(ctx, false);
        AppSettings.INSTANCE.clearRunningGameIdSync(ctx);
        ActivityManager am = (ActivityManager) ctx.getSystemService(Context.ACTIVITY_SERVICE);
        Shadows.shadowOf(am).setProcesses(Collections.emptyList());
        UiKit.INSTANCE.clearIconCaches();
    }

    // --- PR #399: Stale :game process cleanup & SDL destroy watchdog ---

    @Test
    public void startingGameAgainAfterDismissedTaskKillsStaleProcessBeforeRelaunch() throws Exception {
        Context ctx = RuntimeEnvironment.getApplication();
        File gameDir = tmp.newFolder("DismissedTaskGame");
        Intent intent = new Intent(ctx, GameHubActivity.class)
                .putExtra(GameHubActivity.EXTRA_GAME_ID, GameCatalog.ID_BG0);
        try (ActivityController<GameHubActivity> controller =
                     Robolectric.buildActivity(GameHubActivity.class, intent).setup()) {
            GameHubActivity activity = controller.get();
            ActivityManager manager = (ActivityManager) activity.getSystemService(Context.ACTIVITY_SERVICE);
            int stalePid = 9242;
            Shadows.shadowOf(manager).setProcesses(Collections.singletonList(
                    new ActivityManager.RunningAppProcessInfo(
                            activity.getPackageName() + ":game", stalePid,
                            new String[]{activity.getPackageName()}
                    )
            ));
            AppSettings.INSTANCE.clearRunningGameIdSync(activity);

            GameDescriptor desc = GameCatalog.INSTANCE.descriptorFor(activity, GameCatalog.ID_BG0);
            InstalledGame game = new InstalledGame(desc, gameDir, null, false, false, false, null);
            activity.launchGame$app_debug(game);

            assertTrue("Relaunch must actively kill a live :game process without a running marker",
                    ShadowProcess.wasKilled(stalePid));
            assertNull("Replacement task must wait for stale process to exit",
                    Shadows.shadowOf(activity).getNextStartedActivity());

            Shadows.shadowOf(manager).setProcesses(Collections.emptyList());
            Shadows.shadowOf(Looper.getMainLooper()).idleFor(200, TimeUnit.MILLISECONDS);
            Intent relaunched = Shadows.shadowOf(activity).getNextStartedActivity();
            assertNotNull("Replacement game should start once stale process exits", relaunched);
            assertEquals(gameDir.getAbsolutePath(), relaunched.getStringExtra(EushullyActivity.EXTRA_GAME_ROOT));
            assertTrue((relaunched.getFlags() & Intent.FLAG_ACTIVITY_CLEAR_TASK) != 0);
        }
    }

    @Test
    public void sdlDestroyWatchdogKillsGameProcessWhenNativeThreadStaysAlive() throws Exception {
        CountDownLatch started = new CountDownLatch(1);
        Thread stuckSdlThread = new Thread(() -> {
            started.countDown();
            try {
                Thread.sleep(60_000L);
            } catch (InterruptedException ignored) {
                Thread.currentThread().interrupt();
            }
        });
        stuckSdlThread.setDaemon(true);
        stuckSdlThread.start();
        assertTrue(started.await(1, TimeUnit.SECONDS));
        try {
            int pid = android.os.Process.myPid();
            Thread watchdog = EushullyActivity.armSdlDestroyWatchdog(stuckSdlThread, 40L);
            assertNotNull(watchdog);
            watchdog.join(2_000L);
            assertFalse(watchdog.isAlive());
            assertTrue("Watchdog must force-kill :game process after join timeout",
                    ShadowProcess.wasKilled(pid));
        } finally {
            stuckSdlThread.interrupt();
            stuckSdlThread.join(1_000L);
        }
    }

    @Test
    public void sdlDestroyWatchdogDoesNotKillAfterNativeThreadExits() throws Exception {
        CountDownLatch started = new CountDownLatch(1);
        CountDownLatch release = new CountDownLatch(1);
        Thread sdlThread = new Thread(() -> {
            started.countDown();
            try {
                release.await();
            } catch (InterruptedException ignored) {
                Thread.currentThread().interrupt();
            }
        });
        sdlThread.start();
        assertTrue(started.await(1, TimeUnit.SECONDS));
        int pid = android.os.Process.myPid();
        Thread watchdog = EushullyActivity.armSdlDestroyWatchdog(sdlThread, 5_000L);
        assertNotNull(watchdog);
        release.countDown();
        sdlThread.join(1_000L);
        watchdog.join(1_000L);
        assertFalse(watchdog.isAlive());
        assertFalse("Exiting native thread must not trigger force-kill",
                ShadowProcess.wasKilled(pid));
    }

    @Test
    public void sdlDestroyWatchdogIgnoresMissingOrDeadThread() throws Exception {
        int pid = android.os.Process.myPid();
        assertNull(EushullyActivity.armSdlDestroyWatchdog(null, 10L));
        Thread finished = new Thread(() -> {});
        finished.start();
        finished.join(1_000L);
        assertNull(EushullyActivity.armSdlDestroyWatchdog(finished, 10L));
        assertFalse(ShadowProcess.wasKilled(pid));
    }

    // --- PR #401: Messagebox unblocks immediately during destroy ---

    @Test
    public void messageboxReturnsMinusOneImmediatelyWhenDestroying() throws Exception {
        EushullyActivity activity = new EushullyActivity();
        Field destroyingField = EushullyActivity.class.getDeclaredField("destroying");
        destroyingField.setAccessible(true);
        destroyingField.setBoolean(activity, true);

        int res = activity.messageboxShowMessageBox(
                0, "Quit", "Exit?",
                new int[]{0}, new int[]{1}, new String[]{"OK"}, null
        );
        assertEquals(-1, res);
    }

    // --- PR #435: High refresh smooth scrolling, LauncherIconView layout stability, scroll deferral & prefetch ---

    @Test
    public void scrollingViewsWireSmoothScrollingWithoutLockingDisplayMode() {
        Context app = RuntimeEnvironment.getApplication();
        View view = new View(app);
        HighRefreshRate.INSTANCE.preferSmoothScrolling(view);

        try (ActivityController<LauncherActivity> c = Robolectric.buildActivity(LauncherActivity.class).setup()) {
            assertNotNull(c.get().findViewById(R.id.list));
            assertEquals(0, c.get().getWindow().getAttributes().preferredDisplayModeId);
        }
        try (ActivityController<SettingsActivity> c = Robolectric.buildActivity(SettingsActivity.class).setup()) {
            assertNotNull(c.get().findViewById(R.id.settings_scroll_view));
            assertEquals(0, c.get().getWindow().getAttributes().preferredDisplayModeId);
        }
        try (ActivityController<DeveloperSettingsActivity> c =
                     Robolectric.buildActivity(DeveloperSettingsActivity.class).setup()) {
            assertNotNull(c.get().findViewById(R.id.dev_scroll_view));
            assertEquals(0, c.get().getWindow().getAttributes().preferredDisplayModeId);
        }
        try (ActivityController<AboutActivity> c = Robolectric.buildActivity(AboutActivity.class).setup()) {
            assertNotNull(c.get().findViewById(R.id.about_scroll_view));
            assertEquals(0, c.get().getWindow().getAttributes().preferredDisplayModeId);
        }
        try (ActivityController<SaveSyncSettingsActivity> c =
                     Robolectric.buildActivity(SaveSyncSettingsActivity.class).setup()) {
            assertNotNull(c.get().findViewById(R.id.sync_protocol_picker));
            assertEquals(0, c.get().getWindow().getAttributes().preferredDisplayModeId);
        }
    }

    private static final class RowHost extends FrameLayout {
        int requests;

        RowHost(Context context) {
            super(context);
            context.setTheme(R.style.Theme_Launcher);
            LayoutInflater.from(context).inflate(R.layout.launcher_item, this, true);
        }

        @Override
        public void requestLayout() {
            super.requestLayout();
            requests++;
        }

        void layoutRow() {
            int w = MeasureSpec.makeMeasureSpec(1080, MeasureSpec.EXACTLY);
            int h = MeasureSpec.makeMeasureSpec(0, MeasureSpec.UNSPECIFIED);
            measure(w, h);
            layout(0, 0, getMeasuredWidth(), getMeasuredHeight());
            requests = 0;
        }
    }

    @Test
    public void opaqueIconArrivalAndRecyclingDoNotRelayoutTheList() {
        Context ctx = RuntimeEnvironment.getApplication();
        RowHost host = new RowHost(ctx);
        View frame = host.findViewById(R.id.icon_frame);
        ImageView icon = host.findViewById(R.id.icon);
        GameDescriptor first = GameCatalog.INSTANCE.findById(GameCatalog.ID_BG0);
        GameDescriptor next = GameCatalog.INSTANCE.findById("kamidori");
        assertNotNull(first);
        assertNotNull(next);
        assertTrue(first.getIconRes() != 0 && next.getIconRes() != 0);

        UiKit.INSTANCE.clearIconCaches();
        assertFalse(UiKit.INSTANCE.bindGameIcon(frame, icon, first, null, false, 16f, true));
        host.layoutRow();
        int size = frame.getWidth();
        Bitmap bitmap = Bitmap.createBitmap(size, size, Bitmap.Config.RGB_565);
        UiKit.INSTANCE.putBuiltInIconForTest$app_debug(first.getIconRes(), size, bitmap);
        assertTrue(UiKit.INSTANCE.bindGameIcon(frame, icon, first, null, false, 16f, true));
        assertEquals(0, host.requests);
        assertEquals(0, frame.getBackground().getAlpha());

        assertFalse(UiKit.INSTANCE.bindGameIcon(frame, icon, next, null, false, 16f, true));
        assertNull(icon.getDrawable());
        assertEquals(255, frame.getBackground().getAlpha());
        assertEquals(0, host.requests);
    }

    @Test
    public void launcherScrollDeferralPrefetchAndHeldFingerFillWorkCleanly() throws Exception {
        try (ActivityController<LauncherActivity> controller =
                     Robolectric.buildActivity(LauncherActivity.class).setup()) {
            LauncherActivity activity = controller.get();
            ListView list = activity.findViewById(R.id.list);
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            BaseAdapter adapter = (BaseAdapter) list.getAdapter();
            assertNotNull(adapter);
            assertTrue(adapter.getCount() >= 10);

            Field listenerField = AbsListView.class.getDeclaredField("mOnScrollListener");
            listenerField.setAccessible(true);
            AbsListView.OnScrollListener scrollListener = (AbsListView.OnScrollListener) listenerField.get(list);
            assertNotNull(scrollListener);

            Field deferField = adapter.getClass().getDeclaredField("deferAsyncIconDecode");
            deferField.setAccessible(true);
            assertFalse(deferField.getBoolean(adapter));

            // Fling -> TOUCH_SCROLL preserves deferral -> IDLE clears deferral
            scrollListener.onScrollStateChanged(list, AbsListView.OnScrollListener.SCROLL_STATE_FLING);
            assertTrue(deferField.getBoolean(adapter));
            scrollListener.onScrollStateChanged(list, AbsListView.OnScrollListener.SCROLL_STATE_TOUCH_SCROLL);
            assertTrue(deferField.getBoolean(adapter));
            scrollListener.onScrollStateChanged(list, AbsListView.OnScrollListener.SCROLL_STATE_IDLE);
            assertFalse(deferField.getBoolean(adapter));

            // Prefetch warms upcoming rows during fling
            UiKit.INSTANCE.clearIconCaches();
            scrollListener.onScrollStateChanged(list, AbsListView.OnScrollListener.SCROLL_STATE_FLING);
            list.setSelectionFromTop(5, 0);
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            Field prefetchField = adapter.getClass().getDeclaredField("prefetchJob");
            prefetchField.setAccessible(true);
            Job job = (Job) prefetchField.get(adapter);
            if (job != null) {
                CountDownLatch done = new CountDownLatch(1);
                job.invokeOnCompletion(err -> {
                    done.countDown();
                    return Unit.INSTANCE;
                });
                assertTrue(done.await(5, TimeUnit.SECONDS));
            }

            // Held finger loads visible deferred icon after TOUCH_ICON_DELAY_MS
            UiKit.INSTANCE.clearIconCaches();
            scrollListener.onScrollStateChanged(list, AbsListView.OnScrollListener.SCROLL_STATE_TOUCH_SCROLL);
            list.setSelectionFromTop(4, 0);
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            View row = list.getChildAt(0);
            if (row != null) {
                ImageView icon = row.findViewById(R.id.icon);
                InstalledGame game = (InstalledGame) adapter.getItem(list.getFirstVisiblePosition());
                if (game.getDescriptor().getIconRes() != 0 && icon.getWidth() > 0) {
                    assertNull(icon.getDrawable());
                    Bitmap bmp = Bitmap.createBitmap(icon.getWidth(), icon.getWidth(), Bitmap.Config.RGB_565);
                    UiKit.INSTANCE.putBuiltInIconForTest$app_debug(game.getDescriptor().getIconRes(), icon.getWidth(), bmp);
                    Shadows.shadowOf(Looper.getMainLooper()).idleFor(150, TimeUnit.MILLISECONDS);
                    assertSame(bmp, ((BitmapDrawable) icon.getDrawable()).getBitmap());
                }
            }
        }
    }

    // --- PR #438: Hide translation badge & search match when online install disabled ---

    @Test
    public void launcherAndGameHubHideTranslationBadgeWhenOnlineInstallDisabled() {
        Context ctx = RuntimeEnvironment.getApplication();
        assertFalse(AppSettings.INSTANCE.isOnlineInstallEnabled(ctx));

        try (ActivityController<LauncherActivity> controller =
                     Robolectric.buildActivity(LauncherActivity.class).setup()) {
            LauncherActivity launcher = controller.get();
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            ListView list = launcher.findViewById(R.id.list);
            BaseAdapter adapter = (BaseAdapter) list.getAdapter();
            assertTrue(adapter.getCount() > 0);

            View card = adapter.getView(0, null, list);
            TextView badge = card.findViewById(R.id.translation_badge);
            assertEquals(View.GONE, badge.getVisibility());

            // Searching for 熟肉 / 生肉 returns 0 when online install is disabled
            EditText searchInput = launcher.findViewById(R.id.search_input);
            searchInput.setText(launcher.getString(R.string.game_translation_cn));
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            assertEquals(0, adapter.getCount());
            searchInput.setText("");
            Shadows.shadowOf(Looper.getMainLooper()).idle();

            // Enable online install and resume -> badge becomes visible and searchable
            controller.pause();
            AppSettings.INSTANCE.setOnlineInstallEnabled(ctx, true);
            controller.resume();
            Shadows.shadowOf(Looper.getMainLooper()).idle();

            View rebound = adapter.getView(0, card, list);
            assertEquals(View.VISIBLE, rebound.findViewById(R.id.translation_badge).getVisibility());

            searchInput.setText(launcher.getString(R.string.game_translation_cn));
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            assertTrue(adapter.getCount() > 0);
            searchInput.setText("");

            // Disable online install and resume -> recycled card hides badge again
            controller.pause();
            AppSettings.INSTANCE.setOnlineInstallEnabled(ctx, false);
            controller.resume();
            Shadows.shadowOf(Looper.getMainLooper()).idle();

            View hiddenAgain = adapter.getView(0, rebound, list);
            assertEquals(View.GONE, hiddenAgain.findViewById(R.id.translation_badge).getVisibility());
        }

        // GameHubActivity also hides/shows hub_translation_badge based on online install setting
        Intent hubIntent = new Intent(ctx, GameHubActivity.class)
                .putExtra(GameHubActivity.EXTRA_GAME_ID, GameCatalog.ID_BG0);
        try (ActivityController<GameHubActivity> hubCtrl =
                     Robolectric.buildActivity(GameHubActivity.class, hubIntent).setup()) {
            GameHubActivity hub = hubCtrl.get();
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            assertEquals(View.GONE, hub.findViewById(R.id.hub_translation_badge).getVisibility());

            hubCtrl.pause();
            AppSettings.INSTANCE.setOnlineInstallEnabled(ctx, true);
            hubCtrl.resume();
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            assertEquals(View.VISIBLE, hub.findViewById(R.id.hub_translation_badge).getVisibility());
        }
    }

    // --- PR #439: Chip contrast targets & distinct engine tones ---

    @Test
    public void chipTonesMeetContrastTargetsAndEngineBadgesNeverCollideInDayMode() {
        Activity host = Robolectric.buildActivity(Activity.class).setup().get();
        host.setTheme(R.style.Theme_Launcher);
        assertChipPaletteHarmonyAndContrast(host, false);
    }

    @Test
    @Config(sdk = 34, qualifiers = "night")
    public void chipTonesMeetContrastTargetsAndEngineBadgesNeverCollideInNightMode() {
        Activity host = Robolectric.buildActivity(Activity.class).setup().get();
        host.setTheme(R.style.Theme_Launcher);
        assertChipPaletteHarmonyAndContrast(host, true);
    }

    private static void assertChipPaletteHarmonyAndContrast(Context ctx, boolean night) {
        for (UiKit.Tone tone : UiKit.Tone.values()) {
            int bg = ctx.getColor(tone.getBgRes());
            int fg = ctx.getColor(tone.getFgRes());
            float ratio = UiKit.INSTANCE.contrastRatio(fg, bg);
            assertTrue(
                    "Tone " + tone + " (" + (night ? "night" : "day") + ") contrast too low: " + ratio,
                    ratio >= 4.5f
            );
            int stroke = UiKit.INSTANCE.chipStrokeColor(fg, night);
            assertEquals(night ? 0x42 : 0x2A, (stroke >>> 24) & 0xFF);
            assertEquals(fg & 0x00FFFFFF, stroke & 0x00FFFFFF);
        }
        UiKit.Tone[] engines = {
                UiKit.Tone.ENGINE_SYS5,
                UiKit.Tone.ENGINE_SYS4,
                UiKit.Tone.ENGINE_SYS3
        };
        UiKit.Tone[] nonEngines = {
                UiKit.Tone.NEUTRAL,
                UiKit.Tone.INFO,
                UiKit.Tone.SUCCESS,
                UiKit.Tone.WARNING,
                UiKit.Tone.DANGER,
                UiKit.Tone.PRIMARY
        };
        for (int i = 0; i < engines.length; i++) {
            int eFg = ctx.getColor(engines[i].getFgRes());
            int eBg = ctx.getColor(engines[i].getBgRes());
            for (int j = i + 1; j < engines.length; j++) {
                assertNotEquals("Engine tones must be distinct", eFg, ctx.getColor(engines[j].getFgRes()));
                assertNotEquals("Engine backgrounds must be distinct", eBg, ctx.getColor(engines[j].getBgRes()));
            }
            for (UiKit.Tone other : nonEngines) {
                assertNotEquals(engines[i] + " must not collide with " + other, eFg, ctx.getColor(other.getFgRes()));
                assertNotEquals(engines[i] + " bg must not collide with " + other, eBg, ctx.getColor(other.getBgRes()));
            }
        }
    }
}
