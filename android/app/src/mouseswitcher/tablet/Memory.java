package mouseswitcher.tablet;

import android.content.Context;
import android.content.SharedPreferences;

import java.util.HashMap;
import java.util.Map;

/** What the widget knows between taps, and what the person has chosen. */
final class Memory {
    static final int UNKNOWN = 0, HERE = 1, SENT = 2, AWAY = 3;

    private final Context c;
    private final SharedPreferences p;
    /** Set only for a trial: choices that are looked at first. The widget keeps its own until they are taken over. */
    private final Map<String, Object> draft;

    Memory(Context c) { this(c, null); }
    Memory(Context c, Map<String, Object> draft) { this.c = c; p = c.getSharedPreferences("mouse", Context.MODE_PRIVATE); this.draft = draft; }

    private int num(String key, int otherwise) { Object v = draft == null ? null : draft.get(key); return v == null ? p.getInt(key, otherwise) : (Integer) v; }
    private String text(String key) { Object v = draft == null ? null : draft.get(key); return v == null ? p.getString(key, "") : (String) v; }
    private void put(String key, Object v) {
        if (draft != null) draft.put(key, v);
        else if (v instanceof Integer) p.edit().putInt(key, (Integer) v).apply();
        else p.edit().putString(key, (String) v).apply();
    }

    int place() { return num("place", UNKNOWN); }
    int thisSlot() { return num("this", -1); }
    String address() { return p.getString("address", ""); }
    String deviceName() { return p.getString("device", ""); }
    boolean known() { return num("count", 0) > 0; }

    /** null: the mouse did not say. */
    Boolean paired(int slot) {
        int v = p.getInt("paired" + slot, -1);
        return v < 0 ? null : v == 1;
    }

    boolean shown(int slot) { return slot < num("count", 0) && !Boolean.FALSE.equals(paired(slot)); }

    /** Channel to light up, or -1 when we cannot be sure. */
    int active() {
        if (place() == HERE) return thisSlot();
        return place() == SENT ? num("sent", -1) : -1;
    }

    String ownName(int slot) { return text("own" + slot); }

    String name(int slot) { return ownName(slot).length() > 0 ? ownName(slot) : storedName(slot); }

    /** The name in the mouse itself. */
    String storedName(int slot) {
        String stored = p.getString("name" + slot, "");
        return stored.length() > 0 ? stored : slot == thisSlot() ? "Tablet" : "Device " + (slot + 1);
    }

    void rename(int slot, String name) { put("own" + slot, name.trim()); }

    void read(String address, String device, Mouse m) {
        SharedPreferences.Editor e = p.edit().putString("address", address).putString("device", device)
                .putInt("count", m.count).putInt("this", m.current).putInt("place", HERE);
        for (int i = 0; i < Mouse.SLOTS; i++) {
            e.putInt("paired" + i, m.paired[i] == null ? -1 : m.paired[i] ? 1 : 0);
            e.putString("name" + i, m.names[i]);
        }
        e.apply();
    }

    /** A mouse that nobody took comes back by itself after about 5 seconds. */
    boolean cameBackEarly() { return place() == SENT && Math.abs(Clock.now() - p.getLong("sentAt", 0)) < 9000; }
    int sentSlot() { return p.getInt("sent", -1); }

    void here() { p.edit().putInt("place", HERE).putLong("hereAt", Clock.now()).apply(); }
    void sentTo(int slot) { p.edit().putInt("place", SENT).putInt("sent", slot).putLong("sentAt", Clock.now()).apply(); }

    /** It left. If we sent it, we know where; otherwise it is asleep or was moved by hand. */
    void left() { if (place() == HERE) p.edit().putInt("place", AWAY).apply(); }

    // ---- battery: the last reading and when it was made ----

    void battery(Mouse.Power b) {
        if (b == null || b.percent < 0) return;             // keep the last one rather than show nothing
        p.edit().putInt("percent", b.percent).putInt("power", b.state).putLong("readAt", Clock.now()).apply();
    }
    /** -1: never read, or too long ago to mean anything. */
    int percent() { return minutesOld() > 14 * 24 * 60 ? -1 : num("percent", -1); }
    int power() { return num("power", Mouse.Power.UNKNOWN); }
    long readAt() { int sample = num("minutesOld", -1); return sample >= 0 ? Clock.now() - sample * 60000L : p.getLong("readAt", 0); }
    long minutesOld() { int sample = num("minutesOld", -1); return sample >= 0 ? sample : Math.abs(Clock.now() - p.getLong("readAt", 0)) / 60000; }
    /** An older reading, shown as such: the mouse is elsewhere, or it was hours ago. */
    boolean stale() { return place() != HERE || minutesOld() > 180; }

    // ---- choices ----

    static final int SYSTEM = 0, LIGHT = 1, DARK = 2, ORIGINAL = 3;
    static final int[] REFRESH = {-1, 0, 15, 30, 60};       // never, when the mouse arrives, or minutes
    static final String[] CHOICES = {"skin", "theme", "refresh", "picture", "battery", "solid", "gap", "low", "critical", "full", "phone"};

