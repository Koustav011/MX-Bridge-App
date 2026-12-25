package mouseswitcher.tablet;

import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

/**
 * Settings that can travel in a file: "mx-bridge.profiles", version 1, the same file the offline editor
 * and the other apps write. A file is only ever read as data. It is checked in full before anything is
 * used, and one mistake refuses all of it. The checks are the same as in the Windows app's Profile.cs.
 */
final class Profile {
    static final class Refused extends Exception { Refused(String why) { super(why); } }

    static final int LARGEST = 100000;
    static final String[] DEVICES = {"windows", "androidTablet", "androidPhone", "macOS", "iPhone", "iPad"};
    private static final String[] DEVICE_NAMES = {"Windows PC", "Android tablet", "Android phone", "Mac", "iPhone", "iPad"};
    private static final String[] THEMES = {"graphite", "iris", "porcelain", "glacier", "studio", "signal"}, MODES = {"signature", "system", "light", "dark"}, SIZES = {"small", "medium", "large"},
            GAPS = {"none", "small", "normal", "large"}, MOTIONS = {"system", "on", "off"}, LAYOUTS = {"mini", "compact", "expanded"}, REFRESHES = {"off", "arrival", "15", "30", "60"};
    /** In the order of SwitchWidget.ICONS. */
    static final String[] ICONS = {"usb", "tab", "pc", "phone", "mac"};
    private static final int[] GAP_DP = {0, 10, 20, 30};
    private static final Pattern SHORTCUT = Pattern.compile("(Ctrl\\+|Ctrl\\+Alt\\+|Alt\\+)(Shift\\+)?[A-Z0-9]");
    private static final int FIELDS = 20;

    String theme = "studio", mode = "system", size = "medium", tabletGap = "normal", motion = "system", phoneLayout = "compact", refresh = "30";
    int opacity = 100;
    double delay = 1.5;
    boolean showMouse = true, showBattery = true, compact, alwaysOnTop = true, startAtLogin, tray, listen = true, low = true, critical = true, full;
    final String[] label = {"", "", ""}, icon = {"pc", "pc", "pc"}, shortcut = {"", "", ""};

    // ---- reading ----

    static Map<String, Profile> read(String text) throws Refused {
        if (text.length() > LARGEST) throw new Refused("This file is too large for a profile export.");
        Object all = new Json(text.startsWith("\uFEFF") ? text.substring(1) : text).read();
        Map<?, ?> top = all instanceof Map ? (Map<?, ?>) all : null;
        if (top == null || !"mx-bridge.profiles".equals(top.get("format")) || !Double.valueOf(1).equals(top.get("version")) || !(top.get("profiles") instanceof Map))
            throw new Refused("Choose an MX Bridge version 1 profile export.");
        Map<?, ?> profiles = (Map<?, ?>) top.get("profiles");
        for (Object k : top.keySet()) if (!Arrays.asList("format", "version", "profiles", "last").contains(k)) throw new Refused("The file has a part this version doesn't know: " + brief(k) + ".");
        for (Object k : profiles.keySet()) if (!Arrays.asList(DEVICES).contains(k)) throw new Refused("The file has a device this version doesn't know: " + brief(k) + ".");
        if (top.containsKey("last") && !Arrays.asList(DEVICES).contains(top.get("last"))) throw new Refused("The file names a device this version doesn't know.");
        Map<String, Profile> clean = new LinkedHashMap<String, Profile>();
        for (int i = 0; i < DEVICES.length; i++) {
            if (!(profiles.get(DEVICES[i]) instanceof Map)) throw new Refused("Missing " + DEVICE_NAMES[i] + " profile.");
            clean.put(DEVICES[i], one(DEVICES[i], (Map<?, ?>) profiles.get(DEVICES[i])));
        }
        return clean;
    }

    private static String brief(Object k) { String s = String.valueOf(k); return s.length() > 30 ? s.substring(0, 30) + "\u2026" : s; }

