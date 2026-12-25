// The app's decisions: check, switch, notice, read. One conversation with the mouse at a time.
// The windows and widgets only show what is in here. Every message to the mouse goes out from here.

import Foundation

/// Opens a conversation with the mouse, or says why not.
public protocol Finder: AnyObject {
    func open() async -> Wire?
    /// Without asking the mouse anything.
    func mouseIsHere() async -> Bool
    /// Bluetooth off, not allowed, not supported: said to the person as it is. nil: nothing in the way.
    func obstacle() async -> String?
}

public enum Answer: Equatable, Sendable { case ok, problem(String) }

@MainActor
public final class Bridge {
    public private(set) var knows: Knowledge { didSet { if knows != oldValue { save?(knows); changed?() } } }
    public private(set) var switching = -1
    public private(set) var failed = -1
    public private(set) var message = ""
    public private(set) var busy = false
    public var notified: ((String, String) -> Void)?
    public var changed: (() -> Void)?
    public var save: ((Knowledge) -> Void)?
    public var preferences: () -> Preferences

    private let finder: Finder
    private var failedUntil = Date.distantPast, messageUntil = Date.distantPast
    private var queued = -1

    public init(finder: Finder, knows: Knowledge = Knowledge(), preferences: @escaping () -> Preferences) { self.finder = finder; self.knows = knows; self.preferences = preferences }

    // ---- what is shown ----

    public func look(_ slot: Int) -> Look? {
        guard knows.shown(slot) else { return nil }
        return slot == switching ? .switching : slot == failed ? .failed : knows.look(slot)
    }
    public func name(_ slot: Int) -> String { knows.name(slot, preferences()) }
    public func storedName(_ slot: Int) -> String { knows.storedName(slot) }

    private func say(_ s: String) { message = s; messageUntil = Clock.now().addingTimeInterval(12); changed?() }
    private func fail(_ slot: Int, _ why: String) { failed = slot; failedUntil = Clock.now().addingTimeInterval(12); say(why) }

    /// Takes old marks away. Called now and then while the app is on.
    public func tick() async {
        let now = Clock.now()
        if !message.isEmpty, now > messageUntil { message = ""; changed?() }
        if failed >= 0, now > failedUntil { failed = -1; changed?() }
        if !busy, knows.due(everyMinutes: preferences().refresh.minutes), await finder.mouseIsHere() { await readBattery() }
    }

    // ---- talking to the mouse ----

    private func alone(_ job: () async -> Void) async {
        guard !busy else { return }
        busy = true
        await job()
        busy = false
        changed?()
        let next = queued
        queued = -1
        if next >= 0 { await switchTo(next) }
    }

    /// Reads the channels, names and battery. Changes nothing on the mouse. The answer is for the person.
    @discardableResult public func check() async -> Answer {
        var answer = Answer.problem("Still busy with the mouse. Try again in a moment.")
        await alone {
            if let why = await finder.obstacle() { answer = .problem(why); return }
            guard let wire = await finder.open() else {
                answer = .problem(await finder.mouseIsHere() ? "The mouse is here, but this device didn't let the app talk to it." : "The mouse isn't on this device now. Bring it here with the button underneath, move it, and check again.")
                return
            }
            let mouse = Mouse(wire)
            if await mouse.readChannel() {
                await mouse.readNames()
                _ = await mouse.readBattery()
                _ = await wire.listen(false)
                knows.learn(mouse.reading)
                warn()
                answer = .ok
            } else { answer = .problem("The mouse didn't answer the question about its channels (code \(mouse.lastError)).") }
            await wire.close()
        }
        return answer
    }

    public func switchTo(_ slot: Int) async {
        guard switching < 0, (0..<Mouse.slots).contains(slot) else { return }       // one switch at a time
        if busy { queued = slot; switching = slot; changed?(); switching = -1; return }
        if knows.known, slot == knows.thisSlot, knows.place == .here { say("The mouse is already on \(name(slot))."); return }
        guard !knows.known || knows.shown(slot) else { say("Nothing is paired on channel \(slot + 1)."); return }
        switching = slot
        failed = -1
        message = ""
        changed?()
        await alone {
            defer { switching = -1 }
            if let why = await finder.obstacle() { fail(slot, why); return }
            guard let wire = await finder.open() else {
                if await finder.mouseIsHere() { fail(slot, "Couldn't reach the mouse. Try again.") } else { knows.left(); fail(slot, "The mouse isn't on this device. Use the device that has it, or the button under the mouse.") }
                return
            }
            switch await Mouse(wire).switchTo(slot, paired: knows.paired[slot]) {
            case .sent:
                if await wire.gone(within: 2500) { knows.sent(to: slot) } else if await stayed(wire) { fail(slot, "The mouse didn't switch. Try again.") } else { knows.sent(to: slot) }
            case .alreadyThere: knows.here(); say("The mouse is already on \(name(slot)).")
            case .nothingPaired: fail(slot, "Nothing is paired on channel \(slot + 1).")
            case .noAnswer: fail(slot, "The mouse didn't answer. Try again.")
            }
            await wire.close()
        }
    }

    private func stayed(_ wire: Wire) async -> Bool {
        guard await wire.listen(true) else { return false }
        let answered = await Mouse(wire).readChannel()
        if answered { _ = await wire.listen(false) }
        return answered
    }

    public func readBattery() async {
        await alone {
            guard await finder.obstacle() == nil, let wire = await finder.open() else { return }
            let power = await Mouse(wire).readBattery()
            _ = await wire.listen(false)
            await wire.close()
            knows.learn(power)
            if power?.percent != nil { warn() }
        }
    }

    private func warn() {
        let p = preferences(), left = "\(knows.power?.percent ?? 0)% left."
        switch knows.warning() {
        case .critical where p.critical: notified?("Mouse battery is very low", left + " Plug it in soon, or it will stop.")
        case .critical where p.low, .low where p.low: notified?("Mouse battery is low", left + " Plug it in when you can.")
        case .full where p.full: notified?("Mouse battery is full", "You can unplug it.")
        default: break
        }
    }

    // ---- what this device notices by itself ----

    /// It is on this device. Seconds after a send, that usually means nobody took it.
    public func arrived() async {
        let early = knows.cameBackEarly, slot = knows.sentSlot, news = knows.place != .here
        guard knows.known else { await check(); return }
        knows.here()
        if early { fail(slot, "The mouse is back. Is \(name(slot)) asleep, or its Bluetooth off?") }
        if news, preferences().refresh != .off, knows.minutesOld >= 1 { await readBattery() }
    }

    public func left() { knows.left() }
}
