package io.github.eushullyhub;

import android.app.Activity;
import android.content.Context;

import org.junit.After;
import org.junit.Before;
import org.junit.Test;
import org.junit.runner.RunWith;
import org.robolectric.Robolectric;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.RuntimeEnvironment;
import org.robolectric.annotation.Config;
import org.robolectric.annotation.ConscryptMode;

import java.io.BufferedInputStream;
import java.io.BufferedOutputStream;
import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.net.ServerSocket;
import java.net.Socket;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.security.MessageDigest;
import java.util.Arrays;
import java.util.Collections;
import java.util.HashMap;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.zip.ZipEntry;
import java.util.zip.ZipOutputStream;

import kotlin.Unit;

import static org.junit.Assert.assertArrayEquals;
import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertNull;
import static org.junit.Assert.assertSame;
import static org.junit.Assert.assertTrue;
import static org.junit.Assert.fail;

@RunWith(RobolectricTestRunner.class)
@Config(sdk = 33)
@ConscryptMode(ConscryptMode.Mode.OFF)
public class AuditFixesTest {
    private Context context;
    private File tempRoot;

    @Before
    public void setUp() throws Exception {
        context = RuntimeEnvironment.getApplication();
        tempRoot = Files.createTempDirectory("eh-audit-test-").toFile();
    }

    @After
    public void tearDown() {
        deleteTree(tempRoot);
    }

    private static void deleteTree(File f) {
        if (f == null || !f.exists()) return;
        File[] children = f.listFiles();
        if (children != null) {
            for (File c : children) deleteTree(c);
        }
        f.delete();
    }

    private static String sha256Hex(byte[] bytes) throws Exception {
        byte[] digest = MessageDigest.getInstance("SHA-256").digest(bytes);
        StringBuilder sb = new StringBuilder(digest.length * 2);
        for (byte b : digest) {
            sb.append(String.format(Locale.US, "%02x", b & 0xFF));
        }
        return sb.toString();
    }

    private static byte[] buildSingleEntryZip(String entryName, byte[] content) throws Exception {
        ByteArrayOutputStream baos = new ByteArrayOutputStream();
        try (ZipOutputStream zos = new ZipOutputStream(baos)) {
            zos.putNextEntry(new ZipEntry(entryName));
            zos.write(content);
            zos.closeEntry();
        }
        return baos.toByteArray();
    }

    private static void writeFile(File file, byte[] data) throws Exception {
        File parent = file.getParentFile();
        if (parent != null) parent.mkdirs();
        try (FileOutputStream fos = new FileOutputStream(file)) {
            fos.write(data);
        }
    }

    // --- EH-01: Dialog context preserves Activity window token under explicit Light/Dark theme ---

    @Test
    public void eh01_wrapDialogContextAndGamepadControllerPreserveActivityToken() {
        AppSettings.INSTANCE.setThemeMode(context, AppSettings.THEME_DARK);
        Activity activity = Robolectric.buildActivity(SettingsActivity.class).create().get();
        Context dlgCtx = AppSettings.INSTANCE.wrapDialogContext(activity);
        assertSame("wrapDialogContext must preserve Activity in context chain",
                activity, GamepadBridge.INSTANCE.resolveActivity(dlgCtx));

        GamepadConfigController controller = new GamepadConfigController(
                activity,
                null,
                null,
                null,
                null,
                true,
                null,
                null,
                profile -> Unit.INSTANCE
        );
        assertSame("GamepadConfigController.uiCtx must preserve Activity token",
                activity, GamepadBridge.INSTANCE.resolveActivity(controller.getUiCtx()));

        AppSettings.INSTANCE.setThemeMode(context, AppSettings.THEME_LIGHT);
        Context lightDlgCtx = AppSettings.INSTANCE.wrapDialogContext(activity);
        assertSame(activity, GamepadBridge.INSTANCE.resolveActivity(lightDlgCtx));
    }

