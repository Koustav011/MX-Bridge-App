package mouseswitcher.tablet;

import android.app.Activity;
import android.content.res.ColorStateList;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.RippleDrawable;
import android.view.Gravity;
import android.view.MotionEvent;
import android.view.View;
import android.view.ViewGroup;
import android.widget.FrameLayout;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.Switch;
import android.widget.TextView;

/** What the Control Center's pages are made of. */
final class Parts {
    static final int FILL = ViewGroup.LayoutParams.MATCH_PARENT, WRAP = ViewGroup.LayoutParams.WRAP_CONTENT;
    /** The ground behind each theme in the preview, in the order of SwitchWidget.SKINS. */
    private static final int[][] SKY = {{0xFF45251B, 0xFFB16C43, 0xFF774431}, {0xFF0C1727, 0xFF375984, 0xFF0D1A2F}, {0xFF2B193D, 0xFF9165BA, 0xFF432865}, {0xFF183F33, 0xFF668E7E, 0xFF0E584D}, {0xFF0B3183, 0xFF218CB8, 0xFF083794}, {0xFF121212, 0xFF794324, 0xFF090909}};

    interface Picked { void picked(int value); }

    private final Activity a;

    Parts(Activity a) { this.a = a; }

    int dp(float v) { return Math.round(v * a.getResources().getDisplayMetrics().density); }
    int colour(String name) { return name.equals("white") ? 0xFFFFFFFF : a.getResources().getColor(SwitchWidget.res(a, "color", "ui_" + name)); }

    LinearLayout column() { LinearLayout l = new LinearLayout(a); l.setOrientation(LinearLayout.VERTICAL); return l; }
    LinearLayout line() { LinearLayout l = new LinearLayout(a); l.setGravity(Gravity.CENTER_VERTICAL); l.setBaselineAligned(false); return l; }

    LinearLayout card() {
        LinearLayout l = column();
        GradientDrawable d = box("card", 18);
        d.setStroke(Math.max(1, dp(1)), colour("line"));
        l.setBackground(d);
        l.setPadding(dp(16), dp(14), dp(16), dp(14));
        return l;
    }

    void add(LinearLayout to, View v, int top) {
        LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(FILL, WRAP);
        p.topMargin = dp(top);
        to.addView(v, p);
    }

    TextView words(String s, int size, String colour) {
        TextView t = new TextView(a);
        t.setText(s);
        t.setTextSize(size);
        t.setTextColor(colour(colour));
        t.setLineSpacing(0, 1.15f);
        return t;
    }

    TextView strong(String s, int size, String colour) {
        TextView t = words(s, size, colour);
        t.setTypeface(android.graphics.Typeface.create("sans-serif-medium", 0));
        return t;
    }

    GradientDrawable box(String colour, int radius) {
        GradientDrawable d = new GradientDrawable();
        d.setColor(colour(colour));
        d.setCornerRadius(dp(radius));
        return d;
    }

    RippleDrawable touch(GradientDrawable d) { return new RippleDrawable(ColorStateList.valueOf(colour("line")), d, null); }

    TextView button(String s, boolean main, View.OnClickListener tap) {
        TextView t = strong(s, 16, main ? "on" : "ink");
        t.setBackground(touch(box(main ? "accent" : "second", 24)));
        t.setGravity(Gravity.CENTER);
        t.setMinHeight(dp(48));
        t.setPadding(dp(14), dp(8), dp(14), dp(8));
        t.setOnClickListener(tap);
        return t;
    }

    Switch toggle(String s, boolean on) {
        Switch w = new Switch(a);
        w.setText(s);
        w.setTextSize(16);
        w.setTextColor(colour("ink"));
        w.setMinHeight(dp(48));
        w.setChecked(on);
        int[][] when = {{android.R.attr.state_checked}, {}};
        w.setThumbTintList(new ColorStateList(when, new int[]{colour("accent"), colour("quiet")}));
        w.setTrackTintList(new ColorStateList(when, new int[]{colour("accent"), colour("quiet")}));
        return w;
    }

    /** One of a few, side by side; under each other where that would be too tight. */
    View choice(final String name, final String[] what, final int[] values, int now, boolean tight, final Picked then) {
        final LinearLayout row = tight && what.length > 4 ? column() : line();
        final boolean across = row.getOrientation() == LinearLayout.HORIZONTAL;
        row.setBackground(box("second", 24));
        row.setPadding(dp(3), dp(3), dp(3), dp(3));
        for (int i = 0; i < what.length; i++) {
            final int value = values[i];
            TextView t = strong(what[i], tight && across ? 14 : 15, "ink");
            t.setGravity(Gravity.CENTER);
            t.setSingleLine(true);
            t.setMinHeight(dp(48));                 // after setSingleLine, which would undo it
            t.setTag(value);
            t.setContentDescription(name + ": " + what[i]);
            t.setOnClickListener(new View.OnClickListener() { @Override public void onClick(View v) { mark(row, value); then.picked(value); } });
            row.addView(t, across ? new LinearLayout.LayoutParams(0, WRAP, 1) : new LinearLayout.LayoutParams(FILL, WRAP));
        }
        mark(row, now);
        return row;
    }

    private void mark(LinearLayout row, int value) {
        for (int k = 0; k < row.getChildCount(); k++) {
            TextView t = (TextView) row.getChildAt(k);
            boolean on = t.getTag().equals(value);
            t.setSelected(on);
            t.setTextColor(colour(on ? "on" : "ink"));
            t.setBackground(on ? box("accent", 21) : null);
        }
    }

