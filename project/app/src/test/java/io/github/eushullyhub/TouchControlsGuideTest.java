package io.github.eushullyhub;

import android.app.AlertDialog;

import org.junit.Test;
import org.junit.runner.RunWith;
import org.robolectric.Robolectric;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.android.controller.ActivityController;
import org.robolectric.annotation.Config;
import org.robolectric.annotation.ConscryptMode;

import java.util.HashSet;
import java.util.Set;

import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertTrue;

@RunWith(RobolectricTestRunner.class)
@Config(sdk = 34)
@ConscryptMode(ConscryptMode.Mode.OFF)
public class TouchControlsGuideTest {

    @Test
    public void allLanguagesExposeConciseAnimatedCards() {
        boolean[][] locales = new boolean[][]{
                {true, false},  // zh
                {false, true},  // ja
                {false, false}  // en
        };
        for (boolean[] loc : locales) {
            boolean isZh = loc[0];
            boolean isJa = loc[1];
            assertFalse(TouchControlsGuide.INSTANCE.dialogTitle(isZh, isJa).trim().isEmpty());
            for (TouchGuideEngine engine : TouchGuideEngine.values()) {
                TouchGuideSection section = TouchControlsGuide.INSTANCE.sectionFor(engine, isZh, isJa);
                assertFalse(section.getTabLabel().trim().isEmpty());
                assertTrue(section.getItems().size() >= 4);
                boolean hasEmphasized = false;
                Set<TouchGestureAnimation> seenAnimations = new HashSet<>();
                for (TouchControlMapping item : section.getItems()) {
                    assertFalse(item.getAction().trim().isEmpty());
                    assertFalse(item.getGesture().trim().isEmpty());
                    assertTrue(item.getAction().length() <= 16);
                    assertTrue(item.getGesture().length() <= 16);
                    assertTrue(item.getAnimation().getStaticPhase() > 0f && item.getAnimation().getStaticPhase() < 1f);
                    assertTrue(seenAnimations.add(item.getAnimation()));
                    if (item.getEmphasized()) {
                        hasEmphasized = true;
                    }
                }
                assertTrue(hasEmphasized);
            }
        }
    }

    @Test
    public void sectionMatchesEushullyHubTouchControlsAndDialogOpens() {
        TouchGuideSection zh = TouchControlsGuide.INSTANCE.sectionFor(TouchGuideEngine.OPEN_MAID, true, false);
        boolean hasLeftDrag = false;
        boolean hasTwoFingerRight = false;
        boolean hasCtrl = false;
        boolean hasFloating = false;
        boolean hasBack = false;
        for (TouchControlMapping item : zh.getItems()) {
            if (item.getAnimation() == TouchGestureAnimation.TAP_AND_DRAG) hasLeftDrag = true;
            if (item.getAnimation() == TouchGestureAnimation.TWO_FINGER_TAP && item.getAction().contains("右键")) {
                hasTwoFingerRight = true;
            }
            if (item.getAnimation() == TouchGestureAnimation.CTRL_BUTTON) hasCtrl = true;
            if (item.getAnimation() == TouchGestureAnimation.FLOATING_TOOLS) hasFloating = true;
            if (item.getAnimation() == TouchGestureAnimation.SYSTEM_BACK) hasBack = true;
        }
        assertTrue(hasLeftDrag);
        assertTrue(hasTwoFingerRight);
        assertTrue(hasCtrl);
        assertTrue(hasFloating);
        assertTrue(hasBack);

        try (ActivityController<SettingsActivity> controller =
                     Robolectric.buildActivity(SettingsActivity.class).setup()) {
            SettingsActivity activity = controller.get();
            AlertDialog dlg = TouchControlsGuide.INSTANCE.showDialog(activity, TouchGuideEngine.OPEN_MAID, null, null);
            assertNotNull(dlg);
            assertTrue(dlg.isShowing());
            dlg.dismiss();
        }
    }
}