    // --- EH-02: OnlineInstaller resume preserves patched files & replays interrupted Phase 2 cleanly ---

    @Test
    public void eh02_interruptedPhase2AndFinalizeRetryPreservePatchedFiles() throws Exception {
        byte[] baseData = "base-v0-content".getBytes(StandardCharsets.UTF_8);
        byte[] patch1Data = "patched-v1-content".getBytes(StandardCharsets.UTF_8);
        byte[] patch2Data = "patched-v2-final".getBytes(StandardCharsets.UTF_8);
        byte[] patch1Zip = buildSingleEntryZip("data.alf", patch1Data);
        byte[] patch2Zip = buildSingleEntryZip("data.alf", patch2Data);

        OnlineManifestEntry baseEntry = new OnlineManifestEntry(
                "data.alf", "data.alf", baseData.length, sha256Hex(baseData), false
        );
        OnlineManifestEntry p1Entry = new OnlineManifestEntry(
                "patch1.zip", "patch1.zip", patch1Zip.length, sha256Hex(patch1Zip), true
        );
        OnlineManifestEntry p2Entry = new OnlineManifestEntry(
                "patch2.zip", "patch2.zip", patch2Zip.length, sha256Hex(patch2Zip), true
        );
        List<OnlineManifestEntry> manifest = Arrays.asList(baseEntry, p1Entry, p2Entry);

        File staging = new File(tempRoot, ".staging_bg0");
        staging.mkdirs();
        File dataFile = new File(staging, "data.alf");
        File p1Pending = new File(staging, ".pending_" + p1Entry.getSha256().substring(0, 16) + ".zip");
        File p2Pending = new File(staging, ".pending_" + p2Entry.getSha256().substring(0, 16) + ".zip");
        File p1Extracted = new File(staging, ".extracted_" + p1Entry.getSha256().substring(0, 16) + ".ok");

        // Simulate interrupted Phase 2: patch 1 already modified data.alf and wrote .extracted_<p1>.ok,
        // both .pending_*.zip remain intact, and .phase2_complete has NOT been written yet.
        writeFile(dataFile, patch1Data);
        writeFile(p1Pending, patch1Zip);
        writeFile(p2Pending, patch2Zip);
        writeFile(p1Extracted, "ok\n".getBytes(StandardCharsets.UTF_8));
        writeFile(new File(staging, ".staging_base_only_v2"), "base_only=2\n".getBytes(StandardCharsets.UTF_8));

        // 1) Resume before Phase 2 completed must NOT skip Phase 1/2, must delete .extracted_*.ok,
        //    and must keep .pending_*.zip intact.
        assertFalse(OnlineInstaller.INSTANCE.prepareStagingForResume$app_debug(staging, manifest));
        assertFalse("Partial .extracted_*.ok must be cleared on resume", p1Extracted.exists());
        assertTrue("Verified .pending_<p1>.zip must be preserved", p1Pending.isFile());
        assertTrue("Verified .pending_<p2>.zip must be preserved", p2Pending.isFile());

        // Simulate Phase 1 restoring unpatched base file (SHA mismatch vs baseEntry), then Phase 2 running.
        writeFile(dataFile, baseData);
        OnlineInstaller.INSTANCE.executePhase2Bundles$app_debug(
                staging, manifest, () -> Unit.INSTANCE, e -> Unit.INSTANCE, e -> Unit.INSTANCE
        );

        assertArrayEquals("Both patches must apply in manifest order", patch2Data, Files.readAllBytes(dataFile.toPath()));
        assertTrue(".pending_<p1>.zip must remain until finalize", p1Pending.isFile());
        assertTrue(".pending_<p2>.zip must remain until finalize", p2Pending.isFile());
        assertTrue(".phase2_complete must exist after Phase 2", new File(staging, ".phase2_complete").isFile());

        // 2) Retry after aborted finalize must see .phase2_complete and skip Phase 1 & Phase 2,
        //    leaving patched data.alf completely untouched.
        assertTrue(OnlineInstaller.INSTANCE.prepareStagingForResume$app_debug(staging, manifest));
        assertArrayEquals(patch2Data, Files.readAllBytes(dataFile.toPath()));

        // 3) Manifest change must invalidate .phase2_complete and clear .extracted_*.ok.
        OnlineManifestEntry p2Changed = new OnlineManifestEntry(
                "patch2.zip", "patch2.zip", patch2Zip.length, sha256Hex("other".getBytes(StandardCharsets.UTF_8)), true
        );
        assertFalse(OnlineInstaller.INSTANCE.prepareStagingForResume$app_debug(
                staging, Arrays.asList(baseEntry, p1Entry, p2Changed)));
        assertFalse(new File(staging, ".phase2_complete").exists());
        assertFalse(p1Extracted.exists());

        // Re-run Phase 2 for original manifest and verify finalize marker cleanup removes all staging markers/zips.
        OnlineInstaller.INSTANCE.executePhase2Bundles$app_debug(
                staging, manifest, () -> Unit.INSTANCE, e -> Unit.INSTANCE, e -> Unit.INSTANCE
        );
        OnlineInstaller.INSTANCE.cleanupFinalizedMarkers$app_debug(staging);
        assertFalse(p1Pending.exists());
        assertFalse(p2Pending.exists());
        assertFalse(p1Extracted.exists());
        assertFalse(new File(staging, ".phase2_complete").exists());
        assertFalse(new File(staging, ".staging_base_only_v2").exists());
        assertArrayEquals(patch2Data, Files.readAllBytes(dataFile.toPath()));
    }

