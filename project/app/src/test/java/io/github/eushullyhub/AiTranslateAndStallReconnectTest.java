package io.github.eushullyhub;

import android.content.Context;

import org.json.JSONArray;
import org.json.JSONObject;
import org.junit.After;
import org.junit.Before;
import org.junit.Test;
import org.junit.runner.RunWith;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.RuntimeEnvironment;
import org.robolectric.annotation.Config;

import java.util.Locale;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertTrue;
import static org.junit.Assert.fail;

@RunWith(RobolectricTestRunner.class)
@Config(sdk = 34)
public class AiTranslateAndStallReconnectTest {

    private Context context;

    @Before
    public void setUp() {
        context = RuntimeEnvironment.getApplication();
        OpenAiTranslateClient.INSTANCE.resetRateLimitStateForTests$app_debug();
        OnlineInstaller.INSTANCE.resetLowSpeedStallConfigForTests();
    }

    @After
    public void tearDown() {
        OpenAiTranslateClient.INSTANCE.resetRateLimitStateForTests$app_debug();
        OnlineInstaller.INSTANCE.resetLowSpeedStallConfigForTests();
        AppSettings.INSTANCE.setLanguageMode(context, AppSettings.LANG_AUTO);
    }

    @Test
    public void aiTargetLanguageFollowsAppLocaleAndSupportsCustomFreeFormTarget() {
        assertEquals("简体中文", AiTranslateConfig.INSTANCE.defaultTargetLanguageForLocale(Locale.SIMPLIFIED_CHINESE));
        assertEquals("繁體中文", AiTranslateConfig.INSTANCE.defaultTargetLanguageForLocale(Locale.TRADITIONAL_CHINESE));
        assertEquals("日本語", AiTranslateConfig.INSTANCE.defaultTargetLanguageForLocale(Locale.JAPANESE));
        assertEquals("English", AiTranslateConfig.INSTANCE.defaultTargetLanguageForLocale(Locale.US));
        assertEquals("English", AiTranslateConfig.INSTANCE.defaultTargetLanguageForLocale(Locale.FRENCH));

        // Blank targetLanguage sentinel persists and dynamically tracks app language
        AiTranslateConfig.GlobalConfig blankSaved = AiTranslateConfig.INSTANCE.save(
                context,
                new AiTranslateConfig.GlobalConfig()
        );
        assertEquals("", blankSaved.getTargetLanguage());
        assertEquals("", AiTranslateConfig.INSTANCE.load(context).getTargetLanguage());

        AppSettings.INSTANCE.setLanguageMode(context, AppSettings.LANG_EN);
        assertEquals("English", AiTranslateConfig.INSTANCE.load(context).effectiveForGame(context, "bg0").getTargetLanguage());
        AppSettings.INSTANCE.setLanguageMode(context, AppSettings.LANG_JA);
        assertEquals("日本語", AiTranslateConfig.INSTANCE.load(context).effectiveForGame(context, "bg0").getTargetLanguage());
        AppSettings.INSTANCE.setLanguageMode(context, AppSettings.LANG_ZH);
        assertEquals("简体中文", AiTranslateConfig.INSTANCE.load(context).effectiveForGame(context, "bg0").getTargetLanguage());

        // Custom free-form target language persists verbatim and overrides app default
        AiTranslateConfig.GlobalConfig customInput = new AiTranslateConfig.GlobalConfig(
                0L,
                AiTranslateConfig.DEFAULT_BASE_URL,
                "",
                AiTranslateConfig.DEFAULT_MODEL,
                "  Français  "
        );
        AiTranslateConfig.GlobalConfig customSaved = AiTranslateConfig.INSTANCE.save(context, customInput);
        assertEquals("Français", customSaved.getTargetLanguage());
        AiTranslateConfig.GlobalConfig reloaded = AiTranslateConfig.INSTANCE.fromJson(
                AiTranslateConfig.INSTANCE.toJson(customSaved)
        );
        assertEquals("Français", reloaded.getTargetLanguage());
        assertEquals("Français", reloaded.effectiveForGame(context, "bg0").getTargetLanguage());
    }

