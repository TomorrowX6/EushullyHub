import Foundation
#if os(iOS)
import SwiftUI

// MARK: - Runtime Audio Mixer (4-Bus Independent User Gain & Mute)

enum HubAudioMixer {
    static let busCount = 4

    static func volumeKey(_ bus: Int) -> String { "hub.audio.bus.\(bus).volume" }
    static func muteKey(_ bus: Int) -> String { "hub.audio.bus.\(bus).muted" }

    static func volume(for bus: Int) -> Float {
        let key = volumeKey(bus)
        guard UserDefaults.standard.object(forKey: key) != nil else { return 1.0 }
        return max(0.0, min(1.0, UserDefaults.standard.float(forKey: key)))
    }

    static func isMuted(for bus: Int) -> Bool {
        UserDefaults.standard.bool(forKey: muteKey(bus))
    }

    static func setVolume(_ value: Float, for bus: Int) {
        let clamped = max(0.0, min(1.0, value))
        UserDefaults.standard.set(clamped, forKey: volumeKey(bus))
        eushully_audio_set_user_bus_volume(Int32(bus), clamped)
    }

    static func setMuted(_ muted: Bool, for bus: Int) {
        UserDefaults.standard.set(muted, forKey: muteKey(bus))
        eushully_audio_set_user_bus_muted(Int32(bus), muted ? 1 : 0)
    }

    static func applyAllToEngine() {
        for bus in 0..<busCount {
            eushully_audio_set_user_bus_volume(Int32(bus), volume(for: bus))
            eushully_audio_set_user_bus_muted(Int32(bus), isMuted(for: bus) ? 1 : 0)
        }
    }

    static func resetAll() {
        for bus in 0..<busCount {
            setVolume(1.0, for: bus)
            setMuted(false, for: bus)
        }
    }
}

struct RuntimeAudioMixerSection: View {
    @State private var volumes: [Float] = (0..<HubAudioMixer.busCount).map { HubAudioMixer.volume(for: $0) }
    @State private var muted: [Bool] = (0..<HubAudioMixer.busCount).map { HubAudioMixer.isMuted(for: $0) }

    private static let busTitles: [LocalizedStringKey] = [
        "Master", "BGM", "SE", "Voice"
    ]

    var body: some View {
        Section("Audio mixer") {
            ForEach(0..<HubAudioMixer.busCount, id: \.self) { bus in
                VStack(alignment: .leading, spacing: 6) {
                    HStack {
                        Text(Self.busTitles[bus])
                            .font(.subheadline.weight(.medium))
                        Spacer()
                        Text(muted[bus] ? HubLanguage.text("Muted") : "\(Int((volumes[bus] * 100).rounded()))%")
                            .font(.caption.monospacedDigit())
                            .foregroundColor(muted[bus] ? .red : HubTheme.secondary)
                        Button {
                            muted[bus].toggle()
                            HubAudioMixer.setMuted(muted[bus], for: bus)
                        } label: {
                            Image(systemName: muted[bus] ? "speaker.slash.fill" : "speaker.wave.2.fill")
                                .foregroundColor(muted[bus] ? .red : HubTheme.primary)
                                .frame(width: 28, height: 28)
                        }
                        .buttonStyle(.borderless)
                        .accessibilityLabel(muted[bus] ? Text("Unmute") : Text("Mute"))
                    }
                    Slider(
                        value: Binding(
                            get: { Double(volumes[bus]) },
                            set: { newVal in
                                let f = Float(newVal)
                                volumes[bus] = f
                                HubAudioMixer.setVolume(f, for: bus)
                            }
                        ),
                        in: 0...1,
                        step: 0.05
                    )
                    .disabled(muted[bus])
                }
                .padding(.vertical, 2)
            }
            Button("Reset mixer") {
                HubAudioMixer.resetAll()
                volumes = [1.0, 1.0, 1.0, 1.0]
                muted = [false, false, false, false]
            }
            .font(.footnote)
        }
    }
}

// MARK: - Visual Drag-and-Drop Gamepad Editor (ABXY/BAYX + Presets + Snap)

struct GamepadEditorView: View {
    @Environment(\.hubThemeRevision) private var themeRevision
    let gameID: String?
    var onSave: (() -> Void)? = nil