    // --- EH-03: WebDAV CRLF/NUL injection, Digest allowlist, chunked overflow, redirect Digest, non-LAN HTTP ---

    @Test
    public void eh03_isLocalOrLanHostRejectsPublicFcFdDomainsAndAllowsIpv6Ula() {
        assertFalse(AiTranslateConfig.INSTANCE.isLocalOrLanHost("fcdn.example.com"));
        assertFalse(AiTranslateConfig.INSTANCE.isLocalOrLanHost("fd.example.com"));
        assertFalse(AiTranslateConfig.INSTANCE.isLocalOrLanHost("fc00.example.com"));
        assertFalse(AiTranslateConfig.INSTANCE.isLocalOrLanHost("fe80.example.com"));
        assertFalse(AiTranslateConfig.INSTANCE.isLocalOrLanHost("10.example.com"));
        assertFalse(AiTranslateConfig.INSTANCE.isLocalOrLanHost("192.168.example.com"));
        assertFalse(AiTranslateConfig.INSTANCE.isLocalOrLanHost("172.32.0.1"));
        assertFalse(AiTranslateConfig.INSTANCE.isLocalOrLanHost("2001:db8::1"));
        assertFalse(AiTranslateConfig.INSTANCE.isLocalOrLanHost("fc:1::1"));

        assertTrue(AiTranslateConfig.INSTANCE.isLocalOrLanHost("fd00::1"));
        assertTrue(AiTranslateConfig.INSTANCE.isLocalOrLanHost("[fd00::1]"));
        assertTrue(AiTranslateConfig.INSTANCE.isLocalOrLanHost("fc12:3456::1"));
        assertTrue(AiTranslateConfig.INSTANCE.isLocalOrLanHost("fe80::1"));
        assertTrue(AiTranslateConfig.INSTANCE.isLocalOrLanHost("[fe80::1%wlan0]"));
        assertTrue(AiTranslateConfig.INSTANCE.isLocalOrLanHost("::1"));
        assertTrue(AiTranslateConfig.INSTANCE.isLocalOrLanHost("localhost"));
        assertTrue(AiTranslateConfig.INSTANCE.isLocalOrLanHost("127.0.0.1"));
        assertTrue(AiTranslateConfig.INSTANCE.isLocalOrLanHost("10.0.0.5"));
        assertTrue(AiTranslateConfig.INSTANCE.isLocalOrLanHost("172.16.0.1"));
        assertTrue(AiTranslateConfig.INSTANCE.isLocalOrLanHost("192.168.1.50"));
        assertTrue(AiTranslateConfig.INSTANCE.isLocalOrLanHost("nas.local"));
    }

