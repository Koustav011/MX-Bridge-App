// How the mouse and its channels look, in six themes. Used by the menu bar panel, the widgets and the previews.
// Views only: a press is handed to whoever shows them.

import MXBridgeCore
import SwiftUI

extension Color { init(_ t: Tint) { self.init(.sRGB, red: t.red, green: t.green, blue: t.blue) } }

enum FaceSize { case small, medium, large, strip }

/// Wraps a channel in whatever answers a press: a normal button, or a widget's.
typealias Press = (Int, AnyView) -> AnyView

struct FaceView: View {
    let face: Face
    let theme: ThemeID
    let mode: ColourMode
    let size: FaceSize
    var press: Press = { _, v in v }
    @Environment(\.colorScheme) private var scheme

    private var skin: Skin { Skin.of(theme) }
    private var p: MXBridgeCore.Palette { skin.palette(mode, systemIsDark: scheme == .dark) }

    var body: some View {
        Group {
            switch size {
            case .small: small
            case .medium: medium
            case .large: large
            case .strip: strip
            }
        }
        .foregroundStyle(Color(p.ink))
        .dynamicTypeSize(...DynamicTypeSize.xLarge)
    }

    // ---- the four shapes ----

    private var small: some View {
        VStack(spacing: 8) {
            HStack(spacing: 6) {
                if face.showMouse { MouseMark(face: face, skin: skin, p: p, height: 30) }
                Spacer(minLength: 0)
                if face.showBattery { PowerFigure(face: face, skin: skin, p: p, size: 17, words: false) }
            }
            .frame(height: 32)
            if face.slots.isEmpty { empty } else {
                HStack(spacing: 6) { ForEach(face.slots) { s in press(s.id, AnyView(Chip(slot: s, skin: skin, p: p, style: .upright))) } }
            }
        }
    }

    private var strip: some View {
        HStack(spacing: 10) {
            if face.showMouse { MouseMark(face: face, skin: skin, p: p, height: 34) }
            if face.showBattery, !skin.powerLast { PowerFigure(face: face, skin: skin, p: p, size: 17, words: false) }
            if face.showMouse || face.showBattery { line(upright: true) }
            if face.slots.isEmpty { empty } else { ForEach(face.slots) { s in press(s.id, AnyView(Chip(slot: s, skin: skin, p: p, style: .flat))) } }
            if face.showBattery, skin.powerLast { line(upright: true); PowerFigure(face: face, skin: skin, p: p, size: 17, words: false) }
        }
    }

    private var medium: some View {
        HStack(spacing: 14) {
            if face.showMouse || face.showBattery {
                VStack(alignment: .leading, spacing: 6) {
                    if face.showMouse { MouseMark(face: face, skin: skin, p: p, height: 62).frame(maxWidth: .infinity) }
                    Spacer(minLength: 0)
                    if face.showBattery { PowerFigure(face: face, skin: skin, p: p, size: 21, words: true) }
                }
                .frame(width: 104)
                line(upright: true)
            }
            rows(spacing: 5)
        }
    }

    private var large: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack(spacing: 14) {
                if face.showMouse { MouseMark(face: face, skin: skin, p: p, height: skin.mouse == .outline ? 58 : 72) }
                VStack(alignment: .leading, spacing: 4) {
                    Text("MX Master").font(.system(size: 18, weight: .semibold)).lineLimit(1).fixedSize()
                    Text(face.note.isEmpty ? face.summary : face.note).font(.system(size: 13)).foregroundStyle(Color(face.note.isEmpty ? p.quiet : p.accentText)).lineLimit(face.note.isEmpty ? 1 : 3).minimumScaleFactor(0.8).fixedSize(horizontal: false, vertical: true)
                    if face.showBattery, !skin.powerLast { PowerFigure(face: face, skin: skin, p: p, size: 21, words: true) }
                }
                Spacer(minLength: 0)
                if face.showBattery, skin.powerLast { PowerFigure(face: face, skin: skin, p: p, size: 21, words: false) }
            }
            line(upright: false)
            rows(spacing: 8)
        }
    }

    @ViewBuilder private func rows(spacing: CGFloat) -> some View {
        if face.slots.isEmpty { empty } else {
            VStack(spacing: spacing) { ForEach(face.slots) { s in press(s.id, AnyView(Chip(slot: s, skin: skin, p: p, style: .row))) } }
        }
    }

    private var empty: some View { Text("Open MX Bridge and check the mouse once.").font(.system(size: 14, weight: .medium)).multilineTextAlignment(.center).minimumScaleFactor(0.8).frame(maxWidth: .infinity, maxHeight: .infinity) }

    private func line(upright: Bool) -> some View {
        Color(p.divider).frame(width: upright ? 1 : nil, height: upright ? nil : 1).padding(upright ? .vertical : .horizontal, upright ? 6 : 0).accessibilityHidden(true)
    }
}

