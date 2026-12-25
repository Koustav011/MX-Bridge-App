package mouseswitcher.tablet;

import android.app.Notification;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.bluetooth.BluetoothAdapter;
import android.bluetooth.BluetoothDevice;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.os.IBinder;
import android.os.PowerManager;

/** Keeps the Ear open while the screen is on. Its notification is what lets it stay. */
public class Keeper extends Service {
    private Ear ear;

    private final BroadcastReceiver changes = new BroadcastReceiver() {
        @Override public void onReceive(Context c, Intent i) {
            if (BluetoothDevice.ACTION_BOND_STATE_CHANGED.equals(i.getAction())) hush();    // paired again: a new entry
            listen();
        }
    };

    static boolean wanted(Context c) { return new Memory(c).listen(); }

    /** Starts or stops, as the settings now say. */
    static void follow(Context c) {
        if (wanted(c)) start(c); else c.stopService(new Intent(c, Keeper.class));
    }

    static void start(Context c) {
        if (!wanted(c) || !Link.allowed(c)) return;
        try { Context.class.getMethod("startForegroundService", Intent.class).invoke(c, new Intent(c, Keeper.class)); }
        catch (ReflectiveOperationException e) { Diary.add(c, "Android didn't let the app start listening"); }
    }

    @Override public void onCreate() {
        super.onCreate();
        startForeground(1, notification());
        IntentFilter f = new IntentFilter(Intent.ACTION_SCREEN_ON);
        f.addAction(Intent.ACTION_SCREEN_OFF);
        f.addAction(BluetoothAdapter.ACTION_STATE_CHANGED);
        f.addAction(BluetoothDevice.ACTION_BOND_STATE_CHANGED);
        registerReceiver(changes, f);
        listen();
    }

    @Override public int onStartCommand(Intent i, int flags, int id) {
        startForeground(1, notification());
        return START_STICKY;
    }

    @Override public void onDestroy() {
        unregisterReceiver(changes);
        hush();
        super.onDestroy();
    }

    @Override public IBinder onBind(Intent i) { return null; }

    private void listen() {
        BluetoothAdapter a = Link.adapter(this);
        boolean should = a != null && a.isEnabled() && ((PowerManager) getSystemService(POWER_SERVICE)).isInteractive();
        if (should && ear == null) {
            final Context app = getApplicationContext();
            ear = new Ear(app, new Ear.Screen() {
                @Override public void changed() { SwitchWidget.show(app, null, SwitchWidget.NONE); }
                @Override public void here() { Comings.arrived(app, 2500); }
            });
            ear.start();
            Battery.watch(app);
        } else if (!should && ear != null) {
            Diary.add(this, "screen or Bluetooth off: not listening");
            hush();
        }
    }

    private void hush() {
        if (ear != null) { ear.stop(); Battery.rest(); }
        ear = null;
    }

    /** Channels came with Android 8, after the library this is built against, so they are called by name. */
    static Notification.Builder builder(Context c, String id, String name, int importance) {
        try {
            Class<?> channel = Class.forName("android.app.NotificationChannel");
            Object made = channel.getConstructor(String.class, CharSequence.class, int.class).newInstance(id, name, importance);
            NotificationManager.class.getMethod("createNotificationChannel", channel).invoke(c.getSystemService(NOTIFICATION_SERVICE), made);
            return Notification.Builder.class.getConstructor(Context.class, String.class).newInstance(c, id);
        } catch (ReflectiveOperationException e) { return new Notification.Builder(c); }
    }

    private Notification notification() {
        return builder(this, "listen", "Listening for the mouse", 1).setSmallIcon(R.drawable.small).setContentTitle("Ready for the mouse")
                .setContentText("Listening while the screen is on").setOngoing(true)
                .setContentIntent(PendingIntent.getActivity(this, 0, new Intent(this, MainActivity.class), PendingIntent.FLAG_IMMUTABLE)).build();
    }
}
