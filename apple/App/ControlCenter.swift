// MX Bridge Control Center: five pages, a live preview, and nothing changes until Apply.

import MXBridgeCore
import SwiftUI
import UniformTypeIdentifiers

enum Page: String, CaseIterable, Identifiable {
    case mouse = "Mouse", appearance = "Appearance", devices = "Devices", behaviour = "Behaviour", battery = "Battery", profiles = "Profiles"
    var id: String { rawValue }
    var symbol: String { ["computermouse", "paintpalette", "rectangle.on.rectangle", "slider.horizontal.3", "battery.75percent", "arrow.up.arrow.down.square"][Page.allCases.firstIndex(of: self)!] }
    var hint: String {
        ["Where the mouse is, and where to send it.", "Choose the theme and its colours.", "Names and pictures for the three channels.", "How MX Bridge behaves on this device.", "When to read the battery, and when to tell you.", "Take your settings with you, or bring some in."][Page.allCases.firstIndex(of: self)!]
    }
}

/// Changes that are being tried. Apply takes them over, Cancel drops them.
@MainActor
final class Draft: ObservableObject {
    @Published var now: Preferences
    @Published var scene = Face.Scene.connected
    @Published var brought: [DeviceKind: Profile]?
    @Published var said = ""
    init(_ p: Preferences) { now = p }
}

struct ControlCenter: View {
    @ObservedObject var model: AppModel
    @StateObject private var draft: Draft
    @State private var page: Page?
    @State private var resetting = false

    init(model: AppModel, start: Page = Platform.kind == .macOS ? .appearance : .mouse) {
        self.model = model
        _draft = StateObject(wrappedValue: Draft(model.preferences))
        _page = State(initialValue: start)
    }

    private var changed: Bool { draft.now != model.preferences }

    var body: some View {
        NavigationSplitView {
            List(Page.allCases, selection: $page) { p in Label(p.rawValue, systemImage: p.symbol).tag(p).accessibilityIdentifier("page-\(p.rawValue)") }
                .navigationTitle("MX Bridge")
                #if os(macOS)
                .navigationSplitViewColumnWidth(190)
                #endif
        } detail: {
            detail(page ?? .mouse)
                .navigationTitle((page ?? .mouse).rawValue)
                #if os(iOS)
                .navigationBarTitleDisplayMode(.inline)
                #endif
        }
        .navigationSplitViewStyle(.balanced)
        .onChange(of: page) { _ in draft.said = "" }
    }

    @ViewBuilder private func detail(_ page: Page) -> some View {
        VStack(spacing: 0) {
            if page != .mouse { Stage(draft: draft).padding([.horizontal, .top], 16) }
            Form {
                Section { EmptyView() } header: { Text(page.hint).textCase(nil).font(.subheadline) }
                switch page {
                case .mouse: MousePage(model: model)
                case .appearance: AppearancePage(draft: draft)
                case .devices: DevicesPage(draft: draft, model: model)
                case .behaviour: BehaviourPage(model: model)
                case .battery: BatteryPage(draft: draft)
                case .profiles: ProfilesPage(draft: draft, model: model)
                }
            }
            .formStyle(.grouped)
            if page != .mouse { foot }
        }
    }

    private var resetButton: some View {
        Button { resetting = true } label: { Text("Reset\u{2026}").lineLimit(1).fixedSize() }.accessibilityIdentifier("reset")
    }

    private var cancelButton: some View {
        Button { draft.now = model.preferences; draft.brought = nil; draft.said = "Nothing was changed." } label: { Text("Cancel").lineLimit(1).fixedSize() }
            .disabled(!changed).accessibilityIdentifier("cancel")
    }

    private var applyButton: some View {
        Button {
            if draft.brought != nil { Store.beforeImport = model.preferences }
            model.apply(draft.now)
            draft.brought = nil
            draft.said = "Applied."
        } label: { Text("Apply").lineLimit(1).fixedSize() }
            .buttonStyle(.borderedProminent).disabled(!changed).keyboardShortcut(.defaultAction).accessibilityIdentifier("apply")
    }

