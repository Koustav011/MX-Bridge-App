// What a tap on a widget does, also for Shortcuts and Siri. It opens the app, because only the app may use Bluetooth.

import AppIntents

enum Channel: Int, AppEnum {
    case one = 0, two, three
    static let typeDisplayRepresentation: TypeDisplayRepresentation = "Channel"
    static let caseDisplayRepresentations: [Channel: DisplayRepresentation] = [.one: "Channel 1", .two: "Channel 2", .three: "Channel 3"]
}

struct MoveMouse: AppIntent {
    static let title: LocalizedStringResource = "Move the mouse"
    static let description = IntentDescription("Opens MX Bridge and sends your mouse to a channel.")
    static let openAppWhenRun = true

    @Parameter(title: "Channel") var channel: Channel

    init() {}
    init(slot: Int) { channel = Channel(rawValue: slot) ?? .one }

    @MainActor func perform() async throws -> some IntentResult {
        #if !MXB_WIDGET
        await AppModel.shared.move(to: channel.rawValue)
        #endif
        return .result()
    }
}
