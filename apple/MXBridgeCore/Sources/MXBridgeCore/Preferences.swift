// What the person has chosen on this device, and how it travels in a file.

import Foundation

public enum ThemeID: String, Codable, CaseIterable, Sendable {
    case graphite, iris, porcelain, glacier, studio, signal
    public var name: String { rawValue.prefix(1).uppercased() + rawValue.dropFirst() }
}

public enum ColourMode: String, Codable, CaseIterable, Sendable { case original = "signature", system, light, dark }

public enum Refresh: String, Codable, CaseIterable, Sendable {
    case off, arrival, m15 = "15", m30 = "30", m60 = "60"
    public var minutes: Int { Int(rawValue) ?? 0 }
    public var words: String { self == .off ? "Off" : self == .arrival ? "On arrival" : rawValue + " min" }
}

public struct Preferences: Codable, Equatable, Sendable {
    public var theme = ThemeID.studio
    public var mode = ColourMode.system
    public var opacity = 100
    public var showMouse = true
    public var showBattery = true
    public var refresh = Refresh.m30
    public var low = true, critical = true, full = false
    public var names = ["", "", ""]
    public var icons: [DeviceIcon?] = [nil, nil, nil]         // nil: guessed from the name
    public init() {}

    /// Yours if you picked one, otherwise a guess from the name.
    public func icon(_ slot: Int, name: String) -> DeviceIcon {
        if let own = icons[slot] { return own }
        let n = name.lowercased()
        func has(_ words: String...) -> Bool { words.contains { n.contains($0) } }
        if has("bolt", "receiver", "usb", "dongle") { return .usb }
        if has("phone") { return .phone }
        if has("tab", "pad") { return .tab }
        return has("mac", "book", "laptop") ? .mac : .pc
    }

    /// The usual settings. Names and pictures stay.
    public mutating func reset() { var p = Preferences(); p.names = names; p.icons = icons; self = p }

    /// A new theme starts in the colours it was drawn in. Studio starts as the system is set.
    public mutating func choose(_ t: ThemeID) { if theme != t { theme = t; mode = t == .studio ? .system : .original } }
}

public struct Refused: Error, Equatable {
    public let why: String
    public init(why: String) { self.why = why }
}

public enum DeviceKind: String, CaseIterable, Sendable {
    case windows, androidTablet, androidPhone, macOS, iPhone, iPad
    public var words: String { ["Windows PC", "Android tablet", "Android phone", "Mac", "iPhone", "iPad"][DeviceKind.allCases.firstIndex(of: self)!] }
}

/// What one kind of device can carry in the file. The same checks as in the Windows and Android apps.
public struct Profile: Equatable, Sendable {
    public struct Channel: Equatable, Sendable { public var label = "", icon = "pc", shortcut = "" }
    public var theme = "studio", mode = "system", size = "medium", tabletGap = "normal", motion = "system", phoneLayout = "compact", refresh = "30"
    public var opacity = 100
    public var delay = 1.5
    public var showMouse = true, showBattery = true, compact = false, alwaysOnTop = true, startAtLogin = false, tray = false, listen = true, low = true, critical = true, full = false
    public var channels = [Channel(), Channel(), Channel()]
    public init() {}

    static let largest = 100_000, fields = 20
    static let themes = ["graphite", "iris", "porcelain", "glacier", "studio", "signal"], modes = ["signature", "system", "light", "dark"], sizes = ["small", "medium", "large"],
               gaps = ["none", "small", "normal", "large"], motions = ["system", "on", "off"], layouts = ["mini", "compact", "expanded"], refreshes = ["off", "arrival", "15", "30", "60"]

    // ---- reading: only ever as data, checked in full before anything is used ----

    public static func read(_ text: String) throws -> [DeviceKind: Profile] {
        if text.utf16.count > largest { throw Refused(why: "This file is too large for a profile export.") }
        guard case .object(let top) = try JSON.read(text.hasPrefix("\u{FEFF}") ? String(text.dropFirst()) : text), top["format"] == .text("mx-bridge.profiles"), top["version"] == .number(1), case .object(let profiles)? = top["profiles"]
        else { throw Refused(why: "Choose an MX Bridge version 1 profile export.") }
        for k in top.keys where !["format", "version", "profiles", "last"].contains(k) { throw Refused(why: "The file has a part this version doesn't know: \(k.prefix(30)).") }
        for k in profiles.keys where DeviceKind(rawValue: k) == nil { throw Refused(why: "The file has a device this version doesn't know: \(k.prefix(30)).") }
        if let last = top["last"] { guard case .text(let l) = last, DeviceKind(rawValue: l) != nil else { throw Refused(why: "The file names a device this version doesn't know.") } }
        var clean: [DeviceKind: Profile] = [:]
        for d in DeviceKind.allCases {
            guard case .object(let o)? = profiles[d.rawValue] else { throw Refused(why: "Missing \(d.words) profile.") }
            clean[d] = try one(d, o)
        }
        return clean
    }

