// The six themes: colours and shapes. The same numbers as in the Windows and Android apps.

import Foundation

public struct Tint: Equatable, Sendable {
    public var red, green, blue: Double
    public init(_ hex: Int) { red = Double(hex >> 16 & 255) / 255; green = Double(hex >> 8 & 255) / 255; blue = Double(hex & 255) / 255 }
    init(_ r: Double, _ g: Double, _ b: Double) { red = r; green = g; blue = b }

    public func mixed(with o: Tint, _ t: Double) -> Tint { Tint(red + (o.red - red) * t, green + (o.green - green) * t, blue + (o.blue - blue) * t) }

    var light: Double {
        func part(_ d: Double) -> Double { d <= 0.03928 ? d / 12.92 : pow((d + 0.055) / 1.055, 2.4) }
        return 0.2126 * part(red) + 0.7152 * part(green) + 0.0722 * part(blue)
    }
    /// How far apart two colours are to the eye: 1 (the same) to 21 (black on white).
    public func contrast(_ o: Tint) -> Double { (max(light, o.light) + 0.05) / (min(light, o.light) + 0.05) }
    /// The same colour, moved towards black or white until it can be read on `back`.
    func readable(on back: Tint, _ wanted: Double) -> Tint {
        let to = back.light > 0.4 ? Tint(0x000000) : Tint(0xFFFFFF)
        for i in 0...20 { let t = mixed(with: to, Double(i) / 20); if t.contrast(back) >= wanted { return t } }
        return to
    }
}

public struct Palette: Equatable, Sendable {
    public var isDark: Bool
    public var back, second, active, ink, quiet, accent, accentText, divider, onActive, edge, green, amber, orange, red: Tint

    init(dark: Bool, back: Int, second: Int, active: Int, ink: Int, quiet: Int, accent: Int, accentText: Int, divider: Int, onActive: Int, edge: Int, green: Int, amber: Int, orange: Int, red: Int) {
        isDark = dark
        self.back = Tint(back); self.second = Tint(second); self.active = Tint(active); self.ink = Tint(ink); self.quiet = Tint(quiet); self.accent = Tint(accent); self.accentText = Tint(accentText)
        self.divider = Tint(divider); self.onActive = Tint(onActive); self.edge = Tint(edge); self.green = Tint(green); self.amber = Tint(amber); self.orange = Tint(orange); self.red = Tint(red)
    }

    /// The other themes give fewer colours; the rest follows from them, kept readable on their background.
    init(dark: Bool, _ back: Int, _ ink: Int, _ active: Int, _ onActive: Int, _ chip: Int, _ accent: Int, _ line: Int, ownGreen: Bool = false) {
        self.init(dark: dark, back: back, second: chip, active: active, ink: ink, quiet: 0, accent: accent, accentText: 0, divider: line, onActive: onActive, edge: 0,
                  green: dark ? 0x9DBB86 : 0x5F7F4C, amber: dark ? 0xE3B35C : 0xB07A1E, orange: dark ? 0xF28C52 : 0xD2622A, red: dark ? 0xF0776A : 0xBF3B2B)
        quiet = self.ink.mixed(with: self.back, 0.32).readable(on: self.back, 4.5)
        accentText = self.accent.readable(on: self.back, 4.5)
        edge = self.back.mixed(with: divider, 0.8)
        green = (ownGreen ? self.accent : green).readable(on: self.back, 3)
        amber = amber.readable(on: self.back, 4.5); orange = orange.readable(on: self.back, 4.5); red = red.readable(on: self.back, 4.5)
    }

    /// 51 to 100 calm, 21 to 50 amber, 11 to 20 orange, 0 to 10 red.
    public func battery(_ percent: Int) -> Tint { percent > 50 ? green : percent > 20 ? amber : percent > 10 ? orange : red }
}

public struct Skin: Sendable {
    public enum MousePart: Sendable { case picture, outline, ring, gauge }      // ring and gauge also show the charge
    public enum PowerPart: Sendable { case cell, badge, words, dots }
    public enum NumberPart: Sendable { case plain, key, dot }

    public let id: ThemeID
    public let light, dark: Palette
    public let originalIsDark: Bool
    public let sky: [Tint]                  // the backdrop in the settings preview
    public var radius = 26.0, buttonRadius = 17.0
    public var mouse = MousePart.outline, power = PowerPart.cell, number = NumberPart.plain
    public var chips = true, deviceIcons = false, namesWhenChosen = false, powerLast = false, raised = false

    public func palette(_ mode: ColourMode, systemIsDark: Bool) -> Palette {
        switch mode {
        case .original: return originalIsDark ? dark : light
        case .system: return systemIsDark ? dark : light
        case .light: return light
        case .dark: return dark
        }
    }

