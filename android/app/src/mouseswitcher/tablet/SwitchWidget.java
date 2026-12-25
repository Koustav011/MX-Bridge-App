package mouseswitcher.tablet;

import android.app.PendingIntent;
import android.appwidget.AppWidgetManager;
import android.appwidget.AppWidgetProvider;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.text.format.DateFormat;
import android.view.View;
import android.widget.RemoteViews;
import android.widget.Toast;

import java.util.Date;

/** The Home screen widget: the mouse, its battery, and a row for each device. Layouts come from make_layouts.py. */
public class SwitchWidget extends AppWidgetProvider {
    static final int NONE = -1, READING = -2;
    static final String[] THEMES = {"auto", "light", "dark"}, ICONS = {"i_usb", "i_tablet", "i_monitor", "i_phone", "i_laptop"},
            SKINS = {"studio", "graphite", "iris", "porcelain", "glacier", "signal"}, SKIN_NAMES = {"Studio", "Graphite", "Iris", "Porcelain", "Glacier", "Signal"}, LOOKS = {"on", "sent", "off"};

    /** Themes that were drawn on a dark ground. */
    static boolean darkByNature(int skin) { return skin == 1 || skin == 2 || skin == 5; }

    /** The ending of the layout and colour names: "light" for Studio, "iris_light" for Iris, and so on. */
    static String theme(Memory m) {
        int skin = m.skin();
        String tone = m.theme() == Memory.ORIGINAL ? darkByNature(skin) ? "dark" : "light" : THEMES[m.theme()];
        return skin == 0 ? tone : SKINS[skin] + "_" + tone;
    }

    /** Someone who asked Android for stronger text gets a card that lets nothing through. */
    static boolean strongText(Context c) {
        try { return android.provider.Settings.Secure.getInt(c.getContentResolver(), "high_text_contrast_enabled", 0) == 1; } catch (RuntimeException e) { return false; }
    }

    static int solid(Context c, Memory m) {
        int alpha = 255 * m.choice("solid", 100) / 100;
        return strongText(c) ? 255 : m.skin() == 4 ? alpha * 224 / 255 : alpha;      // Glacier is frosted
    }

    @Override public void onUpdate(Context c, AppWidgetManager m, int[] ids) {
        Comings.look(c);
        show(c, null, NONE);
    }

    @Override public void onAppWidgetOptionsChanged(Context c, AppWidgetManager m, int id, Bundle size) { draw(c, m, id, null, NONE, NONE); }

    /** Draws every copy. message: a line for the person. busy: the channel being switched to, READING, or NONE. */
    static void show(Context c, String message, int busy) {
        all(c, message, busy, NONE);
        if (message != null) { tell(c, message); Battery.tidy(c); }
    }

    /** A switch that didn't work: says why and marks the device. */
    static void fail(Context c, int slot, String message) {
        all(c, message, NONE, slot);
        tell(c, message);
        Battery.tidy(c);
    }

    /** The small layouts on a phone have no room for a line, so Android shows it for a moment. */
    private static void tell(final Context c, final String message) {
        if (!phone(c)) return;
        new Handler(Looper.getMainLooper()).post(new Runnable() { @Override public void run() { Toast.makeText(c, message, Toast.LENGTH_LONG).show(); } });
    }

    private static void all(Context c, String message, int busy, int failed) {
        AppWidgetManager m = AppWidgetManager.getInstance(c);
        for (int id : m.getAppWidgetIds(new ComponentName(c, SwitchWidget.class))) draw(c, m, id, message, busy, failed);
    }

    private static void draw(Context c, AppWidgetManager m, int id, String message, int busy, int failed) {
        Bundle o = m.getAppWidgetOptions(id);
        Memory now = new Memory(c);
        String upright = pick(c, now, o.getInt(AppWidgetManager.OPTION_APPWIDGET_MIN_WIDTH), o.getInt(AppWidgetManager.OPTION_APPWIDGET_MAX_HEIGHT));
        String across = pick(c, now, o.getInt(AppWidgetManager.OPTION_APPWIDGET_MAX_WIDTH), o.getInt(AppWidgetManager.OPTION_APPWIDGET_MIN_HEIGHT));
        int gap = phone(c) ? 0 : now.choice("gap", GAP);
        int gapAcross = gap(across, o.getInt(AppWidgetManager.OPTION_APPWIDGET_MIN_HEIGHT), gap), gapUpright = gap(upright, o.getInt(AppWidgetManager.OPTION_APPWIDGET_MAX_HEIGHT), gap);
        RemoteViews v = apart(c, views(c, across, message, busy, failed), gapAcross);
        // The Home screen picks by itself when the tablet is turned.
        m.updateAppWidget(id, upright.equals(across) && gapAcross == gapUpright ? v : new RemoteViews(v, apart(c, views(c, upright, message, busy, failed), gapUpright)));
    }

