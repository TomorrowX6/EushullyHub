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

struct PadControl: Codable, Identifiable, Equatable {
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

struct GamepadProfile: Codable, Equatable {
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
    var virtualSwapFaceButtons = false
    var snapToGrid = false
    var rumbleEnabled: Bool?
    var controls = GamepadProfile.visualNovel
    var bindings = GamepadProfile.defaultBindings

    private enum CodingKeys: String, CodingKey {
        case touchEnabled, controllerEnabled, opacity, scale, cursorSpeed, deadZone
        case stick, rightStick, dpad, swapFaceButtons, virtualSwapFaceButtons, snapToGrid
        case rumbleEnabled, controls, bindings
    }

    init() {}

    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: CodingKeys.self)
        touchEnabled = try c.decodeIfPresent(Bool.self, forKey: .touchEnabled) ?? true
        controllerEnabled = try c.decodeIfPresent(Bool.self, forKey: .controllerEnabled) ?? true
        opacity = try c.decodeIfPresent(Double.self, forKey: .opacity) ?? 0.85
        scale = try c.decodeIfPresent(Double.self, forKey: .scale) ?? 1.0
        cursorSpeed = try c.decodeIfPresent(Double.self, forKey: .cursorSpeed) ?? 1.0
        deadZone = try c.decodeIfPresent(Double.self, forKey: .deadZone) ?? 0.18
        stick = try c.decodeIfPresent(PadAxisMode.self, forKey: .stick) ?? .cursor
        rightStick = try c.decodeIfPresent(PadAxisMode.self, forKey: .rightStick) ?? .wheel
        dpad = try c.decodeIfPresent(PadAxisMode.self, forKey: .dpad) ?? .arrows
        swapFaceButtons = try c.decodeIfPresent(Bool.self, forKey: .swapFaceButtons) ?? false
        virtualSwapFaceButtons = try c.decodeIfPresent(Bool.self, forKey: .virtualSwapFaceButtons) ?? false
        snapToGrid = try c.decodeIfPresent(Bool.self, forKey: .snapToGrid) ?? false
        rumbleEnabled = try c.decodeIfPresent(Bool.self, forKey: .rumbleEnabled)
        controls = try c.decodeIfPresent([PadControl].self, forKey: .controls) ?? GamepadProfile.visualNovel
        bindings = try c.decodeIfPresent([String: PadAction].self, forKey: .bindings) ?? GamepadProfile.defaultBindings
    }

    static let slots = ["A", "B", "X", "Y", "L1", "R1", "L2", "R2", "L3", "R3", "Menu", "Options", "↑", "↓", "←", "→"]
    private static let arrowKeys: [String: Int32] = ["↑": 38, "↓": 40, "←": 37, "→": 39]
    private static let swappedFaceMap: [String: String] = ["A": "B", "B": "A", "X": "Y", "Y": "X"]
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

    func effectiveTitle(for control: PadControl) -> String {
        guard virtualSwapFaceButtons, control.axis == nil,
              let swapped = Self.swappedFaceMap[control.title.uppercased()] else {
            return control.title
        }
        return swapped
    }

    func effectiveAction(for control: PadControl) -> PadAction {
        guard virtualSwapFaceButtons, control.axis == nil,
              let swapped = Self.swappedFaceMap[control.title.uppercased()],
              let partner = controls.first(where: { $0.axis == nil && $0.title.uppercased() == swapped }) else {
            return control.action
        }
        return partner.action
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

    static var gamepadPreset: [PadControl] {
        [
            PadControl(title: "Esc", x: 0.92, y: 0.20, action: .key(27)),
            PadControl(title: "Ctrl", x: 0.84, y: 0.20, action: .skip),
            PadControl(title: "A", x: 0.87, y: 0.86, action: .click(1)),
            PadControl(title: "B", x: 0.94, y: 0.72, action: .click(2)),
            PadControl(title: "X", x: 0.80, y: 0.72, action: .key(32)),
            PadControl(title: "Y", x: 0.87, y: 0.58, action: .key(13)),
            PadControl(title: "＋", x: 0.13, y: 0.76, scale: 1.6, shape: .square, axis: .arrows)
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
    let gameID: String?
    var onSave: (() -> Void)? = nil

    var body: some View {
        GamepadEditorView(gameID: gameID, onSave: onSave)
    }
}
#endif