    @Test
    public void eh03_webDavClientRejectsNonLanCleartextHttpAndAllowsLanAndHttps() {
        String[] forbidden = {
                "http://example.com/dav",
                "http://fcdn.example.com/dav",
                "http://dav.jianguoyun.com/dav",
                "http://[2001:db8::1]/dav"
        };
        for (String url : forbidden) {
            try {
                new WebDavClient(url, "u", "p", 1000, 1000);
                fail("Expected IOException for non-LAN cleartext HTTP: " + url);
            } catch (Throwable expected) {
                assertTrue("Expected IOException for " + url + ", got " + expected,
                        expected instanceof IOException);
            }
        }

        // Local/LAN HTTP and public HTTPS must be allowed.
        assertNotNull(new WebDavClient("http://127.0.0.1:8080/dav", "u", "p", 1000, 1000));
        assertNotNull(new WebDavClient("http://192.168.1.10:5005/dav", "u", "p", 1000, 1000));
        assertNotNull(new WebDavClient("http://[fd00::1]:5005/dav", "u", "p", 1000, 1000));
        assertNotNull(new WebDavClient("https://dav.jianguoyun.com/dav", "u", "p", 1000, 1000));
    }

    @Test
    public void eh03_webDavHeaderAndDigestCrlfRejectionAndAlgorithmAllowlist() {
        // ETag validation
        assertTrue(WebDavClient.isStrongEtag("\"abc-123\""));
        assertFalse(WebDavClient.isStrongEtag("\"abc\r\nX-Evil: 1\""));
        assertFalse(WebDavClient.isStrongEtag("\"abc\nX-Evil: 1\""));
        assertFalse(WebDavClient.isStrongEtag("\"abc\u0000def\""));
        assertNull(WebDavClient.Companion.normalizeEtag$app_debug("\"abc\r\nX-Evil: 1\""));
        assertNull(WebDavClient.Companion.normalizeEtag$app_debug("\"abc\u0000\""));
        assertEquals("\"ok\"", WebDavClient.Companion.normalizeEtag$app_debug(" \"ok\" "));

        WebDavClient client = new WebDavClient("http://127.0.0.1:8080/dav", "user", "pass", 1000, 1000);

        // escapeQuoted rejects CR/LF/NUL
        for (String bad : Arrays.asList("a\rb", "a\nb", "a\u0000b")) {
            try {
                client.escapeQuoted$app_debug(bad);
                fail("Expected IOException from escapeQuoted for control char");
            } catch (Throwable expected) {
                assertTrue(expected instanceof IOException);
            }
        }

        // Digest algorithm allowlist & CRLF rejection
        assertNull(client.buildDigestAuthHeader$app_debug(
                "Digest realm=\"r\", nonce=\"n\", algorithm=MD5\r\nX-Injected: yes", "GET", "/dav/a"));
        assertNull(client.buildDigestAuthHeader$app_debug(
                "Digest realm=\"r\", nonce=\"n\", algorithm=MD5-evil", "GET", "/dav/a"));
        assertNull(client.buildDigestAuthHeader$app_debug(
                "Digest realm=\"r\", nonce=\"n\", algorithm=SHA-1", "GET", "/dav/a"));
        assertNull(client.buildDigestAuthHeader$app_debug(
                "Digest realm=\"r\r\nX: 1\", nonce=\"n\"", "GET", "/dav/a"));
        assertNull(client.buildDigestAuthHeader$app_debug(
                "Digest realm=\"r\", nonce=\"n\", opaque=\"op\u0000\"", "GET", "/dav/a"));

        for (String algo : Arrays.asList("MD5", "md5-sess", "SHA-256", "sha-256-sess", "SHA-512-256", "sha-512-256-sess")) {
            String hdr = client.buildDigestAuthHeader$app_debug(
                    "Digest realm=\"r\", nonce=\"n\", qop=\"auth\", algorithm=" + algo, "GET", "/dav/a");
            assertNotNull("Expected Digest header to accept allowlisted algorithm " + algo, hdr);
            assertFalse(hdr.contains("\r"));
            assertFalse(hdr.contains("\n"));
            assertFalse(hdr.contains("\u0000"));
        }

        // Central executeOnce header validator rejects CR/LF/NUL everywhere
        Map<String, String> okHeaders = Collections.singletonMap("Depth", "1");
        client.validateRequestHeaders$app_debug("PROPFIND", "/dav/", "127.0.0.1:8080", "Basic dTpw", okHeaders);

        assertThrowsIo(() -> client.validateRequestHeaders$app_debug("GET\r\nX: 1", "/dav/", "127.0.0.1", null, okHeaders));
        assertThrowsIo(() -> client.validateRequestHeaders$app_debug("GET", "/dav/\r\nX: 1", "127.0.0.1", null, okHeaders));
        assertThrowsIo(() -> client.validateRequestHeaders$app_debug("GET", "/dav/", "127.0.0.1\nEvil: 1", null, okHeaders));
        assertThrowsIo(() -> client.validateRequestHeaders$app_debug("GET", "/dav/", "127.0.0.1", "Basic abc\r\nX: 1", okHeaders));
        assertThrowsIo(() -> client.validateRequestHeaders$app_debug(
                "GET", "/dav/", "127.0.0.1", null, Collections.singletonMap("X-Test\r\n", "ok")));
        assertThrowsIo(() -> client.validateRequestHeaders$app_debug(
                "GET", "/dav/", "127.0.0.1", null, Collections.singletonMap("X-Test", "ok\r\nInjected: 1")));
        assertThrowsIo(() -> client.validateRequestHeaders$app_debug(
                "GET", "/dav/", "127.0.0.1", null, Collections.singletonMap("X-Test", "ok\u0000bad")));
    }