    public static func of(_ id: ThemeID) -> Skin {
        switch id {
        case .graphite:
            return Skin(id: id, light: Palette(dark: false, 0xF4F7FB, 0x192435, 0x125AE0, 0xFFFFFF, 0xE7ECF3, 0x007D62, 0xBBC4D0, ownGreen: true), dark: Palette(dark: true, 0x161B23, 0xF1F5FF, 0x145BE9, 0xFFFFFF, 0x2A313C, 0x4CE7AE, 0x424E5C, ownGreen: true),
                        originalIsDark: true, sky: [0x0C1727, 0x375984, 0x0D1A2F].map(Tint.init), radius: 14, buttonRadius: 8, number: .key)
        case .iris:
            return Skin(id: id, light: Palette(dark: false, 0xF6F1FF, 0x332551, 0x5A3689, 0xFFFFFF, 0xEAE1F9, 0x8246B0, 0xD7C4EC), dark: Palette(dark: true, 0x271E30, 0xFBF6FF, 0xCCB4FF, 0x241639, 0x45374D, 0xC6AAFE, 0x594962),
                        originalIsDark: true, sky: [0x2B193D, 0x9165BA, 0x432865].map(Tint.init), mouse: .ring, power: .words, number: .dot)
        case .porcelain:
            return Skin(id: id, light: Palette(dark: false, 0xFFFEFA, 0x25352E, 0x075844, 0xFFFFFF, 0xF2F5F1, 0x08715D, 0xCFDCD6, ownGreen: true), dark: Palette(dark: true, 0x152824, 0xEBFCF4, 0xA3E8CC, 0x153D32, 0x223F34, 0x99F3C9, 0x3B6053, ownGreen: true),
                        originalIsDark: false, sky: [0x183F33, 0x668E7E, 0x0E584D].map(Tint.init), radius: 14, buttonRadius: 8, power: .badge, powerLast: true)
        case .glacier:
            return Skin(id: id, light: Palette(dark: false, 0xD4EEFF, 0x061D4C, 0x092D63, 0xFFFFFF, 0xBDDFFB, 0x169BE9, 0x82BCEA), dark: Palette(dark: true, 0x102E51, 0xE9FAFF, 0x90DDFF, 0x091F39, 0x1C416C, 0x4FCBFF, 0x336CA4),
                        originalIsDark: false, sky: [0x0B3183, 0x218CB8, 0x083794].map(Tint.init), mouse: .gauge, power: .words, deviceIcons: true, namesWhenChosen: true)
        case .studio:
            return Skin(id: id, light: Palette(dark: false, back: 0xFFF8F0, second: 0xF5EBE0, active: 0x452619, ink: 0x321C14, quiet: 0x856B5C, accent: 0xD97742, accentText: 0xA84B1C, divider: 0xDFCBBB, onActive: 0xFFFFFF, edge: 0xEFE0D2, green: 0x5F7F4C, amber: 0xB07A1E, orange: 0xD2622A, red: 0xBF3B2B),
                        dark: Palette(dark: true, back: 0x1C1917, second: 0x292524, active: 0xE7B89B, ink: 0xFAF5EF, quiet: 0xBDA99D, accent: 0xF28C52, accentText: 0xF28C52, divider: 0x443B36, onActive: 0x211A16, edge: 0x332D29, green: 0x9DBB86, amber: 0xE3B35C, orange: 0xF28C52, red: 0xF0776A),
                        originalIsDark: false, sky: [0x45251B, 0xB16C43, 0x774431].map(Tint.init), mouse: .picture, chips: false)
        case .signal:
            return Skin(id: id, light: Palette(dark: false, 0xF7F4EF, 0x1D1D1F, 0xFF8B24, 0x1C150A, 0xE3DFD7, 0xB0420D, 0xC1BCB2), dark: Palette(dark: true, 0x161616, 0xF7F4EF, 0xFF8A1A, 0x171209, 0x343434, 0xFF8640, 0x515151),
                        originalIsDark: true, sky: [0x121212, 0x794324, 0x090909].map(Tint.init), radius: 14, buttonRadius: 9, power: .dots, deviceIcons: true, raised: true)
        }
    }
}

/// Digits made of dots: 7 rows of 5.
public enum Dots {
    static let rows: [Character: String] = [
        "0": "01110 10001 10011 10101 11001 10001 01110", "1": "00100 01100 00100 00100 00100 00100 01110", "2": "01110 10001 00001 00010 00100 01000 11111", "3": "11111 00010 00100 00010 00001 10001 01110",
        "4": "00010 00110 01010 10010 11111 00010 00010", "5": "11111 10000 11110 00001 00001 10001 01110", "6": "00110 01000 10000 11110 10001 10001 01110", "7": "11111 00001 00010 00100 01000 01000 01000",
        "8": "01110 10001 10001 01110 10001 10001 01110", "9": "01110 10001 10001 01111 00001 00010 01100", "%": "11000 11001 00010 00100 01000 10011 00011", "-": "00000 00000 00000 11111 00000 00000 00000"]
    /// Places of the lit dots, six columns for each character.
    public static func lit(_ text: String) -> [(x: Int, y: Int)] {
        text.enumerated().flatMap { n, c in (rows[c] ?? rows["-"]!).split(separator: " ").enumerated().flatMap { y, row in row.enumerated().compactMap { x, v in v == "1" ? (x: n * 6 + x, y: y) : nil } } }
    }
}