    /** Clear space above and below the card, in dp. Samsung's calendar reaches about 8 dp past its own place, so a card that fills its place touches it. */
    static final int GAP = 20;

    /** The space asked for, or as much as the height allows while three rows still fit. */
    static int gap(String size, int height, int wanted) {
        if (height <= 0) return wanted;
        int needed = size.equals("tall") ? 230 : size.equals("bar") || size.equals("mini") ? 60 : 150;
        return Math.max(0, Math.min(wanted, (height - needed) / 2));
    }

    static RemoteViews apart(Context c, RemoteViews v, int gap) {
        int px = Math.round(gap * c.getResources().getDisplayMetrics().density);
        v.setViewPadding(android.R.id.background, 0, px, 0, px);
        return v;
    }

    static boolean phone(Context c) { return c.getResources().getConfiguration().smallestScreenWidthDp < 600; }

    /** The layout for a size in dp on this device. */
    static String pick(Context c, Memory m, int width, int height) { return phone(c) ? small(width, height, m.choice("phone", 1)) : size(width, height); }

    /** On a phone: three pictures, pictures with the battery, or everything. most: the largest the person wants. */
    static String small(int width, int height, int most) {
        if (most <= 0 || width > 0 && width < 230) return "icons";
        if (most > 1 && width >= 240 && height >= 246) return "tall";
        return most > 1 && height >= 124 ? "card" : "chip";
    }

    /** The layout for a size in dp. Rows need 48 dp each to be comfortable to touch. */
    static String size(int width, int height) {
        if (width <= 0 || height <= 0) return "wide";
        if (width >= 430 && height >= 176) return width >= 580 ? "wide" : "mid";
        if (width >= 240 && height >= 246) return "tall";
        return width >= 400 ? "bar" : "mini";
    }

    static RemoteViews views(Context c, String size, String message, int busy, int failed) { return views(c, new Memory(c), size, message, busy, failed, true); }