    private GradientDrawable sky(int skin, int radius) {
        GradientDrawable d = new GradientDrawable(GradientDrawable.Orientation.TL_BR, SKY[skin]);
        d.setCornerRadius(dp(radius));
        return d;
    }

    // ---- the widget itself, drawn by the same code as on the Home screen ----

    /** The real widget, laid out at its own size and then made smaller, where nothing in it can be tapped. */
    private static class Glass extends FrameLayout {
        Glass(Activity a) { super(a); setImportantForAccessibility(IMPORTANT_FOR_ACCESSIBILITY_NO_HIDE_DESCENDANTS); }
        @Override public boolean onInterceptTouchEvent(MotionEvent e) { return true; }

        void put(View v, int width, int height, float scale) {
            removeAllViews();
            v.setPivotX(0);
            v.setPivotY(0);
            v.setScaleX(scale);
            v.setScaleY(scale);
            addView(v, new LayoutParams(width, height));
        }
    }

    final class Stage extends FrameLayout {
        private final Glass glass;
        Stage() { super(a); glass = new Glass(a); setClipToOutline(true); addView(glass); }

        void corner(View v) { addView(v, new LayoutParams(WRAP, WRAP, Gravity.TOP | Gravity.START)); }

        void show(Memory draft, boolean phone, int scene, int sample) {
            setBackground(sky(draft.skin(), 22));
            int width = getWidth(), height = getHeight();
            if (width <= 0 || height <= 0) return;
            int here = draft.known() ? draft.thisSlot() : 1, other = -1;
            for (int i = Mouse.SLOTS - 1; i >= 0; i--) if (i != here && (!draft.known() || draft.shown(i))) other = i;
            boolean sent = scene == 1 && other >= 0;
            Memory m = draft.scene(sent ? Memory.SENT : Memory.HERE, other, scene == 6 ? -1 : sample, scene == 4 ? Mouse.Power.CHARGING : Mouse.Power.IN_USE, scene == 5 ? 200 : 0);
            float inside = (width - dp(28)) / (float) dp(1), room = (height - dp(44 + 12)) / (float) dp(1);
            int w = (int) Math.min(inside, phone ? 400 : 640), h = (int) Math.min(room, phone ? 118 : 190);
            String size = SwitchWidget.size(w, h);
            String message = scene == 3 && other >= 0 ? "The mouse didn't switch. Tap again" : null;
            View v = SwitchWidget.views(a, m, size, message, scene == 2 ? other : SwitchWidget.NONE, scene == 3 ? other : SwitchWidget.NONE, false).apply(a.getApplicationContext(), glass);
            glass.put(v, dp(w), dp(h), 1);
            glass.setLayoutParams(new LayoutParams(dp(w), dp(h), Gravity.CENTER_HORIZONTAL | Gravity.BOTTOM));
            ((LayoutParams) glass.getLayoutParams()).bottomMargin = dp(12);
        }
    }

    Stage stage() { return new Stage(); }

    /** A theme to choose, shown as the small version of the widget in the colours it was drawn in. */
    View theme(final Memory draft, final int skin, boolean on, View.OnClickListener tap) {
        final FrameLayout f = new FrameLayout(a);
        f.setBackground(sky(skin, 16));
        f.setClipToOutline(true);
        final Glass g = new Glass(a);
        f.addView(g, new FrameLayout.LayoutParams(FILL, FILL));
        TextView name = strong(SwitchWidget.SKIN_NAMES[skin] + (skin == 0 ? " (usual)" : ""), 14, "white");
        FrameLayout.LayoutParams p = new FrameLayout.LayoutParams(WRAP, WRAP, Gravity.BOTTOM | Gravity.START);
        p.leftMargin = dp(12);
        p.bottomMargin = dp(9);
        f.addView(name, p);
        if (on) {
            ImageView check = new ImageView(a);
            check.setImageResource(R.drawable.check);
            check.setImageTintList(ColorStateList.valueOf(0xFFFFFFFF));
            FrameLayout.LayoutParams q = new FrameLayout.LayoutParams(dp(20), dp(20), Gravity.BOTTOM | Gravity.END);
            q.rightMargin = dp(11);
            q.bottomMargin = dp(8);
            f.addView(check, q);
        }
        GradientDrawable frame = new GradientDrawable();
        frame.setCornerRadius(dp(16));
        if (on) frame.setStroke(dp(3), 0xFFFFFFFF);
        f.setForeground(new RippleDrawable(ColorStateList.valueOf(0x33FFFFFF), frame, null));
        f.setSelected(on);
        f.setContentDescription("Theme " + SwitchWidget.SKIN_NAMES[skin] + (on ? ", chosen" : ""));
        f.setOnClickListener(tap);
        f.post(new Runnable() {
            @Override public void run() {
                if (f.getWidth() == 0 || a.isDestroyed()) return;
                Memory m = draft.scene(Memory.HERE, -1, 82, Mouse.Power.IN_USE, 0);
                m.choose("skin", skin);
                m.choose("theme", Memory.ORIGINAL);
                m.choose("solid", 100);
                m.choose("battery", 1);
                View v = SwitchWidget.views(a, m, "mini", null, SwitchWidget.NONE, SwitchWidget.NONE, false).apply(a.getApplicationContext(), g);
                int wide = dp(290), high = dp(64);
                float s = Math.min(1, (f.getWidth() - dp(20)) / (float) wide);
                g.put(v, wide, high, s);
                v.setTranslationX((f.getWidth() - wide * s) / 2);
                v.setTranslationY(dp(12));
            }
        });
        return f;
    }
}
