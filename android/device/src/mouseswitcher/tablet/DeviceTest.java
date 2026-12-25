package mouseswitcher.tablet;

import android.app.Activity;
import android.app.Instrumentation;
import android.appwidget.AppWidgetHost;
import android.appwidget.AppWidgetHostView;
import android.appwidget.AppWidgetManager;
import android.appwidget.AppWidgetProviderInfo;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.ActivityInfo;
import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.graphics.Rect;
import android.net.Uri;
import android.os.Bundle;
import android.os.SystemClock;
import android.view.View;
import android.view.ViewGroup;
import android.widget.EditText;
import android.widget.FrameLayout;
import android.widget.TextView;

import java.io.File;
import java.io.FileOutputStream;
import java.util.ArrayList;
import java.util.List;

/**
 * Uses the installed Control Center and a real copy of the widget on an emulator: real Android, no mouse.
 * What a mouse would have told the app is written into its memory first. Pictures go to files/shots.
 */
public class DeviceTest extends Instrumentation {
    private int good, bad;
    private final StringBuilder log = new StringBuilder();
    private Context app;
    private File shots;
    private String tag;
    private Activity screen;

    @Override public void onCreate(Bundle b) { super.onCreate(b); tag = b.getString("tag", "run"); start(); }

    @Override public void onStart() {
        super.onStart();
        app = getTargetContext();
        shots = new File(app.getFilesDir(), "shots");
        shots.mkdirs();
        try { run(); } catch (Throwable t) { bad++; note("STOPPED " + android.util.Log.getStackTraceString(t)); }
        note(good + " passed, " + bad + " failed");
        Bundle b = new Bundle();
        b.putString(REPORT_KEY_STREAMRESULT, "\n" + log);
        finish(bad == 0 ? Activity.RESULT_OK : 1, b);
    }

    private void note(String s) { log.append(s).append('\n'); android.util.Log.i("DeviceTest", s); }
    private void eq(Object a, Object b, String what) { if (String.valueOf(a).equals(String.valueOf(b))) good++; else { bad++; note("FAIL " + what + ": got " + a + ", want " + b); } }

    private Memory memory() { return new Memory(app); }

    /** As version 2.1 left it: a checked mouse, a chosen look, names. Nothing that only the new version knows. */
    private void from21() {
        SharedPreferences.Editor e = app.getSharedPreferences("mouse", 0).edit().clear();
        e.putString("address", "00:11:22:33:44:55").putString("device", "MX Master 3S").putInt("count", 3).putInt("this", 1).putInt("place", Memory.HERE);
        for (int i = 0; i < 3; i++) e.putInt("paired" + i, 1);
        e.putString("name0", "Bolt Receiver").putString("name1", "Galaxy Tablet").putString("name2", "DESKTOP-ONE").putString("own2", "Desk PC");
        e.putInt("percent", 82).putInt("power", Mouse.Power.IN_USE).putLong("readAt", System.currentTimeMillis()).putInt("set.solid", 85).putInt("listen", 0).commit();
    }

    // ---- hands and eyes ----

    private interface Test { boolean fits(View v); }

    private static void all(View v, Test t, List<View> found) {
        if (v.getVisibility() != View.VISIBLE) return;
        if (t.fits(v)) found.add(v);
        if (v instanceof ViewGroup) for (int i = 0; i < ((ViewGroup) v).getChildCount(); i++) all(((ViewGroup) v).getChildAt(i), t, found);
    }

    private View find(final String s) {
        final List<View> found = new ArrayList<View>();
        runOnMainSync(new Runnable() { @Override public void run() {
            all(screen.getWindow().getDecorView(), new Test() { @Override public boolean fits(View v) { return s.contentEquals(String.valueOf(v.getContentDescription())) || v instanceof TextView && s.contentEquals(((TextView) v).getText()); } }, found);
        } });
        return found.isEmpty() ? null : found.get(0);
    }