    private static Profile one(String device, Map<?, ?> o) throws Refused {
        Profile p = new Profile();
        p.theme = pick(o, "theme", THEMES);
        p.mode = pick(o, "mode", MODES);
        p.size = pick(o, "size", SIZES);
        p.opacity = (int) between(o, "opacity", 40, 100, 1);
        if ((device.equals("androidTablet") || device.equals("iPad")) && p.opacity != 70 && p.opacity != 85 && p.opacity != 100) throw wrong("opacity");
        p.tabletGap = pick(o, "tabletGap", GAPS);
        p.showMouse = yes(o, "showMouse");
        p.showBattery = yes(o, "showBattery");
        p.motion = pick(o, "motion", MOTIONS);
        p.compact = yes(o, "compact");
        p.delay = between(o, "delay", 0.5, 10, 2);
        p.alwaysOnTop = yes(o, "alwaysOnTop");
        p.startAtLogin = yes(o, "startAtLogin");
        p.tray = yes(o, "tray");
        p.listen = yes(o, "listen");
        p.phoneLayout = pick(o, "phoneLayout", LAYOUTS);
        p.refresh = pick(o, "refresh", REFRESHES);
        if (device.equals("windows") && p.refresh.equals("off")) throw wrong("refresh");
        p.low = yes(o, "low");
        p.critical = yes(o, "critical");
        p.full = yes(o, "full");
        List<?> l = o.get("channels") instanceof List ? (List<?>) o.get("channels") : null;
        if (l == null || l.size() != 3) throw new Refused("Each profile needs three channel settings.");
        if (o.size() != FIELDS) throw new Refused("A profile has a setting this version doesn't know.");
        for (int i = 0; i < 3; i++) {
            Map<?, ?> c = l.get(i) instanceof Map ? (Map<?, ?>) l.get(i) : null;
            if (c == null || c.size() != 3 || !words(c, "label", 40) || !words(c, "icon", 10) || !words(c, "shortcut", 32) || !Arrays.asList(ICONS).contains(c.get("icon"))) throw new Refused("Invalid channel settings.");
            p.label[i] = (String) c.get("label");
            p.icon[i] = (String) c.get("icon");
            p.shortcut[i] = (String) c.get("shortcut");
            if (p.shortcut[i].length() == 0) continue;
            if (!SHORTCUT.matcher(p.shortcut[i]).matches()) throw new Refused("Invalid channel settings.");
            for (int k = 0; k < i; k++) if (p.shortcut[k].equals(p.shortcut[i])) throw new Refused("Each shortcut must be unique.");
        }
        return p;
    }

    private static Refused wrong(String field) { return new Refused("Invalid value for " + field + "."); }

    private static boolean words(Map<?, ?> o, String key, int longest) {
        Object v = o.get(key);
        if (!(v instanceof String) || ((String) v).length() > longest) return false;
        for (char c : ((String) v).toCharArray()) if (c < ' ') return false;
        return true;
    }

    private static String pick(Map<?, ?> o, String key, String[] allowed) throws Refused {
        Object v = o.get(key);
        if (!(v instanceof String) || !Arrays.asList(allowed).contains(v)) throw wrong(key);
        return (String) v;
    }

    private static boolean yes(Map<?, ?> o, String key) throws Refused {
        if (!(o.get(key) instanceof Boolean)) throw wrong(key);
        return (Boolean) o.get(key);
    }

    private static double between(Map<?, ?> o, String key, double low, double high, int perUnit) throws Refused {
        if (!(o.get(key) instanceof Double)) throw wrong(key);
        double d = (Double) o.get(key);
        if (d < low || d > high || d * perUnit != Math.floor(d * perUnit)) throw wrong(key);
        return d;
    }

    // ---- writing ----

    static String write(Map<String, Profile> profiles, String last) {
        StringBuilder t = new StringBuilder("{\r\n  \"format\": \"mx-bridge.profiles\",\r\n  \"version\": 1,\r\n  \"profiles\": {");
        for (int i = 0; i < DEVICES.length; i++) {
            Profile p = profiles.get(DEVICES[i]);
            t.append(i > 0 ? "," : "").append("\r\n    \"").append(DEVICES[i]).append("\": {");
            put(t, "theme", Json.quote(p.theme)); put(t, "mode", Json.quote(p.mode)); put(t, "size", Json.quote(p.size)); put(t, "opacity", p.opacity);
            put(t, "tabletGap", Json.quote(p.tabletGap)); put(t, "showMouse", p.showMouse); put(t, "showBattery", p.showBattery); put(t, "motion", Json.quote(p.motion)); put(t, "compact", p.compact);
            put(t, "delay", new BigDecimal(String.valueOf(p.delay)).stripTrailingZeros().toPlainString()); put(t, "alwaysOnTop", p.alwaysOnTop); put(t, "startAtLogin", p.startAtLogin); put(t, "tray", p.tray); put(t, "listen", p.listen);
            put(t, "phoneLayout", Json.quote(p.phoneLayout)); put(t, "refresh", Json.quote(p.refresh)); put(t, "low", p.low); put(t, "critical", p.critical); put(t, "full", p.full);
            t.append("\r\n      \"channels\": [");
            for (int c = 0; c < 3; c++)
                t.append(c > 0 ? ", " : "").append("{ \"label\": ").append(Json.quote(p.label[c])).append(", \"icon\": ").append(Json.quote(p.icon[c])).append(", \"shortcut\": ").append(Json.quote(p.shortcut[c])).append(" }");
            t.append("]\r\n    }");
        }
        return t.append("\r\n  },\r\n  \"last\": \"").append(last).append("\"\r\n}\r\n").toString();
    }