    @Test
    public void openAiClientRejectsTruncatedFinishReasonAndEnforces429RetryAfterBackoff() throws Exception {
        // 1. finish_reason=length and content_filter must be rejected
        for (String reason : new String[]{"length", "LENGTH", "content_filter"}) {
            String truncatedJson = new JSONObject()
                    .put("choices", new JSONArray().put(
                            new JSONObject()
                                    .put("finish_reason", reason)
                                    .put("message", new JSONObject().put("content", "半截译文"))
                    ))
                    .toString();
            try {
                OpenAiTranslateClient.INSTANCE.extractTranslatedText(truncatedJson);
                fail("Expected TranslateException for finish_reason=" + reason);
            } catch (Throwable expected) {
                assertTrue("Expected TranslateException, got " + expected,
                        expected instanceof OpenAiTranslateClient.TranslateException);
                assertTrue(expected.getMessage().toLowerCase(Locale.ROOT).contains(reason.toLowerCase(Locale.ROOT)));
            }
        }
        String okJson = new JSONObject()
                .put("choices", new JSONArray().put(
                        new JSONObject()
                                .put("finish_reason", "stop")
                                .put("message", new JSONObject().put("content", "完整译文"))
                ))
                .toString();
        assertEquals("完整译文", OpenAiTranslateClient.INSTANCE.extractTranslatedText(okJson));

        // 2. Retry-After parsing: delta-seconds + RFC 1123 GMT HTTP-date
        long baseNow = 1_700_000_000_000L; // Tue, 14 Nov 2023 22:13:20 GMT
        assertEquals(Long.valueOf(12_000L), OpenAiTranslateClient.INSTANCE.parseRetryAfterMs$app_debug("12", baseNow));
        assertEquals(Long.valueOf(1_500L), OpenAiTranslateClient.INSTANCE.parseRetryAfterMs$app_debug("1.5", baseNow));
        assertEquals(Long.valueOf(1_000L), OpenAiTranslateClient.INSTANCE.parseRetryAfterMs$app_debug("0.2", baseNow));
        assertNull(OpenAiTranslateClient.INSTANCE.parseRetryAfterMs$app_debug("0", baseNow));
        assertNull(OpenAiTranslateClient.INSTANCE.parseRetryAfterMs$app_debug("not-a-date", baseNow));
        Long parsedGmt = OpenAiTranslateClient.INSTANCE.parseRetryAfterMs$app_debug("Tue, 14 Nov 2023 22:13:35 GMT", baseNow);
        assertNotNull(parsedGmt);
        assertEquals(15_000L, parsedGmt.longValue());

        // 3. Per-endpoint 429 cooldown honors Retry-After, preserves active cooldown across in-flight 200,
        //    and applies exponential backoff 2s -> 4s -> 8s -> 16s -> 30s cap when Retry-After is absent.
        String endpoint = "https://api.deepseek.com/v1/chat/completions";
        String model = "deepseek-flash";
        long now = baseNow;
        long firstWait = OpenAiTranslateClient.INSTANCE.recordRateLimitFailure$app_debug(endpoint, model, "12", now);
        assertEquals(12_000L, firstWait);
        assertEquals(12_000L, OpenAiTranslateClient.INSTANCE.checkRateLimitCooldown$app_debug(endpoint, model, now));

        // Concurrent older 200 arriving during active cooldown MUST NOT clear cooldown
        now += 5_000L;
        OpenAiTranslateClient.INSTANCE.recordRequestSuccess$app_debug(endpoint, model, now);
        assertEquals(7_000L, OpenAiTranslateClient.INSTANCE.checkRateLimitCooldown$app_debug(endpoint, model, now));

        // Once cooldown expires, 200 clears streak & cooldown
        now += 8_000L;
        assertEquals(0L, OpenAiTranslateClient.INSTANCE.checkRateLimitCooldown$app_debug(endpoint, model, now));
        OpenAiTranslateClient.INSTANCE.recordRequestSuccess$app_debug(endpoint, model, now);

        long[] expectedDelays = new long[]{2_000L, 4_000L, 8_000L, 16_000L, 30_000L, 30_000L};
        for (long expected : expectedDelays) {
            long wait = OpenAiTranslateClient.INSTANCE.recordRateLimitFailure$app_debug(endpoint, model, null, now);
            assertEquals(expected, wait);
            now += wait + 100L;
        }
    }

