package mouseswitcher.tablet;

import android.bluetooth.BluetoothDevice;
import android.content.Context;

import java.util.List;

/** The two things the app does with the mouse: read it, and move it. One at a time. */
final class Job {
    /** For the check: what was read, or why it was not. */
    static final class Report { boolean ready; String text; }

    private static volatile Link reading;           // a battery reading that a switch may cut short

    private Job() { }

    private static Link open(Context c, String[] who, StringBuilder log, long deadline, boolean gives) {
        for (BluetoothDevice d : Link.candidates(c, new Memory(c).address())) {
            Link l = new Link(log, deadline);
            if (gives) reading = l;
            log.append("  trying ").append(d.getName()).append('\n');
            if (l.open(c, d)) { who[0] = d.getAddress(); who[1] = d.getName(); return l; }
            l.close();
        }
        return null;
    }

    /** Reads the channels. Changes nothing on the mouse. */
    static synchronized Report read(Context c) {
        Report r = new Report();
        StringBuilder log = new StringBuilder();
        Memory memory = new Memory(c);
        boolean pointer = Link.mouseIsHere(c);
        String head;
        try {
            List<BluetoothDevice> found = Link.candidates(c, memory.address());
            if (Link.adapter(c) == null || !Link.adapter(c).isEnabled()) head = "Bluetooth is off. Turn it on and check again.";
            else if (found.isEmpty()) head = "No Logitech mouse is paired with this tablet over Bluetooth.";
            else {
                String[] who = new String[2];
                Link l = open(c, who, log, Link.in(25000), false);
                if (l == null) head = pointer ? "This tablet didn't let the app reach the mouse."
                        : "The mouse isn't on this tablet now. Bring it here with the button underneath, move it, and check again.";
                else {
                    try {
                        Mouse m = new Mouse(l);
                        if (m.readChannel()) {
                            m.readNames();
                            Mouse.Power power = power(m, l);
                            l.listen(false);
                            memory.read(who[0], who[1], m);
                            memory.battery(power);
                            r.ready = true;
                            head = "Ready. The widget can switch this mouse.\n\n" + who[1];
                            head += "\nBattery: " + (power == null || power.percent < 0 ? "not reported" : power.percent + "%" + (power.state == Mouse.Power.CHARGING ? ", charging" : power.state == Mouse.Power.FULL ? ", fully charged" : ""));
                            for (int i = 0; i < m.count; i++)
                                head += "\nChannel " + (i + 1) + ": " + (m.paired[i] == null ? "not reported" : m.paired[i] ? memory.name(i) : "empty")
                                        + (i == m.current ? "  (this tablet)" : "");
                        } else head = "The mouse didn't answer the question about its channels (code " + m.lastError + ").";
                    } finally { l.close(); }
                }
            }
        } catch (SecurityException e) {
            head = "Android blocked the app from the mouse.";
            log.append("  ").append(e.getMessage()).append('\n');
        }
        r.text = head + "\n\nNothing was switched.\n\nDetails:\n  " + android.os.Build.MANUFACTURER + " " + android.os.Build.MODEL
                + ", Android " + android.os.Build.VERSION.RELEASE + "\n  Logitech pointer here: " + pointer + ", paired entries: " + (Link.allowed(c) ? Link.mice(c).size() : 0) + "\n" + log;
        return r;
    }

    private static Mouse.Power power(Mouse m, Link l) {
        Mouse.Power p = m.readBattery();
        if (p != null && p.percent >= 0) return p;
        int plain = l.plainBattery();
        if (plain < 0) return p;
        if (p == null) p = new Mouse.Power();
        p.percent = plain;
        return p;
    }

    /** Reads only the battery. True if there is a new reading. Gives way at once when a switch is waiting. */
    static synchronized boolean battery(Context c) {
        Memory memory = new Memory(c);
        if (!Link.allowed(c) || Link.adapter(c) == null || !Link.adapter(c).isEnabled() || !Link.mouseIsHere(c)) return false;
        String[] who = new String[2];
        StringBuilder log = new StringBuilder();
        try {
            Link l = open(c, who, log, Link.in(8000), true);
            if (l == null) return false;
            try {
                Mouse.Power p = power(new Mouse(l), l);
                if (p == null) return false;
                memory.battery(p);
                return true;
            } finally {
                if (!l.gone) l.quiet();
                l.close();
            }
        } catch (SecurityException e) { return false; }
        finally { reading = null; }
    }

    /** Moves the mouse. Returns a line to show, or null when it worked. */
    static String switchTo(Context c, int slot) {
        Link l = reading;
        if (l != null) l.hurry();
        return move(c, slot);
    }

    private static synchronized String move(Context c, int slot) {
        Memory memory = new Memory(c);
        if (!Link.allowed(c)) return "Open the app and allow Bluetooth";
        if (Link.adapter(c) == null || !Link.adapter(c).isEnabled()) return "Bluetooth is off";
        String[] who = new String[2];
        try {
            Link l = open(c, who, new StringBuilder(), Link.in(8000), false);
            if (l == null) {
                if (Link.mouseIsHere(c)) return "Couldn't reach the mouse. Tap again";
                memory.left();
                return "The mouse isn't on this tablet";
            }
            try {
                switch (new Mouse(l).switchTo(slot, memory.paired(slot))) {
                    case SENT:
                        if (!l.waitGone(2500) && l.listen(true) && new Mouse(l).readChannel()) {
                            l.listen(false);
                            return "The mouse didn't switch. Tap again";
                        }
                        memory.sentTo(slot);
                        return null;
                    case ALREADY_THERE: memory.here(); return "The mouse is already on " + memory.name(slot);
                    case NOTHING_PAIRED: return "Nothing is paired on channel " + (slot + 1);
                    default: return "The mouse didn't answer. Tap again";
                }
            } finally { l.close(); }
        } catch (SecurityException e) {
            return "Android blocked the switch. Open the app";
        }
    }
}
