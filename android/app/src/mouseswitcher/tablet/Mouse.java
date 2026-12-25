package mouseswitcher.tablet;

import java.nio.charset.Charset;
import java.util.Arrays;

/**
 * Talks to a Logitech Easy-Switch mouse. Pure Java: no Android in here, so it is tested on any computer.
 *
 * Over Bluetooth, Logitech's own service carries "HID++" messages as 18 bytes: feature index,
 * function and our id, then 16 bytes of data. It is the message the Windows widget sends, without
 * its first two bytes. Feature 0x1814 moves the mouse; 0x1815 knows the name of each device;
 * 0x1004 (0x1000 on older mice) reports the battery.
 */
final class Mouse {
    interface Wire {
        boolean send(byte[] message);       // false: it never left this tablet
        byte[] receive(int timeoutMs);      // null: nothing came in time
        boolean listen(boolean on);         // ask the mouse to send replies, or to stop
    }

    /** What the mouse says about its battery. percent -1: it gave no figure. */
    static final class Power {
        static final int UNKNOWN = 0, IN_USE = 1, CHARGING = 2, FULL = 3, PROBLEM = 4;
        int percent = -1, state = UNKNOWN;

        /** percent, level, state. Layouts as in Solaar and the Linux kernel driver. Never a guess. */
        static Power of(int feature, int[] d) {
            if (d == null) return null;
            Power p = new Power();
            int s = d[2];
            p.state = s == 0 ? IN_USE : s == 1 || s == 2 || feature == BATTERY_STATUS && s == 4 ? CHARGING : s == 3 ? FULL : PROBLEM;
            if (d[0] >= 1 && d[0] <= 100) p.percent = d[0];
            else if (p.state == FULL) p.percent = 100;          // the mouse itself says "complete"
            return p.percent < 0 && p.state == PROBLEM ? null : p;
        }
    }

    enum Result { SENT, ALREADY_THERE, NOTHING_PAIRED, NO_ANSWER }

    static final int SLOTS = 3;
    private static final int CHANGE_HOST = 0x1814, HOSTS_INFO = 0x1815, UNIFIED_BATTERY = 0x1004, BATTERY_STATUS = 0x1000, BUSY = 8, WAIT = 1200;

    int current = -1;                       // zero-based channel the mouse is on
    int count = 0;
    final Boolean[] paired = new Boolean[SLOTS];    // null: the mouse did not say
    final String[] names = {"", "", ""};
    int lastError;

    private final Wire wire;
    private int id = 8;
    private int change;

    Mouse(Wire wire) { this.wire = wire; }

    static byte[] message(int feature, int function, int id, int... data) {
        byte[] m = new byte[18];
        m[0] = (byte) feature;
        m[1] = (byte) (function << 4 | id);
        for (int i = 0; i < data.length; i++) m[2 + i] = (byte) data[i];
        return m;
    }

    /** The reply's data, or null. Replies to other programs and news from the mouse are passed over. */
    private int[] ask(int feature, int function, int wait, int... data) {
        for (int attempt = 0; attempt < 3; attempt++) {
            lastError = 0;
            id = id >= 15 ? 8 : id + 1;
            byte[] m = message(feature, function, id, data);
            if (!wire.send(m)) return null;
            long end = System.nanoTime() + wait * 1000000L;
            while (true) {
                int left = (int) ((end - System.nanoTime()) / 1000000L);
                byte[] r = left > 0 ? wire.receive(left) : null;
                if (r == null) return null;
                if (r.length < 4) continue;
                if ((r[0] & 0xFF) == 0xFF && r[1] == m[0] && r[2] == m[1]) { lastError = r[3] & 0xFF; break; }
                if (r[0] != m[0] || r[1] != m[1]) continue;
                int[] d = new int[16];
                for (int i = 0; i < 16 && i + 2 < r.length; i++) d[i] = r[i + 2] & 0xFF;
                return d;
            }
            if (lastError != BUSY) return null;
            try { Thread.sleep(80); } catch (InterruptedException e) { return null; }
        }
        return null;
    }

    /** Place of a feature in this mouse's own list; 0 if it has none. It can differ by firmware. */
    private int find(int feature) {
        int[] r = ask(0, 0, WAIT, feature >> 8, feature & 0xFF);
        return r == null ? 0 : r[0];
    }

    /** Which channel the mouse is on. False if it does not answer or cannot switch. */
    boolean readChannel() {
        change = find(CHANGE_HOST);
        if (change == 0) return false;
        int[] r = ask(change, 0, WAIT);
        if (r == null || r[0] == 0) return false;
        count = Math.min(r[0], SLOTS);
        current = r[1];
        return true;
    }

    /** Names of the paired devices. The widget works without them. */
    void readNames() {
        int info = find(HOSTS_INFO);
        if (info == 0) return;
        int[] able = ask(info, 0, WAIT);
        if (able == null || (able[0] & 1) == 0) return;
        for (int h = 0; h < count; h++) {
            int[] r = ask(info, 1, WAIT, h);
            if (r == null || r[0] != h) continue;
            paired[h] = r[1] != 0 || h == current;
            byte[] text = new byte[r[4]];
            int have = 0;
            while (have < text.length) {
                int[] piece = ask(info, 3, WAIT, h, have);
                if (piece == null) break;
                for (int i = 2; i < 16 && have < text.length; i++) text[have++] = (byte) piece[i];
            }
            String name = new String(Arrays.copyOf(text, have), Charset.forName("UTF-8"));
            int end = name.indexOf('\0');
            names[h] = (end >= 0 ? name.substring(0, end) : name).trim();
        }
    }

    /** The battery, or null when the mouse doesn't say. */
    Power readBattery() {
        int f = find(UNIFIED_BATTERY);
        if (f != 0) return Power.of(UNIFIED_BATTERY, ask(f, 1, WAIT));
        f = find(BATTERY_STATUS);
        return f == 0 ? null : Power.of(BATTERY_STATUS, ask(f, 0, WAIT));
    }

    /** Moves the mouse. Asks first where it is, and never sends it to an empty channel. */
    Result switchTo(int host, Boolean knownPaired) {
        if (Boolean.FALSE.equals(knownPaired)) return Result.NOTHING_PAIRED;
        if (!readChannel()) return Result.NO_ANSWER;
        if (host < 0 || host >= count) return Result.NOTHING_PAIRED;
        if (host == current) return Result.ALREADY_THERE;
        // Leave the mouse as we found it: it remembers a request for replies for as long as it is paired.
        wire.listen(false);
        id = id >= 15 ? 8 : id + 1;
        return wire.send(message(change, 1, id, host)) ? Result.SENT : Result.NO_ANSWER;
    }
}
