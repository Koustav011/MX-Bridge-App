// The widgets. They show what the app last knew and can't talk to the mouse themselves.

import AppIntents
import MXBridgeCore
import SwiftUI
import WidgetKit

struct Moment: TimelineEntry {
    let date: Date
    let face: Face
    let preferences: Preferences
}

struct Moments: TimelineProvider {
    func placeholder(in context: Context) -> Moment { Moment(date: .now, face: .sample(.connected, Preferences()), preferences: Preferences()) }
    func getSnapshot(in context: Context, completion: @escaping (Moment) -> Void) {
        let p = Store.preferences, k = Store.knowledge
        completion(Moment(date: .now, face: context.isPreview && !k.known ? .sample(.connected, p) : k.face(p), preferences: p))
    }
    /// Now, and once more when the reading has become an old one.
    func getTimeline(in context: Context, completion: @escaping (Timeline<Moment>) -> Void) {
        let p = Store.preferences, k = Store.knowledge, now = Moment(date: .now, face: k.face(p), preferences: p)
        var later = now.face
        later.stale = later.percent != nil
        let old = k.readAt.addingTimeInterval(181 * 60)
        completion(Timeline(entries: old > .now ? [now, Moment(date: old, face: later, preferences: p)] : [now], policy: .never))
    }
}

struct WidgetFace: View {
    let moment: Moment
    @Environment(\.widgetFamily) private var family
    @Environment(\.colorScheme) private var scheme

    var body: some View {
        FaceView(face: moment.face, theme: moment.preferences.theme, mode: moment.preferences.mode, size: family == .systemSmall ? .small : family == .systemMedium ? .medium : .large) { slot, v in
            AnyView(Button(intent: MoveMouse(slot: slot)) { v }.buttonStyle(.plain))
        }
        .containerBackground(for: .widget) { Color(Skin.of(moment.preferences.theme).palette(moment.preferences.mode, systemIsDark: scheme == .dark).back) }
    }
}

@main
struct MXBridgeWidget: Widget {
    var body: some WidgetConfiguration {
        StaticConfiguration(kind: "MXBridge", provider: Moments()) { WidgetFace(moment: $0) }
            .configurationDisplayName("MX Bridge")
            .description("Your mouse, its battery and its three devices.")
            .supportedFamilies([.systemSmall, .systemMedium, .systemLarge])
    }
}
