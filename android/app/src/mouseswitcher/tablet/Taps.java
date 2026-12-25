package mouseswitcher.tablet;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;

import java.util.concurrent.atomic.AtomicBoolean;

/** A tap on the widget: a device to switch to, or NONE for the battery, which looks again. */
public class Taps extends BroadcastReceiver {
    private static final AtomicBoolean switching = new AtomicBoolean(), reading = new AtomicBoolean();

    @Override public void onReceive(final Context c, Intent i) {
        final int slot = i.getIntExtra("slot", SwitchWidget.NONE);
        final AtomicBoolean busy = slot < 0 ? reading : switching;
        if (slot < 0) {
            Comings.look(c);
            if (new Memory(c).place() != Memory.HERE || switching.get()) { SwitchWidget.show(c, null, SwitchWidget.NONE); return; }
        }
        if (!busy.compareAndSet(false, true)) return;           // a second tap while the first one works
        SwitchWidget.show(c, null, slot < 0 ? SwitchWidget.READING : slot);
        final PendingResult wait = goAsync();
        new Thread(new Runnable() {
            @Override public void run() {
                if (slot < 0) {
                    Battery.read(c);
                    // A switch that came in meanwhile has drawn its own state.
                    busy.set(false);
                } else {
                    String problem;
                    try { problem = Job.switchTo(c, slot); }
                    catch (RuntimeException e) { problem = "Something went wrong. Tap again"; }
                    Diary.add(c, "widget tap, channel " + (slot + 1) + ": " + (problem == null ? "sent" : problem));
                    busy.set(false);
                    if (problem == null || new Memory(c).active() == slot) SwitchWidget.show(c, problem, SwitchWidget.NONE);
                    else SwitchWidget.fail(c, slot, problem);
                }
                if (wait != null) wait.finish();
            }
        }).start();
    }

    static boolean switching() { return switching.get(); }
}