// ---- one channel ----

struct Chip: View {
    enum Style { case flat, upright, row }
    let slot: Face.Slot
    let skin: Skin
    let p: MXBridgeCore.Palette
    let style: Style

    private var filled: Bool { slot.look == .connected }
    private var chosen: Bool { slot.look == .connected || slot.look == .sent }
    private var ink: Color { Color(filled ? p.onActive : p.ink) }
    private var shape: RoundedRectangle { RoundedRectangle(cornerRadius: min(skin.buttonRadius, style == .flat ? 17 : 15), style: .continuous) }

    var body: some View {
        content
            .foregroundStyle(ink)
            .frame(maxWidth: style == .flat ? nil : .infinity, minHeight: style == .flat ? 34 : 30, maxHeight: style == .flat ? 34 : .infinity)
            .background { back }
            .contentShape(shape)
            .accessibilityElement(children: .ignore)
            .accessibilityLabel("\(slot.id + 1), \(slot.name)")
            .accessibilityValue(slot.look == .none ? "" : slot.says)
            .accessibilityHint(slot.look == .none ? slot.says : "")
            .accessibilityAddTraits(filled ? .isSelected : [])
    }

    @ViewBuilder private var back: some View {
        if skin.raised { shape.fill(Color((filled ? p.active : p.second).mixed(with: Tint(0), p.isDark ? 0.5 : 0.28))).offset(y: 2) }
        if filled { shape.fill(Color(p.active)) }
        else if slot.look == .sent { shape.fill(Color(p.back)); shape.strokeBorder(Color(skin.id == .studio ? p.active : p.ink), lineWidth: 1.6) }
        else if skin.chips { shape.fill(Color(p.second)); if skin.id == .porcelain || skin.id == .glacier { shape.strokeBorder(Color(p.divider), lineWidth: 1) } }
    }

    @ViewBuilder private var content: some View {
        switch style {
        case .upright:
            VStack(spacing: 6) {
                DeviceShape(icon: slot.icon).stroke(ink, style: StrokeStyle(lineWidth: 1.7, lineCap: .round, lineJoin: .round)).frame(width: 24, height: 24)
                HStack(spacing: 3) { number; mark(size: 13) }
            }
            .padding(.vertical, 6)
        case .flat:
            HStack(spacing: 8) {
                mark(size: 14)
                number
                if skin.deviceIcons { DeviceShape(icon: slot.icon).stroke(ink, style: StrokeStyle(lineWidth: 1.4, lineCap: .round, lineJoin: .round)).frame(width: 18, height: 18) }
                if !skin.namesWhenChosen || chosen { name(14) }
            }
            .padding(.horizontal, 13)
        case .row:
            HStack(spacing: 10) {
                number
                DeviceShape(icon: slot.icon).stroke(ink, style: StrokeStyle(lineWidth: 1.5, lineCap: .round, lineJoin: .round)).frame(width: 20, height: 20)
                name(15)
                Spacer(minLength: 0)
                mark(size: 17)
            }
            .padding(.horizontal, 12)
        }
    }

    private func name(_ size: CGFloat) -> some View { Text(slot.name).font(.system(size: size, weight: filled ? .semibold : .medium)).lineLimit(1).truncationMode(.tail) }

    @ViewBuilder private var number: some View {
        let t = Text("\(slot.id + 1)").font(.system(size: 14, weight: .semibold)).monospacedDigit()
        switch skin.number {
        case .plain: t
        case .key: t.frame(width: 21, height: 21).overlay(RoundedRectangle(cornerRadius: 6).strokeBorder(ink.opacity(0.45), lineWidth: 1.2))
        case .dot: t.frame(width: 21, height: 21).background(Circle().fill(filled ? ink.opacity(0.16) : Color(p.divider)))
        }
    }