    private static func one(_ device: DeviceKind, _ o: [String: JSON]) throws -> Profile {
        func wrong(_ field: String) -> Refused { Refused(why: "Invalid value for \(field).") }
        func pick(_ key: String, _ allowed: [String]) throws -> String { guard case .text(let s)? = o[key], allowed.contains(s) else { throw wrong(key) }; return s }
        func yes(_ key: String) throws -> Bool { guard case .bool(let b)? = o[key] else { throw wrong(key) }; return b }
        func between(_ key: String, _ low: Double, _ high: Double, _ perUnit: Double) throws -> Double {
            guard case .number(let d)? = o[key], d >= low, d <= high, d * perUnit == (d * perUnit).rounded(.down) else { throw wrong(key) }
            return d
        }
        var p = Profile()
        p.theme = try pick("theme", themes); p.mode = try pick("mode", modes); p.size = try pick("size", sizes)
        p.opacity = Int(try between("opacity", 40, 100, 1))
        if device == .androidTablet || device == .iPad, ![70, 85, 100].contains(p.opacity) { throw wrong("opacity") }
        p.tabletGap = try pick("tabletGap", gaps)
        p.showMouse = try yes("showMouse"); p.showBattery = try yes("showBattery"); p.motion = try pick("motion", motions); p.compact = try yes("compact")
        p.delay = try between("delay", 0.5, 10, 2)
        p.alwaysOnTop = try yes("alwaysOnTop"); p.startAtLogin = try yes("startAtLogin"); p.tray = try yes("tray"); p.listen = try yes("listen")
        p.phoneLayout = try pick("phoneLayout", layouts); p.refresh = try pick("refresh", refreshes)
        if device == .windows, p.refresh == "off" { throw wrong("refresh") }
        p.low = try yes("low"); p.critical = try yes("critical"); p.full = try yes("full")
        guard case .list(let l)? = o["channels"], l.count == 3 else { throw Refused(why: "Each profile needs three channel settings.") }
        if o.count != fields { throw Refused(why: "A profile has a setting this version doesn't know.") }
        var used: [String] = []
        for i in 0..<3 {
            guard case .object(let c) = l[i], c.count == 3, let label = plain(c["label"], 40), let icon = plain(c["icon"], 10), let shortcut = plain(c["shortcut"], 32), DeviceIcon(rawValue: icon) != nil, shortcut.isEmpty || isShortcut(shortcut)
            else { throw Refused(why: "Invalid channel settings.") }
            if !shortcut.isEmpty, used.contains(shortcut) { throw Refused(why: "Each shortcut must be unique.") }
            used.append(shortcut)
            p.channels[i] = Channel(label: label, icon: icon, shortcut: shortcut)
        }
        return p
    }

    private static func plain(_ v: JSON?, _ longest: Int) -> String? {
        guard case .text(let s)? = v, s.utf16.count <= longest, !s.unicodeScalars.contains(where: { $0.value < 32 }) else { return nil }
        return s
    }

    private static func isShortcut(_ s: String) -> Bool {
        var parts = s.components(separatedBy: "+")
        guard let key = parts.popLast(), key.utf8.count == 1, let k = key.utf8.first, (65...90).contains(k) || (48...57).contains(k) else { return false }
        if parts.last == "Shift" { parts.removeLast() }
        return [["Ctrl"], ["Ctrl", "Alt"], ["Alt"]].contains(parts)
    }

    // ---- writing ----

