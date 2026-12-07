#import <UIKit/UIKit.h>
#include <SDL.h>
#include <SDL_syswm.h>
#include "RuntimeBridge.h"

int eushully_sdl_main(int argc, char **argv);

static __weak UIWindow *launcherWindow;
static EushullyRuntimeSetup configureRuntime;
static EushullyRuntimeTick tickRuntime;
static EushullyRuntimePointer moveRuntimePointer;

void eushully_ios_tick(void)
{
    if (tickRuntime) tickRuntime();
}

void eushully_ios_pointer_moved(int x, int y)
{
    if (moveRuntimePointer) moveRuntimePointer(x, y);
}

static UIWindow *activeWindow(void)
{
    for (UIScene *scene in UIApplication.sharedApplication.connectedScenes) {
        if (scene.activationState == UISceneActivationStateForegroundActive &&
            [scene isKindOfClass:UIWindowScene.class]) {
            return ((UIWindowScene *)scene).keyWindow;
        }
    }
    return nil;
}

static UIInterfaceOrientationMask maskForOrientation(UIInterfaceOrientation orientation)
{
    switch (orientation) {
        case UIInterfaceOrientationLandscapeLeft:
            return UIInterfaceOrientationMaskLandscapeLeft;
        case UIInterfaceOrientationLandscapeRight:
            return UIInterfaceOrientationMaskLandscapeRight;
        case UIInterfaceOrientationPortraitUpsideDown:
            return UIInterfaceOrientationMaskPortraitUpsideDown;
        default:
            return UIInterfaceOrientationMaskPortrait;
    }
}

void eushully_ios_exit_game(void)
{
    SDL_Event event = {.type = SDL_QUIT};
    SDL_PushEvent(&event);
}

void eushully_ios_show_window(SDL_Window *window)
{
    SDL_SysWMinfo info = {0};
    SDL_VERSION(&info.version);
    if (!SDL_GetWindowWMInfo(window, &info) || info.subsystem != SDL_SYSWM_UIKIT) return;
    UIWindow *native = info.info.uikit.window;
    if (launcherWindow.windowScene) native.windowScene = launcherWindow.windowScene;
    native.windowLevel = UIWindowLevelNormal + 1;
    [native makeKeyAndVisible];

    UIViewController *host = native.rootViewController;
    if (@available(iOS 16.0, *)) {
        [host setNeedsUpdateOfSupportedInterfaceOrientations];
        UIWindowSceneGeometryPreferencesIOS *landscape = [[UIWindowSceneGeometryPreferencesIOS alloc]
            initWithInterfaceOrientations:UIInterfaceOrientationMaskLandscape];
        [native.windowScene requestGeometryUpdateWithPreferences:landscape errorHandler:nil];
    } else {
        [UIViewController attemptRotationToDeviceOrientation];
    }

    if (configureRuntime) configureRuntime(host);
}

int eushully_ios_play(const char *root, const char *saves, const char *profile,
                     const char *fonts, int codepage, double speed, EushullyRuntimeSetup setup,
                     EushullyRuntimeTick tick, EushullyRuntimePointer pointer)
{
    launcherWindow = activeWindow();
    if (!launcherWindow) return 1;
    UIInterfaceOrientationMask restoreMask = maskForOrientation(launcherWindow.windowScene.interfaceOrientation);
    char encoding[16];
    char speedArg[32];
    snprintf(encoding, sizeof(encoding), "%d", codepage);
    snprintf(speedArg, sizeof(speedArg), "%.2f", speed);
    const char *args[] = {"EushullyHub", "--game-root", root, "--save-dir", saves,
                          "--game", profile, "--font-dir", fonts, "--codepage", encoding,
                          "--speed", speedArg, NULL};
    SDL_SetMainReady();
    SDL_iPhoneSetEventPump(SDL_TRUE);
    SDL_SetHint(SDL_HINT_ORIENTATIONS, "LandscapeLeft LandscapeRight");
    configureRuntime = setup;
    tickRuntime = tick;
    moveRuntimePointer = pointer;
    int status = eushully_sdl_main((int)(sizeof(args) / sizeof(args[0])) - 1, (char **)args);
    configureRuntime = nil;
    tickRuntime = nil;
    moveRuntimePointer = nil;
    SDL_iPhoneSetEventPump(SDL_FALSE);
    SDL_SetHint(SDL_HINT_ORIENTATIONS, "Portrait LandscapeLeft LandscapeRight");
    [launcherWindow makeKeyAndVisible];
    if (@available(iOS 16.0, *)) {
        [launcherWindow.rootViewController setNeedsUpdateOfSupportedInterfaceOrientations];
        UIWindowSceneGeometryPreferencesIOS *restore = [[UIWindowSceneGeometryPreferencesIOS alloc]
            initWithInterfaceOrientations:restoreMask];
        [launcherWindow.windowScene requestGeometryUpdateWithPreferences:restore errorHandler:nil];
    } else {
        [UIViewController attemptRotationToDeviceOrientation];
    }
    launcherWindow = nil;
    return status;
}

int eushully_ios_selftest(const char *shot)
{
    if (ome_movie_backend_version() != 3) {
        char error[1024] = {0};
        ome_get_last_error(error, sizeof(error));
        NSLog(@"OpenMaid FFmpeg backend is unavailable: %s", error);
        return 1;
    }
    const char *args[] = {"EushullyHub", "--selftest", "--headless", "--shot", shot,
                          "--codepage", "936", "--max-frames", "30", NULL};
    SDL_SetMainReady();
    return eushully_sdl_main((int)(sizeof(args) / sizeof(args[0])) - 1, (char **)args);
}

int eushully_ios_windowed_selftest(const char *shot, const char *fonts)
{
    launcherWindow = activeWindow();
    if (!launcherWindow) {
        NSLog(@"Windowed self-test could not find an active launcher window");
        return 1;
    }
    const char *args[] = {"EushullyHub", "--selftest", "--shot", shot, "--font-dir", fonts,
                          "--codepage", "936", "--max-frames", "180", NULL};
    SDL_SetMainReady();
    SDL_iPhoneSetEventPump(SDL_TRUE);
    int status = eushully_sdl_main((int)(sizeof(args) / sizeof(args[0])) - 1, (char **)args);
    SDL_iPhoneSetEventPump(SDL_FALSE);
    [launcherWindow makeKeyAndVisible];
    launcherWindow = nil;
    if (status != 0) NSLog(@"Windowed self-test runtime returned %d", status);
    return status;
}