    private static void put(StringBuilder t, String key, Object value) { t.append("\r\n      \"").append(key).append("\": ").append(value).append(","); }

    // ---- between a file and this device's own settings ----

    static String modeOf(Memory m) { return MODES[m.theme() == Memory.ORIGINAL ? 0 : m.theme() + 1]; }

    static Profile from(Memory m, boolean phone) {
        Profile p = new Profile();
        p.theme = SwitchWidget.SKINS[m.skin()];
        p.mode = modeOf(m);
        p.opacity = m.choice("solid", 100);
        p.tabletGap = GAPS[Math.max(0, Math.min(3, Math.round(m.choice("gap", SwitchWidget.GAP) / 10f)))];
        p.showMouse = m.on("picture", true);
        p.showBattery = m.on("battery", true);
        p.listen = m.listen();
        p.refresh = m.refresh() < 0 ? "off" : m.refresh() == 0 ? "arrival" : String.valueOf(m.refresh());
        p.low = m.on("low", true); p.critical = m.on("critical", true); p.full = m.on("full", false);
        if (phone) p.phoneLayout = LAYOUTS[Math.max(0, Math.min(2, m.choice("phone", 1)))];
        for (int i = 0; i < 3; i++) {
            String n = m.ownName(i);
            p.label[i] = n.length() > 40 ? n.substring(0, 40) : n;
            p.icon[i] = ICONS[m.icon(i)];
        }
        return p;
    }

    /** The whole file. The other devices get the theme and otherwise the usual settings, with no names. */
    static String export(Memory m, boolean phone) {
        String mine = phone ? "androidPhone" : "androidTablet";
        Map<String, Profile> all = new LinkedHashMap<String, Profile>();
        for (String d : DEVICES) { Profile p = new Profile(); p.theme = SwitchWidget.SKINS[m.skin()]; p.mode = modeOf(m); all.put(d, p); }
        all.put(mine, from(m, phone));
        return write(all, mine);
    }

    /** Only the look: the theme and its colours. */
    void takeTheme(Memory to) {
        to.choose("skin", Arrays.asList(SwitchWidget.SKINS).indexOf(theme));
        to.choose("theme", mode.equals("signature") ? Memory.ORIGINAL : Arrays.asList(MODES).indexOf(mode) - 1);
    }

    /** Everything this device has a setting for. Listening runs all day, so switching it on needs its own yes. */
    void takeAll(Memory to, boolean phone, boolean listening) {
        takeTheme(to);
        to.choose("solid", opacity);
        if (phone) to.choose("phone", Arrays.asList(LAYOUTS).indexOf(phoneLayout));
        else to.choose("gap", GAP_DP[Arrays.asList(GAPS).indexOf(tabletGap)]);
        to.choose("picture", showMouse ? 1 : 0);
        to.choose("battery", showBattery ? 1 : 0);
        to.choose("refresh", refresh.equals("off") ? -1 : refresh.equals("arrival") ? 0 : Integer.parseInt(refresh));
        to.choose("low", low ? 1 : 0); to.choose("critical", critical ? 1 : 0); to.choose("full", full ? 1 : 0);
        if (listening) to.listen(listen);
        for (int i = 0; i < 3; i++) {
            int shown = to.icon(i), wanted = Arrays.asList(ICONS).indexOf(icon[i]);
            boolean own = to.ownIcon(i);
            to.rename(i, label[i]);
            if (own || shown != wanted) to.icon(i, wanted);         // else it is the picture the device gets by itself
        }
    }

    /** In words, what would be different. For the summary before anything is taken over. */
    static List<String> differences(Memory a, Memory b) {
        List<String> d = new ArrayList<String>();
        differ(d, "Theme", SwitchWidget.SKIN_NAMES[a.skin()], SwitchWidget.SKIN_NAMES[b.skin()]);
        differ(d, "Colours", colours(a), colours(b));
        differ(d, "Card", a.choice("solid", 100) + "%", b.choice("solid", 100) + "%");
        differ(d, "Space above and below", a.choice("gap", 20) + " dp", b.choice("gap", 20) + " dp");
        differ(d, "Largest layout", LAYOUTS[a.choice("phone", 1)], LAYOUTS[b.choice("phone", 1)]);
        differ(d, "Mouse picture", onOff(a.on("picture", true)), onOff(b.on("picture", true)));
        differ(d, "Battery", onOff(a.on("battery", true)), onOff(b.on("battery", true)));
        differ(d, "Listening for the mouse", onOff(a.listen()), onOff(b.listen()));
        differ(d, "Battery refresh", minutes(a.refresh()), minutes(b.refresh()));
        differ(d, "Warning at 20%", onOff(a.on("low", true)), onOff(b.on("low", true)));
        differ(d, "Warning at 10%", onOff(a.on("critical", true)), onOff(b.on("critical", true)));
        differ(d, "Message when full", onOff(a.on("full", false)), onOff(b.on("full", false)));
        for (int i = 0; i < 3; i++) {
            differ(d, "Channel " + (i + 1) + " name", a.ownName(i).length() > 0 ? a.ownName(i) : "as in the mouse", b.ownName(i).length() > 0 ? b.ownName(i) : "as in the mouse");
            differ(d, "Channel " + (i + 1) + " picture", picture(a.icon(i)), picture(b.icon(i)));
        }
        return d;
    }

