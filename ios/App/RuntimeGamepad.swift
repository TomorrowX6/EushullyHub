import CoreHaptics
import GameController
import SwiftUI
import UIKit

final class RuntimeGamepad: UIView {
    private weak var host: UIViewController?
    private let game: InstalledGame
    private let language: HubLanguage
    private var profile: GamepadProfile
    private var controls: [PadTouchControl] = []
    private let menu = UIButton(type: .system)
    private let cursor = UIView()
    private var cursorPoint = CGPoint(x: 0.5, y: 0.5)
    private var cursorVisible = false
    private var sources: [String: Set<Input>] = [:]
    private var held: Set<Input> = []
    private var pressed: Set<String> = []
    private var latched: [String: PadAction] = [:]
    private var controller: GCController?
    private var controllerNeedsNeutral = true
    private var haptics: CHHapticEngine?
    private var sticks: [String: (PadAxisMode, CGPoint, Int32)] = [:]
    private var joy: [Int32: Float] = [:]
    private var joyPov: Int32 = -1
    private var pendingRightClickWorkItem: DispatchWorkItem?
    private var lastTick = CACurrentMediaTime()
    private var lastScroll = 0.0
    private var running = true
    private var skipEnabled = false
    private var inMovie = false

    private enum Input: Hashable {
        case key(Int32), mouse(Int32), joystick(Int32)
    }