    private var foot: some View {
        VStack(spacing: 8) {
            Divider()
            Text(draft.said.isEmpty ? changed ? "Not in use yet. Apply keeps it, Cancel leaves everything as it was." : "These settings are in use." : draft.said)
                .font(.footnote).foregroundStyle(.secondary).frame(maxWidth: .infinity, alignment: .leading).accessibilityIdentifier("said")
            // With large text the three don't fit side by side, so the last one gets its own line.
            ViewThatFits(in: .horizontal) {
                HStack { resetButton; Spacer(); cancelButton; applyButton }
                VStack(alignment: .trailing, spacing: 8) {
                    HStack { resetButton; Spacer(); cancelButton }
                    applyButton
                }
            }
        }
        .padding([.horizontal, .bottom], 16)
        .controlSize(.large)
        .confirmationDialog("Go back to the usual settings?", isPresented: $resetting, titleVisibility: .visible) {
            Button("Use the usual settings", role: .destructive) { draft.now.reset(); draft.said = "The usual settings are ready. Apply keeps them." }
            Button("Keep mine", role: .cancel) {}
        } message: { Text("Theme, display and battery settings go back. Your device names and pictures stay.") }
    }
}

/// The preview. It shows made-up states and can't send anything.
struct Stage: View {
    @ObservedObject var draft: Draft
    var body: some View {
        let skin = Skin.of(draft.now.theme)
        ZStack(alignment: .topLeading) {
            LinearGradient(colors: skin.sky.map { Color($0) }, startPoint: .topLeading, endPoint: .bottomTrailing)
            Card(face: .sample(draft.scene, draft.now), preferences: draft.now, size: .medium).frame(maxWidth: 380).frame(height: 148).frame(maxWidth: .infinity, maxHeight: .infinity).padding(.top, 34).padding([.horizontal, .bottom], 14)
            Picker("Preview", selection: $draft.scene) { ForEach(Face.Scene.allCases, id: \.self) { Text($0.rawValue) } }
                .pickerStyle(.menu).labelsHidden().tint(.white).padding(.horizontal, 6).padding(.top, 2).fixedSize()
                .accessibilityLabel("What the preview shows")
        }
        .frame(height: 200)
        .clipShape(RoundedRectangle(cornerRadius: 18, style: .continuous))
        .environment(\.colorScheme, draft.now.mode == .dark ? .dark : draft.now.mode == .light ? .light : Platform.systemIsDark ? .dark : .light)
    }
}

/// A theme's card with something on it.
struct Card: View {
    let face: Face
    let preferences: Preferences
    let size: FaceSize
    var press: Press = { _, v in v }
    @Environment(\.colorScheme) private var scheme
    var body: some View {
        let p = Skin.of(preferences.theme).palette(preferences.mode, systemIsDark: scheme == .dark)
        FaceView(face: face, theme: preferences.theme, mode: preferences.mode, size: size, press: press)
            .padding(14)
            .background(Color(p.back).opacity(Platform.hasOpacity ? Double(preferences.opacity) / 100 : 1), in: RoundedRectangle(cornerRadius: 20, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 20, style: .continuous).strokeBorder(Color(p.edge), lineWidth: 1))
    }
}

/// The small print under a section, on the left on every system.
private struct Small: View {
    let text: String
    init(_ t: String) { text = t }
    var body: some View { Text(text).font(.footnote).foregroundStyle(.secondary).multilineTextAlignment(.leading).frame(maxWidth: .infinity, alignment: .leading) }
}

// ---- the pages ----

struct MousePage: View {
    @ObservedObject var model: AppModel
    var body: some View {
        Section {
            Card(face: model.face, preferences: model.preferences, size: .large) { slot, v in
                AnyView(Button { Task { await model.move(to: slot) } } label: { v.frame(minHeight: 46) }.buttonStyle(.plain).accessibilityIdentifier("channel-\(slot + 1)"))
            }
            .listRowInsets(EdgeInsets()).listRowBackground(Color.clear)
        }
        Section {
            Button(model.checking ? "Asking the mouse\u{2026}" : "Check the mouse (doesn't switch it)") { Task { await model.check() } }.disabled(model.checking).accessibilityIdentifier("check")
            if !model.answer.isEmpty { Text(model.answer).accessibilityIdentifier("answer") }
        } footer: { Small(Platform.checkHint) }
    }
}