    @State private var profile = GamepadProfile()
    @State private var usesOverride = false
    @State private var loaded = false
    @State private var selectedID: UUID?
    @State private var isDragging = false
    @State private var deletedControl: (control: PadControl, index: Int)?
    @State private var showingResetConfirm = false
    @State private var showingTouchGuide = false

    var body: some View {
        let _ = themeRevision
        Form {
            if let gameID {
                Section {
                    Toggle("Use per-game profile", isOn: $usesOverride)
                        .onChange(of: usesOverride) { enabled in
                            deletedControl = nil
                            if enabled {
                                GamepadProfiles.save(profile, for: gameID)
                            } else {
                                selectedID = nil
                                GamepadProfiles.reset(gameID)
                                profile = GamepadProfiles.load(nil)
                            }
                            onSave?()
                        }
                }.listRowBackground(HubTheme.surface)
            }

            configuration.disabled(gameID != nil && !usesOverride)
        }
        .listStyle(.insetGrouped).modifier(HubListStyle())
        .navigationTitle("Gamepad and touch controls")
        .navigationBarTitleDisplayMode(.inline)
        .toolbar {
            ToolbarItem(placement: .navigationBarTrailing) {
                Button { showingTouchGuide = true } label: {
                    Image(systemName: "questionmark.circle")
                        .accessibilityLabel("Touch controls guide")
                }
            }
        }
        .safeAreaInset(edge: .bottom) {
            if let deleted = deletedControl {
                HStack {
                    Text("Control removed")
                    Spacer()
                    Button("Undo") {
                        let insertIndex = min(deleted.index, profile.controls.count)
                        profile.controls.insert(deleted.control, at: insertIndex)
                        selectedID = deleted.control.id
                        deletedControl = nil
                        persist()
                    }
                    .font(.headline)
                }
                .padding(.horizontal, 20)
                .padding(.vertical, 12)
                .background(HubTheme.surface)
            }
        }
        .onAppear {
            guard !loaded else { return }
            profile = GamepadProfiles.load(gameID)
            usesOverride = gameID.map(GamepadProfiles.hasOverride) ?? false
            DispatchQueue.main.async { loaded = true }
        }
        .onChange(of: profile) { _ in
            guard loaded, !isDragging else { return }
            persist()
        }
        .confirmationDialog("Reset profile", isPresented: $showingResetConfirm, titleVisibility: .visible) {
            Button("Reset profile", role: .destructive) {
                selectedID = nil
                deletedControl = nil
                GamepadProfiles.reset(gameID)
                profile = GamepadProfiles.load(gameID)
                if gameID != nil { usesOverride = false }
                onSave?()
            }
            Button("Cancel", role: .cancel) {}
        }
        .sheet(isPresented: $showingTouchGuide) {
            TouchGuideView()
        }
    }

    private func persist() {
        if let gameID {
            guard usesOverride else { return }
            GamepadProfiles.save(profile, for: gameID)
        } else {
            GamepadProfiles.save(profile, for: nil)
        }
        onSave?()
    }