    init(host: UIViewController, game: InstalledGame, language: HubLanguage) {
        self.host = host
        self.game = game
        self.language = language
        profile = GamepadProfiles.load(game.id)
        super.init(frame: host.view.bounds)
        autoresizingMask = [.flexibleWidth, .flexibleHeight]
        cursor.bounds = CGRect(x: 0, y: 0, width: 12, height: 12)
        cursor.layer.cornerRadius = 6
        cursor.layer.borderWidth = 2
        cursor.layer.borderColor = UIColor.white.cgColor
        cursor.backgroundColor = UIColor.black.withAlphaComponent(0.6)
        cursor.isUserInteractionEnabled = false
        addSubview(cursor)
        menu.setImage(UIImage(systemName: "ellipsis"), for: .normal)
        menu.accessibilityLabel = HubLanguage.text("Game menu")
        menu.tintColor = .white
        menu.backgroundColor = UIColor.black.withAlphaComponent(0.65)
        menu.layer.cornerRadius = 18
        menu.addTarget(self, action: #selector(openMenu), for: .touchUpInside)
        addSubview(menu)
        rebuild()
        NotificationCenter.default.addObserver(self, selector: #selector(handleResignActive),
                                               name: UIApplication.willResignActiveNotification, object: nil)
        NotificationCenter.default.addObserver(self, selector: #selector(handleBecomeActive),
                                               name: UIApplication.didBecomeActiveNotification, object: nil)
    }

    deinit {
        NotificationCenter.default.removeObserver(self)
    }

    required init?(coder: NSCoder) { nil }

    override func hitTest(_ point: CGPoint, with event: UIEvent?) -> UIView? {
        let result = super.hitTest(point, with: event)
        return result === self ? nil : result
    }

    override func layoutSubviews() {
        super.layoutSubviews()
        let safe = bounds.inset(by: safeAreaInsets)
        menu.frame = CGRect(x: safe.midX - 22, y: safe.minY + 4, width: 44, height: 36)
        for control in controls {
            let spec = control.spec
            let side = min(100, 44 * spec.scale * profile.scale)
            let width = spec.shape == .pill ? side * 1.5 : side
            let x = max(safe.minX + width / 2, min(safe.maxX - width / 2, safe.minX + safe.width * spec.x))
            let y = max(safe.minY + side / 2, min(safe.maxY - side / 2, safe.minY + safe.height * spec.y))
            control.frame = CGRect(x: x - width / 2, y: y - side / 2, width: width, height: side)
            control.layer.cornerRadius = spec.shape == .square ? 8 : side / 2
        }
        layoutCursor()
    }

    private func rebuild() {
        releaseAllInputs()
        profile = GamepadProfiles.load(game.id)
        controls.forEach { $0.removeFromSuperview() }
        controls = profile.touchEnabled ? profile.controls.filter(\.visible).map { spec in
            let effectiveTitle = profile.effectiveTitle(for: spec)
            let effectiveAction = profile.effectiveAction(for: spec)
            let control = PadTouchControl(spec: spec, displayTitle: effectiveTitle, opacity: profile.opacity) { [weak self] point in
                guard let self else { return }
                let source = spec.id.uuidString
                if let axis = spec.axis {
                    self.setStick(source, axis, point ?? .zero, axisIndex: 0)
                } else {
                    self.setAction(source, effectiveAction, down: point != nil)
                }
            }
            insertSubview(control, belowSubview: menu)
            return control
        } : []
        controls.forEach { $0.isHidden = inMovie }
        setNeedsLayout()
    }

    private func canvasSize() -> CGSize {
        var w: Int32 = 0
        var h: Int32 = 0
        eushully_ios_canvas_size(&w, &h)
        return CGSize(width: CGFloat(max(1, w)), height: CGFloat(max(1, h)))
    }

    private func layoutCursor() {
        let size = canvasSize()
        let fit = min(bounds.width / size.width, bounds.height / size.height)
        cursor.center = CGPoint(x: bounds.midX + (cursorPoint.x - 0.5) * size.width * fit,
                                y: bounds.midY + (cursorPoint.y - 0.5) * size.height * fit)
        cursor.isHidden = !cursorVisible || inMovie
    }

    private func cursorPixels() -> (Int32, Int32) {
        let size = canvasSize()
        return (Int32((cursorPoint.x * (size.width - 1)).rounded()),
                Int32((cursorPoint.y * (size.height - 1)).rounded()))
    }

    func movePointer(_ x: Int32, _ y: Int32) {
        let size = canvasSize()
        cursorPoint = CGPoint(x: CGFloat(x) / max(1, size.width - 1),
                              y: CGFloat(y) / max(1, size.height - 1))
        layoutCursor()
    }

    private func send(_ input: Input, down: Bool) {
        let state: Int32 = down ? 1 : 0
        switch input {
        case .key(let key): ome_input_key(key, state)
        case .joystick(let button): ome_input_joy_button(button, state)
        case .mouse(let button):
            let (x, y) = cursorPixels()
            ome_input_mouse_button(button, state, x, y)
        }
    }

    private func update(_ source: String, _ inputs: Set<Input>) {
        guard sources[source] ?? [] != inputs else { return }
        sources[source] = inputs.isEmpty ? nil : inputs
        let next = sources.values.reduce(into: Set<Input>()) { $0.formUnion($1) }
        let order: (Input) -> Int = {
            if case .key(let key) = $0, [16, 17, 18, 160, 161, 162, 163, 164, 165].contains(key) { return 0 }
            return 1
        }
        for input in held.subtracting(next).sorted(by: { order($0) > order($1) }) { send(input, down: false) }
        for input in next.subtracting(held).sorted(by: { order($0) < order($1) }) { send(input, down: true) }
        held = next
    }

    private func setAction(_ source: String, _ action: PadAction, down: Bool) {
        if down {
            guard pressed.insert(source).inserted else { return }
            if source.hasPrefix("physical:"), action.kind != .none { rumble() }
        } else {
            guard pressed.remove(source) != nil else { return }
        }
        if [.menu, .toggleTouch, .toggleCursor, .screenshot].contains(action.kind) {
            guard down else { return }
            switch action.kind {
            case .menu: openMenu()
            case .toggleTouch: toggleTouchControls()
            case .toggleCursor: cursorVisible.toggle(); layoutCursor()
            case .screenshot: screenshot()
            default: break
            }
            return
        }
        if action.toggle && action.kind != .wheel {
            guard down else { return }
            if latched.removeValue(forKey: source) != nil {
                update(source, [])
                return
            }
            latched[source] = action
        } else if !down {
            update(source, [])
            return
        }
        switch action.kind {
        case .none: update(source, [])
        case .key: update(source, [.key(action.code)])
        case .combination: update(source, [.key(action.modifier), .key(action.code)])
        case .joyButton: update(source, [.joystick(action.code)])
        case .skip: update(source, [.key(17)])
        case .mouse:
            guard action.code == 1 || action.code == 2 else { return }
            update(source, [.mouse(action.code - 1)])
        case .wheel: ome_input_mouse_wheel(action.code < 0 ? -120 : 120)
        case .menu, .toggleTouch, .toggleCursor, .screenshot: break
        }
    }

    private func setStick(_ source: String, _ mode: PadAxisMode, _ raw: CGPoint, axisIndex: Int32) {
        let x = abs(raw.x) >= profile.deadZone ? raw.x : 0
        let y = abs(raw.y) >= profile.deadZone ? raw.y : 0
        sticks[source] = x == 0 && y == 0 ? nil : (mode, CGPoint(x: x, y: y), axisIndex)
        switch mode {
        case .arrows, .wasd:
            let keys: [Int32] = mode == .arrows ? [37, 39, 38, 40] : [65, 68, 87, 83]
            let active = zip([x < -0.4, x > 0.4, y < -0.4, y > 0.4], keys).compactMap { held, key in
                held ? Input.key(key) : nil
            }
            update(source, Set(active))
        default: break
        }
    }

    func tick() {
        let now = CACurrentMediaTime()
        let dt = min(0.05, now - lastTick)
        lastTick = now
        guard running, UIApplication.shared.applicationState == .active else { return }
        let playingMovie = ome_is_modal_movie_playing() != 0
        if inMovie != playingMovie {
            inMovie = playingMovie
            releaseAllInputs()
            controls.forEach { $0.isHidden = playingMovie }
            menu.isHidden = playingMovie
            if playingMovie { host?.dismiss(animated: false) }
        }
        guard host?.presentedViewController == nil else { return }
        if !inMovie { restoreSkip() }
        if profile.controllerEnabled { pollController() }
        guard host?.presentedViewController == nil else { return }
        let size = canvasSize()
        var motion = CGPoint.zero
        var scroll = CGPoint.zero
        var axes: [Int32: Float] = [:]
        for (mode, point, axis) in sticks.values {
            switch mode {
            case .cursor:
                motion.x += point.x
                motion.y += point.y
            case .wheel:
                scroll.x += point.x
                scroll.y += point.y
            case .joystick:
                axes[axis, default: 0] += Float(point.x)
                axes[axis + 1, default: 0] += Float(point.y)
            default: break
            }
        }
        for axis in Set(axes.keys).union(joy.keys) {
            let value = max(-1, min(1, axes[axis] ?? 0))
            if joy[axis] ?? 0 != value { ome_input_joy_axis(axis, value) }
        }
        joy = axes.mapValues { max(-1, min(1, $0)) }
        if motion != .zero && !inMovie {
            let speed = 480 * profile.cursorSpeed * dt
            cursorPoint.x = max(0, min(1, cursorPoint.x + motion.x * speed / size.width))
            cursorPoint.y = max(0, min(1, cursorPoint.y + motion.y * speed / size.height))
            cursorVisible = true
            layoutCursor()
            let (x, y) = cursorPixels()
            ome_input_pointer_move(x, y)
        }
        if now - lastScroll >= 0.13 && scroll != .zero {
            if abs(scroll.x) > 0.4 { ome_input_mouse_hwheel(scroll.x > 0 ? 120 : -120) }
            if abs(scroll.y) > 0.4 { ome_input_mouse_wheel(scroll.y < 0 ? 120 : -120) }
            lastScroll = now
        }
    }

    private func pollController() {
        let active = GCController.controllers().first { $0.extendedGamepad != nil }
        if active !== controller {
            release(prefix: "physical:")
            setJoyPov(-1)
            stopRumble()
            controller = active
            controllerNeedsNeutral = true
        }
        guard let pad = active?.extendedGamepad else { return }
        let names = profile.swapFaceButtons ? ["B", "A", "Y", "X"] : ["A", "B", "X", "Y"]
        let buttons: [(String, GCControllerButtonInput?)] = [
            (names[0], pad.buttonA), (names[1], pad.buttonB), (names[2], pad.buttonX), (names[3], pad.buttonY),
            ("L1", pad.leftShoulder), ("R1", pad.rightShoulder), ("L2", pad.leftTrigger), ("R2", pad.rightTrigger),
            ("L3", pad.leftThumbstickButton), ("R3", pad.rightThumbstickButton),
            ("Menu", pad.buttonMenu), ("Options", pad.buttonOptions)
        ]
        if controllerNeedsNeutral {
            let directions = [pad.leftThumbstick, pad.rightThumbstick, pad.dpad]
            guard !buttons.contains(where: { $0.1?.isPressed == true }),
                  directions.allSatisfy({ abs($0.xAxis.value) < 0.2 && abs($0.yAxis.value) < 0.2 }) else { return }
            controllerNeedsNeutral = false
        }
        for (name, button) in buttons {
            if controllerNeedsNeutral { return }
            setAction("physical:" + name, profile.binding(for: name), down: button?.isPressed == true)
        }
        if profile.dpad == .joystick {
            let directions: [(String, Bool)] = [
                ("↑", pad.dpad.up.isPressed),
                ("↓", pad.dpad.down.isPressed),
                ("←", pad.dpad.left.isPressed),
                ("→", pad.dpad.right.isPressed)
            ]
            var povUp = false, povDown = false, povLeft = false, povRight = false
            for (name, isDown) in directions {
                if controllerNeedsNeutral { return }
                let action = profile.binding(for: name)
                if action.kind != .none {
                    setAction("physical:" + name, action, down: isDown)
                } else {
                    setAction("physical:" + name, action, down: false)
                    switch name {
                    case "↑": povUp = isDown
                    case "↓": povDown = isDown
                    case "←": povLeft = isDown
                    case "→": povRight = isDown
                    default: break
                    }
                }
            }
            let dx = (povRight ? 1 : 0) - (povLeft ? 1 : 0)
            let dy = (povDown ? 1 : 0) - (povUp ? 1 : 0)
            let pov: Int32
            switch (dx, dy) {
            case (0, -1): pov = 0
            case (1, -1): pov = 4500
            case (1, 0): pov = 9000
            case (1, 1): pov = 13500
            case (0, 1): pov = 18000
            case (-1, 1): pov = 22500
            case (-1, 0): pov = 27000
            case (-1, -1): pov = 31500
            default: pov = -1
            }
            setJoyPov(pov)
        } else {
            setJoyPov(-1)
            if profile.dpad == .arrows {
                let direction = point(pad.dpad)
                let threshold = profile.deadZone
                let directions: [(String, CGFloat)] = [
                    ("↑", -direction.y), ("↓", direction.y),
                    ("←", -direction.x), ("→", direction.x)
                ]
                for (name, value) in directions {
                    if controllerNeedsNeutral { return }
                    setAction("physical:" + name, profile.binding(for: name),
                              down: value > 0.4 && value >= threshold)
                }
            } else {
                setStick("physical:dpad", profile.dpad, point(pad.dpad), axisIndex: 0)
            }
        }
        setStick("physical:left", profile.stick, point(pad.leftThumbstick), axisIndex: 0)
        setStick("physical:right", profile.rightStick, point(pad.rightThumbstick), axisIndex: 2)
    }

    private func point(_ direction: GCControllerDirectionPad) -> CGPoint {
        CGPoint(x: CGFloat(direction.xAxis.value), y: -CGFloat(direction.yAxis.value))
    }

    private func release(prefix: String) {
        for source in sources.keys.filter({ $0.hasPrefix(prefix) }) { update(source, []) }
        pressed = pressed.filter { !$0.hasPrefix(prefix) }
        latched = latched.filter { !$0.key.hasPrefix(prefix) }
        sticks = sticks.filter { !$0.key.hasPrefix(prefix) }
    }

    private func setJoyPov(_ pov: Int32) {
        guard joyPov != pov else { return }
        joyPov = pov
        ome_input_joy_pov(pov)
    }

    @objc private func handleResignActive() {
        releaseAllInputs()
        HubScreenAwake.handleBackground()
    }

    @objc private func handleBecomeActive() {
        HubScreenAwake.handleForeground(inGame: running)
    }

    @objc private func releaseAllInputs() {
        controllerNeedsNeutral = true
        stopRumble()
        if let pending = pendingRightClickWorkItem {
            pending.cancel()
            pendingRightClickWorkItem = nil
            let (x, y) = cursorPixels()
            ome_input_mouse_button(1, 0, x, y)
        }
        release(prefix: "")
        for axis in joy.keys { ome_input_joy_axis(axis, 0) }
        joy.removeAll()
        setJoyPov(-1)
        cursorVisible = false
        cursor.isHidden = true
    }

    func finish() {
        running = false
        NotificationCenter.default.removeObserver(self)
        HubScreenAwake.endGame()
        releaseAllInputs()
        host?.dismiss(animated: false)
        removeFromSuperview()
    }

    @objc private func openMenu() {
        guard !inMovie, let host, host.presentedViewController == nil else { return }
        releaseAllInputs()
        ome_input_cancel_touch()
        let view = RuntimeGameMenu(game: game, runtime: self, skipEnabled: skipEnabled, touchEnabled: profile.touchEnabled)
            .environment(\.locale, language.locale)
        let sheet = UIHostingController(rootView: view)
        host.present(sheet, animated: true)
    }

    func editedProfile() { rebuild() }

    func toggleTouchControls() {
        profile.touchEnabled.toggle()
        GamepadProfiles.save(profile, for: GamepadProfiles.hasOverride(game.id) ? game.id : nil)
        rebuild()
    }

    func dismissMenu(_ completion: (() -> Void)? = nil) {
        host?.dismiss(animated: true, completion: completion)
    }

    func rightClick() {
        pendingRightClickWorkItem?.cancel()
        pendingRightClickWorkItem = nil
        let (x, y) = cursorPixels()
        ome_input_pointer_move(x, y)
        ome_input_mouse_button(1, 1, x, y)
        let work = DispatchWorkItem { [weak self] in
            guard let self else { return }
            self.pendingRightClickWorkItem = nil
            guard self.running else { return }
            ome_input_mouse_button(1, 0, x, y)
        }
        pendingRightClickWorkItem = work
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.055, execute: work)
    }