    @FunctionalInterface
    private interface ThrowingRunnable {
        void run() throws Throwable;
    }

    private static void assertThrowsIo(ThrowingRunnable r) {
        try {
            r.run();
            fail("Expected IOException");
        } catch (Throwable expected) {
            assertTrue("Expected IOException, got " + expected, expected instanceof IOException);
        }
    }

    @Test
    public void eh03_readChunkedBodyRejectsSignedIntOverflow() {
        WebDavClient client = new WebDavClient("http://127.0.0.1:8080/dav", "u", "p", 1000, 1000);
        // Chunk 1 writes 1 byte ("a"); chunk 2 claims 0x7fffffff bytes.
        // In 32-bit signed int, 1 + 0x7fffffff overflows to -2147483648 <= maxBytes!
        byte[] malicious = "1\r\na\r\n7fffffff\r\n".getBytes(StandardCharsets.ISO_8859_1);
        assertThrowsIo(() -> client.readChunkedBody$app_debug(new ByteArrayInputStream(malicious), 1024));
        byte[] huge64 = "1\r\na\r\n7fffffffffffffff\r\n".getBytes(StandardCharsets.ISO_8859_1);
        assertThrowsIo(() -> client.readChunkedBody$app_debug(new ByteArrayInputStream(huge64), 1024));

        // Valid chunked body still works cleanly.
        byte[] valid = "5\r\nhello\r\n6\r\n world\r\n0\r\n\r\n".getBytes(StandardCharsets.ISO_8859_1);
        byte[] decoded = client.readChunkedBody$app_debug(new ByteArrayInputStream(valid), 1024);
        assertArrayEquals("hello world".getBytes(StandardCharsets.UTF_8), decoded);
    }

