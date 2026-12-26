package io.github.eushullyhub;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertTrue;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.Context;
import android.os.Looper;
import android.view.KeyEvent;
import android.view.MotionEvent;
import android.view.View;
import android.widget.FrameLayout;
import android.widget.ListView;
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
import org.robolectric.shadows.ShadowAlertDialog;

import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;

@RunWith(RobolectricTestRunner.class)
@Config(sdk = 34)
public class FloatingMenuReorderTest {

    private Context context;

    @Before
    public void setUp() {
        context = RuntimeEnvironment.getApplication();
        AppSettings.INSTANCE.clearFloatingMenuOrder(context);
    }

    @After
    public void tearDown() {
        AppSettings.INSTANCE.clearFloatingMenuOrder(context);
    }

    private static List<String> readMenuLabels(AlertDialog dlg) {
        ListView list = dlg.getListView();
        assertNotNull(list);
        List<String> out = new ArrayList<>();
        for (int i = 0; i < list.getAdapter().getCount(); i++) {
            out.add(list.getAdapter().getItem(i).toString());
        }
        return out;
    }

    private static int findLabelIndex(List<String> labels, String... needles) {
        for (int i = 0; i < labels.size(); i++) {
            String row = labels.get(i);
            for (String n : needles) {
                if (row.contains(n)) {
                    return i;
                }
            }
        }
        return -1;
    }

    @Test
    public void defaultOrderShowsCoreItemsAndHidesReorderButtonsInNormalMode() {
        try (ActivityController<Activity> controller = Robolectric.buildActivity(Activity.class).setup()) {
            Activity host = controller.get();
            FrameLayout root = (FrameLayout) host.getWindow().getDecorView();
            FloatingModifierOverlay overlay = new FloatingModifierOverlay(host);
            overlay.attach(root);
            overlay.openMainMenu();
            Shadows.shadowOf(Looper.getMainLooper()).idle();

            AlertDialog dlg = ShadowAlertDialog.getLatestAlertDialog();
            assertNotNull(dlg);
            assertTrue(dlg.isShowing());
            List<String> labels = readMenuLabels(dlg);

            int audioIdx = findLabelIndex(labels, "独立混音器", "Audio Mixer", "オーディオミキサー");
            int restartIdx = findLabelIndex(labels, "快速重启游戏", "Quick Restart Game", "ゲームをリスタート");
            int closeIdx = findLabelIndex(labels, "快速关闭游戏", "Quick Close Game", "ゲームを強制終了");

            assertTrue("Expected Audio Mixer in " + labels, audioIdx >= 0);
            assertTrue("Expected Quick Restart in " + labels, restartIdx > audioIdx);
            assertEquals("Quick Close must sit right after Quick Restart", restartIdx + 1, closeIdx);

            // Reorder-mode buttons are hidden in normal mode
            assertEquals(View.GONE, dlg.getButton(AlertDialog.BUTTON_POSITIVE).getVisibility());
            assertEquals(View.GONE, dlg.getButton(AlertDialog.BUTTON_NEUTRAL).getVisibility());

            dlg.dismiss();
            overlay.detach();
        }
    }

