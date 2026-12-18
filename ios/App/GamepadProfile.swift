import Foundation
#if os(iOS)
import SwiftUI
#endif

struct PadAction: Codable, Hashable {
    enum Kind: String, Codable, CaseIterable {
        case none, key, combination, mouse, wheel, joyButton, skip, menu, toggleTouch, toggleCursor, screenshot
    }
    var kind: Kind = .none
    var code: Int32 = 0
    var modifier: Int32 = 17
    var toggle = false

    static func key(_ code: Int32) -> Self { Self(kind: .key, code: code) }
    static func click(_ code: Int32) -> Self { Self(kind: .mouse, code: code) }
    static let skip = Self(kind: .skip)

    private var hasInvalidJoystickCode: Bool { kind == .joyButton && !(0...31).contains(code) }

    var restored: Self {
        if hasInvalidJoystickCode { return Self() }
        var action = self
        switch action.kind {
        case .mouse:
            if action.code != 1 && action.code != 2 { action.code = 1 }
        case .wheel:
            if action.code != 1 && action.code != -1 { action.code = 1 }
        default:
            break
        }
        return action
    }

    func selecting(_ kind: Kind) -> Self {
        var action = self
        action.kind = kind
        switch kind {
        case .key, .combination:
            if !(0...255).contains(action.code) { action.code = 0 }
        case .joyButton:
            if action.hasInvalidJoystickCode { action.code = 0 }
        case .mouse:
            if action.code != 1 && action.code != 2 { action.code = 1 }
        case .wheel:
            if action.code != 1 && action.code != -1 { action.code = 1 }
        default:
            break
        }
        return action
    }
}

enum PadAxisMode: String, Codable, CaseIterable {
    case none, cursor, arrows, wasd, wheel, joystick
}

struct PadControl: Codable, Identifiable {
    enum Shape: String, Codable, CaseIterable { case round, square, pill }
    var id = UUID()
    var title: String
    var x: Double
    var y: Double
    var scale = 1.0
    var opacity = 0.72
    var visible = true
    var shape = Shape.round
    var action = PadAction()
    var axis: PadAxisMode?
}

struct GamepadProfile: Codable {
    var touchEnabled = true
    var controllerEnabled = true
    var opacity = 0.85
    var scale = 1.0
    var cursorSpeed = 1.0
    var deadZone = 0.18
    var stick = PadAxisMode.cursor
    var rightStick = PadAxisMode.wheel
    var dpad = PadAxisMode.arrows
    var swapFaceButtons = false
    var rumbleEnabled: Bool?
    var controls = GamepadProfile.visualNovel
    var bindings = GamepadProfile.defaultBindings

    static let slots = ["A", "B", "X", "Y", "L1", "R1", "L2", "R2", "L3", "R3", "Menu", "Options", "↑", "↓", "←", "→"]
    private static let arrowKeys: [String: Int32] = ["↑": 38, "↓": 40, "←": 37, "→": 39]
    static let defaultBindings: [String: PadAction] = [
        "A": .click(1), "B": .click(2), "X": .key(32), "Y": .key(13),
        "L1": PadAction(kind: .wheel, code: 1), "R1": PadAction(kind: .wheel, code: -1),
        "L2": .key(27), "R2": PadAction(kind: .skip, toggle: true),
        "L3": .key(16), "R3": PadAction(kind: .screenshot),
        "Menu": PadAction(kind: .menu), "Options": PadAction(kind: .toggleCursor)
    ]

    func binding(for slot: String) -> PadAction {
        if let action = bindings[slot] { return action }
        if dpad == .arrows, let key = Self.arrowKeys[slot] { return .key(key) }
        return PadAction()
    }

    static var visualNovel: [PadControl] {
        [
            PadControl(title: "Esc", x: 0.92, y: 0.22, action: .key(27)),
            PadControl(title: "Ctrl", x: 0.84, y: 0.22, action: .skip),
            PadControl(title: "L", x: 0.87, y: 0.78, action: .click(1)),
            PadControl(title: "R", x: 0.94, y: 0.67, action: .click(2)),
            PadControl(title: "＋", x: 0.13, y: 0.78, scale: 1.5, axis: .cursor)
        ]
    }

    static var rpg: [PadControl] {
        [
            PadControl(title: "Esc", x: 0.92, y: 0.22, action: .key(27)),
            PadControl(title: "Ctrl", x: 0.84, y: 0.22, action: .skip),
            PadControl(title: "A", x: 0.89, y: 0.82, action: .key(13)),
            PadControl(title: "B", x: 0.94, y: 0.65, action: .key(27)),
            PadControl(title: "＋", x: 0.13, y: 0.78, scale: 1.6, shape: .square, axis: .arrows)
        ]
    }
}

enum GamepadProfiles {
    private static func key(_ game: String?) -> String {
        "hub.gamepad." + (game.map { Data($0.utf8).base64EncodedString() } ?? "global")
    }

    static func hasOverride(_ game: String) -> Bool { UserDefaults.standard.data(forKey: key(game)) != nil }

