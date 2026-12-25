import Foundation

/// Hands what a system callback brings to whoever waits for it, or gives up after a while. One waiter at a time.
public final class Mailbox<T>: @unchecked Sendable {
    private let lock = NSLock()
    private var items: [T] = []
    private var waiting: (id: Int, ask: CheckedContinuation<T?, Never>)?
    private var count = 0

    public init() {}

    public func put(_ item: T) {
        lock.lock()
        let w = waiting
        waiting = nil
        if w == nil { items.append(item) }
        lock.unlock()
        w?.ask.resume(returning: item)
    }

    public func clear() { lock.lock(); items = []; lock.unlock() }

    public func take(within ms: Int) async -> T? {
        await withCheckedContinuation { ask in
            lock.lock()
            if !items.isEmpty {
                let first = items.removeFirst()
                lock.unlock()
                ask.resume(returning: first)
                return
            }
            count += 1
            let id = count, before = waiting
            waiting = (id, ask)
            lock.unlock()
            before?.ask.resume(returning: nil)
            DispatchQueue.global().asyncAfter(deadline: .now() + .milliseconds(max(0, ms))) { self.giveUp(id) }
        }
    }

    private func giveUp(_ id: Int) {
        lock.lock()
        guard let w = waiting, w.id == id else { lock.unlock(); return }
        waiting = nil
        lock.unlock()
        w.ask.resume(returning: nil)
    }
}