    /// Solid check only for what this device knows itself; an arrow for "sent".
    @ViewBuilder private func mark(size: CGFloat) -> some View {
        switch slot.look {
        case .connected:
            if skin.id == .studio { Image(systemName: "checkmark.circle.fill").symbolRenderingMode(.palette).foregroundStyle(p.isDark ? Color(p.onActive) : .white, Color(p.accent)).font(.system(size: size)) }
            else { Image(systemName: "checkmark").font(.system(size: size * 0.85, weight: .bold)) }
        case .sent: Image(systemName: "arrow.right").font(.system(size: size * 0.85, weight: .semibold))
        case .switching: ProgressView().controlSize(.mini)
        case .failed: Image(systemName: "exclamationmark.circle").font(.system(size: size, weight: .medium)).foregroundStyle(Color(p.red))
        case .none: if style == .row { Circle().strokeBorder(Color(p.quiet).opacity(0.7), lineWidth: 1.4).frame(width: size, height: size) }
        }
    }
}

// ---- the mouse and its battery ----

struct MouseMark: View {
    let face: Face
    let skin: Skin
    let p: MXBridgeCore.Palette
    let height: CGFloat

    private var level: Double { Double(face.percent ?? 0) / 100 }
    private var colour: Color { Color(face.percent.map { $0 <= 20 && !face.charging ? p.battery($0) : p.accent } ?? p.quiet).opacity(face.stale ? 0.55 : 1) }
    private var ring: Bool { skin.mouse == .ring && face.showBattery && face.percent != nil }

    var body: some View {
        Group {
            if skin.mouse == .picture { Image(p.isDark ? "MouseDark" : "MouseLight").resizable().interpolation(.high).scaledToFit() }
            else {
                ZStack {
                    if ring {
                        Circle().stroke(Color(p.divider), lineWidth: height * 0.085).padding(height * 0.045)
                        Circle().trim(from: 0, to: level).stroke(colour, style: StrokeStyle(lineWidth: height * 0.085, lineCap: .round)).rotationEffect(.degrees(-90)).padding(height * 0.045)
                    }
                    if skin.mouse == .gauge, face.showBattery, face.percent != nil {
                        GeometryReader { g in VStack(spacing: 0) { Spacer(minLength: 0); colour.frame(height: g.size.height * level) } }.mask { MouseShape(wheel: false) }
                    }
                    MouseShape(wheel: true).stroke(Color(p.ink), style: StrokeStyle(lineWidth: max(1.6, height * 0.055), lineCap: .round)).padding(ring ? height * 0.24 : 1)
                }
                .aspectRatio(1, contentMode: .fit)
            }
        }
        .frame(height: height)
        .opacity(face.slots.contains { $0.look == .connected } ? 1 : 0.6)
        .accessibilityHidden(true)
    }
}

struct PowerFigure: View {
    let face: Face
    let skin: Skin
    let p: MXBridgeCore.Palette
    let size: CGFloat
    let words: Bool

    private var colour: Color { Color(face.percent.map { face.stale ? p.quiet : $0 <= 10 ? p.red : $0 <= 20 ? p.orange : p.ink } ?? p.quiet) }
    private var symbol: String? { face.percent == nil ? nil : face.charging ? "bolt.fill" : face.full ? "checkmark" : face.problem ? "exclamationmark.circle" : face.stale ? "clock" : nil }

    var body: some View {
        VStack(alignment: .leading, spacing: 2) {
            HStack(spacing: 6) {
                if let symbol { Image(systemName: symbol).font(.system(size: size * 0.8, weight: .semibold)).foregroundStyle(Color(face.stale ? p.quiet : face.problem ? p.orange : p.accent)) }
                else if skin.power == .cell || skin.power == .badge { Cell(percent: face.percent, p: p).frame(width: size * 1.35, height: size * 0.75) }
                if skin.power == .dots { DotFigure(text: face.figure, colour: colour).frame(height: size) }
                else { Text(face.figure).font(.system(size: size, weight: .semibold)).monospacedDigit().foregroundStyle(colour).lineLimit(1).fixedSize() }
            }
            .padding(.horizontal, skin.power == .badge ? 9 : 0)
            .padding(.vertical, skin.power == .badge ? 4 : 0)
            .background { if skin.power == .badge { Capsule().fill(Color(p.back.mixed(with: p.accent, p.isDark ? 0.22 : 0.15))) } }
            if skin.power == .dots, words { Lamps(percent: face.percent ?? 0, on: colour, off: Color(p.divider)).frame(maxWidth: size * 4.2).frame(height: 4) }
            if words, !face.batteryWords.isEmpty { Text(face.batteryWords).font(.system(size: 12)).foregroundStyle(Color(p.quiet)).lineLimit(1).minimumScaleFactor(0.8) }
        }
        .accessibilityElement(children: .ignore)
        .accessibilityLabel(face.percent == nil ? "Mouse battery not read yet" : "Mouse battery \(face.figure). \(face.batteryWords)")
    }
}