    public static func write(_ all: [DeviceKind: Profile], last: DeviceKind) -> String {
        var t = "{\r\n  \"format\": \"mx-bridge.profiles\",\r\n  \"version\": 1,\r\n  \"profiles\": {"
        for (i, d) in DeviceKind.allCases.enumerated() {
            let p = all[d] ?? Profile()
            func put(_ k: String, _ v: String) { t += "\r\n      \"\(k)\": \(v)," }
            t += (i > 0 ? "," : "") + "\r\n    \"\(d.rawValue)\": {"
            put("theme", JSON.quote(p.theme)); put("mode", JSON.quote(p.mode)); put("size", JSON.quote(p.size)); put("opacity", "\(p.opacity)")
            put("tabletGap", JSON.quote(p.tabletGap)); put("showMouse", "\(p.showMouse)"); put("showBattery", "\(p.showBattery)"); put("motion", JSON.quote(p.motion)); put("compact", "\(p.compact)")
            put("delay", p.delay == p.delay.rounded() ? "\(Int(p.delay))" : "\(p.delay)"); put("alwaysOnTop", "\(p.alwaysOnTop)"); put("startAtLogin", "\(p.startAtLogin)"); put("tray", "\(p.tray)"); put("listen", "\(p.listen)")
            put("phoneLayout", JSON.quote(p.phoneLayout)); put("refresh", JSON.quote(p.refresh)); put("low", "\(p.low)"); put("critical", "\(p.critical)"); put("full", "\(p.full)")
            t += "\r\n      \"channels\": [" + p.channels.map { "{ \"label\": \(JSON.quote($0.label)), \"icon\": \(JSON.quote($0.icon)), \"shortcut\": \(JSON.quote($0.shortcut)) }" }.joined(separator: ", ") + "]\r\n    }"
        }
        return t + "\r\n  },\r\n  \"last\": \"\(last.rawValue)\"\r\n}\r\n"
    }

    /// The whole file. The other devices get the theme and otherwise the usual settings, with no names.
    public static func export(_ s: Preferences, from kind: DeviceKind, startAtLogin: Bool = false, name: (Int) -> String) -> String {
        var all: [DeviceKind: Profile] = [:]
        for d in DeviceKind.allCases { var p = Profile(); p.theme = s.theme.rawValue; p.mode = s.mode.rawValue; all[d] = p }
        var p = all[kind]!
        p.opacity = s.opacity; p.showMouse = s.showMouse; p.showBattery = s.showBattery; p.refresh = s.refresh.rawValue; p.low = s.low; p.critical = s.critical; p.full = s.full; p.startAtLogin = startAtLogin
        for i in 0..<3 { p.channels[i] = Channel(label: cut(s.names[i]), icon: s.icon(i, name: name(i)).rawValue, shortcut: "") }
        all[kind] = p
        return write(all, last: kind)
    }

    static func cut(_ s: String) -> String { var s = s; while s.utf16.count > 40 { s.removeLast() }; return s }

    /// Only the look: the theme and its colours.
    public func takeTheme(_ to: inout Preferences) { to.theme = ThemeID(rawValue: theme)!; to.mode = ColourMode(rawValue: mode)! }

    /// Everything this device has a setting for. Opening at login needs its own yes, so it isn't in here.
    public func takeAll(_ to: inout Preferences, name: (Int) -> String) {
        takeTheme(&to)
        to.opacity = opacity; to.showMouse = showMouse; to.showBattery = showBattery; to.refresh = Refresh(rawValue: refresh)!; to.low = low; to.critical = critical; to.full = full
        for i in 0..<3 {
            let wanted = DeviceIcon(rawValue: channels[i].icon)!, same = to.icons[i] == nil && to.icon(i, name: name(i)) == wanted     // the picture it already gets by itself
            to.names[i] = channels[i].label
            if !same { to.icons[i] = wanted }
        }
    }

    /// In words, what would be different. For the summary before anything is taken over.
    public static func differences(_ a: Preferences, _ b: Preferences) -> [String] {
        var d: [String] = []
        func differ(_ what: String, _ x: String, _ y: String) { if x != y { d.append("\(what): \(x) \u{2192} \(y)") } }
        func onOff(_ b: Bool) -> String { b ? "on" : "off" }
        func icon(_ i: DeviceIcon?) -> String { switch i { case .pc: return "desktop"; case .mac: return "laptop"; case .phone: return "phone"; case .tab: return "tablet"; case .usb: return "receiver"; case nil: return "automatic" } }
        func colours(_ m: ColourMode) -> String { m == .original ? "theme original" : m == .system ? "as the system" : m.rawValue }
        differ("Theme", a.theme.name, b.theme.name); differ("Colours", colours(a.mode), colours(b.mode)); differ("Opacity", "\(a.opacity)%", "\(b.opacity)%")
        differ("Mouse picture", onOff(a.showMouse), onOff(b.showMouse)); differ("Battery", onOff(a.showBattery), onOff(b.showBattery)); differ("Battery refresh", a.refresh.words, b.refresh.words)
        differ("Warning at 20%", onOff(a.low), onOff(b.low)); differ("Warning at 10%", onOff(a.critical), onOff(b.critical)); differ("Message when full", onOff(a.full), onOff(b.full))
        for i in 0..<3 {
            differ("Channel \(i + 1) name", a.names[i].isEmpty ? "as in the mouse" : a.names[i], b.names[i].isEmpty ? "as in the mouse" : b.names[i])
            differ("Channel \(i + 1) picture", icon(a.icons[i]), icon(b.icons[i]))
        }
        return d
    }
}