    static func load(_ game: String?) -> GamepadProfile {
        if let data = UserDefaults.standard.data(forKey: key(game)),
           var profile = try? JSONDecoder().decode(GamepadProfile.self, from: data) {
            profile.bindings = profile.bindings.mapValues(\.restored)
            for index in profile.controls.indices {
                profile.controls[index].action = profile.controls[index].action.restored
            }
            return profile
        }
        return game == nil ? GamepadProfile() : load(nil)
    }

    static func save(_ profile: GamepadProfile, for game: String?) {
        if let data = try? JSONEncoder().encode(profile) {
            UserDefaults.standard.set(data, forKey: key(game))
        }
    }

    static func reset(_ game: String?) { UserDefaults.standard.removeObject(forKey: key(game)) }
}

#if os(iOS)
struct GamepadSettingsView: View {
    @Environment(\.hubThemeRevision) private var themeRevision
    let gameID: String?
    var onSave: (() -> Void)? = nil
    @State private var profile = GamepadProfile()
    @State private var usesOverride = false
    @State private var loaded = false
    @State private var selected: UUID?

    var body: some View {
        let _ = themeRevision
        Form {
            if let gameID {
                Toggle("Use per-game profile", isOn: $usesOverride)
                    .onChange(of: usesOverride) { enabled in
                        if enabled {
                            GamepadProfiles.save(profile, for: gameID)
                        } else {
                            selected = nil
                            GamepadProfiles.reset(gameID)
                            profile = GamepadProfiles.load(nil)
                        }
                        onSave?()
                    }
            }
            configuration.disabled(gameID != nil && !usesOverride)
        }
        .navigationTitle("Gamepad and touch controls")
        .onAppear {
            guard !loaded else { return }
            loaded = true
            profile = GamepadProfiles.load(gameID)
            usesOverride = gameID.map(GamepadProfiles.hasOverride) ?? false
        }
    }

    private var configuration: some View {
        Group {
            Section("Touch layout") {
                Toggle("Show virtual controls", isOn: $profile.touchEnabled)
                Slider(value: $profile.opacity, in: 0.15...1) { Text("Opacity") }
                Slider(value: $profile.scale, in: 0.5...1.5) { Text("Size") }
                Menu("Layout presets") {
                    Button("Visual novel") {
                        selected = nil
                        profile.controls = GamepadProfile.visualNovel
                    }
                    Button("RPG") {
                        selected = nil
                        profile.controls = GamepadProfile.rpg
                    }
                    Button("Empty layout") {
                        selected = nil
                        profile.controls = []
                    }
                }
                preview
                Button("Add button") {
                    let button = PadControl(title: "A", x: 0.5, y: 0.5, action: .key(13))
                    profile.controls.append(button)
                    selected = button.id
                }
                Button("Add directional control") {
                    let button = PadControl(title: "＋", x: 0.5, y: 0.65, axis: .arrows)
                    profile.controls.append(button)
                    selected = button.id
                }
                if let id = selected, let control = profile.controls.first(where: { $0.id == id }) {
                    controlEditor(controlBinding(for: id, fallback: control))
                    Button("Remove control", role: .destructive) {
                        selected = nil
                        profile.controls.removeAll { $0.id == id }
                    }
                }
            }
            Section("Physical controller") {
                Toggle("Enable controller", isOn: $profile.controllerEnabled)
                Toggle("Swap A/B and X/Y", isOn: $profile.swapFaceButtons)
                Toggle("Controller rumble", isOn: Binding(
                    get: { profile.rumbleEnabled ?? false },
                    set: { profile.rumbleEnabled = $0 }
                ))
                Picker("Left stick", selection: $profile.stick) {
                    ForEach(PadAxisMode.allCases, id: \.self) { Text(axisTitle($0)).tag($0) }
                }
                Picker("Right stick", selection: $profile.rightStick) {
                    ForEach(PadAxisMode.allCases, id: \.self) { Text(axisTitle($0)).tag($0) }
                }
                Picker("D-pad", selection: $profile.dpad) {
                    ForEach(PadAxisMode.allCases, id: \.self) { Text(axisTitle($0)).tag($0) }
                }
                Slider(value: $profile.deadZone, in: 0...0.85) { Text("Dead zone") }
                Slider(value: $profile.cursorSpeed, in: 0.2...3) { Text("Cursor speed") }
                ForEach(GamepadProfile.slots, id: \.self) { slot in
                    NavigationLink(slot) {
                        Form {
                            ActionEditor(action: Binding(
                                get: { profile.binding(for: slot) },
                                set: { profile.bindings[slot] = $0 }
                            ))
                        }.navigationTitle(slot)
                    }
                }
            }
            Section {
                Button("Save profile") {
                    GamepadProfiles.save(profile, for: gameID)
                    onSave?()
                }
                Button("Reset profile", role: .destructive) {
                    selected = nil
                    GamepadProfiles.reset(gameID)
                    profile = GamepadProfiles.load(gameID)
                    if gameID != nil { usesOverride = false }
                    onSave?()
                }
            }
        }
    }

