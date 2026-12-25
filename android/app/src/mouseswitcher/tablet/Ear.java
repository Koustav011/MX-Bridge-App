package mouseswitcher.tablet;

import android.bluetooth.BluetoothDevice;
import android.bluetooth.BluetoothGatt;
import android.bluetooth.BluetoothGattCallback;
import android.bluetooth.BluetoothProfile;
import android.content.Context;

import java.util.ArrayList;
import java.util.List;
import java.util.concurrent.Executors;
import java.util.concurrent.RejectedExecutionException;
import java.util.concurrent.ScheduledExecutorService;
import java.util.concurrent.TimeUnit;

/**
 * Keeps asking for the mouse while it is away. 24-Dec-2026: a sent mouse calls for about 5 seconds and
 * then goes back, and the tablet didn't answer in that time. By itself Android only listens now and then
 * for a paired device; an open connection request makes it listen closely, so it can answer at once.
 */
final class Ear {
    interface Screen { void changed(); void here(); }

    private final Context c;
    private final Screen screen;
    private final ScheduledExecutorService line = Executors.newSingleThreadScheduledExecutor();
    private final List<Call> calls = new ArrayList<Call>();

    Ear(Context c, Screen screen) { this.c = c; this.screen = screen; }

    /** One request for each paired entry that may be the mouse: after pairing again there can be two. */
    void start() {
        List<BluetoothDevice> mice = Link.mice(c);
        Diary.add(c, "listening for " + mice.size() + (mice.size() == 1 ? " paired mouse" : " paired mice"));
        for (BluetoothDevice d : mice) {
            Call call = new Call(d);
            calls.add(call);
            later(call, 0);
        }
    }

    void stop() {
        line.shutdownNow();
        try { line.awaitTermination(1, TimeUnit.SECONDS); } catch (InterruptedException e) { Thread.currentThread().interrupt(); }
        for (Call call : calls) call.close();
    }

    private void later(Runnable r, int ms) {
        try { line.schedule(r, ms, TimeUnit.MILLISECONDS); } catch (RejectedExecutionException e) { /* stopped */ }
    }

    private static int seconds(long since) { return (int) ((System.nanoTime() - since) / 1000000000L); }

    private final class Call extends BluetoothGattCallback implements Runnable {
        private final BluetoothDevice device;
        private final String tag;
        private volatile BluetoothGatt gatt;
        private long asked, linked, awaySince = System.nanoTime();
        private boolean up;
        private int misses;

        Call(BluetoothDevice device) {
            this.device = device;
            String a = device.getAddress();
            tag = a.substring(Math.max(0, a.length() - 5));
        }

        @Override public void run() {
            close();
            asked = System.nanoTime();
            up = false;
            try { gatt = device.connectGatt(c, false, this, BluetoothDevice.TRANSPORT_LE); }
            catch (SecurityException e) { Diary.add(c, "Android blocked listening"); return; }
            if (gatt == null) later(this, 5000);
        }

        @Override public void onConnectionStateChange(final BluetoothGatt g, final int status, final int state) {
            later(new Runnable() {
                @Override public void run() {
                    if (g != gatt && gatt != null) return;              // news about an older request
                    if (state == BluetoothProfile.STATE_CONNECTED && status == 0) arrived(); else ended(status);
                }
            }, 0);
        }

        private void arrived() {
            up = true;
            misses = 0;
            linked = System.nanoTime();
            Diary.add(c, tag + " linked after " + seconds(awaySince) + " s away");
            later(new Runnable() {
                @Override public void run() {
                    if (!up) return;
                    if (Link.pointer(c)) {
                        Diary.add(c, tag + " pointer on, " + seconds(linked) + " s after the link");
                        screen.here();
                    } else if (seconds(linked) < 12) later(this, 500);
                    else Diary.add(c, tag + " linked but no pointer");
                }
            }, 300);
        }

        private void ended(int status) {
            boolean wasUp = up;
            close();
            up = false;
            if (wasUp) {
                Diary.add(c, tag + " left after " + seconds(linked) + " s, code " + status);
                awaySince = System.nanoTime();
                new Memory(c).left();
                screen.changed();
            } else if (misses++ % 20 == 0) Diary.add(c, tag + " no call yet, code " + status);
            // A request that ends at once would end at once again: wait a little longer then.
            later(this, wasUp || seconds(asked) >= 2 ? 200 : 2000);
        }

        void close() {
            BluetoothGatt g = gatt;
            gatt = null;
            if (g != null) g.close();
        }
    }
}
