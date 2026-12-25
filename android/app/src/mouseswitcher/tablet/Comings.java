package mouseswitcher.tablet;

import android.bluetooth.BluetoothDevice;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;

/** The system tells us when a Bluetooth device joins or leaves. Only the mouse matters. */
public class Comings extends BroadcastReceiver {
    @Override public void onReceive(Context c, Intent i) {
        BluetoothDevice d = i.getParcelableExtra(BluetoothDevice.EXTRA_DEVICE);
        Memory m = new Memory(c);
        if (d == null || !Link.allowed(c) || !Link.mice(c).contains(d)) return;
        if (BluetoothDevice.ACTION_ACL_CONNECTED.equals(i.getAction())) { Diary.add(c, "Android: mouse connected"); arrived(c, 6000); Keeper.start(c); return; }
        else if (BluetoothDevice.ACTION_ACL_DISCONNECTED.equals(i.getAction())) { m.left(); Diary.add(c, "Android: mouse disconnected"); }
        else return;
        SwitchWidget.show(c, null, SwitchWidget.NONE);
        Keeper.start(c);
    }

    /** It is on this tablet. Seconds after a send, that usually means nobody took it. */
    static void arrived(Context c, int batteryIn) {
        Memory m = new Memory(c);
        boolean back = m.cameBackEarly(), news = m.place() != Memory.HERE;
        m.here();
        if (back) SwitchWidget.fail(c, m.sentSlot(), "The mouse is back. Is " + m.name(m.sentSlot()) + " asleep?");
        else if (news) SwitchWidget.show(c, null, SwitchWidget.NONE);
        Battery.soon(c, batteryIn);
    }

    /** Sees for itself whether the mouse is on this tablet. */
    static void look(Context c) {
        Memory m = new Memory(c);
        if (!m.known()) return;
        if (!Link.mouseIsHere(c)) m.left(); else if (m.place() != Memory.HERE) m.here();
    }
}
