// Where the mouse is, as far as this device can know, and what each button shows.

import Foundation

/// The time. The tests put their own clock here, so that nine seconds or fourteen days take no time.
public enum Clock {
    nonisolated(unsafe) public static var now: () -> Date = { Date() }
}

public enum Place: String, Codable, Sendable {
    case unknown        // never seen on this device
    case here           // it answered, or it arrived
    case sent           // this device sent it away
    case silent         // it left by itself: asleep, off, or moved with its own button
}

/// What a device's button shows. Only `connected` is confirmed.
public enum Look: String, Codable, Sendable { case none, connected, switching, sent, failed }

public enum DeviceIcon: String, Codable, CaseIterable, Sendable { case pc, mac, phone, tab, usb }

public struct Knowledge: Codable, Equatable, Sendable {
    public var place = Place.unknown
    public var thisSlot = -1
    public var sentSlot = -1
    public var sentAt = Date.distantPast
    public var count = 0
    public var paired: [Bool?] = [nil, nil, nil]
    public var names = ["", "", ""]                 // as stored in the mouse
    public var power: Power?
    public var readAt = Date.distantPast
    public var told = 0                             // which battery warning was given last
    public var wasCharging = false

    public init() {}

    public var known: Bool { count > 0 }
    public func shown(_ slot: Int) -> Bool { slot < count && paired[slot] != false }

    /// The channel to highlight, or -1 when we cannot be sure.
    public var active: Int { place == .here ? thisSlot : place == .sent ? sentSlot : -1 }

    public mutating func learn(_ r: Reading) {
        count = r.count; thisSlot = r.current; paired = r.paired; names = r.names; place = .here; sentSlot = -1
        learn(r.power)
    }

    /// Keeps the last figure rather than show nothing.
    public mutating func learn(_ p: Power?) { if let p, p.percent != nil { power = p; readAt = Clock.now() } }

    public mutating func here() { place = .here; sentSlot = -1 }
    public mutating func sent(to slot: Int) { place = .sent; sentSlot = slot; sentAt = Clock.now() }
    /// If we sent it, we know where; otherwise it is asleep or was moved by hand.
    public mutating func left() { if place == .here { place = .silent } }

    /// A mouse that nobody took comes back by itself after about 5 seconds.
    public var cameBackEarly: Bool { place == .sent && abs(Clock.now().timeIntervalSince(sentAt)) < 9 }

    public var minutesOld: Double { abs(Clock.now().timeIntervalSince(readAt)) / 60 }
    /// nil: never read, or too long ago to mean anything.
    public var percent: Int? { minutesOld > 14 * 24 * 60 ? nil : power?.percent }
    public var charging: Bool { power?.state == .charging }
    /// An older reading, shown as such.
    public var stale: Bool { percent != nil && (place != .here || minutesOld > 180) }

    public func due(everyMinutes refresh: Int) -> Bool {
        guard refresh > 0, place == .here else { return false }
        return minutesOld >= Double(charging ? min(10, refresh) : refresh)
    }

    public enum Warning: Equatable, Sendable { case low, critical, full }

    /// One warning for each step down, one "full" for each charge. No repeats.
    public mutating func warning() -> Warning? {
        guard let percent = power?.percent, let state = power?.state else { return nil }
        switch state {
        case .charging: wasCharging = true; told = 0; return nil
        case .full:
            let news = wasCharging && told != 100
            wasCharging = false; told = 100
            return news ? .full : nil
        case .problem: return nil
        default: break
        }
        wasCharging = false
        if told == 100 || percent >= 25 { told = 0 }
        if percent <= 10, told != 10 { told = 10; return .critical }
        if percent <= 20, told == 0 { told = 20; return .low }
        return nil
    }
}