    private static void differ(List<String> d, String what, String a, String b) { if (!a.equals(b)) d.add(what + ": " + a + " \u2192 " + b); }
    private static String onOff(boolean b) { return b ? "on" : "off"; }
    private static String minutes(int m) { return m < 0 ? "off" : m == 0 ? "on arrival" : m + " min"; }
    static String colours(Memory m) { return new String[]{"as Android", "light", "dark", "theme original"}[m.theme()]; }
    static String picture(int icon) { return new String[]{"receiver", "tablet", "desktop", "phone", "laptop"}[icon]; }

    /** Reads plain JSON: objects, lists, text, numbers, true, false, null. Strict, small and bounded. */
    static final class Json {
        private static final Pattern NUMBER = Pattern.compile("-?(0|[1-9][0-9]*)(\\.[0-9]+)?([eE][+-]?[0-9]+)?");
        private static final int DEEPEST = 8;
        private final String s;
        private int i;

        Json(String text) { s = text; }

        Object read() throws Refused {
            Object v = value(0);
            space();
            if (i < s.length()) throw bad();
            return v;
        }

        private static Refused bad() { return new Refused("Choose a valid JSON file."); }
        private void space() { while (i < s.length() && " \t\r\n".indexOf(s.charAt(i)) >= 0) i++; }
        private boolean next(char c) { space(); if (i >= s.length() || s.charAt(i) != c) return false; i++; return true; }
        private boolean word(String w) { if (!s.startsWith(w, i)) return false; i += w.length(); return true; }

        private Object value(int deep) throws Refused {
            if (deep > DEEPEST) throw bad();
            space();
            if (i >= s.length()) throw bad();
            if (s.charAt(i) == '"') return words();
            if (next('{')) {
                Map<String, Object> o = new LinkedHashMap<String, Object>();
                if (next('}')) return o;
                do {
                    space();
                    if (i >= s.length() || s.charAt(i) != '"') throw bad();
                    String key = words();
                    if (!next(':') || o.containsKey(key)) throw bad();
                    o.put(key, value(deep + 1));
                    if (next('}')) return o;
                } while (next(','));
                throw bad();
            }
            if (next('[')) {
                List<Object> l = new ArrayList<Object>();
                if (next(']')) return l;
                do {
                    l.add(value(deep + 1));
                    if (next(']')) return l;
                } while (next(','));
                throw bad();
            }
            if (word("true")) return true;
            if (word("false")) return false;
            if (word("null")) return null;
            Matcher m = NUMBER.matcher(s).region(i, s.length());
            if (!m.lookingAt()) throw bad();
            i = m.end();
            double d = Double.parseDouble(m.group());
            if (Double.isInfinite(d)) throw bad();
            return d;
        }

        private String words() throws Refused {
            StringBuilder t = new StringBuilder();
            i++;
            while (true) {
                if (i >= s.length() || s.charAt(i) < ' ') throw bad();
                char c = s.charAt(i++);
                if (c == '"') return t.toString();
                if (c != '\\') { t.append(c); continue; }
                if (i >= s.length()) throw bad();
                c = s.charAt(i++);
                int at = "\"\\/bfnrt".indexOf(c);
                if (at >= 0) { t.append("\"\\/\b\f\n\r\t".charAt(at)); continue; }
                if (c != 'u' || i + 4 > s.length() || !s.substring(i, i + 4).matches("[0-9a-fA-F]{4}")) throw bad();
                t.append((char) Integer.parseInt(s.substring(i, i + 4), 16));
                i += 4;
            }
        }

        static String quote(String text) {
            StringBuilder t = new StringBuilder("\"");
            for (char c : text.toCharArray()) {
                if (c == '"' || c == '\\') t.append('\\').append(c);
                else if (c < ' ' || c > '~') t.append(String.format(Locale.ROOT, "\\u%04x", (int) c));
                else t.append(c);
            }
            return t.append('"').toString();
        }
    }
}