    func screenshot() {
        let saved = (try? saveScreenshot()) ?? false
        UIAccessibility.post(notification: .announcement, argument: HubLanguage.text(
            saved ? "Screenshot saved in Files" : "Could not save screenshot"
        ))
    }

    private func saveScreenshot() throws -> Bool {
        let files = FileManager.default
        guard let location = files.urls(for: .documentDirectory, in: .userDomainMask).first else { return false }
        let documents = location.resolvingSymlinksInPath()
        let folder = try LibraryStorage.checkedDirectory(
            documents.appendingPathComponent("Screenshots", isDirectory: true), under: documents
        )
        try files.createDirectory(at: folder, withIntermediateDirectories: true)
        let output = folder.appendingPathComponent("EushullyHub-\(UUID().uuidString).bmp")
        return eushully_ios_screenshot(output.path) == 0
    }

    private func rumble() {
        guard profile.rumbleEnabled == true, let device = controller?.haptics else { return }
        do {
            if haptics == nil { haptics = device.createEngine(withLocality: .default) }
            guard let haptics else { return }
            let event = CHHapticEvent(eventType: .hapticTransient, parameters: [
                CHHapticEventParameter(parameterID: .hapticIntensity, value: 0.4),
                CHHapticEventParameter(parameterID: .hapticSharpness, value: 0.4)
            ], relativeTime: 0)
            let pattern = try CHHapticPattern(events: [event], parameters: [])
            try haptics.start()
            try haptics.makePlayer(with: pattern).start(atTime: CHHapticTimeImmediate)
        } catch {
            stopRumble()
        }
    }

