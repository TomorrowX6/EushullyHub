package io.github.eushullyhub;

import android.content.Context;

import org.junit.After;
import org.junit.Test;
import org.junit.runner.RunWith;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.RuntimeEnvironment;
import org.robolectric.annotation.Config;

import java.util.ArrayList;
import java.util.List;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertTrue;

@RunWith(RobolectricTestRunner.class)
@Config(sdk = 34)
public class AudioMixerGamepadScreenshotTest {

    @After
    public void tearDown() {
        Context ctx = RuntimeEnvironment.getApplication();
        AudioMixerDialog.reset(ctx, "bg0");
        GamepadBridge.INSTANCE.saveVirtualAbxyNintendoLayout(ctx, false);
        AppSettings.INSTANCE.setScreenshotOverlayEnabled(ctx, false);
    }

    @Test
    public void audioMixerConfigPersistsClampsAndResetsCleanly() {
        Context ctx = RuntimeEnvironment.getApplication();
        AudioMixerConfig initial = AudioMixerDialog.load(ctx, "bg0");
        assertEquals(AudioMixerDialog.DEFAULT_PCT, initial.getMasterPct());
        assertEquals(0, initial.getMuteMask());

        AudioMixerConfig saved = AudioMixerDialog.save(
                ctx,
                "bg0",
                new AudioMixerConfig(
                        150, // clamps to 100
                        65,
                        -10, // clamps to 0
                        80,
                        AudioMixerDialog.MUTE_BGM | AudioMixerDialog.MUTE_VOICE | 0xFF00
                )
        );
        assertEquals(100, saved.getMasterPct());
        assertEquals(65, saved.getBgmPct());
        assertEquals(0, saved.getSePct());
        assertEquals(80, saved.getVoicePct());
        assertEquals(AudioMixerDialog.MUTE_BGM | AudioMixerDialog.MUTE_VOICE, saved.getMuteMask());

        AudioMixerConfig reloaded = AudioMixerDialog.load(ctx, "bg0");
        assertEquals(saved, reloaded);
        assertTrue(reloaded.isMuted(AudioMixerDialog.MUTE_BGM));
        assertTrue(reloaded.isMuted(AudioMixerDialog.MUTE_VOICE));
        assertFalse(reloaded.isMuted(AudioMixerDialog.MUTE_MASTER));

        AudioMixerConfig reset = AudioMixerDialog.reset(ctx, "bg0");
        assertEquals(new AudioMixerConfig(100, 100, 100, 100, 0), reset);
        assertEquals(reset, AudioMixerDialog.load(ctx, "bg0"));
    }

    @Test
    public void virtualGamepadAbxySwapPersistsMigratesAndTogglesCleanly() {
        Context ctx = RuntimeEnvironment.getApplication();
        assertFalse(GamepadBridge.INSTANCE.loadVirtualAbxyNintendoLayout(ctx));

        // Legacy profile without btn_abxy_swap and abxySwapMigrated=false gets migrated once
        List<VirtualControlSpec> withoutSwap = new ArrayList<>();
        for (VirtualControlSpec c : GamepadBridge.INSTANCE.buildPresetControls(GamepadBridge.PRESET_VN_MOUSE)) {
            if (!GamepadBridge.VIRTUAL_SWAP_ABXY_ID.equals(c.getId())) {
                withoutSwap.add(c);
            }
        }
        VirtualPadConfig legacyVirt = new VirtualPadConfig(
                false, GamepadBridge.PRESET_VN_MOUSE, 100, 58, false, false, withoutSwap, false
        );
        GamepadProfile legacy = new GamepadProfile(1, 0L, false, legacyVirt, new PhysicalPadConfig());

        GamepadProfile migrated = GamepadBridge.INSTANCE.withVirtualAbxySwapButton(legacy);
        assertTrue(migrated.getVirtual().getAbxySwapMigrated());
        VirtualControlSpec swapBtn = null;
        for (VirtualControlSpec c : migrated.getVirtual().getControls()) {
            if (GamepadBridge.VIRTUAL_SWAP_ABXY_ID.equals(c.getId())) {
                swapBtn = c;
                break;
            }
        }
        assertNotNull("Expected ABXY swap pill to be added on migration", swapBtn);
        assertEquals(GamepadBridge.ACTION_EMU_CMD, swapBtn.getAction().getType());
        assertEquals(GamepadBridge.EMU_TOGGLE_ABXY_SWAP, swapBtn.getAction().getCode());

        // User-deleted pill stays deleted once abxySwapMigrated == true
        VirtualPadConfig deletedVirt = new VirtualPadConfig(
                false, GamepadBridge.PRESET_VN_MOUSE, 100, 58, false, false, withoutSwap, true
        );
        GamepadProfile afterReload = GamepadBridge.INSTANCE.withVirtualAbxySwapButton(
                new GamepadProfile(1, 0L, false, deletedVirt, new PhysicalPadConfig())
        );
        VirtualControlSpec stillAbsent = null;
        for (VirtualControlSpec c : afterReload.getVirtual().getControls()) {
            if (GamepadBridge.VIRTUAL_SWAP_ABXY_ID.equals(c.getId())) {
                stillAbsent = c;
            }
        }
        assertNull(stillAbsent);

        // VirtualGamepadView toggles ABXY <-> BAYX and persists
        VirtualGamepadView view = new VirtualGamepadView(ctx);
        assertFalse(view.isAbxySwapped());
        view.toggleAbxySwap();
        assertTrue(view.isAbxySwapped());
        assertTrue(GamepadBridge.INSTANCE.loadVirtualAbxyNintendoLayout(ctx));
        view.toggleAbxySwap();
        assertFalse(view.isAbxySwapped());
        assertFalse(GamepadBridge.INSTANCE.loadVirtualAbxyNintendoLayout(ctx));
    }

    @Test
    public void cleanScreenshotFileNameSanitizationAndOverlayPrefWork() {
        Context ctx = RuntimeEnvironment.getApplication();
        assertFalse(AppSettings.INSTANCE.isScreenshotOverlayEnabled(ctx));
        AppSettings.INSTANCE.setScreenshotOverlayEnabled(ctx, true);
        assertTrue(AppSettings.INSTANCE.isScreenshotOverlayEnabled(ctx));

        String safe = EushullyActivity.Companion.sanitizeScreenshotGameName$app_debug("戦女神ZERO / Ver:1.0*");
        assertFalse(safe.contains("/"));
        assertFalse(safe.contains(":"));
        assertFalse(safe.contains("*"));
        String fileName = EushullyActivity.Companion.buildCleanScreenshotFileName$app_debug("戦女神ZERO", 1700000000000L);
        assertTrue(fileName.startsWith("EushullyHub_"));
        assertTrue(fileName.endsWith(".png"));
        assertFalse(fileName.contains("AliceHub"));
    }
}
