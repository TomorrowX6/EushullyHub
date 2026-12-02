import SwiftUI

struct ModifierPreset: Decodable, Identifiable {
    let labelZh: String
    let labelJa: String
    let labelEn: String
    let address: Int32
    let scale: Int
    let quickValues: [Int64]

    var id: Int32 { address }
    var displayAddress: String { "0x" + String(address, radix: 16, uppercase: true) }

    func label(_ locale: Locale) -> String {
        switch locale.languageCode {
        case "zh": return labelZh
        case "ja": return labelJa
        default: return labelEn
        }
    }
}

enum GameOptions {
    static func speedKey(_ game: String) -> String { "hub.game.speed." + game }
    static func encodingKey(_ game: String) -> String { "hub.game.encoding." + game }

    static func speed(_ game: String) -> Double {
        let stored = UserDefaults.standard.object(forKey: speedKey(game)) as? Double
        let global = UserDefaults.standard.object(forKey: "speed") as? Double
        return max(0.5, min(8, stored ?? global ?? 1))
    }

    static func encoding(_ game: String) -> Int {
        let stored = UserDefaults.standard.object(forKey: encodingKey(game)) as? Int
        return stored ?? UserDefaults.standard.integer(forKey: "codepage")
    }
}

struct GameModifierView: View {
    @Environment(\.locale) private var locale
    let game: InstalledGame
    var live = false
    @State private var speed = 1.0
    @State private var encoding = 0
    @State private var address = ""
    @State private var input = ""
    @State private var values: [Int32: Int64] = [:]
    @State private var busy = false
    @State private var failed = false

    private var presets: [ModifierPreset] { game.catalog?.modifierPresets ?? [] }

    var body: some View {
        Form {
            Section("Game speed") {
                Text(speed.formatted(.number.precision(.fractionLength(0...2))) + "×")
                Slider(value: Binding(get: { speed }, set: { value in
                    guard value != speed else { return }
                    speed = value
                    UserDefaults.standard.set(value, forKey: GameOptions.speedKey(game.id))
                    if live { ome_set_speed(Float(value)) }
                }), in: 0.5...8, step: 0.05)
            }
            if !live {
                Picker("Text encoding", selection: Binding(get: { encoding }, set: { value in
                    guard value != encoding else { return }
                    encoding = value
                    UserDefaults.standard.set(value, forKey: GameOptions.encodingKey(game.id))
                })) {
                    Text("Automatic").tag(0)
                    Text("Japanese (CP932)").tag(932)
                    Text("Simplified Chinese (CP936)").tag(936)
                }
                Text("Open the game menu while playing to read or change values.")
                    .foregroundColor(.secondary)
            }
            if !presets.isEmpty {
                Section("Modifier presets") {
                    ForEach(presets) { preset in
                        VStack(alignment: .leading, spacing: 6) {
                            Text(preset.label(locale))
                            Text(preset.displayAddress + (values[preset.address].map { " = \($0)" } ?? ""))
                                .font(.caption.monospaced()).foregroundColor(.secondary)
                            if live {
                                ScrollView(.horizontal, showsIndicators: false) {
                                    HStack {
                                        Button("Read") { access(preset.address) { values[preset.address] = $0 } }
                                        ForEach(preset.quickValues, id: \.self) { value in
                                            Button(value.formatted()) {
                                                access(preset.address, write: value) { values[preset.address] = $0 }
                                            }
                                        }
                                    }.buttonStyle(.bordered)
                                }
                            } else {
                                Text(preset.quickValues.map { $0.formatted() }.joined(separator: " · "))
                                    .foregroundColor(.secondary)
                            }
                        }
                    }
                }
            }
            if live {
                Section("Custom global variable") {
                    TextField("Address (hex or decimal)", text: $address).autocapitalization(.none)
                    TextField("Value (integer)", text: $input).keyboardType(.numbersAndPunctuation)
                    HStack {
                        Button("Read") {
                            guard let parsed = parsedAddress else { failed = true; return }
                            access(parsed) { input = String($0); values[parsed] = $0 }
                        }
                        Button("Write") {
                            guard let parsed = parsedAddress,
                                  let value = Int64(input.trimmingCharacters(in: .whitespacesAndNewlines))
                            else { failed = true; return }
                            access(parsed, write: value) { values[parsed] = $0 }
                        }
                    }.buttonStyle(.bordered)
                }
            }
        }
        .disabled(busy)
        .navigationTitle("Modifier")
        .onAppear {
            speed = GameOptions.speed(game.id)
            encoding = GameOptions.encoding(game.id)
        }
        .alert("Operation failed", isPresented: $failed) { Button("OK", role: .cancel) {} }
    }