    private var configuration: some View {
        Group {
            Section("Touch layout") {
                Toggle("Show virtual controls", isOn: $profile.touchEnabled)
                Toggle("Virtual BAYX layout (Nintendo)", isOn: Binding(
                    get: { profile.virtualSwapFaceButtons },
                    set: { next in
                        profile.virtualSwapFaceButtons = next
                    }
                ))
                Toggle("Snap to grid", isOn: $profile.snapToGrid)

                VStack(alignment: .leading) {
                    HStack {
                        Text("Opacity")
                        Spacer()
                        Text("\(Int((profile.opacity * 100).rounded()))%").foregroundColor(HubTheme.secondary)
                    }
                    Slider(value: $profile.opacity, in: 0.15...1, step: 0.05)
                }

                VStack(alignment: .leading) {
                    HStack {
                        Text("Size")
                        Spacer()
                        Text(String(format: "%.1f×", profile.scale)).foregroundColor(HubTheme.secondary)
                    }
                    Slider(value: $profile.scale, in: 0.5...1.5, step: 0.05)
                }

                Menu("Layout presets") {
                    Button("Visual novel") {
                        selectedID = nil
                        deletedControl = nil
                        profile.controls = GamepadProfile.visualNovel
                    }
                    Button("RPG") {
                        selectedID = nil
                        deletedControl = nil
                        profile.controls = GamepadProfile.rpg
                    }
                    Button("ABXY / BAYX Gamepad") {
                        selectedID = nil
                        deletedControl = nil
                        profile.controls = GamepadProfile.gamepadPreset
                    }
                    Button("Empty layout") {
                        selectedID = nil
                        deletedControl = nil
                        profile.controls = []
                    }
                }

                layoutPreviewCanvas

                HStack {
                    Button("Add button") {
                        let button = PadControl(title: "A", x: 0.5, y: 0.5, action: .key(13))
                        profile.controls.append(button)
                        selectedID = button.id
                    }
                    Spacer()
                    Button("Add directional control") {
                        let stick = PadControl(title: "＋", x: 0.2, y: 0.72, scale: 1.5, axis: .arrows)
                        profile.controls.append(stick)
                        selectedID = stick.id
                    }
                }
                .buttonStyle(.borderless)

                if let id = selectedID, let index = profile.controls.firstIndex(where: { $0.id == id }) {
                    controlEditor(controlBinding(for: id, fallback: profile.controls[index]))
                    Button("Remove control", role: .destructive) {
                        if let idx = profile.controls.firstIndex(where: { $0.id == id }) {
                            let removed = profile.controls.remove(at: idx)
                            deletedControl = (removed, idx)
                        }
                        selectedID = nil
                    }
                }
            }.listRowBackground(HubTheme.surface)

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
                VStack(alignment: .leading) {
                    HStack {
                        Text("Dead zone")
                        Spacer()
                        Text("\(Int((profile.deadZone * 100).rounded()))%").foregroundColor(HubTheme.secondary)
                    }
                    Slider(value: $profile.deadZone, in: 0...0.85, step: 0.02)
                }
                VStack(alignment: .leading) {
                    HStack {
                        Text("Cursor speed")
                        Spacer()
                        Text(String(format: "%.1f×", profile.cursorSpeed)).foregroundColor(HubTheme.secondary)
                    }
                    Slider(value: $profile.cursorSpeed, in: 0.2...3.0, step: 0.1)
                }
                ForEach(GamepadProfile.slots, id: \.self) { slot in
                    NavigationLink(slot) {
                        Form {
                            GamepadActionEditor(action: Binding(
                                get: { profile.binding(for: slot) },
                                set: { profile.bindings[slot] = $0 }
                            ))
                        }
                        .listStyle(.insetGrouped).modifier(HubListStyle())
                        .navigationTitle(slot)
                    }
                }
            }.listRowBackground(HubTheme.surface)

            Section {
                Button("Save profile") {
                    persist()
                }
                Button("Reset profile", role: .destructive) {
                    showingResetConfirm = true
                }
            }.listRowBackground(HubTheme.surface)
        }
    }

    private var layoutPreviewCanvas: some View {
        GeometryReader { geometry in
            ZStack {
                RoundedRectangle(cornerRadius: 14)
                    .fill(Color.black.opacity(0.86))
                if profile.snapToGrid {
                    Canvas { ctx, size in
                        let stepX = size.width / 20
                        let stepY = size.height / 12
                        var path = Path()
                        for col in 1..<20 {
                            let x = CGFloat(col) * stepX
                            path.move(to: CGPoint(x: x, y: 0))
                            path.addLine(to: CGPoint(x: x, y: size.height))
                        }
                        for row in 1..<12 {
                            let y = CGFloat(row) * stepY
                            path.move(to: CGPoint(x: 0, y: y))
                            path.addLine(to: CGPoint(x: size.width, y: y))
                        }
                        ctx.stroke(path, with: .color(.white.opacity(0.08)), lineWidth: 0.5)
                    }
                    .clipShape(RoundedRectangle(cornerRadius: 14))
                }
                Text("Drag controls to reposition")
                    .font(.caption2)
                    .foregroundColor(.white.opacity(0.42))
                    .allowsHitTesting(false)

                ForEach($profile.controls) { $control in
                    let side = min(58, 28 * control.scale * profile.scale)
                    let width = control.shape == .pill ? side * 1.5 : side
                    let isSelected = selectedID == control.id
                    let displayTitle = profile.effectiveTitle(for: control)
                    ZStack {
                        RoundedRectangle(cornerRadius: control.shape == .square ? 6 : side / 2)
                            .fill(isSelected
                                  ? HubTheme.primary.opacity(0.88)
                                  : Color.white.opacity(max(0.14, 0.28 * control.opacity * profile.opacity)))
                            .overlay(
                                RoundedRectangle(cornerRadius: control.shape == .square ? 6 : side / 2)
                                    .stroke(isSelected ? Color.white : Color.white.opacity(0.55),
                                            lineWidth: isSelected ? 2 : 1)
                            )
                        Text(displayTitle)
                            .font(.system(size: 10, weight: .bold))
                            .foregroundColor(.white)
                            .lineLimit(1)
                    }
                    .opacity(control.visible ? 1.0 : 0.35)
                    .frame(width: width, height: side)
                    .position(
                        x: max(width / 2, min(geometry.size.width - width / 2, geometry.size.width * control.x)),
                        y: max(side / 2, min(geometry.size.height - side / 2, geometry.size.height * control.y))
                    )
                    .gesture(
                        DragGesture(minimumDistance: 0, coordinateSpace: .named("padCanvas"))
                            .onChanged { event in
                                isDragging = true
                                selectedID = control.id
                                var nx = Double(max(0.05, min(0.95, event.location.x / max(1, geometry.size.width))))
                                var ny = Double(max(0.08, min(0.92, event.location.y / max(1, geometry.size.height))))
                                if profile.snapToGrid {
                                    nx = (nx * 20).rounded() / 20
                                    ny = (ny * 20).rounded() / 20
                                }
                                control.x = nx
                                control.y = ny
                            }
                            .onEnded { _ in
                                isDragging = false
                                persist()
                            }
                    )
                }
            }
            .coordinateSpace(name: "padCanvas")
        }
        .frame(height: 196)
        .listRowInsets(EdgeInsets(top: 8, leading: 8, bottom: 8, trailing: 8))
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

    @ViewBuilder
    private func controlEditor(_ control: Binding<PadControl>) -> some View {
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
            GamepadActionEditor(action: control.action)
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
}

struct GamepadActionEditor: View {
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
        case .none, .skip, .menu, .toggleTouch, .toggleCursor, .screenshot:
            EmptyView()
        }
        if [.key, .combination, .mouse, .joyButton, .skip].contains(action.kind) {
            Toggle("Latch on press", isOn: $action.toggle)
        }
    }
}

