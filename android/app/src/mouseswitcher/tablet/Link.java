package mouseswitcher.tablet;

import android.bluetooth.BluetoothAdapter;
import android.bluetooth.BluetoothDevice;
import android.bluetooth.BluetoothGatt;
import android.bluetooth.BluetoothGattCallback;
import android.bluetooth.BluetoothGattCharacteristic;
import android.bluetooth.BluetoothGattDescriptor;
import android.bluetooth.BluetoothGattService;
import android.bluetooth.BluetoothManager;
import android.bluetooth.BluetoothProfile;
import android.content.Context;
import android.content.pm.PackageManager;
import android.hardware.input.InputManager;
import android.os.Build;
import android.view.InputDevice;

import java.util.ArrayList;
import java.util.Collections;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;
import java.util.concurrent.LinkedBlockingQueue;
import java.util.concurrent.TimeUnit;

/**
 * One short Bluetooth conversation with the mouse, beside the connection that moves the pointer.
 * Blocks, so it runs off the main thread. Closing it leaves the pointer connected.
 */
final class Link extends BluetoothGattCallback implements Mouse.Wire {
    static final UUID SERVICE = UUID.fromString("00010000-0000-1000-8000-011f2000046d");
    static final UUID MESSAGES = UUID.fromString("00010001-0000-1000-8000-011f2000046d");
    private static final UUID BATTERY = UUID.fromString("0000180f-0000-1000-8000-00805f9b34fb");
    private static final UUID LEVEL = UUID.fromString("00002a19-0000-1000-8000-00805f9b34fb");
    private static final UUID NOTIFY = UUID.fromString("00002902-0000-1000-8000-00805f9b34fb");
    private static final int LOGITECH = 0x046D;

    private final LinkedBlockingQueue<String> events = new LinkedBlockingQueue<String>();
    private final LinkedBlockingQueue<byte[]> inbox = new LinkedBlockingQueue<byte[]>();
    private final StringBuilder log;
    private BluetoothGatt gatt;
    private BluetoothGattCharacteristic messages;
    private volatile long deadline;
    private volatile boolean hurried;
    private byte[] value;
    volatile boolean gone;

    /** Android stops a widget's tap after 10 seconds, so a conversation has an end time. */
    Link(StringBuilder log, long deadline) { this.log = log; this.deadline = deadline; }

    static long in(int ms) { return System.nanoTime() + ms * 1000000L; }

    /** A tap on the widget is waiting: give up what is being read. */
    void hurry() {
        hurried = true;
        deadline = System.nanoTime();
        events.add("hurried");
        inbox.add(new byte[0]);
    }

    /** Leaves the mouse as it was found: no replies asked for, even when hurried. */
    void quiet() {
        if (hurried) deadline = in(1200);
        listen(false);
    }

    /** The percentage every Bluetooth device can offer, or -1. It says nothing about charging. */
    int plainBattery() {
        BluetoothGattService s = gatt.getService(BATTERY);
        BluetoothGattCharacteristic c = s == null ? null : s.getCharacteristic(LEVEL);
        if (c == null) return -1;
        events.clear();
        value = null;
        if (!gatt.readCharacteristic(c) || !expect("read", 1500) || value == null || value.length == 0) return -1;
        return value[0] >= 0 && value[0] <= 100 ? value[0] : -1;
    }

    private int within(int ms) { return (int) Math.max(0, Math.min(ms, (deadline - System.nanoTime()) / 1000000L)); }

    static boolean allowed(Context c) {
        return Build.VERSION.SDK_INT < 31
                || c.checkSelfPermission("android.permission.BLUETOOTH_CONNECT") == PackageManager.PERMISSION_GRANTED;
    }

    /** True if the mouse is connected to this tablet right now. Asks the mouse nothing. */
    static boolean mouseIsHere(Context c) {
        BluetoothManager b = (BluetoothManager) c.getSystemService(Context.BLUETOOTH_SERVICE);
        String mouse = new Memory(c).address();
        if (b != null && mouse.length() > 0 && allowed(c))
            for (BluetoothDevice d : b.getConnectedDevices(BluetoothProfile.GATT)) if (d.getAddress().equals(mouse)) return true;
        return pointer(c);
    }

    /** True if Android has a Logitech mouse as a pointer right now. */
    static boolean pointer(Context c) {
        InputManager in = (InputManager) c.getSystemService(Context.INPUT_SERVICE);
        for (int id : in.getInputDeviceIds()) {
            InputDevice d = in.getInputDevice(id);
            if (d != null && d.getVendorId() == LOGITECH && d.supportsSource(InputDevice.SOURCE_MOUSE)) return true;
        }
        return false;
    }

    static BluetoothAdapter adapter(Context c) {
        BluetoothManager m = (BluetoothManager) c.getSystemService(Context.BLUETOOTH_SERVICE);
        return m == null ? null : m.getAdapter();
    }

    /** Paired devices that may be the mouse, the likeliest first. */
    static List<BluetoothDevice> candidates(Context c, final String remembered) {
        List<BluetoothDevice> list = new ArrayList<BluetoothDevice>();
        BluetoothAdapter a = adapter(c);
        if (a == null || !a.isEnabled() || a.getBondedDevices() == null) return list;
        for (BluetoothDevice d : a.getBondedDevices()) if (rank(d, remembered) < 3) list.add(d);
        Collections.sort(list, new Comparator<BluetoothDevice>() {
            @Override public int compare(BluetoothDevice x, BluetoothDevice y) { return rank(x, remembered) - rank(y, remembered); }
        });
        // An entry that is connected now goes first: an older pairing of the same mouse never answers.
        BluetoothManager m = (BluetoothManager) c.getSystemService(Context.BLUETOOTH_SERVICE);
        for (BluetoothDevice d : m.getConnectedDevices(BluetoothProfile.GATT)) if (list.remove(d)) list.add(0, d);
        return list;
    }

