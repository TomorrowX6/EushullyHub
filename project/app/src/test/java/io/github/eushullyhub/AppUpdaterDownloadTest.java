package io.github.eushullyhub;

import org.junit.Before;
import org.junit.Rule;
import org.junit.Test;
import org.junit.rules.TemporaryFolder;

import java.io.File;
import java.io.IOException;
import java.nio.file.Files;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collections;
import java.util.List;
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.function.Predicate;

import kotlin.Unit;

import static org.junit.Assert.assertArrayEquals;
import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertThrows;
import static org.junit.Assert.assertTrue;

public class AppUpdaterDownloadTest {
    @Rule public final TemporaryFolder tmp = new TemporaryFolder();
    private final byte[] payload = {0x50, 0x4b, 3, 4, 42};
    private final AtomicBoolean cancelled = new AtomicBoolean();
    private final List<String> urls = Arrays.asList("mirror", "origin");
    private final List<String> attempts = new ArrayList<>();
    private File target;
    private File staged;
    private UpdateCheck.ReleaseInfo release;

    @Before public void setUp() throws IOException {
        target = new File(tmp.newFolder("updates"), "release.apk");
        String sha = writePayload(tmp.newFile());
        release = new UpdateCheck.ReleaseInfo("abcdef1", "", "", "", urls, target.getName(), payload.length, sha);
    }

    private String writePayload(File file) throws IOException {
        Files.write(file.toPath(), payload);
        return AppUpdater.computeSha256(file);
    }

    private boolean prepare(Predicate<File> verify, AppUpdater.ApkDownload download) throws IOException {
        return AppUpdater.prepareUpdateApk(release, target, release.getSha256(), cancelled,
                () -> Unit.INSTANCE, verify::test, (url, file) -> {
                    attempts.add(url);
                    staged = file;
                    return download.fetch(url, file);
                });
    }

    private boolean prepare(Predicate<File> verify) throws IOException {
        return prepare(verify, (url, file) -> writePayload(file));
    }

    @Test public void packageManagerGetsAnApkOutsideTheProviderRoot() throws IOException {
        assertTrue(prepare(file -> file.getName().endsWith(".apk")
                && !file.getParentFile().equals(target.getParentFile()) && !target.exists()));
        assertArrayEquals(payload, Files.readAllBytes(target.toPath()));
        assertEquals(Collections.singletonList("mirror"), attempts);
    }

    @Test public void packageRejectionAfterMatchingDigestDoesNotRedownloadOrPublish() {
        assertThrows(IOException.class, () -> prepare(file -> false));
        assertEquals(Collections.singletonList("mirror"), attempts);
        assertFalse(staged.exists());
        assertFalse(target.exists());
    }

    @Test public void cachedPackageRejectionDoesNotFetchIdenticalBytes() throws IOException {
        writePayload(target);
        assertThrows(IOException.class, () -> prepare(file -> false));
        assertTrue(attempts.isEmpty());
    }

    @Test public void corruptMirrorFallsBackAndReusesVerifiedCache() throws IOException {
        assertTrue(prepare(file -> true, (url, file) -> {
            if (url.equals("origin")) return writePayload(file);
            Files.write(file.toPath(), new byte[]{0x50, 0x4b, 3, 4, 0});
            return AppUpdater.computeSha256(file);
        }));
        assertTrue(prepare(file -> true));
        assertEquals(urls, attempts);
        assertArrayEquals(payload, Files.readAllBytes(target.toPath()));
    }

    @Test public void failedFinalRenameDoesNotRetryOrLeaveTheStagedApk() {
        assertTrue(target.mkdir());
        assertThrows(IOException.class, () -> prepare(file -> true));
        assertEquals(Collections.singletonList("mirror"), attempts);
        assertFalse(staged.exists());
        assertTrue(target.isDirectory());
    }

    @Test public void invalidBytesFromBothSourcesNeverReachPackageManager() {
        assertThrows(IOException.class, () -> prepare(file -> {
            throw new AssertionError("Unexpected package check");
        }, (url, file) -> {
            Files.write(file.toPath(), Arrays.copyOf(payload, 4));
            return AppUpdater.computeSha256(file);
        }));
        assertEquals(urls, attempts);
        assertFalse(target.exists());
    }

    @Test public void networkFailureStillFallsBack() throws IOException {
        assertTrue(prepare(file -> true, (url, file) -> {
            if (url.equals("mirror")) throw new IOException("timeout");
            return writePayload(file);
        }));
        assertEquals(urls, attempts);
    }

    @Test public void cancellationDuringVerificationDoesNotPublishOrRetry() throws IOException {
        assertFalse(prepare(file -> {
            cancelled.set(true);
            return true;
        }));
        assertEquals(Collections.singletonList("mirror"), attempts);
        assertFalse(target.exists());
        assertFalse(staged.exists());
    }
}
