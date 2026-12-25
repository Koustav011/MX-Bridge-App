package mouseswitcher.tablet;

import android.content.Context;
import android.content.SharedPreferences;

import java.text.SimpleDateFormat;
import java.util.Date;
import java.util.Locale;

/** The last things that happened between the mouse and this tablet, for the report. */
final class Diary {
    private static final int LINES = 40;

    private Diary() { }

    static synchronized void add(Context c, String what) {
        SharedPreferences p = c.getSharedPreferences("diary", Context.MODE_PRIVATE);
        String[] old = p.getString("text", "").split("\n");
        StringBuilder t = new StringBuilder();
        for (int i = Math.max(0, old.length - LINES + 1); i < old.length; i++) if (old[i].length() > 0) t.append(old[i]).append('\n');
        t.append(new SimpleDateFormat("HH:mm:ss", Locale.ROOT).format(new Date())).append("  ").append(what);
        p.edit().putString("text", t.toString()).apply();
    }

    static String read(Context c) { return c.getSharedPreferences("diary", Context.MODE_PRIVATE).getString("text", ""); }
}