    @Test
    public void eh03_digestAuthSucceedsAcrossSameOriginRedirect() throws Exception {
        AtomicInteger requests = new AtomicInteger(0);
        try (ServerSocket server = new ServerSocket(0)) {
            int port = server.getLocalPort();
            AtomicBoolean running = new AtomicBoolean(true);
            Thread t = new Thread(() -> {
                while (running.get()) {
                    try (Socket sock = server.accept()) {
                        BufferedInputStream in = new BufferedInputStream(sock.getInputStream());
                        BufferedOutputStream out = new BufferedOutputStream(sock.getOutputStream());
                        String reqLine = readAsciiLine(in);
                        if (reqLine == null) continue;
                        String[] parts = reqLine.split(" ");
                        String target = parts.length >= 2 ? parts[1] : "/";
                        Map<String, String> hdrs = new HashMap<>();
                        while (true) {
                            String line = readAsciiLine(in);
                            if (line == null || line.isEmpty()) break;
                            int colon = line.indexOf(':');
                            if (colon > 0) {
                                hdrs.put(line.substring(0, colon).trim().toLowerCase(Locale.ROOT),
                                        line.substring(colon + 1).trim());
                            }
                        }
                        requests.incrementAndGet();
                        String auth = hdrs.get("authorization");
                        boolean hasMatchingDigest = auth != null
                                && auth.startsWith("Digest ")
                                && auth.contains("uri=\"" + target + "\"");
                        if (!hasMatchingDigest) {
                            String resp = "HTTP/1.1 401 Unauthorized\r\n"
                                    + "WWW-Authenticate: Digest realm=\"TestRealm\", nonce=\"nonce-" + target.hashCode() + "\", qop=\"auth\", algorithm=SHA-256\r\n"
                                    + "Content-Length: 0\r\nConnection: close\r\n\r\n";
                            out.write(resp.getBytes(StandardCharsets.ISO_8859_1));
                            out.flush();
                        } else if ("/old/file.sav".equals(target)) {
                            String resp = "HTTP/1.1 307 Temporary Redirect\r\n"
                                    + "Location: /new/file.sav\r\n"
                                    + "Content-Length: 0\r\nConnection: close\r\n\r\n";
                            out.write(resp.getBytes(StandardCharsets.ISO_8859_1));
                            out.flush();
                        } else if ("/new/file.sav".equals(target)) {
                            byte[] body = "redirect-digest-ok".getBytes(StandardCharsets.UTF_8);
                            String resp = "HTTP/1.1 200 OK\r\n"
                                    + "Content-Length: " + body.length + "\r\nConnection: close\r\n\r\n";
                            out.write(resp.getBytes(StandardCharsets.ISO_8859_1));
                            out.write(body);
                            out.flush();
                        }
                    } catch (Throwable ignored) {
                        if (!running.get()) break;
                    }
                }
            });
            t.setDaemon(true);
            t.start();
            try {
                WebDavClient client = new WebDavClient("http://127.0.0.1:" + port + "/old", "eushully", "s3cr3t", 3000, 3000);
                byte[] data = client.download("file.sav");
                assertArrayEquals("redirect-digest-ok".getBytes(StandardCharsets.UTF_8), data);
                assertEquals("Expected 4 requests: Basic->401, Digest(/old)->307, Basic(/new)->401, Digest(/new)->200",
                        4, requests.get());
            } finally {
                running.set(false);
                server.close();
            }
        }
    }

    private static String readAsciiLine(BufferedInputStream in) throws Exception {
        ByteArrayOutputStream buf = new ByteArrayOutputStream();
        boolean any = false;
        while (true) {
            int b = in.read();
            if (b < 0) return any ? buf.toString("ISO-8859-1") : null;
            any = true;
            if (b == '\n') break;
            if (b != '\r') buf.write(b);
        }
        return buf.toString("ISO-8859-1");
    }

    // --- EH-07: WebDavSaveSync local discovery avoids eager mkdirs & prefers non-empty root ---