    int choice(String key, int otherwise) { return num("set." + key, otherwise); }
    void choose(String key, int v) { put("set." + key, v); }
    int skin() { int s = choice("skin", 0); return s >= 0 && s < SwitchWidget.SKINS.length ? s : 0; }
    int theme() { int t = choice("theme", SYSTEM); return t >= SYSTEM && t <= ORIGINAL ? t : SYSTEM; }
    int refresh() { return choice("refresh", 30); }
    boolean on(String key, boolean otherwise) { return choice(key, otherwise ? 1 : 0) == 1; }
    boolean listen() { return num("listen", 1) == 1; }
    void listen(boolean on) { put("listen", on ? 1 : 0); }

    /** The usual setting for each choice. */
    static int usual(String key) { return key.equals("refresh") ? 30 : key.equals("solid") ? 100 : key.equals("gap") ? SwitchWidget.GAP : key.equals("skin") || key.equals("theme") || key.equals("full") ? 0 : 1; }

    /** Device names, icons, listening and the mouse itself stay. */
    void reset() {
        if (draft != null) { for (String k : CHOICES) choose(k, usual(k)); return; }
        SharedPreferences.Editor e = p.edit();
        for (String k : CHOICES) e.remove("set." + k);
        e.apply();
    }

    static final int USB = 0, TABLET = 1, MONITOR = 2, PHONE = 3, LAPTOP = 4;

    boolean ownIcon(int slot) { return num("icon" + slot, -1) >= 0; }

    /** Yours if you picked one, otherwise a guess from the name. */
    int icon(int slot) {
        int own = num("icon" + slot, -1);
        if (own >= 0 && own < SwitchWidget.ICONS.length) return own;
        String n = name(slot).toLowerCase(java.util.Locale.ROOT);
        if (n.contains("bolt") || n.contains("receiver") || n.contains("usb") || n.contains("dongle")) return USB;
        if (n.contains("phone")) return PHONE;
        if (slot == thisSlot() || n.contains("tab") || n.contains("pad")) return TABLET;
        return n.contains("book") || n.contains("laptop") ? LAPTOP : MONITOR;
    }
    void icon(int slot, int icon) { put("icon" + slot, icon); }

    // ---- trying choices out ----

    Memory trial() { return new Memory(c, draft == null ? new HashMap<String, Object>() : new HashMap<String, Object>(draft)); }
    HashMap<String, Object> draft() { return new HashMap<String, Object>(draft); }

    private static String[] kept() {
        String[] k = new String[CHOICES.length + 1 + 2 * Mouse.SLOTS];
        for (int i = 0; i < CHOICES.length; i++) k[i] = "set." + CHOICES[i];
        k[CHOICES.length] = "listen";
        for (int i = 0; i < Mouse.SLOTS; i++) { k[CHOICES.length + 1 + i] = "own" + i; k[CHOICES.length + 1 + Mouse.SLOTS + i] = "icon" + i; }
        return k;
    }

    private Object value(String key) {
        if (key.startsWith("own")) return text(key);
        return num(key, key.startsWith("set.") ? usual(key.substring(4)) : key.equals("listen") ? 1 : -1);
    }

    boolean sameAs(Memory other) {
        for (String k : kept()) if (!value(k).equals(other.value(k))) return false;
        return true;
    }

    /** Takes a trial's choices over, all of them or none. False: nothing was saved. */
    boolean take(Memory trial) {
        SharedPreferences.Editor e = p.edit();
        for (String k : kept()) write(e, k, trial.value(k), value(k));
        return e.commit();
    }

    private static void write(SharedPreferences.Editor e, String key, Object v, Object was) {
        if (v.equals(was)) return;
        if (v instanceof String) e.putString(key, (String) v); else e.putInt(key, (Integer) v);
    }

    /** What you had before a file was brought in, so that one step back is always there. */
    void keepBeforeImport() {
        SharedPreferences.Editor e = c.getSharedPreferences("before-import", Context.MODE_PRIVATE).edit();
        for (String k : kept()) write(e, k, value(k), null);
        e.putInt("kept", 1).apply();
    }

    boolean hasBeforeImport() { return c.getSharedPreferences("before-import", Context.MODE_PRIVATE).getInt("kept", 0) == 1; }

    void takeBeforeImport() {
        SharedPreferences old = c.getSharedPreferences("before-import", Context.MODE_PRIVATE);
        for (String k : kept()) put(k, k.startsWith("own") ? old.getString(k, "") : (Object) old.getInt(k, (Integer) value(k)));
    }

    // ---- which warning was given last ----

    int told() { return p.getInt("told", 0); }
    boolean wasCharging() { return p.getInt("wasCharging", 0) == 1; }
    void told(int what, boolean charging) { p.edit().putInt("told", what).putInt("wasCharging", charging ? 1 : 0).apply(); }

    /** For the preview: the same mouse, but in a state of your choosing. Only ever on a trial. */
    Memory scene(int place, int sent, int percent, int power, int minutesOld) {
        Memory m = trial();
        if (!known()) { m.draft.put("count", Mouse.SLOTS); m.draft.put("this", 1); }
        m.draft.put("place", place); m.draft.put("sent", sent); m.draft.put("percent", percent); m.draft.put("power", power); m.draft.put("minutesOld", minutesOld);
        return m;
    }
}
