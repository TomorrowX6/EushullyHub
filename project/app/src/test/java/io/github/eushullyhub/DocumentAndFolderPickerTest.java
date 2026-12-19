package io.github.eushullyhub;

import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.Intent;

import org.junit.Test;
import org.junit.runner.RunWith;
import org.robolectric.RobolectricTestRunner;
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
public class DocumentAndFolderPickerTest {

    private interface StartHandler {
        void onStart(Intent intent, int requestCode);
    }

    private static class RecordingActivity extends Activity {
        final List<Intent> intents = new ArrayList<>();
        final List<Integer> requestCodes = new ArrayList<>();
        private final StartHandler handler;

        RecordingActivity(StartHandler handler) {
            this.handler = handler;
        }

        @Override
        @SuppressWarnings("deprecation")
        public void startActivityForResult(Intent intent, int requestCode) {
            intents.add(intent);
            requestCodes.add(requestCode);
            if (handler != null) {
                handler.onStart(intent, requestCode);
            }
        }
    }

    @Test
    public void documentPickerPrefersImplicitOpenDocumentWithExpectedFlagsAndExtras() {
        RecordingActivity activity = new RecordingActivity(null);
        assertTrue(DocumentPickerLauncher.INSTANCE.launch(activity, 77, true, "Pick"));
        assertEquals(1, activity.intents.size());
        Intent intent = activity.intents.get(0);
        assertEquals(77, (int) activity.requestCodes.get(0));
        assertEquals(Intent.ACTION_OPEN_DOCUMENT, intent.getAction());
        assertEquals("*/*", intent.getType());
        assertTrue(intent.hasCategory(Intent.CATEGORY_OPENABLE));
        assertTrue(intent.getBooleanExtra(Intent.EXTRA_ALLOW_MULTIPLE, false));
        assertTrue((intent.getFlags() & Intent.FLAG_GRANT_READ_URI_PERMISSION) != 0);
        assertNull(intent.getPackage());
    }

    @Test
    public void documentPickerFallsBackToGetContentChooserOnActivityNotFoundOrSecurityException() {
        RuntimeException[] errors = new RuntimeException[]{
                new ActivityNotFoundException("no handler"),
                new SecurityException("oem denied")
        };
        for (RuntimeException ex : errors) {
            final int[] attempts = {0};
            RecordingActivity activity = new RecordingActivity((intent, code) -> {
                attempts[0]++;
                if (attempts[0] == 1) {
                    throw ex;
                }
            });
            assertTrue(DocumentPickerLauncher.INSTANCE.launch(activity, 88, false, "Select file"));
            assertEquals(2, activity.intents.size());
            assertEquals(Intent.ACTION_OPEN_DOCUMENT, activity.intents.get(0).getAction());
            Intent fallback = activity.intents.get(1);
            assertEquals(Intent.ACTION_CHOOSER, fallback.getAction());
            @SuppressWarnings("deprecation")
            Intent wrapped = fallback.getParcelableExtra(Intent.EXTRA_INTENT);
            assertNotNull(wrapped);
            assertEquals(Intent.ACTION_GET_CONTENT, wrapped.getAction());
            assertFalse(wrapped.getBooleanExtra(Intent.EXTRA_ALLOW_MULTIPLE, false));
        }
    }

    @Test
    public void documentPickerReturnsFalseWhenBothPrimaryAndFallbackFail() {
        RecordingActivity activity = new RecordingActivity((intent, code) -> {
            throw new ActivityNotFoundException("none");
        });
        assertFalse(DocumentPickerLauncher.INSTANCE.launch(activity, 99, false, null));
        assertEquals(2, activity.intents.size());
    }

    @Test
    public void folderPickerPrefersImplicitOpenDocumentTreeThenFallsBackToDocumentsUi() {
        RecordingActivity direct = new RecordingActivity(null);
        assertTrue(FolderPickerLauncher.INSTANCE.launch(direct, 42));
        assertEquals(1, direct.intents.size());
        Intent directIntent = direct.intents.get(0);
        assertEquals(Intent.ACTION_OPEN_DOCUMENT_TREE, directIntent.getAction());
        assertNull(directIntent.getPackage());
        assertTrue((directIntent.getFlags() & Intent.FLAG_GRANT_PERSISTABLE_URI_PERMISSION) != 0);

        final int[] step = {0};
        RecordingActivity fallback = new RecordingActivity((intent, code) -> {
            step[0]++;
            if (step[0] == 1) throw new SecurityException("oem blocked implicit");
            if (step[0] == 2) throw new ActivityNotFoundException("no aosp documentsui");
        });
        assertTrue(FolderPickerLauncher.INSTANCE.launch(fallback, 42));
        assertEquals(3, fallback.intents.size());
        assertNull(fallback.intents.get(0).getPackage());
        assertEquals("com.android.documentsui", fallback.intents.get(1).getPackage());
        assertEquals("com.google.android.documentsui", fallback.intents.get(2).getPackage());

        RecordingActivity allFail = new RecordingActivity((intent, code) -> {
            throw new ActivityNotFoundException("missing");
        });
        assertFalse(FolderPickerLauncher.INSTANCE.launch(allFail, 42));
        assertEquals(3, allFail.intents.size());
    }
}
