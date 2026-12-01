#import <UIKit/UIKit.h>
#include <SDL.h>
#include <SDL_syswm.h>
#include "RuntimeBridge.h"

int eushully_sdl_main(int argc, char **argv);

static __weak UIWindow *launcherWindow;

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

static void sendKey(SDL_Keycode key, Uint32 type)
{
    SDL_Event event = {0};
    event.type = type;
    event.key.state = (type == SDL_KEYDOWN) ? SDL_PRESSED : SDL_RELEASED;
    event.key.keysym.sym = key;
    event.key.keysym.scancode = SDL_GetScancodeFromKey(key);
    SDL_PushEvent(&event);
}

static UIButton *control(NSString *title, NSString *symbol)
{
    UIButton *button = [UIButton buttonWithType:UIButtonTypeSystem];
    [button setImage:[UIImage systemImageNamed:symbol] forState:UIControlStateNormal];
    button.accessibilityLabel = title;
    button.tintColor = UIColor.whiteColor;
    button.backgroundColor = [UIColor colorWithWhite:0 alpha:0.65];
    button.layer.cornerRadius = 22;
    [button.widthAnchor constraintEqualToConstant:44].active = YES;
    [button.heightAnchor constraintEqualToConstant:44].active = YES;
    return button;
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

    UIButton *exit = control(NSLocalizedString(@"Exit game", nil), @"xmark");
    [exit addAction:[UIAction actionWithHandler:^(UIAction *action) {
        SDL_Event event = {.type = SDL_QUIT};
        SDL_PushEvent(&event);
    }] forControlEvents:UIControlEventTouchUpInside];
    UIButton *escape = control(NSLocalizedString(@"Escape", nil), @"escape");
    [escape addAction:[UIAction actionWithHandler:^(UIAction *action) {
        sendKey(SDLK_ESCAPE, SDL_KEYDOWN);
        sendKey(SDLK_ESCAPE, SDL_KEYUP);
    }] forControlEvents:UIControlEventTouchUpInside];
    UIButton *skip = control(NSLocalizedString(@"Hold to skip", nil), @"forward.fill");
    [skip addAction:[UIAction actionWithHandler:^(UIAction *action) {
        sendKey(SDLK_LCTRL, SDL_KEYDOWN);
    }] forControlEvents:UIControlEventTouchDown | UIControlEventTouchDragEnter];
    [skip addAction:[UIAction actionWithHandler:^(UIAction *action) {
        sendKey(SDLK_LCTRL, SDL_KEYUP);
    }] forControlEvents:UIControlEventTouchUpInside | UIControlEventTouchUpOutside |
                        UIControlEventTouchCancel | UIControlEventTouchDragExit];
    UIStackView *buttons = [[UIStackView alloc] initWithArrangedSubviews:@[skip, escape, exit]];
    buttons.spacing = 8;
    buttons.translatesAutoresizingMaskIntoConstraints = NO;
    [host.view addSubview:buttons];
    [NSLayoutConstraint activateConstraints:@[
        [buttons.topAnchor constraintEqualToAnchor:host.view.safeAreaLayoutGuide.topAnchor constant:6],
        [buttons.trailingAnchor constraintEqualToAnchor:host.view.safeAreaLayoutGuide.trailingAnchor constant:-6],
    ]];
}

int eushully_ios_play(const char *root, const char *saves, const char *profile,
                     const char *fonts, int codepage, double speed)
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
    int status = eushully_sdl_main((int)(sizeof(args) / sizeof(args[0])) - 1, (char **)args);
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
    const char *args[] = {"EushullyHub", "--selftest", "--headless", "--shot", shot,
                          "--codepage", "936", "--max-frames", "30", NULL};
    SDL_SetMainReady();
    return eushully_sdl_main((int)(sizeof(args) / sizeof(args[0])) - 1, (char **)args);
}