    @Test
    public void eh07_discoverLocalGameSaveDirsPrefersPopulatedRootWithoutEagerMkdirs() throws Exception {
        File activeRoot = new File(tempRoot, "public_saves");
        File fallbackRoot = new File(tempRoot, "private_saves");
        activeRoot.mkdirs();
        fallbackRoot.mkdirs();

        // GameEmptyActive: empty dir in activeRoot, populated dir in fallbackRoot -> must choose fallbackRoot!
        File activeEmpty = new File(activeRoot, "GameEmptyActive");
        activeEmpty.mkdirs();
        File fallbackPopulated = new File(fallbackRoot, "GameEmptyActive");
        writeFile(new File(fallbackPopulated, "SaveData/slot1.sav"), "save".getBytes(StandardCharsets.UTF_8));

        // GameBothPopulated: populated in both -> must prefer activeRoot!
        File activePop = new File(activeRoot, "GameBothPopulated");
        writeFile(new File(activePop, "slot1.sav"), "active".getBytes(StandardCharsets.UTF_8));
        File fallbackPop = new File(fallbackRoot, "GameBothPopulated");
        writeFile(new File(fallbackPop, "slot1.sav"), "fallback".getBytes(StandardCharsets.UTF_8));

        // GameOnlyFallback: only exists in fallbackRoot -> must map fallbackRoot directly and NOT create in activeRoot!
        File fallbackOnly = new File(fallbackRoot, "GameOnlyFallback");
        writeFile(new File(fallbackOnly, "slot2.sav"), "legacy".getBytes(StandardCharsets.UTF_8));

        LinkedHashMap<String, File> discovered = WebDavSaveSync.INSTANCE.discoverLocalGameSaveDirs$app_debug(
                Arrays.asList(activeRoot, fallbackRoot)
        );
        assertEquals(fallbackPopulated.getCanonicalFile(), discovered.get("GameEmptyActive").getCanonicalFile());
        assertEquals(activePop.getCanonicalFile(), discovered.get("GameBothPopulated").getCanonicalFile());
        assertEquals(fallbackOnly.getCanonicalFile(), discovered.get("GameOnlyFallback").getCanonicalFile());
        assertFalse("Discovery must NOT eagerly create directories in active root",
                new File(activeRoot, "GameOnlyFallback").exists());
    }

    // --- EH-09: WebDavCancelHandle.cancel() never blocks caller on writeGate ---

    @Test
    public void eh09_webDavCancelHandleCancelIsNonBlockingWhileWriteGateHeld() throws Exception {
        WebDavCancelHandle handle = new WebDavCancelHandle();
        CountDownLatch insideWrite = new CountDownLatch(1);
        CountDownLatch releaseWrite = new CountDownLatch(1);

        Thread writer = new Thread(() -> handle.runWriteIfActive$app_debug(() -> {
            insideWrite.countDown();
            try {
                releaseWrite.await(5, TimeUnit.SECONDS);
            } catch (InterruptedException ignored) {
            }
            return Unit.INSTANCE;
        }));
        writer.setDaemon(true);
        writer.start();

        assertTrue("Writer should enter writeGate", insideWrite.await(2, TimeUnit.SECONDS));

        long t0 = System.nanoTime();
        handle.cancel();
        long elapsedMs = TimeUnit.NANOSECONDS.toMillis(System.nanoTime() - t0);

        assertTrue("cancel() must not block waiting on writeGate (took " + elapsedMs + " ms)", elapsedMs < 500L);
        assertTrue(handle.isCancelled());

        releaseWrite.countDown();
        writer.join(2000);

        AtomicBoolean secondWriteRan = new AtomicBoolean(false);
        assertFalse(handle.runWriteIfActive$app_debug(() -> {
            secondWriteRan.set(true);
            return Unit.INSTANCE;
        }));
        assertFalse(secondWriteRan.get());
    }
}
