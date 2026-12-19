package io.github.eushullyhub;

import android.content.Context;
import android.os.Looper;
import android.view.View;
import android.widget.AdapterView;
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

import java.util.ArrayList;
import java.util.HashSet;
import java.util.Set;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertTrue;

@RunWith(RobolectricTestRunner.class)
@Config(sdk = 34)
public class LauncherFilterAndGuardTest {

    @Before
    public void setUp() {
        Context ctx = RuntimeEnvironment.getApplication();
        AppSettings.INSTANCE.completeOnboarding(ctx, false);
        for (String id : new ArrayList<>(AppSettings.INSTANCE.getFavoriteGameIds(ctx))) {
            AppSettings.INSTANCE.setGameFavorite(ctx, id, false);
        }
        AppSettings.INSTANCE.setGameSortMode(ctx, GameSortMode.CATALOG);
    }

    @After
    public void tearDown() {
        Context ctx = RuntimeEnvironment.getApplication();
        for (String id : new ArrayList<>(AppSettings.INSTANCE.getFavoriteGameIds(ctx))) {
            AppSettings.INSTANCE.setGameFavorite(ctx, id, false);
        }
    }

    @Test
    public void catalogClassifiesEngineSeriesAcrossSys3Sys4Sys5() {
        Set<EngineSeries> seriesSet = new HashSet<>();
        for (GameDescriptor desc : GameCatalog.INSTANCE.getGAMES()) {
            seriesSet.add(desc.engineSeries());
        }
        assertTrue(seriesSet.contains(EngineSeries.SYS3));
        assertTrue(seriesSet.contains(EngineSeries.SYS4));
        assertTrue(seriesSet.contains(EngineSeries.SYS5));
        GameDescriptor bg0 = GameCatalog.INSTANCE.findById(GameCatalog.ID_BG0);
        assertNotNull(bg0);
        assertEquals(EngineSeries.SYS4, bg0.engineSeries());
    }

    @Test
    public void emptyFavoritesFilterNeverCrashesAndReturnsInvalidRowId() {
        try (ActivityController<LauncherActivity> controller =
                     Robolectric.buildActivity(LauncherActivity.class).setup()) {
            LauncherActivity activity = controller.get();
            Shadows.shadowOf(Looper.getMainLooper()).idle();

            ListView list = activity.findViewById(R.id.list);
            assertNotNull(list);
            assertTrue("Expected built-in games under All filter", list.getAdapter().getCount() > 0);

            // Switch to Favorites when 0 games are favorited (PR #379 regression guard)
            TextView favChip = activity.findViewById(R.id.filter_chip_favorites);
            favChip.performClick();
            Shadows.shadowOf(Looper.getMainLooper()).idle();

            assertEquals(0, list.getAdapter().getCount());
            assertEquals(AdapterView.INVALID_ROW_ID, list.getAdapter().getItemId(0));
            assertEquals(AdapterView.INVALID_ROW_ID, list.getAdapter().getItemId(-1));
            assertEquals(View.VISIBLE, activity.findViewById(R.id.search_empty_view).getVisibility());

            // Expand Engine filter -> SYS5 and verify every visible row is SYS5
            TextView engineChip = activity.findViewById(R.id.filter_chip_engine);
            engineChip.performClick();
            assertEquals(View.VISIBLE, activity.findViewById(R.id.engine_subfilter_scroll).getVisibility());
            activity.findViewById(R.id.filter_chip_sys5).performClick();
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            assertTrue(list.getAdapter().getCount() > 0);
            for (int i = 0; i < list.getAdapter().getCount(); i++) {
                InstalledGame item = (InstalledGame) list.getAdapter().getItem(i);
                assertEquals(EngineSeries.SYS5, item.getDescriptor().engineSeries());
            }

            // Click inline favorite star on first row -> Favorites filter now shows that game
            View firstRow = list.getAdapter().getView(0, null, list);
            InstalledGame firstGame = (InstalledGame) list.getAdapter().getItem(0);
            View starBtn = firstRow.findViewById(R.id.favorite_star);
            assertNotNull(starBtn);
            starBtn.performClick();
            assertTrue(AppSettings.INSTANCE.isGameFavorite(activity, firstGame.getDescriptor().getId()));

            favChip.performClick();
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            assertEquals(1, list.getAdapter().getCount());
            assertEquals(
                    firstGame.getDescriptor().getId(),
                    ((InstalledGame) list.getAdapter().getItem(0)).getDescriptor().getId()
            );

            // Unfavorite while inside Favorites -> cleanly drops to 0 without crashing
            View favRow = list.getAdapter().getView(0, null, list);
            favRow.findViewById(R.id.favorite_star).performClick();
            Shadows.shadowOf(Looper.getMainLooper()).idle();
            assertFalse(AppSettings.INSTANCE.isGameFavorite(activity, firstGame.getDescriptor().getId()));
            assertEquals(0, list.getAdapter().getCount());
            assertEquals(AdapterView.INVALID_ROW_ID, list.getAdapter().getItemId(0));
        }
    }
}
