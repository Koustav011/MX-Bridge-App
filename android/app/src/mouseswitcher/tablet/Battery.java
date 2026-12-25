package mouseswitcher.tablet;

import android.app.Notification;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;

import java.util.concurrent.Executors;
import java.util.concurrent.ScheduledExecutorService;
import java.util.concurrent.ScheduledFuture;
import java.util.concurrent.TimeUnit;

/**
 * Decides when to read the battery: when the mouse arrives, and now and then while it is here and the
 * screen is on. Each reading is one short conversation that ends with replies switched off again, because
 * version 1.0 left them on and the tablet then had trouble taking the mouse back.
 */
final class Battery {
    private static ScheduledExecutorService line;
    private static ScheduledFuture<?> watch;

    private Battery() { }

    private static synchronized ScheduledExecutorService line() {
        if (line == null) line = Executors.newSingleThreadScheduledExecutor();
        return line;
    }

    private static void later(Runnable what, int ms) { if (!Clock.source.later(what, ms)) line().schedule(what, ms, TimeUnit.MILLISECONDS); }

    /** After the pointer is on, so the reading never competes with the mouse's arrival. */
    static void soon(final Context c, int ms) {
        if (new Memory(c).refresh() < 0) return;
        later(new Runnable() {
            @Override public void run() { if (new Memory(c).minutesOld() >= 1) read(c); }
        }, ms);
    }

    /** Takes a message off the widget after a while. */
    static void tidy(final Context c) {
        later(new Runnable() {
            @Override public void run() { if (!Taps.switching()) SwitchWidget.show(c, null, SwitchWidget.NONE); }
        }, 12000);
    }

    static synchronized void watch(final Context c) {
        rest();
        watch = line().scheduleWithFixedDelay(new Runnable() {
            @Override public void run() { if (due(new Memory(c)) && Link.mouseIsHere(c)) read(c); }
        }, 3, 120, TimeUnit.SECONDS);
    }

    static synchronized void rest() {
        if (watch != null) watch.cancel(false);
        watch = null;
    }

    /** Asking costs the mouse almost nothing, but there is no reason to ask often. */
    static boolean due(Memory m) {
        int minutes = m.refresh();
        if (minutes <= 0 || m.place() != Memory.HERE) return false;
        if (m.power() == Mouse.Power.CHARGING) minutes = Math.min(10, minutes);
        return m.minutesOld() >= minutes;
    }

    /** Reads now. Blocks. */
    static boolean read(Context c) {
        boolean ok;
        try { ok = Job.battery(c); } catch (RuntimeException e) { ok = false; }
        Memory m = new Memory(c);
        Diary.add(c, ok ? "battery " + m.percent() + "%" : "battery not read");
        if (ok) warn(c, m);
        if (!Taps.switching()) SwitchWidget.show(c, null, SwitchWidget.NONE);      // else the switch draws its own state
        return ok;
    }

    static void warn(Context c, Memory m) {
        Alerts a = new Alerts(m.told(), m.wasCharging());
        int what = a.next(m.percent(), m.power());
        m.told(a.told, a.wasCharging);
        if (what == Alerts.CRITICAL && m.on("critical", true)) tell(c, "Mouse battery is very low", m.percent() + "% left. Plug it in soon, or it will stop.");
        else if ((what == Alerts.LOW || what == Alerts.CRITICAL) && m.on("low", true)) tell(c, "Mouse battery is low", m.percent() + "% left. Plug it in when you can.");
        else if (what == Alerts.FULL && m.on("full", false)) tell(c, "Mouse battery is full", "You can unplug it.");
    }

    private static void tell(Context c, String title, String text) {
        Notification.Builder b = Keeper.builder(c, "battery", "Mouse battery", 3);
        b.setSmallIcon(R.drawable.small).setContentTitle(title).setContentText(text).setAutoCancel(true)
                .setContentIntent(PendingIntent.getActivity(c, 0, new Intent(c, MainActivity.class), PendingIntent.FLAG_IMMUTABLE));
        ((NotificationManager) c.getSystemService(Context.NOTIFICATION_SERVICE)).notify(2, b.build());
    }
}
