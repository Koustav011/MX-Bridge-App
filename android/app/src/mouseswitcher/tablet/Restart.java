package mouseswitcher.tablet;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;

/** After the tablet restarts, or the app is updated: listen again. */
public class Restart extends BroadcastReceiver {
    @Override public void onReceive(Context c, Intent i) { SwitchWidget.show(c, null, SwitchWidget.NONE); Keeper.start(c); }
}
