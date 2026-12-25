package io.github.eushullyhub;

import org.junit.Test;
import org.junit.runner.RunWith;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.annotation.Config;

import java.lang.reflect.Method;
import java.util.Arrays;
import java.util.List;

import static org.junit.Assert.assertTrue;

@RunWith(RobolectricTestRunner.class)
@Config(sdk = 34)
public class MovieNativeLibraryTest {

    @Test
    public void eushullyActivityLoadsMovieFfmpegBeforeEngine() throws Exception {
        EushullyActivity activity = new EushullyActivity();
        Method getLibraries = EushullyActivity.class.getDeclaredMethod("getLibraries");
        getLibraries.setAccessible(true);
        String[] libs = (String[]) getLibraries.invoke(activity);
        List<String> list = Arrays.asList(libs);

        int sdlIdx = list.indexOf("SDL2");
        int movieIdx = list.indexOf("ome_movie_ffmpeg");
        int engineIdx = list.indexOf("ome_engine");
        int frontendIdx = list.indexOf("eushully_sdl");

        assertTrue("SDL2 must be loaded", sdlIdx >= 0);
        assertTrue("ome_movie_ffmpeg must be loaded", movieIdx >= 0);
        assertTrue("ome_engine must be loaded", engineIdx >= 0);
        assertTrue("eushully_sdl must be loaded", frontendIdx >= 0);
        assertTrue("ome_movie_ffmpeg must load before ome_engine", movieIdx < engineIdx);
        assertTrue("ome_engine must load before eushully_sdl", engineIdx < frontendIdx);
    }
}