/// Everything a widget, a popover or a preview needs to draw. Nothing in here can reach the mouse.
public struct Face: Equatable, Sendable {
    public struct Slot: Equatable, Sendable, Identifiable {
        public var id: Int, name: String, icon: DeviceIcon, look: Look, says: String
        public init(id: Int, name: String, icon: DeviceIcon, look: Look, says: String) { self.id = id; self.name = name; self.icon = icon; self.look = look; self.says = says }
    }
    public var slots: [Slot] = []
    public var percent: Int?
    public var charging = false, full = false, problem = false, stale = false
    public var showMouse = true, showBattery = true
    public var note = ""
    public init() {}

    public var figure: String { percent.map { "\($0)%" } ?? "--%" }
    public var batteryWords: String { percent == nil ? "Battery not read yet" : charging ? "Charging" : full ? "Full" : problem ? "Check the mouse" : stale ? "Last reading" : "" }
    public var summary: String {
        guard let s = slots.first(where: { $0.look != .none }) else { return slots.isEmpty ? "Not set up yet" : "Not on this device" }
        switch s.look { case .connected: return s.name == "This device" ? "On this device" : "On \(s.name)"; case .switching: return "Switching to \(s.name)"; case .sent: return "Sent to \(s.name)"; default: return "\(s.name) didn't take it" }
    }

    /// For the previews in the settings: made-up names, clearly not anybody's.
    public static func sample(_ scene: Scene, _ p: Preferences, names: [String]? = nil) -> Face {
        var f = Face()
        let n = names ?? ["Desk PC", "Tablet", "Laptop"]
        for i in 0..<3 { let name = p.names[i].isEmpty ? n[i] : p.names[i]; f.slots.append(Slot(id: i, name: name, icon: p.icon(i, name: name), look: .none, says: name)) }
        f.percent = 54; f.showMouse = p.showMouse; f.showBattery = p.showBattery
        switch scene {
        case .connected: f.slots[2].look = .connected
        case .switching: f.slots[0].look = .switching
        case .sent: f.slots[0].look = .sent; f.stale = true
        case .failed: f.slots[2].look = .connected; f.slots[0].look = .failed; f.note = "The mouse is back. Is \(f.slots[0].name) asleep, or its Bluetooth off?"
        case .low: f.slots[2].look = .connected; f.percent = 9
        case .charging: f.slots[2].look = .connected; f.percent = 72; f.charging = true
        }
        return f
    }
    public enum Scene: String, CaseIterable, Sendable { case connected = "Connected", switching = "Switching", sent = "Sent away", failed = "Failed", low = "Battery low", charging = "Charging" }
}

extension Knowledge {
    /// What this device knows by itself, without a switch under way.
    public func look(_ slot: Int) -> Look? {
        guard shown(slot) else { return nil }
        if place == .here, slot == thisSlot { return .connected }
        return place == .sent && slot == sentSlot ? .sent : Look.none
    }

    public func name(_ slot: Int, _ p: Preferences) -> String { p.names[slot].isEmpty ? storedName(slot) : p.names[slot] }

    public func storedName(_ slot: Int) -> String {
        if !names[slot].isEmpty { return names[slot] }
        return slot == thisSlot ? "This device" : "Device \(slot + 1)"
    }

    /// What to draw. A widget uses this alone; the app adds a switch under way and its message.
    public func face(_ p: Preferences, look special: (Int) -> Look? = { _ in nil }, note: String = "") -> Face {
        var f = Face()
        for i in 0..<Mouse.slots {
            guard let l = special(i) ?? look(i) else { continue }
            let n = name(i, p), says: String
            switch l {                                                          // for someone who can't see the button
            case .connected: says = "Connected. The mouse is on \(n)"
            case .switching: says = "Switching to \(n)"
            case .sent: says = "Mouse sent to \(n). This device can't see whether it arrived"
            case .failed: says = "Connection to \(n) failed. Press to try again"
            case .none: says = "Move the mouse to \(n)"
            }
            f.slots.append(.init(id: i, name: n, icon: p.icon(i, name: n), look: l, says: says))
        }
        f.percent = percent; f.stale = stale; f.showMouse = p.showMouse; f.showBattery = p.showBattery; f.note = note
        if percent != nil { f.charging = charging; f.full = power?.state == .full; f.problem = power?.state == .problem }
        return f
    }
}

extension Bridge {
    /// What to draw now.
    public var face: Face { knows.face(preferences(), look: { self.look($0) }, note: message) }
}