/// Plain JSON: strict, small and bounded.
enum JSON: Equatable {
    case object([String: JSON]), list([JSON]), text(String), number(Double), bool(Bool), null

    static func read(_ text: String) throws -> JSON {
        var r = Reader(s: Array(text.utf16))
        let v = try r.value(0)
        r.space()
        if r.i < r.s.count { throw Reader.bad }
        return v
    }

    static func quote(_ text: String) -> String {
        var t = "\""
        for u in text.utf16 {
            if u == 34 || u == 92 { t += "\\" + String(UnicodeScalar(UInt8(u))) } else if u < 32 || u > 126 { t += String(format: "\\u%04x", Int(u)) } else { t += String(UnicodeScalar(UInt8(u))) }
        }
        return t + "\""
    }

    struct Reader {
        let s: [UInt16]
        var i = 0
        static let bad = Refused(why: "Choose a valid JSON file.")
        static func c(_ x: Character) -> UInt16 { UInt16(x.asciiValue!) }

        init(s: [UInt16]) { self.s = s }

        mutating func space() { while i < s.count, [32, 9, 13, 10].contains(s[i]) { i += 1 } }
        mutating func next(_ x: Character) -> Bool { space(); if i < s.count, s[i] == Reader.c(x) { i += 1; return true }; return false }
        mutating func word(_ w: String) -> Bool { let u = Array(w.utf16); if i + u.count <= s.count, Array(s[i..<i + u.count]) == u { i += u.count; return true }; return false }

        mutating func value(_ deep: Int) throws -> JSON {
            if deep > 8 { throw Reader.bad }
            space()
            if i >= s.count { throw Reader.bad }
            if s[i] == 34 { return .text(try words()) }
            if next("{") {
                var o: [String: JSON] = [:]
                if next("}") { return .object(o) }
                repeat {
                    space()
                    guard i < s.count, s[i] == 34 else { throw Reader.bad }
                    let k = try words()
                    guard next(":"), o[k] == nil else { throw Reader.bad }
                    o[k] = try value(deep + 1)
                    if next("}") { return .object(o) }
                } while next(",")
                throw Reader.bad
            }
            if next("[") {
                var l: [JSON] = []
                if next("]") { return .list(l) }
                repeat { l.append(try value(deep + 1)); if next("]") { return .list(l) } } while next(",")
                throw Reader.bad
            }
            if word("true") { return .bool(true) }
            if word("false") { return .bool(false) }
            if word("null") { return .null }
            return .number(try number())
        }

        mutating func number() throws -> Double {
            let from = i
            func digit(_ k: Int) -> Bool { k < s.count && (48...57).contains(s[k]) }
            if i < s.count, s[i] == Reader.c("-") { i += 1 }
            guard digit(i) else { throw Reader.bad }
            if s[i] == 48 { i += 1 } else { while digit(i) { i += 1 } }
            if i < s.count, s[i] == Reader.c("."), digit(i + 1) { i += 1; while digit(i) { i += 1 } }
            if i < s.count, s[i] == Reader.c("e") || s[i] == Reader.c("E") {
                var k = i + 1
                if k < s.count, s[k] == Reader.c("+") || s[k] == Reader.c("-") { k += 1 }
                if digit(k) { i = k; while digit(i) { i += 1 } }
            }
            guard let d = Double(String(decoding: s[from..<i], as: UTF16.self)), d.isFinite else { throw Reader.bad }
            return d
        }

        mutating func words() throws -> String {
            var t: [UInt16] = []
            i += 1
            while true {
                guard i < s.count, s[i] >= 32 else { throw Reader.bad }
                let x = s[i]
                i += 1
                if x == 34 { return String(decoding: t, as: UTF16.self) }
                if x != 92 { t.append(x); continue }
                guard i < s.count else { throw Reader.bad }
                let e = s[i]
                i += 1
                switch e {
                case 34, 92, 47: t.append(e)
                case Reader.c("b"): t.append(8)
                case Reader.c("f"): t.append(12)
                case Reader.c("n"): t.append(10)
                case Reader.c("r"): t.append(13)
                case Reader.c("t"): t.append(9)
                case Reader.c("u"):
                    let hex = i + 4 <= s.count ? String(decoding: s[i..<i + 4], as: UTF16.self) : ""
                    guard hex.utf8.count == 4, hex.utf8.allSatisfy({ (48...57).contains($0) || (65...70).contains($0) || (97...102).contains($0) }), let code = UInt16(hex, radix: 16) else { throw Reader.bad }
                    t.append(code)
                    i += 4
                default: throw Reader.bad
                }
            }
        }
    }
}