struct AppearancePage: View {
    @ObservedObject var draft: Draft
    var body: some View {
        Section("Theme") {
            LazyVGrid(columns: [GridItem(.adaptive(minimum: 132), spacing: 10)], spacing: 10) {
                ForEach(ThemeID.allCases, id: \.self) { id in
                    Button { draft.now.choose(id) } label: { ThemeCard(id: id, chosen: draft.now.theme == id) }
                        .buttonStyle(.plain).accessibilityIdentifier("theme-\(id.rawValue)").accessibilityLabel(id.name + (id == .studio ? ", the usual theme" : "")).accessibilityAddTraits(draft.now.theme == id ? .isSelected : [])
                }
            }
            .padding(.vertical, 6)
        }
        Section("Display") {
            Picker("Colours", selection: $draft.now.mode) { Text("Original").tag(ColourMode.original); Text("System").tag(ColourMode.system); Text("Light").tag(ColourMode.light); Text("Dark").tag(ColourMode.dark) }
                .pickerStyle(.segmented).accessibilityIdentifier("colours")
            if Platform.hasOpacity {
                LabeledContent("Opacity, \(draft.now.opacity)%") { Slider(value: Binding(get: { Double(draft.now.opacity) }, set: { draft.now.opacity = Int($0.rounded()) }), in: 40...100).accessibilityLabel("Opacity") }
            }
            Toggle("Show the mouse", isOn: $draft.now.showMouse)
            Toggle("Show the battery", isOn: $draft.now.showBattery).accessibilityIdentifier("show-battery")
        }
    }
}

private struct ThemeCard: View {
    let id: ThemeID
    let chosen: Bool
    var body: some View {
        let skin = Skin.of(id), p = skin.palette(.original, systemIsDark: false)
        ZStack(alignment: .bottomLeading) {
            LinearGradient(colors: skin.sky.map { Color($0) }, startPoint: .topLeading, endPoint: .bottomTrailing)
            HStack(spacing: 5) {
                Text("54%").font(.system(size: 11, weight: .semibold)).foregroundStyle(Color(p.ink))
                ForEach(0..<3) { i in
                    Text("\(i + 1)").font(.system(size: 11, weight: .semibold)).foregroundStyle(Color(i == 1 ? p.onActive : p.ink)).frame(width: 22, height: 20)
                        .background(i == 1 ? Color(p.active) : skin.chips ? Color(p.second) : .clear, in: RoundedRectangle(cornerRadius: min(10, skin.buttonRadius * 0.6)))
                }
            }
            .padding(.horizontal, 9).padding(.vertical, 6)
            .background(Color(p.back), in: RoundedRectangle(cornerRadius: skin.radius > 20 ? 16 : 9))
            .frame(maxWidth: .infinity, maxHeight: .infinity).padding(.bottom, 24)
            HStack { Text(id == .studio ? "Studio (usual)" : id.name).font(.system(size: 13, weight: .semibold)); Spacer(); if chosen { Image(systemName: "checkmark.circle.fill") } }.foregroundStyle(.white).padding(10)
        }
        .frame(height: 96)
        .clipShape(RoundedRectangle(cornerRadius: 14, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 14, style: .continuous).strokeBorder(chosen ? Color.accentColor : .clear, lineWidth: 3))
        .contentShape(Rectangle())
    }
}

struct DevicesPage: View {
    @ObservedObject var draft: Draft
    @ObservedObject var model: AppModel
    var body: some View {
        ForEach(0..<3) { i in
            Section("Channel \(i + 1)" + (model.bridge.knows.thisSlot == i ? ", this device" : "")) {
                TextField("Name", text: Binding(get: { draft.now.names[i] }, set: { draft.now.names[i] = String($0.prefix(40)) }), prompt: Text(model.bridge.storedName(i))).accessibilityIdentifier("name-\(i + 1)")
                Picker("Picture", selection: $draft.now.icons[i]) {
                    Text("By its name").tag(DeviceIcon?.none)
                    ForEach(DeviceIcon.allCases, id: \.self) { d in Text(["Desktop PC", "Laptop", "Phone", "Tablet", "Receiver"][DeviceIcon.allCases.firstIndex(of: d)!]).tag(DeviceIcon?.some(d)) }
                }
            }
        }
        Section {} footer: { Small("These names are only for this device. Without one, you see the name that the mouse itself has stored.") }
    }
}