    @Test
    public void longPressEntersReorderModePersistsAcrossReopenAndResetsToDefault() {
        try (ActivityController<Activity> controller = Robolectric.buildActivity(Activity.class).setup()) {
            Activity host = controller.get();
            FrameLayout root = (FrameLayout) host.getWindow().getDecorView();
            FloatingModifierOverlay overlay = new FloatingModifierOverlay(host);
            overlay.attach(root);
            overlay.openMainMenu();
            Shadows.shadowOf(Looper.getMainLooper()).idle();

            AlertDialog dlg = ShadowAlertDialog.getLatestAlertDialog();
            ListView list = dlg.getListView();
            List<String> initial = readMenuLabels(dlg);
            int closeIdx = findLabelIndex(initial, "快速关闭游戏", "Quick Close Game", "ゲームを強制終了");
            assertTrue("Expected quick close at index >= 2, got " + closeIdx, closeIdx >= 2);

            // Long-press on Quick Close row to enter reorder mode
            View rowView = list.getAdapter().getView(closeIdx, null, list);
            assertNotNull(list.getOnItemLongClickListener());
            boolean consumed = list.getOnItemLongClickListener()
                    .onItemLongClick(list, rowView, closeIdx, closeIdx);
            assertTrue(consumed);
            Shadows.shadowOf(Looper.getMainLooper()).idle();

            // Done (positive) and Reset (neutral) buttons become visible in reorder mode
            assertEquals(View.VISIBLE, dlg.getButton(AlertDialog.BUTTON_POSITIVE).getVisibility());
            assertEquals(View.VISIBLE, dlg.getButton(AlertDialog.BUTTON_NEUTRAL).getVisibility());

            // End the initial drag gesture with ACTION_UP, then move Quick Close up twice via ↑ button
            MotionEvent upEv = MotionEvent.obtain(0L, 10L, MotionEvent.ACTION_UP, 10f, 10f, 0);
            list.dispatchTouchEvent(upEv);
            upEv.recycle();

            for (int step = 0; step < 2; step++) {
                View curRow = list.getAdapter().getView(closeIdx - step, null, list);
                TextView upBtn = curRow.findViewWithTag("up");
                assertNotNull(upBtn);
                assertEquals(View.VISIBLE, upBtn.getVisibility());
                upBtn.performClick();
                Shadows.shadowOf(Looper.getMainLooper()).idle();
            }

            List<String> reordered = readMenuLabels(dlg);
            int newCloseIdx = findLabelIndex(reordered, "快速关闭游戏", "Quick Close Game", "ゲームを強制終了");
            assertEquals(closeIdx - 2, newCloseIdx);

            // Clicking Done exits reorder mode without dismissing the dialog
            dlg.getButton(AlertDialog.BUTTON_POSITIVE).performClick();
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            assertTrue(dlg.isShowing());
            assertEquals(View.GONE, dlg.getButton(AlertDialog.BUTTON_POSITIVE).getVisibility());
            assertEquals(View.GONE, dlg.getButton(AlertDialog.BUTTON_NEUTRAL).getVisibility());

            // Close and reopen menu: persisted order must be restored
            dlg.dismiss();
            overlay.openMainMenu();
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            AlertDialog reopened = ShadowAlertDialog.getLatestAlertDialog();
            List<String> restored = readMenuLabels(reopened);
            assertEquals(reordered, restored);

            // Enter reorder mode again, test Back key exits reorder mode without dismissing dialog
            ListView list2 = reopened.getListView();
            list2.getOnItemLongClickListener().onItemLongClick(list2, null, 0, 0);
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            assertEquals(View.VISIBLE, reopened.getButton(AlertDialog.BUTTON_POSITIVE).getVisibility());
            reopened.dispatchKeyEvent(new KeyEvent(KeyEvent.ACTION_DOWN, KeyEvent.KEYCODE_BACK));
            reopened.dispatchKeyEvent(new KeyEvent(KeyEvent.ACTION_UP, KeyEvent.KEYCODE_BACK));
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            assertTrue(reopened.isShowing());
            assertEquals(View.GONE, reopened.getButton(AlertDialog.BUTTON_POSITIVE).getVisibility());

            // Enter reorder mode once more and click Reset to restore default order
            list2.getOnItemLongClickListener().onItemLongClick(list2, null, 0, 0);
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            // Tapping an item in reorder mode must NOT dismiss the dialog or fire its action
            list2.performItemClick(list2.getAdapter().getView(0, null, list2), 0, 0);
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            assertTrue(reopened.isShowing());

            reopened.getButton(AlertDialog.BUTTON_NEUTRAL).performClick();
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            assertEquals(initial, readMenuLabels(reopened));
            assertTrue(AppSettings.INSTANCE.getFloatingMenuOrder(host).isEmpty());

            // Exit reorder mode and tap Quick Restart to confirm normal clicks still work
            reopened.getButton(AlertDialog.BUTTON_POSITIVE).performClick();
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            int restartIdx = findLabelIndex(readMenuLabels(reopened), "快速重启游戏", "Quick Restart Game", "ゲームをリスタート");
            assertTrue(restartIdx >= 0);
            list2.performItemClick(list2.getAdapter().getView(restartIdx, null, list2), restartIdx, restartIdx);
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            assertFalse(reopened.isShowing());
            AlertDialog confirmDlg = ShadowAlertDialog.getLatestAlertDialog();
            assertNotNull(confirmDlg);
            assertTrue(confirmDlg.isShowing());
            confirmDlg.dismiss();

            overlay.detach();
        }
    }

    @Test
    public void mergeFloatingMenuOrderPreservesHiddenEntries() {
        List<String> saved = Arrays.asList("quick_close", "ai_transparent", "speed", "audio", "quick_restart");
        List<String> visibleNow = Arrays.asList("quick_close", "audio", "speed", "quick_restart");

        List<String> merged = AppSettings.INSTANCE.mergeFloatingMenuOrder(saved, visibleNow);
        assertEquals(
                Arrays.asList("quick_close", "ai_transparent", "audio", "speed", "quick_restart"),
                merged
        );

        List<String> allDefaults = Arrays.asList("speed", "ai_transparent", "quick_restart", "audio", "quick_close", "brand_new");
        List<String> applied = AppSettings.INSTANCE.applyFloatingMenuOrder(allDefaults, merged, s -> s);
        assertEquals(
                Arrays.asList("quick_close", "ai_transparent", "audio", "speed", "quick_restart", "brand_new"),
                applied
        );
        assertFalse(applied.isEmpty());
    }
}
