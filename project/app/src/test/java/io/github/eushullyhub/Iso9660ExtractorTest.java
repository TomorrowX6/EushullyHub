package io.github.eushullyhub;

import static org.junit.Assert.*;

import java.io.File;
import java.io.IOException;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.util.concurrent.CancellationException;
import kotlin.Unit;
import kotlin.jvm.functions.Function0;
import org.junit.Rule;
import org.junit.Test;
import org.junit.rules.TemporaryFolder;

public class Iso9660ExtractorTest {
    @Rule public TemporaryFolder temp = new TemporaryFolder();

    private File image(int... links) throws IOException {
        byte[] bytes = new byte[24 * 2048];
        ByteBuffer buffer = ByteBuffer.wrap(bytes).order(ByteOrder.LITTLE_ENDIAN);
        bytes[16 * 2048] = 1;
        System.arraycopy("CD001".getBytes(StandardCharsets.US_ASCII), 0, bytes, 16 * 2048 + 1, 5);
        buffer.putInt(16 * 2048 + 158, 20);
        buffer.putInt(16 * 2048 + 166, 2048);
        for (int i = 0; i < links.length; i += 2) {
            int offset = links[i] * 2048;
            bytes[offset] = 38;
            buffer.putInt(offset + 2, links[i + 1]);
            buffer.putInt(offset + 10, 2048);
            bytes[offset + 25] = 2;
            bytes[offset + 32] = 4;
            System.arraycopy("LOOP".getBytes(StandardCharsets.US_ASCII), 0, bytes, offset + 33, 4);
        }
        File file = temp.newFile();
        Files.write(file.toPath(), bytes);
        return file;
    }

    private int extract(File iso, Function0<Unit> checkCancelled) throws IOException {
        return Iso9660Extractor.INSTANCE.extractFileToDirectory(
                iso, temp.newFolder(), path -> false, checkCancelled, null);
    }

    @Test public void detectsDiscImageFileNames() {
        assertTrue(Iso9660Extractor.INSTANCE.isDiscImageName("game.iso"));
        assertTrue(Iso9660Extractor.INSTANCE.isDiscImageName("DISC1.MDF"));
        assertTrue(Iso9660Extractor.INSTANCE.isDiscImageName("track01.bin"));
        assertTrue(Iso9660Extractor.INSTANCE.isDiscImageName("disc.iso.part"));
        assertFalse(Iso9660Extractor.INSTANCE.isDiscImageName("game.zip"));
        assertFalse(Iso9660Extractor.INSTANCE.isDiscImageName("game.7z"));
        assertFalse(Iso9660Extractor.INSTANCE.isDiscImageName(null));
    }

    @Test(timeout = 2000) public void cyclicDirectoriesAreRejected() throws IOException {
        for (File iso : new File[]{image(20, 20), image(20, 21, 21, 20)}) {
            assertTrue(Iso9660Extractor.INSTANCE.isIsoOrMdfFile(iso));
            IOException error = assertThrows(IOException.class, () -> extract(iso, null));
            assertTrue(error.getMessage().contains("Cyclic or repeated ISO directory extent"));
        }
    }

    @Test(timeout = 2000) public void extractionScanHonorsCancellation() throws IOException {
        File iso = image(20, 21);
        int[] checks = {0};
        assertThrows(CancellationException.class, () -> extract(iso, () -> {
            if (++checks[0] == 2) throw new CancellationException();
            return Unit.INSTANCE;
        }));
        assertEquals(2, checks[0]);
    }

    @Test public void emptyAndAcyclicDirectoriesTerminateNormally() throws IOException {
        for (File iso : new File[]{image(), image(20, 21)}) {
            assertTrue(Iso9660Extractor.INSTANCE.isIsoOrMdfFile(iso));
            assertEquals(0, extract(iso, null));
        }
    }

    private File nestedFileIso(byte[] payload) throws IOException {
        byte[] bytes = new byte[25 * 2048];
        ByteBuffer buffer = ByteBuffer.wrap(bytes).order(ByteOrder.LITTLE_ENDIAN);
        bytes[16 * 2048] = 1;
        System.arraycopy("CD001".getBytes(StandardCharsets.US_ASCII), 0, bytes, 16 * 2048 + 1, 5);
        buffer.putInt(16 * 2048 + 158, 20);
        buffer.putInt(16 * 2048 + 166, 2048);

        int off = 20 * 2048;
        byte[] name = "MANUAL".getBytes(StandardCharsets.US_ASCII);
        bytes[off] = (byte) (34 + name.length);
        buffer.putInt(off + 2, 21);
        buffer.putInt(off + 10, 2048);
        bytes[off + 25] = 2;
        bytes[off + 32] = (byte) name.length;
        System.arraycopy(name, 0, bytes, off + 33, name.length);

        off = 21 * 2048;
        name = "IMG".getBytes(StandardCharsets.US_ASCII);
        bytes[off] = (byte) (34 + name.length);
        buffer.putInt(off + 2, 22);
        buffer.putInt(off + 10, 2048);
        bytes[off + 25] = 2;
        bytes[off + 32] = (byte) name.length;
        System.arraycopy(name, 0, bytes, off + 33, name.length);

        off = 22 * 2048;
        name = "PAGE.JPG;1".getBytes(StandardCharsets.US_ASCII);
        bytes[off] = (byte) (34 + name.length);
        buffer.putInt(off + 2, 23);
        buffer.putInt(off + 10, payload.length);
        bytes[off + 25] = 0;
        bytes[off + 32] = (byte) name.length;
        System.arraycopy(name, 0, bytes, off + 33, name.length);

        System.arraycopy(payload, 0, bytes, 23 * 2048, payload.length);
        File file = temp.newFile("nested.iso");
        Files.write(file.toPath(), bytes);
        return file;
    }

    @Test public void extractsNestedDirectoryAndFilesAccurately() throws IOException {
        byte[] payload = "FAKE_EUSHULLY_DISC_PAYLOAD".getBytes(StandardCharsets.US_ASCII);
        File iso = nestedFileIso(payload);
        File outDir = temp.newFolder("iso-out");
        int count = Iso9660Extractor.INSTANCE.extractFileToDirectory(
                iso, outDir, Iso9660Extractor.INSTANCE::defaultShouldSkip, null, null);
        assertEquals(1, count);
        assertArrayEquals(payload, Files.readAllBytes(new File(outDir, "MANUAL/IMG/PAGE.JPG").toPath()));
    }
}