    private var parsedAddress: Int32? {
        let clean = address.trimmingCharacters(in: .whitespacesAndNewlines)
        return clean.lowercased().hasPrefix("0x") ? Int32(clean.dropFirst(2), radix: 16) : Int32(clean)
    }

    private func access(_ address: Int32, write: Int64? = nil, result: @escaping (Int64) -> Void) {
        guard !busy else { return }
        busy = true
        let presetAddresses = write != nil ? presets.map(\.address) : []
        Task { @MainActor in
            let outcome = await Task.detached(priority: .userInitiated) { () -> (Int64, [Int32: Int64])? in
                if let write {
                    guard ome_write_global_int(address, write) == 0 else { return nil }
                    var refreshed: [Int32: Int64] = [:]
                    for presetAddress in presetAddresses {
                        var current: Int64 = 0
                        if ome_read_global_int(presetAddress, &current) == 0 {
                            refreshed[presetAddress] = current
                        }
                    }
                    var readBack: Int64 = write
                    if let cached = refreshed[address] {
                        readBack = cached
                    } else if ome_read_global_int(address, &readBack) != 0 {
                        readBack = write
                    }
                    return (readBack, refreshed)
                }
                var value: Int64 = 0
                return ome_read_global_int(address, &value) == 0 ? (value, [:]) : nil
            }.value
            busy = false
            if let (value, refreshed) = outcome {
                for (presetAddress, current) in refreshed {
                    values[presetAddress] = current
                }
                result(value)
            } else {
                failed = true
            }
        }
    }
}

struct RuntimeGameMenu: View {
    let game: InstalledGame
    let runtime: RuntimeGamepad
    let skipEnabled: Bool
    let touchEnabled: Bool

    var body: some View {
        NavigationView {
            Form {
                Section {
                    NavigationLink {
                        GameModifierView(game: game, live: true)
                    } label: { Label("Modifier", systemImage: "slider.horizontal.3") }
                    NavigationLink {
                        GamepadSettingsView(gameID: game.id) { runtime.editedProfile() }
                    } label: { Label("Gamepad and touch controls", systemImage: "gamecontroller") }
                }
                Section {
                    Button {
                        runtime.dismissMenu { runtime.toggleSkip() }
                    } label: {
                        Label("Ctrl skip", systemImage: skipEnabled ? "checkmark.circle.fill" : "circle")
                    }
                    Button(touchEnabled ? LocalizedStringKey("Hide touch controls") : "Show touch controls") {
                        runtime.dismissMenu { runtime.toggleTouchControls() }
                    }
                    Button("Right click") { runtime.dismissMenu { runtime.rightClick() } }
                    Button("Screenshot") { runtime.dismissMenu { runtime.screenshot() } }
                    Button("Return to title") { runtime.dismissMenu { ome_request_return_to_title() } }
                    Button("Exit game", role: .destructive) { runtime.dismissMenu { eushully_ios_exit_game() } }
                }
            }
            .navigationTitle("Game menu")
            .toolbar { ToolbarItem(placement: .confirmationAction) { Button("Done") { runtime.dismissMenu() } } }
        }
        .navigationViewStyle(.stack)
        .tint(HubTheme.primary)
    }
}