    private var preview: some View {
        GeometryReader { geometry in
            ZStack(alignment: .topLeading) {
                RoundedRectangle(cornerRadius: 16).fill(HubTheme.background)
                ForEach($profile.controls) { $control in
                    Text(control.title).font(.caption.bold())
                        .frame(width: 35 * control.scale, height: 35 * control.scale)
                        .background(HubTheme.primary.opacity(control.opacity), in: RoundedRectangle(
                            cornerRadius: control.shape == .square ? 5 : 18))
                        .foregroundColor(HubTheme.onPrimary)
                        .overlay {
                            if selected == control.id { RoundedRectangle(cornerRadius: 10).stroke(HubTheme.text, lineWidth: 2) }
                        }
                        .position(x: control.x * geometry.size.width, y: control.y * geometry.size.height)
                        .onTapGesture { selected = control.id }
                        .gesture(DragGesture(minimumDistance: 2, coordinateSpace: .named("layout")).onChanged { event in
                            selected = control.id
                            control.x = max(0.05, min(0.95, event.location.x / max(1, geometry.size.width)))
                            control.y = max(0.08, min(0.92, event.location.y / max(1, geometry.size.height)))
                        })
                }
            }.coordinateSpace(name: "layout")
        }.frame(height: 180)
    }

    private func controlBinding(for id: UUID, fallback: PadControl) -> Binding<PadControl> {
        Binding(
            get: { profile.controls.first(where: { $0.id == id }) ?? fallback },
            set: { updated in
                guard let index = profile.controls.firstIndex(where: { $0.id == id }) else { return }
                profile.controls[index] = updated
            }
        )
    }

    @ViewBuilder private func controlEditor(_ control: Binding<PadControl>) -> some View {
        TextField("Button label", text: control.title)
        Toggle("Visible", isOn: control.visible)
        Slider(value: control.scale, in: 0.5...2.0) { Text("Size") }
        Slider(value: control.opacity, in: 0.15...1) { Text("Opacity") }
        Picker("Shape", selection: control.shape) {
            Text("Round").tag(PadControl.Shape.round)
            Text("Square").tag(PadControl.Shape.square)
            Text("Pill").tag(PadControl.Shape.pill)
        }
        if control.wrappedValue.axis != nil {
            Picker("Movement", selection: control.axis) {
                ForEach(PadAxisMode.allCases, id: \.self) { Text(axisTitle($0)).tag(Optional($0)) }
            }
        } else {
            ActionEditor(action: control.action)
        }
    }
}

private func axisTitle(_ mode: PadAxisMode) -> LocalizedStringKey {
    switch mode {
    case .none: return "None"
    case .cursor: return "Mouse cursor"
    case .arrows: return "Arrow keys"
    case .wasd: return "WASD"
    case .wheel: return "Scroll"
    case .joystick: return "Joystick"
    }
}

private struct ActionEditor: View {
    @Binding var action: PadAction

    private var actionKind: Binding<PadAction.Kind> {
        Binding(get: { action.kind }, set: { action = action.selecting($0) })
    }

    var body: some View {
        Picker("Action", selection: actionKind) {
            Text("None").tag(PadAction.Kind.none)
            Text("Key").tag(PadAction.Kind.key)
            Text("Key combination").tag(PadAction.Kind.combination)
            Text("Mouse button").tag(PadAction.Kind.mouse)
            Text("Scroll").tag(PadAction.Kind.wheel)
            Text("Gamepad button").tag(PadAction.Kind.joyButton)
            Text("Ctrl skip").tag(PadAction.Kind.skip)
            Text("Game menu").tag(PadAction.Kind.menu)
            Text("Toggle touch controls").tag(PadAction.Kind.toggleTouch)
            Text("Toggle cursor").tag(PadAction.Kind.toggleCursor)
            Text("Screenshot").tag(PadAction.Kind.screenshot)
        }
        switch action.kind {
        case .key, .combination:
            Stepper(value: $action.code, in: 0...255) { Text("Code") + Text(" \(action.code)") }
            if action.kind == .combination {
                Stepper(value: $action.modifier, in: 0...255) { Text("Modifier key code") + Text(" \(action.modifier)") }
            }
        case .joyButton:
            Stepper(value: $action.code, in: 0...31) { Text("Code") + Text(" \(action.code)") }
        case .mouse:
            Picker("Mouse button", selection: $action.code) {
                Text("Left").tag(Int32(1))
                Text("Right").tag(Int32(2))
            }
        case .wheel:
            Picker("Scroll", selection: $action.code) {
                Text("Up").tag(Int32(1))
                Text("Down").tag(Int32(-1))
            }
        case .none, .skip, .menu, .toggleTouch, .toggleCursor, .screenshot: EmptyView()
        }
        if [.key, .combination, .mouse, .joyButton, .skip].contains(action.kind) {
            Toggle("Latch on press", isOn: $action.toggle)
        }
    }
}
#endif