struct TouchGuideView: View {
    @Environment(\.dismiss) private var dismiss
    @Environment(\.hubThemeRevision) private var themeRevision

    var body: some View {
        let _ = themeRevision
        NavigationView {
            List {
                Section("Touch controls") {
                    guideRow(icon: "hand.tap", title: "Single tap", detail: "Left click or advance dialogue.")
                    guideRow(icon: "hand.point.up.left", title: "Virtual buttons", detail: "Drag buttons in the editor to customize layout; toggle ABXY/BAYX for Nintendo or Xbox face labels.")
                    guideRow(icon: "ellipsis.circle", title: "In-game menu", detail: "Tap the top menu button for audio mixer, keep-screen-awake, modifiers, screenshots, and exit.")
                }.listRowBackground(HubTheme.surface)
                Section("Physical controller") {
                    guideRow(icon: "gamecontroller", title: "Bluetooth / USB controller", detail: "Supports custom button bindings, ABXY/BAYX swap, stick cursor, and rumble.")
                }.listRowBackground(HubTheme.surface)
            }
            .listStyle(.insetGrouped).modifier(HubListStyle())
            .navigationTitle("Touch controls guide")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .confirmationAction) {
                    Button("Done") { dismiss() }
                }
            }
        }
        .navigationViewStyle(.stack)
        .modifier(HubAppearanceModifier())
    }

    private func guideRow(icon: String, title: LocalizedStringKey, detail: LocalizedStringKey) -> some View {
        HStack(alignment: .top, spacing: 12) {
            Image(systemName: icon)
                .font(.title3)
                .foregroundColor(HubTheme.primary)
                .frame(width: 28)
            VStack(alignment: .leading, spacing: 4) {
                Text(title).font(.headline)
                Text(detail).font(.subheadline).foregroundColor(HubTheme.secondary)
            }
        }
        .padding(.vertical, 4)
    }
}
#endif