    /** live: taps work. The preview in the settings is drawn by the same code, but nothing in it can be tapped. */
    static RemoteViews views(Context c, Memory m, String size, String message, int busy, int failed, boolean live) {
        String theme = theme(m);
        boolean studio = m.skin() == 0;
        RemoteViews v = new RemoteViews(c.getPackageName(), res(c, "layout", "w_" + size + "_" + theme));
        boolean set = m.known() && (Link.allowed(c) || !live), icons = size.equals("mini") || size.equals("icons") || size.equals("chip"), rows = !size.equals("bar") && !icons, names = !icons, pictures = !size.equals("icons");

        v.setInt(R.id.card, "setImageAlpha", solid(c, m));
        v.setViewVisibility(R.id.rows, set ? View.VISIBLE : View.GONE);
        v.setViewVisibility(R.id.setup, set ? View.GONE : View.VISIBLE);
        if (live) v.setOnClickPendingIntent(R.id.setup, openApp(c));
        if (names) {
            if (studio) v.setViewVisibility(R.id.mouse, m.on("picture", true) ? View.VISIBLE : size.equals("wide") || size.equals("mid") ? View.INVISIBLE : View.GONE);
            else v.setViewVisibility(R.id.mark, m.on("picture", true) ? View.VISIBLE : View.GONE);
            v.setInt(R.id.mouse, "setImageAlpha", !set || m.place() == Memory.AWAY || m.place() == Memory.UNKNOWN ? 130 : 255);
            if (live) v.setOnClickPendingIntent(studio ? R.id.mouse : R.id.mark, openApp(c));
        }
        if (rows) {
            v.setTextViewText(R.id.title, title(m));
            if (live) v.setOnClickPendingIntent(R.id.title, openApp(c));
            v.setViewVisibility(R.id.note, message != null ? View.VISIBLE : View.GONE);
            if (message != null) v.setTextViewText(R.id.note, message);
        }
        if (pictures) battery(c, v, m, theme, busy == READING, rows, names, live);
        if ((!studio || size.equals("card")) && rows && message != null) {               // the line for the person takes this place
            v.setViewVisibility(R.id.status_accent, View.GONE);
            v.setViewVisibility(R.id.status_quiet, View.GONE);
        }
        if (!set) return v;

        for (int i = 0; i < Mouse.SLOTS; i++) {
            boolean shown = m.shown(i), here = busy < 0 && m.place() == Memory.HERE && i == m.active(), sent = busy < 0 && m.place() == Memory.SENT && i == m.active();
            // While it is switching, the mouse is still on this tablet, and the row says so.
            if (busy >= 0 && busy != i && m.place() == Memory.HERE && i == m.thisSlot()) here = true;
            String look = failed == i ? "off" : here ? "on" : sent ? "sent" : "off", p = "r" + (i + 1);
            v.setViewVisibility(id(c, p), shown ? View.VISIBLE : View.GONE);
            if (i > 0 && rows && (studio && !size.equals("card") || size.equals("tall"))) v.setViewVisibility(id(c, p + "_line"), shown ? View.VISIBLE : View.GONE);
            for (String l : LOOKS) v.setViewVisibility(id(c, p + "_" + l), l.equals(look) ? View.VISIBLE : View.GONE);
            String q = p + "_" + look;
            if (names) v.setTextViewText(id(c, q + "_name"), m.name(i));
            if (rows || !names) v.setImageViewResource(id(c, q + "_icon"), res(c, "drawable", ICONS[m.icon(i)]));
            if (look.equals("off")) {
                if (rows && (studio && !size.equals("card") || size.equals("tall"))) v.setViewVisibility(id(c, q + "_circle"), busy != i && failed != i ? View.VISIBLE : View.GONE);
                v.setViewVisibility(id(c, q + "_warn"), failed == i ? View.VISIBLE : View.GONE);
                v.setViewVisibility(id(c, q + "_wait"), busy == i ? View.VISIBLE : View.GONE);
            }
            v.setContentDescription(id(c, q), says(m, i, look, busy == i, failed == i));
            if (live) v.setOnClickPendingIntent(id(c, q), tap(c, i));
        }
        return v;
    }

    private static String title(Memory m) {
        String n = m.deviceName();
        return n.length() == 0 ? "MX Master 3S" : n;
    }

    private static void battery(Context c, RemoteViews v, Memory m, String theme, boolean reading, boolean words, boolean picture, boolean live) {
        int percent = m.on("battery", true) ? m.percent() : -1, power = m.power();
        boolean stale = percent >= 0 && m.stale(), calm = power == Mouse.Power.CHARGING || power == Mouse.Power.FULL;
        String icon = percent < 0 ? "none" : stale ? "stale" : power == Mouse.Power.CHARGING ? "bolt" : power == Mouse.Power.FULL ? "full" : power == Mouse.Power.PROBLEM ? "problem"
                : percent > 50 ? "good" : percent > 20 ? "mid" : percent > 10 ? "low" : "critical";
        String colour = percent < 0 || stale ? "quiet" : calm || percent > 20 ? "ink" : percent > 10 ? "low" : "critical";
        v.setViewVisibility(R.id.battery, m.on("battery", true) ? View.VISIBLE : words ? View.INVISIBLE : View.GONE);
        v.setImageViewResource(R.id.battery_icon, res(c, "drawable", "bat_" + icon + "_" + theme));
        // Where the mouse itself is the gauge, or lamps are, a second battery would only say it twice.
        boolean gauge = m.skin() == 2 || m.skin() == 4, dots = m.skin() == 5;
        if (gauge || dots) v.setViewVisibility(R.id.battery_icon, percent >= 0 && (stale || calm || power == Mouse.Power.PROBLEM) ? View.VISIBLE : View.GONE);
        for (String k : new String[]{"ink", "quiet", "low", "critical"}) {
            boolean on = k.equals(colour);
            v.setViewVisibility(id(c, "percent_" + k), on ? View.VISIBLE : View.GONE);
            if (on && dots) digits(c, v, k, percent);
            else if (on) v.setTextViewText(id(c, "percent_" + k), percent < 0 ? "--%" : percent + "%");
            if (gauge && picture) {
                v.setViewVisibility(id(c, "level_" + k), on && (m.on("battery", true) || m.skin() == 2) ? View.VISIBLE : View.GONE);
                if (on) v.setImageViewResource(id(c, "level_" + k), res(c, "drawable", (m.skin() == 2 ? "dial_" : "fill_") + step(percent, 20)));
            }
        }
        String word = word(c, m, percent, power, stale, reading);
        if (words) {
            boolean warm = !reading && percent >= 0 && !stale && (calm || m.skin() == 0 && (percent <= 20 || power == Mouse.Power.PROBLEM));
            v.setViewVisibility(R.id.status_accent, warm ? View.VISIBLE : View.GONE);
            v.setViewVisibility(R.id.status_quiet, warm ? View.GONE : View.VISIBLE);
            v.setTextViewText(warm ? R.id.status_accent : R.id.status_quiet, word);
        }
        v.setContentDescription(R.id.battery, percent < 0 ? "Battery unavailable. Tap to read it" : "Mouse battery " + percent + "%, " + word + ". Tap to read it again");
        if (live) v.setOnClickPendingIntent(R.id.battery, tap(c, NONE));
    }

