// Settings and what is known of the mouse, in one place that the app and its widgets can both read.

import Foundation
import MXBridgeCore

enum Store {
    /// The app and its widget share this group. On a Mac there is no widget and no group.
    static let defaults: UserDefaults = {
        guard let group = Bundle.main.object(forInfoDictionaryKey: "MXBGroup") as? String, !group.isEmpty, let shared = UserDefaults(suiteName: group) else { return .standard }
        return shared
    }()

    static var preferences: Preferences {
        get { read("preferences") ?? Preferences() }
        set { write(newValue, "preferences") }
    }
    static var knowledge: Knowledge {
        get { read("knowledge") ?? Knowledge() }
        set { write(newValue, "knowledge") }
    }
    /// The settings from just before the last import, until the next change.
    static var beforeImport: Preferences? {
        get { read("beforeImport") }
        set { if let newValue { write(newValue, "beforeImport") } else { defaults.removeObject(forKey: "beforeImport") } }
    }

    private static func read<T: Decodable>(_ key: String) -> T? { defaults.data(forKey: key).flatMap { try? JSONDecoder().decode(T.self, from: $0) } }
    private static func write<T: Encodable>(_ value: T, _ key: String) { if let d = try? JSONEncoder().encode(value) { defaults.set(d, forKey: key) } }
}