    /** The paired entries that are this mouse. */
    static List<BluetoothDevice> mice(Context c) {
        String known = new Memory(c).address();
        List<BluetoothDevice> list = new ArrayList<BluetoothDevice>();
        for (BluetoothDevice d : candidates(c, known)) if (rank(d, known) < 2) list.add(d);
        return list;
    }

    private static int rank(BluetoothDevice d, String remembered) {
        if (d.getAddress().equals(remembered)) return 0;
        String n = d.getName() == null ? "" : d.getName().toLowerCase(java.util.Locale.ROOT);
        if (n.contains("mx master")) return 1;
        return n.contains("mx anywhere") || n.contains("logi") || n.contains("mouse") ? 2 : 3;
    }

    boolean open(Context c, BluetoothDevice d) {
        for (int attempt = 1; attempt <= 2; attempt++) {
            events.clear();
            gone = false;
            gatt = d.connectGatt(c.getApplicationContext(), false, this, BluetoothDevice.TRANSPORT_LE);
            if (gatt == null) { note("Bluetooth would not start a connection"); return false; }
            String e = next(2500);
            if (e.equals("connected")) break;
            note("connection " + attempt + ": " + e);
            close();
            if (attempt == 2 || hurried || e.equals("timeout")) return false;      // nobody there: do not keep him waiting
        }
        if (!gatt.discoverServices() || !expect("services", 3000)) return false;
        BluetoothGattService s = gatt.getService(SERVICE);
        messages = s == null ? null : s.getCharacteristic(MESSAGES);
        if (messages == null) {
            StringBuilder have = new StringBuilder();
            for (BluetoothGattService x : gatt.getServices()) have.append(' ').append(x.getUuid().toString().substring(0, 8));
            note("no Logitech service; it has:" + have);
            return false;
        }
        note("Logitech service found, properties " + messages.getProperties());
        return listen(true);
    }

    @Override public boolean listen(boolean on) {
        gatt.setCharacteristicNotification(messages, on);
        BluetoothGattDescriptor n = messages.getDescriptor(NOTIFY);
        if (n == null) return true;
        boolean indicate = (messages.getProperties() & BluetoothGattCharacteristic.PROPERTY_NOTIFY) == 0;
        n.setValue(!on ? BluetoothGattDescriptor.DISABLE_NOTIFICATION_VALUE
                : indicate ? BluetoothGattDescriptor.ENABLE_INDICATION_VALUE : BluetoothGattDescriptor.ENABLE_NOTIFICATION_VALUE);
        events.clear();
        return gatt.writeDescriptor(n) && expect("notify", 1500);
    }

    @Override public boolean send(byte[] message) {
        inbox.clear();
        events.clear();
        boolean answered = (messages.getProperties() & BluetoothGattCharacteristic.PROPERTY_WRITE) != 0;
        messages.setWriteType(answered ? BluetoothGattCharacteristic.WRITE_TYPE_DEFAULT : BluetoothGattCharacteristic.WRITE_TYPE_NO_RESPONSE);
        messages.setValue(message);
        if (!gatt.writeCharacteristic(messages)) { note("write not accepted"); return false; }
        String e = next(1500);
        if (e.startsWith("code")) { note("write refused, " + e); return false; }
        return true;                                            // no word: it may have left already
    }

    @Override public byte[] receive(int timeoutMs) {
        try { return inbox.poll(within(timeoutMs), TimeUnit.MILLISECONDS); } catch (InterruptedException e) { return null; }
    }

    /** True once the mouse has dropped this connection. */
    boolean waitGone(int timeoutMs) {
        long end = in(within(timeoutMs));
        while (!gone && System.nanoTime() < end) {
            try { Thread.sleep(50); } catch (InterruptedException e) { break; }
        }
        return gone;
    }

    void close() {
        if (gatt != null) gatt.close();
        gatt = null;
    }

    private boolean expect(String event, int timeoutMs) {
        String e = next(timeoutMs);
        if (e.equals(event)) return true;
        note("waited for " + event + ", got " + e);
        return false;
    }

    private String next(int timeoutMs) {
        try {
            String e = events.poll(within(timeoutMs), TimeUnit.MILLISECONDS);
            return e == null ? "timeout" : e;
        } catch (InterruptedException e) { return "interrupted"; }
    }

    private void note(String text) { log.append("  ").append(text).append('\n'); }

    // ---- called by Android ----

    @Override public void onConnectionStateChange(BluetoothGatt g, int status, int state) {
        if (state == BluetoothProfile.STATE_CONNECTED && status == 0) events.add("connected");
        else { gone = true; events.add("disconnected, code " + status); }
    }
    @Override public void onServicesDiscovered(BluetoothGatt g, int status) { events.add(status == 0 ? "services" : "code " + status); }
    @Override public void onDescriptorWrite(BluetoothGatt g, BluetoothGattDescriptor d, int status) { events.add(status == 0 ? "notify" : "code " + status); }
    @Override public void onCharacteristicRead(BluetoothGatt g, BluetoothGattCharacteristic c, int status) {
        value = c.getValue();
        events.add(status == 0 ? "read" : "code " + status);
    }
    @Override public void onCharacteristicWrite(BluetoothGatt g, BluetoothGattCharacteristic c, int status) { events.add(status == 0 ? "written" : "code " + status); }
    @Override public void onCharacteristicChanged(BluetoothGatt g, BluetoothGattCharacteristic c) {
        byte[] v = c.getValue();
        if (v != null) inbox.add(v.clone());
    }
}