private struct Cell: View {
    let percent: Int?
    let p: MXBridgeCore.Palette
    var body: some View {
        GeometryReader { g in
            let w = g.size.width * 0.9, h = g.size.height
            RoundedRectangle(cornerRadius: h * 0.28).strokeBorder(Color(p.quiet), lineWidth: 1.5).frame(width: w, height: h)
            Capsule().fill(Color(p.quiet)).frame(width: 2, height: h * 0.35).offset(x: w + 1.5, y: h * 0.325)
            if let percent { RoundedRectangle(cornerRadius: h * 0.12).fill(Color(p.battery(percent))).frame(width: max(2, (w - 6) * Double(percent) / 100), height: h - 6).offset(x: 3, y: 3) }
        }
    }
}

private struct DotFigure: View {
    let text: String
    let colour: Color
    var body: some View {
        Canvas { c, size in
            let step = size.height / 7
            for d in Dots.lit(text) { c.fill(Path(ellipseIn: CGRect(x: Double(d.x) * step, y: Double(d.y) * step, width: step * 0.92, height: step * 0.92)), with: .color(colour)) }
        }
        .aspectRatio(CGFloat(text.count * 6 - 1) / 7, contentMode: .fit)
    }
}

private struct Lamps: View {
    let percent: Int
    let on, off: Color
    var body: some View { HStack(spacing: 2) { ForEach(0..<10, id: \.self) { i in RoundedRectangle(cornerRadius: 1).fill(i * 10 < percent ? on : off) } } }
}

// ---- drawings on a 24 by 24 grid ----

struct MouseShape: Shape {
    let wheel: Bool
    func path(in r: CGRect) -> Path {
        let s = min(r.width, r.height) / 24, o = CGPoint(x: r.midX - 12 * s, y: r.midY - 12 * s)
        var p = Path(roundedRect: CGRect(x: o.x + 5.6 * s, y: o.y + 2.4 * s, width: 12.8 * s, height: 19.2 * s), cornerRadius: 6.4 * s)
        if wheel { p.move(to: CGPoint(x: o.x + 12 * s, y: o.y + 6.4 * s)); p.addLine(to: CGPoint(x: o.x + 12 * s, y: o.y + 9.6 * s)) }
        return p
    }
}

struct DeviceShape: Shape {
    let icon: DeviceIcon
    func path(in r: CGRect) -> Path {
        let s = min(r.width, r.height) / 24, ox = r.midX - 12 * s, oy = r.midY - 12 * s
        var p = Path()
        func box(_ x: Double, _ y: Double, _ w: Double, _ h: Double, _ c: Double) { p.addRoundedRect(in: CGRect(x: ox + x * s, y: oy + y * s, width: w * s, height: h * s), cornerSize: CGSize(width: c * s, height: c * s)) }
        func line(_ a: Double, _ b: Double, _ c: Double, _ d: Double) { p.move(to: CGPoint(x: ox + a * s, y: oy + b * s)); p.addLine(to: CGPoint(x: ox + c * s, y: oy + d * s)) }
        switch icon {
        case .pc: box(2, 3.6, 20, 12.6, 1.8); line(12, 16.4, 12, 20.4); line(8, 20.6, 16, 20.6)
        case .mac: box(4.5, 5, 15, 11, 1.6); line(2, 19.4, 22, 19.4)
        case .phone: box(6.6, 2.4, 10.8, 19.2, 2.2); line(11, 18.4, 13, 18.4)
        case .tab: box(2, 4.6, 20, 14.8, 1.8); line(18.9, 11.9, 18.9, 12.1)
        case .usb: box(3.8, 12.2, 16.4, 8.6, 1.6); box(6.6, 3.2, 10.8, 9, 1.4); line(9.9, 7.2, 9.9, 7.8); line(14.1, 7.2, 14.1, 7.8)
        }
        return p
    }
}