    private func stopRumble() {
        haptics?.stop(completionHandler: nil)
        haptics = nil
    }

    func toggleSkip() {
        skipEnabled.toggle()
        update("menu:skip", skipEnabled ? [.key(17)] : [])
    }

    func restoreSkip() {
        if skipEnabled { update("menu:skip", [.key(17)]) }
    }
}

private final class PadTouchControl: UIControl {
    let spec: PadControl
    private let changed: (CGPoint?) -> Void

    init(spec: PadControl, displayTitle: String, opacity: Double, changed: @escaping (CGPoint?) -> Void) {
        self.spec = spec
        self.changed = changed
        super.init(frame: .zero)
        backgroundColor = UIColor.black.withAlphaComponent(spec.opacity * opacity)
        let label = UILabel(frame: bounds)
        label.text = displayTitle
        label.font = .boldSystemFont(ofSize: 14)
        label.textColor = .white
        label.textAlignment = .center
        label.autoresizingMask = [.flexibleWidth, .flexibleHeight]
        label.isUserInteractionEnabled = false
        addSubview(label)
        isAccessibilityElement = true
        accessibilityLabel = displayTitle
        accessibilityTraits = .button
    }

    required init?(coder: NSCoder) { nil }

    override func beginTracking(_ touch: UITouch, with event: UIEvent?) -> Bool {
        changed(point(touch))
        return true
    }

    override func continueTracking(_ touch: UITouch, with event: UIEvent?) -> Bool {
        changed(point(touch))
        return true
    }

    override func endTracking(_ touch: UITouch?, with event: UIEvent?) { changed(nil) }
    override func cancelTracking(with event: UIEvent?) { changed(nil) }

    private func point(_ touch: UITouch) -> CGPoint {
        let point = touch.location(in: self)
        return CGPoint(x: max(-1, min(1, (point.x - bounds.midX) / max(1, bounds.midX))),
                       y: max(-1, min(1, (point.y - bounds.midY) / max(1, bounds.midY))))
    }
}