struct BehaviourPage: View {
    @ObservedObject var model: AppModel
    @State private var login = Platform.startsAtLogin
    @State private var problem = ""
    var body: some View {
        if Platform.canStartAtLogin {
            Section("On this Mac") {
                Toggle("Open MX Bridge when I log in", isOn: Binding(get: { login }, set: { problem = Platform.startAtLogin($0) ?? ""; login = Platform.startsAtLogin }))
                if !problem.isEmpty { Text(problem).foregroundStyle(.red) }
            }
        }
        Section("What this device can know") { ForEach(Platform.limits, id: \.self) { Text($0) } }
    }
}

struct BatteryPage: View {
    @ObservedObject var draft: Draft
    var body: some View {
        Section {
            Picker("Read it again", selection: $draft.now.refresh) { ForEach(Refresh.allCases, id: \.self) { Text($0.words).tag($0) } }
        } header: { Text("Reading") } footer: { Small(Platform.batteryHint) }
        Section("Messages") {
            Toggle("Tell me at 20%", isOn: $draft.now.low)
            Toggle("Tell me at 10%", isOn: $draft.now.critical)
            Toggle("Tell me when it's full", isOn: $draft.now.full)
        }
    }
}

struct ProfilesPage: View {
    @ObservedObject var draft: Draft
    @ObservedObject var model: AppModel
    @State private var saving = false
    @State private var opening = false
    @State private var from = Platform.kind

    var body: some View {
        Section {
            Button("Export\u{2026}") { saving = true }.accessibilityIdentifier("export")
                .fileExporter(isPresented: $saving, document: ProfileDocument(text: export), contentType: .json, defaultFilename: "MX-Bridge-profiles") { r in
                    if case .success = r { draft.said = "Saved." } else { draft.said = "The file wasn't saved." }
                }
        } header: { Text("Export") } footer: { Small("One file for all six kinds of device. It holds your device names, so keep it to yourself. The battery reading and the mouse's own details stay out.") }
        Section {
            Button("Import\u{2026}") { opening = true }.accessibilityIdentifier("import")
                .fileImporter(isPresented: $opening, allowedContentTypes: [.json]) { r in if case .success(let url) = r { take(url) } }
            if let all = draft.brought {
                Picker("Settings from", selection: $from) { ForEach(DeviceKind.allCases, id: \.self) { Text(Platform.words($0)).tag($0) } }
                Button("Try only the theme") { all[from]!.takeTheme(&draft.now); tell() }
                Button("Try all settings") { all[from]!.takeAll(&draft.now) { model.bridge.storedName($0) }; tell() }
                ForEach(Profile.differences(model.preferences, draft.now), id: \.self) { Text($0).font(.footnote) }
            }
            if let before = Store.beforeImport { Button("Go back to before the last import") { draft.now = before; draft.said = "Your earlier settings are ready. Apply keeps them." } }
        } header: { Text("Import") } footer: { Small("Checks the file and shows what would change. Nothing changes until you apply it.") }
    }

    private var export: String { Profile.export(model.preferences, from: Platform.kind, startAtLogin: Platform.startsAtLogin) { model.bridge.storedName($0) } }
    private func tell() { let n = Profile.differences(model.preferences, draft.now).count; draft.said = n == 0 ? "That's what you already have." : "\(n) \(n == 1 ? "change" : "changes") ready. Apply keeps \(n == 1 ? "it" : "them")." }

    private func take(_ url: URL) {
        let mine = url.startAccessingSecurityScopedResource()
        defer { if mine { url.stopAccessingSecurityScopedResource() } }
        do {
            let size = try url.resourceValues(forKeys: [.fileSizeKey]).fileSize ?? 0
            if size > 400_000 { throw Refused(why: "This file is too large for a profile export.") }
            guard let text = String(data: try Data(contentsOf: url), encoding: .utf8) else { throw Refused(why: "Choose a valid JSON file.") }
            draft.brought = try Profile.read(text)
            draft.said = "The file is fine. Choose what to try."
        } catch let e as Refused { draft.brought = nil; draft.said = e.why + " Nothing was changed." } catch { draft.brought = nil; draft.said = "The file couldn't be read. Nothing was changed." }
    }
}

struct ProfileDocument: FileDocument {
    static let readableContentTypes = [UTType.json]
    let text: String
    init(text: String) { self.text = text }
    init(configuration: ReadConfiguration) throws { text = String(decoding: configuration.file.regularFileContents ?? Data(), as: UTF8.self) }
    func fileWrapper(configuration: WriteConfiguration) throws -> FileWrapper { FileWrapper(regularFileWithContents: Data(text.utf8)) }
}