    /** One of `steps` parts of full. Anything above zero shows at least one. */
    static int step(int percent, int steps) { return percent <= 0 ? 0 : Math.max(1, Math.round(percent * steps / 100f)); }

    /** The percentage in dots. */
    private static void digits(Context c, RemoteViews v, String k, int percent) {
        String s = percent < 0 ? "--" : String.valueOf(percent);
        for (int i = 0; i < 4; i++) {
            int d = id(c, "dot" + (i + 1) + "_" + k);
            v.setViewVisibility(d, i < s.length() || i == 3 ? View.VISIBLE : View.GONE);
            if (i < s.length() || i == 3) v.setImageViewResource(d, res(c, "drawable", "dot_" + (i == 3 ? "pc" : s.charAt(i) == '-' ? "dash" : String.valueOf(s.charAt(i)))));
        }
        v.setImageViewResource(id(c, "seg_" + k), res(c, "drawable", "seg_" + step(percent, 10)));
    }

    private static String word(Context c, Memory m, int percent, int power, boolean stale, boolean reading) {
        if (reading) return "Reading\u2026";
        if (percent < 0) return "Unavailable";
        if (stale) {
            Date at = new Date(m.readAt());
            return m.minutesOld() < 2 ? "Just now" : m.minutesOld() < 60 ? m.minutesOld() + " min ago" : m.minutesOld() < 20 * 60 ? "at " + DateFormat.getTimeFormat(c).format(at) : "on " + DateFormat.format("d MMM", at);
        }
        if (power == Mouse.Power.CHARGING) return "Charging";
        if (power == Mouse.Power.FULL) return "Full";
        if (power == Mouse.Power.PROBLEM) return "Charging problem";
        return percent <= 10 ? "Very low" : percent <= 20 ? "Low" : "On battery";
    }

    private static String says(Memory m, int i, String look, boolean busy, boolean failed) {
        String n = m.name(i);
        if (busy) return "Switching to " + n;
        if (failed) return "Connection to " + n + " failed. Tap to try again";
        return look.equals("on") ? "Connected. The mouse is on " + n : look.equals("sent") ? "Mouse sent to " + n + ". This tablet can't see whether it arrived" : "Move the mouse to " + n;
    }

    static int id(Context c, String name) { return res(c, "id", name); }
    static int res(Context c, String kind, String name) { return c.getResources().getIdentifier(name, kind, "mouseswitcher.tablet"); }

    private static PendingIntent tap(Context c, int slot) {
        Intent i = new Intent(c, Taps.class).setAction("tap" + slot).putExtra("slot", slot).addFlags(Intent.FLAG_RECEIVER_FOREGROUND);
        return PendingIntent.getBroadcast(c, 0, i, PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);
    }

    private static PendingIntent openApp(Context c) {
        return PendingIntent.getActivity(c, 0, new Intent(c, MainActivity.class), PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);
    }
}