    private boolean tap(String s) {
        android.util.Log.i("DeviceTest", "tap " + s);
        final View v = find(s);
        if (v == null) { eq("nothing", s, "to tap"); return false; }
        runOnMainSync(new Runnable() { @Override public void run() { v.performClick(); } });
        settle();
        return true;
    }

    private void settle() { waitForIdleSync(); SystemClock.sleep(250); waitForIdleSync(); }

    private void shot(String name) throws Exception {
        settle();
        Bitmap b = getUiAutomation().takeScreenshot();
        FileOutputStream o = new FileOutputStream(new File(shots, tag + "-" + name + ".png"));
        b.compress(Bitmap.CompressFormat.PNG, 100, o);
        o.close();
    }

    private void open(int page) {
        android.util.Log.i("DeviceTest", "open page " + page);
        if (screen != null) { final Activity old = screen; runOnMainSync(new Runnable() { @Override public void run() { old.finish(); } }); settle(); }
        screen = startActivitySync(new Intent(app, MainActivity.class).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TASK).putExtra("page", page));
        settle();
    }

    /** Words that don't fit their place, and things too small to tap. */
    private void tidy(final String where) {
        runOnMainSync(new Runnable() { @Override public void run() {
            List<View> found = new ArrayList<View>();
            all(screen.findViewById(android.R.id.content), new Test() { @Override public boolean fits(View v) { return true; } }, found);
            float dp = app.getResources().getDisplayMetrics().density;
            for (View v : found) {
                if (v.isClickable() && !(v instanceof TextView && ((TextView) v).isTextSelectable()) && v.isShown() && v.getWidth() > 0 && !(v instanceof ViewGroup) && Math.min(v.getWidth(), v.getHeight()) < 44 * dp) eq(v.getWidth() / dp + "x" + v.getHeight() / dp, "44 dp or more", where + ": " + v.getContentDescription() + " " + (v instanceof TextView ? ((TextView) v).getText() : ""));
                if (v instanceof TextView && !(v instanceof EditText) && v.getId() == View.NO_ID && ((TextView) v).getLayout() != null) {
                    android.text.Layout l = ((TextView) v).getLayout();
                    for (int i = 0; i < l.getLineCount(); i++) if (l.getLineMax(i) > v.getWidth() - v.getPaddingLeft() - v.getPaddingRight() + 1.5f) eq(((TextView) v).getText(), "fits", where);
                }
            }
            good++;
        } });
    }

    // ---- the checks ----

    private void run() throws Exception {
        boolean phone = app.getResources().getConfiguration().smallestScreenWidthDp < 600;
        note("Android " + android.os.Build.VERSION.RELEASE + ", " + (phone ? "phone" : "tablet") + ", " + app.getResources().getConfiguration().screenWidthDp + " x " + app.getResources().getConfiguration().screenHeightDp + " dp, text " + app.getResources().getConfiguration().fontScale);
        from21();
        open(0);
        eq(memory().skin() + " " + memory().choice("solid", 100) + " " + memory().name(2), "0 85 Desk PC", "2.1's settings after the update");
        tidy("appearance");
        shot("1-appearance");

        // try a theme, cancel, try again, apply
        tap("Theme Iris");
        eq(memory().skin(), 0, "trying a theme leaves the widget alone");
        eq(find("Theme Iris, chosen") != null, true, "marked as chosen");
        shot("2-trying-iris");
        tap("Cancel");
        eq(memory().skin() + " " + (find("Theme Studio, chosen") != null), "0 true", "cancelled");
        for (int k : new int[]{1, 2, 3, 4, 5, 0}) {
            tap("Theme " + SwitchWidget.SKIN_NAMES[k]);
            tap("Apply");
            eq(memory().skin() + " " + memory().theme(), k + " " + (k == 0 ? 0 : 3), SwitchWidget.SKIN_NAMES[k] + " applied without a restart");
            shot("3-applied-" + SwitchWidget.SKINS[k]);
        }

        // turning the screen in the middle of trying something
        tap("Theme Signal");
        final Activity was = screen;
        ActivityMonitor m = addMonitor(MainActivity.class.getName(), null, false);
        runOnMainSync(new Runnable() { @Override public void run() { was.setRequestedOrientation(was.getResources().getConfiguration().orientation == 2 ? ActivityInfo.SCREEN_ORIENTATION_PORTRAIT : ActivityInfo.SCREEN_ORIENTATION_LANDSCAPE); } });
        Activity turned = waitForMonitorWithTimeout(m, 8000);
        eq(turned != null, true, "the page is made again when the screen turns");
        if (turned != null) screen = turned;
        SystemClock.sleep(1200);
        eq(find("Theme Signal, chosen") != null, true, "still trying Signal after the turn");
        eq(memory().skin(), 0, "and not applied by it");
        tidy("turned");
        shot("4-turned");
        tap("Cancel");
        runOnMainSync(new Runnable() { @Override public void run() { screen.setRequestedOrientation(ActivityInfo.SCREEN_ORIENTATION_UNSPECIFIED); } });
        SystemClock.sleep(1500);

        // the other pages
        String[] pages = {"appearance", "devices", "behaviour", "battery", "profiles"};
        for (int i = 1; i < 5; i++) { open(i); tidy(pages[i]); shot("5-" + pages[i]); }
        open(1);
        final View name = find("Name for channel 1");
        eq(name instanceof EditText, true, "a box for the name");
        if (name != null) runOnMainSync(new Runnable() { @Override public void run() { ((EditText) name).setText("Meeting room"); } });
        settle();
        tap("Picture for channel 1: laptop");
        eq(memory().name(0), "Bolt Receiver", "a name is tried first too");
        tap("Apply");
        eq(memory().name(0) + " " + memory().icon(0), "Meeting room 4", "name and picture applied");
        open(3);
        tap("Read it again: 60 min");
        tap("Tell me at 10%");
        tap("Apply");
        eq(memory().refresh() + " " + memory().on("critical", true), "60 false", "battery choices applied");
        tap("Reset\u2026");
        eq(find("Sure?") != null, true, "asks before a reset");
        tap("Sure?");
        tap("Apply");
        eq(memory().refresh() + " " + memory().on("critical", true) + " " + memory().name(0) + " " + memory().icon(0), "30 true Meeting room 4", "reset keeps names and pictures");

        files();
        widget(phone);
        eq(memory().place(), Memory.HERE, "nothing here moved the mouse");
        eq(Diary.read(app).contains("widget tap"), false, "no switch was asked for");
    }

    /** Through the same door as the system's file picker. */
    private void files() throws Exception {
        final File f = new File(app.getFilesDir(), "profiles.json"), junk = new File(app.getFilesDir(), "junk.json");
        open(0);
        tap("Theme Glacier");
        tap("Apply");
        open(4);
        bring(3, f);
        eq(f.length() > 2000, true, "exported");
        tap("Appearance");
        tap("Theme Studio");
        tap("Apply");
        tap("Profiles");
        FileOutputStream o = new FileOutputStream(junk);
        o.write("{\"format\":\"mx-bridge.profiles\"}".getBytes());
        o.close();
        bring(2, junk);
        eq(find("Take everything") == null && memory().skin() == 0, true, "a bad file is refused");
        shot("6-bad-file");
        bring(2, f);
        eq(find("Take everything") != null, true, "a summary first");
        shot("7-summary");
        tap("Only the theme");
        eq(memory().skin(), 0, "still only tried");
        tap("Apply");
        eq(memory().skin(), 4, "imported theme applied");
        tap("Bring back");
        tap("Apply");
        eq(memory().skin(), 0, "and brought back");
    }

    private void bring(final int code, final File f) {
        runOnMainSync(new Runnable() { @Override public void run() { ((MainActivity) screen).onActivityResult(code, Activity.RESULT_OK, new Intent().setData(Uri.fromFile(f))); } });
        settle();
    }

    /** A real widget from Android's own widget service, in all themes and sizes. */
    private void widget(boolean phone) throws Exception {
        final AppWidgetManager w = AppWidgetManager.getInstance(app);
        final AppWidgetHost host = new AppWidgetHost(app, 77);
        List<ComponentName> kinds = new ArrayList<ComponentName>();
        for (AppWidgetProviderInfo i : w.getInstalledProviders()) if (i.provider.getPackageName().equals(app.getPackageName())) kinds.add(i.provider);
        note("widgets offered: " + kinds);
        eq(kinds.size(), 1, "one kind of widget offered on this device");
        final int id = host.allocateAppWidgetId();
        if (!w.bindAppWidgetIdIfAllowed(id, kinds.get(0))) { eq("refused", "bound", "a widget of our own"); return; }
        final FrameLayout ground = new FrameLayout(app);
        ground.setBackgroundColor(0xFF52687A);
        final AppWidgetHostView[] v = new AppWidgetHostView[1];
        runOnMainSync(new Runnable() { @Override public void run() {
            host.startListening();
            v[0] = host.createView(app, id, w.getAppWidgetInfo(id));
            ground.addView(v[0]);
            screen.setContentView(ground);
        } });
        settle();
        final float dp = app.getResources().getDisplayMetrics().density;
        int[][] sizes = phone ? new int[][]{{150, 76}, {330, 76}, {330, 160}} : new int[][]{{600, 212}, {480, 210}, {300, 330}, {540, 76}, {300, 76}};
        for (int k = 0; k < 6; k++) for (int t = 1; t < 3; t++) for (final int[] z : sizes) {
            Memory m = memory();
            m.choose("skin", k);
            m.choose("theme", t);
            m.here();                               // made up: the app itself has long noticed that there is no mouse
            if (phone) m.choose("phone", 2);
            runOnMainSync(new Runnable() { @Override public void run() {
                v[0].setLayoutParams(new FrameLayout.LayoutParams(Math.round(z[0] * dp), Math.round(z[1] * dp)));
                v[0].updateAppWidgetSize(null, z[0], z[1], z[0], z[1]);
            } });
            SwitchWidget.show(app, null, SwitchWidget.NONE);
            settle();
            final String where = SwitchWidget.SKINS[k] + "-" + (t == 1 ? "light" : "dark") + "-" + z[0] + "x" + z[1];
            final Bitmap[] b = new Bitmap[1];
            runOnMainSync(new Runnable() { @Override public void run() {
                List<View> on = new ArrayList<View>(), cut = new ArrayList<View>();
                all(v[0], new Test() { @Override public boolean fits(View x) { return String.valueOf(x.getContentDescription()).startsWith("Connected."); } }, on);
                eq(on.size(), 1, where + ": one confirmed device");
                all(v[0], new Test() { @Override public boolean fits(View x) { return x.isClickable() && x.isShown() && String.valueOf(x.getContentDescription()).startsWith("Move") && (x.getHeight() < 36 * dp || x.getWidth() < 38 * dp); } }, cut);
                for (View x : cut) eq(x.getWidth() / dp + "x" + x.getHeight() / dp, "big enough to tap", where + ": " + x.getContentDescription());
                b[0] = Bitmap.createBitmap(Math.max(1, v[0].getWidth()), Math.max(1, v[0].getHeight()), Bitmap.Config.ARGB_8888);
                Canvas c = new Canvas(b[0]);
                c.drawColor(0xFF52687A);
                v[0].draw(c);
            } });
            FileOutputStream o = new FileOutputStream(new File(shots, tag + "-widget-" + where + ".png"));
            b[0].compress(Bitmap.CompressFormat.PNG, 100, o);
            o.close();
        }
        Memory m = memory();
        m.reset();
        runOnMainSync(new Runnable() { @Override public void run() { host.stopListening(); } });
        host.deleteAppWidgetId(id);
        SwitchWidget.show(app, null, SwitchWidget.NONE);
    }
}