    @Test
    public void lowSpeedStallDetectorHonorsGraceAdaptiveWindowsAndRecoveryReset() {
        OnlineInstaller.LowSpeedStallDetector detector = new OnlineInstaller.LowSpeedStallDetector();
        long t = 100_000L;

        // Connection 1: 5s ramp-up grace, then 15s stall window
        detector.startConnection(t, true);
        assertEquals(15_000L, detector.getCurrentStallWindowMs());
        for (int i = 1; i <= 5; i++) {
            t += 1_000L;
            assertFalse(detector.recordSample(0L, t));
        }
        for (int i = 1; i <= 14; i++) {
            t += 1_000L;
            assertFalse(detector.recordSample(0L, t));
        }
        t += 1_000L;
        assertTrue(detector.recordSample(0L, t));
        assertEquals(1, detector.getConsecutiveUnrecoveredStalls());

        // Connection 2: adaptive window widens to 30s; healthy throughput resets streak
        detector.startConnection(t, true);
        assertEquals(30_000L, detector.getCurrentStallWindowMs());
        for (int i = 1; i <= 4; i++) {
            t += 1_000L;
            assertFalse(detector.recordSample(64L * 1024L, t));
        }
        assertTrue(detector.getLastConnectionRecovered());
        assertEquals(0, detector.getConsecutiveUnrecoveredStalls());
        assertEquals(15_000L, detector.getCurrentStallWindowMs());

        // Exhaust all 3 adaptive windows (15s -> 30s -> 60s -> disabled)
        long[] windows = new long[]{15_000L, 30_000L, 60_000L};
        for (int idx = 0; idx < windows.length; idx++) {
            long winMs = windows[idx];
            detector.startConnection(t, true);
            assertTrue(detector.isEnabledForCurrentConnection());
            assertEquals(winMs, detector.getCurrentStallWindowMs());
            t += 5_000L;
            assertFalse(detector.recordSample(0L, t));
            int steps = (int) (winMs / 1_000L);
            for (int s = 1; s < steps; s++) {
                t += 1_000L;
                assertFalse("Should not fire at step " + s, detector.recordSample(0L, t));
            }
            t += 1_000L;
            assertTrue("Should fire at window #" + idx, detector.recordSample(0L, t));
            assertEquals(idx + 1, detector.getConsecutiveUnrecoveredStalls());
        }
        // 4th connection disables low-speed abort so genuinely slow networks can finish
        detector.startConnection(t, true);
        assertFalse(detector.isEnabledForCurrentConnection());
        assertEquals(Long.MAX_VALUE, detector.getCurrentStallWindowMs());

        assertTrue(OnlineInstaller.INSTANCE.acceptRangesHasToken$app_debug("bytes", "bytes"));
        assertTrue(OnlineInstaller.INSTANCE.acceptRangesHasToken$app_debug("none", "none"));
        assertTrue(OnlineInstaller.INSTANCE.acceptRangesHasToken$app_debug("items, BYTES", "bytes"));
        assertFalse(OnlineInstaller.INSTANCE.acceptRangesHasToken$app_debug(null, "bytes"));
        assertFalse(OnlineInstaller.INSTANCE.acceptRangesHasToken$app_debug("none", "bytes"));
    }
}
