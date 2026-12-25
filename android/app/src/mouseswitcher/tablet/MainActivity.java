package mouseswitcher.tablet;

import android.app.Activity;
import android.app.AlertDialog;
import android.app.PendingIntent;
import android.appwidget.AppWidgetManager;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.ComponentName;
import android.content.Context;
import android.content.DialogInterface;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.content.res.ColorStateList;
import android.content.res.Configuration;
import android.net.Uri;
import android.os.Bundle;
import android.text.Editable;
import android.text.InputFilter;
import android.text.InputType;
import android.text.TextUtils;
import android.text.TextWatcher;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.widget.CompoundButton;
import android.widget.EditText;
import android.widget.FrameLayout;
import android.widget.HorizontalScrollView;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.SeekBar;
import android.widget.Switch;
import android.widget.TextView;
import android.widget.Toast;

import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.nio.ByteBuffer;
import java.nio.charset.CharacterCodingException;
import java.nio.charset.Charset;
import java.util.HashMap;
import java.util.List;

/**
 * The MX Bridge Control Center. Everything you change is tried out in the preview first. Apply puts it on
 * the widget at once, Cancel leaves the widget as it is. Nothing on these pages sends the mouse anywhere.
 */
public class MainActivity extends Activity {
    static final int APPEARANCE = 0, DEVICES = 1, BEHAVIOUR = 2, BATTERY = 3, PROFILES = 4;
    private static final int FILL = Parts.FILL, WRAP = Parts.WRAP, OPEN_FILE = 2, SAVE_FILE = 3;
    private static final String OLD_APP = "mouseswitcher.tablet";
    private static final String[] TITLES = {"Appearance", "Devices", "Behaviour", "Battery", "Profiles"};
    private static final String[] HINTS = {"Choose the widget's theme and colours.", "The mouse, and names and pictures for its three channels.", "How the widget behaves on this device.",
            "When to read the battery, and when to tell you.", "Take your settings with you, or bring some in."};
    private static final String[] SCENES = {"Connected", "Sent", "Switching", "Failed", "Charging", "Last reading", "No reading"};

    private Memory memory, draft;
    private Parts ui;
    private boolean phone, wide;
    private int page = -1, scene, sample = 82;
    private boolean sure, withListening;
    private String said = "Bring the mouse to this device, then tap the button.";
    private Profile brought;                        // a file that was read and checked, waiting for your choice

    private LinearLayout body, card;
    private Parts.Stage stage;
    private ScrollView scroll;
    private TextView title, hint, news, apply, reset, power, report, diary, which;
    private final TextView[] nav = new TextView[TITLES.length];

    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        memory = new Memory(this);
        draft = memory.trial();
        Configuration screen = getResources().getConfiguration();
        phone = screen.smallestScreenWidthDp < 600;
        wide = screen.screenWidthDp >= 720;
        ui = new Parts(this);
        int start = memory.known() ? APPEARANCE : DEVICES;
        if (b != null) {
            said = b.getString("said", said);
            start = b.getInt("page", start);
            scene = b.getInt("scene");
            sample = b.getInt("sample", sample);
            @SuppressWarnings("unchecked") HashMap<String, Object> tried = (HashMap<String, Object>) b.getSerializable("draft");
            if (tried != null) draft = new Memory(this, tried);
        } else if (getIntent().hasExtra("page")) start = Math.max(0, Math.min(PROFILES, getIntent().getIntExtra("page", start)));
        frame(screen);
        open(start);
    }

    @Override protected void onSaveInstanceState(Bundle b) {
        super.onSaveInstanceState(b);
        b.putString("said", said);
        b.putInt("page", page);
        b.putInt("scene", scene);
        b.putInt("sample", sample);
        b.putSerializable("draft", draft.draft());
    }

    @Override protected void onResume() {
        super.onResume();
        Comings.look(this);
        redraw();
        Keeper.start(this);
        refresh();
        if (memory.known() && memory.place() == Memory.HERE && memory.refresh() >= 0 && memory.minutesOld() >= 5) readBattery();
    }

    @Override public void onBackPressed() {
        if (page != APPEARANCE && !wide) { open(APPEARANCE); return; }
        if (untouched()) { super.onBackPressed(); return; }
        new AlertDialog.Builder(this).setTitle("Keep your changes?").setMessage("They are only in the preview so far.")
                .setPositiveButton("Apply", new DialogInterface.OnClickListener() { @Override public void onClick(DialogInterface d, int w) { if (applyNow()) finish(); } })
                .setNegativeButton("Cancel them", new DialogInterface.OnClickListener() { @Override public void onClick(DialogInterface d, int w) { finish(); } })
                .setNeutralButton("Stay", null).show();
    }

    // ---- the frame ----

    private void frame(Configuration screen) {
        LinearLayout all = ui.column(), middle = ui.line();
        all.setBackgroundColor(ui.colour("back"));
        all.setFitsSystemWindows(true);
        all.setFocusableInTouchMode(true);                  // so the keyboard stays down at the start
        middle.setGravity(Gravity.TOP);
        if (wide) middle.addView(side(), new LinearLayout.LayoutParams(ui.dp(212), FILL)); else all.addView(top());

        LinearLayout main = ui.column();
        int edge = ui.dp(wide ? 26 : 16);
        main.setPadding(edge, ui.dp(wide ? 18 : 4), edge, 0);
        title = ui.strong("", 24, "ink");
        hint = ui.words("", 14, "quiet");
        if (wide) { main.addView(title); ui.add(main, hint, 2); }
        stage = ui.stage();
        LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(FILL, ui.dp(phone ? 176 : 248));
        p.topMargin = ui.dp(12);
        which = ui.strong("", 13, "white");
        which.setPadding(ui.dp(14), 0, ui.dp(14), 0);
        which.setMinHeight(ui.dp(44));
        which.setGravity(Gravity.CENTER_VERTICAL);
        which.setOnClickListener(new View.OnClickListener() { @Override public void onClick(View v) { chooseScene(); } });
        stage.corner(which);
        body = ui.column();
        body.setPadding(0, ui.dp(14), 0, ui.dp(24));
        LinearLayout moving = ui.column();
        boolean low = screen.screenHeightDp < 560;          // a phone on its side: the preview scrolls along
        (low ? moving : main).addView(stage, p);
        moving.addView(body);
        scroll = new ScrollView(this);
        scroll.setVerticalScrollBarEnabled(true);
        scroll.addView(moving, new ViewGroup.LayoutParams(FILL, WRAP));
        main.addView(scroll, new LinearLayout.LayoutParams(FILL, 0, 1));
        middle.addView(main, new LinearLayout.LayoutParams(0, FILL, 1));
        all.addView(middle, new LinearLayout.LayoutParams(FILL, 0, 1));
        all.addView(foot());
        setContentView(all);
    }

    private View side() {
        LinearLayout s = ui.column();
        s.setPadding(ui.dp(14), ui.dp(20), ui.dp(14), ui.dp(16));
        s.addView(brand());
        for (int i = 0; i < TITLES.length; i++) ui.add(s, nav[i] = item(i), i == 0 ? 22 : 4);
        s.addView(new View(this), new LinearLayout.LayoutParams(1, 0, 1));
        power = ui.words("", 13, "quiet");
        power.setPadding(ui.dp(10), 0, 0, 0);
        s.addView(power);
        TextView v = ui.words("Version " + version(), 13, "quiet");
        v.setPadding(ui.dp(10), ui.dp(4), 0, 0);
        s.addView(v);
        ScrollView all = new ScrollView(this);              // a phone on its side is too low for five pages
        all.setFillViewport(true);
        all.setVerticalScrollBarEnabled(false);
        all.addView(s, new ViewGroup.LayoutParams(FILL, WRAP));
        return all;
    }

    private View top() {
        LinearLayout t = ui.column();
        LinearLayout row = ui.line();
        row.setPadding(ui.dp(16), ui.dp(12), ui.dp(16), 0);
        row.addView(brand(), new LinearLayout.LayoutParams(0, WRAP, 1));
        power = ui.words("", 13, "quiet");
        row.addView(power);
        t.addView(row);
        LinearLayout tabs = ui.line();
        tabs.setPadding(ui.dp(10), ui.dp(6), ui.dp(10), 0);
        for (int i = 0; i < TITLES.length; i++) tabs.addView(nav[i] = item(i));
        HorizontalScrollView h = new HorizontalScrollView(this);
        h.setHorizontalScrollBarEnabled(false);
        h.addView(tabs);
        t.addView(h);
        return t;
    }

    private View brand() {
        LinearLayout b = ui.line();
        ImageView logo = new ImageView(this);
        logo.setImageResource(R.drawable.logo);
        b.addView(logo, new LinearLayout.LayoutParams(ui.dp(38), ui.dp(38)));
        LinearLayout t = ui.column();
        t.setPadding(ui.dp(10), 0, 0, 0);
        t.addView(ui.strong("MX Bridge", 18, "ink"));
        t.addView(ui.words("Control Center", 13, "quiet"));
        b.addView(t);
        return b;
    }

    private TextView item(final int i) {
        TextView t = ui.strong(TITLES[i], 15, "ink");
        t.setGravity(Gravity.CENTER_VERTICAL);
        t.setMinHeight(ui.dp(48));
        t.setPadding(ui.dp(14), 0, ui.dp(14), 0);
        t.setOnClickListener(new View.OnClickListener() { @Override public void onClick(View v) { open(i); } });
        return t;
    }

    private View foot() {
        LinearLayout f = ui.column();
        View line = new View(this);
        line.setBackgroundColor(ui.colour("line"));
        f.addView(line, new LinearLayout.LayoutParams(FILL, Math.max(1, ui.dp(1))));
        LinearLayout row = ui.line();
        row.setPadding(ui.dp(16), ui.dp(8), ui.dp(16), ui.dp(8));
        news = ui.words("", 13, "quiet");
        news.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        if (wide) row.addView(news, new LinearLayout.LayoutParams(0, WRAP, 1)); else { news.setPadding(ui.dp(16), ui.dp(8), ui.dp(16), 0); f.addView(news); }
        reset = ui.button("Reset\u2026", false, new View.OnClickListener() { @Override public void onClick(View v) { reset(); } });
        TextView cancel = ui.button("Cancel", false, new View.OnClickListener() { @Override public void onClick(View v) { cancel(); } });
        apply = ui.button("Apply", true, new View.OnClickListener() { @Override public void onClick(View v) { applyNow(); } });
        for (TextView b : new TextView[]{reset, cancel, apply}) {
            LinearLayout.LayoutParams p = wide ? new LinearLayout.LayoutParams(ui.dp(112), WRAP) : new LinearLayout.LayoutParams(0, WRAP, 1);
            p.leftMargin = b == reset && !wide ? 0 : ui.dp(10);
            row.addView(b, p);
        }
        f.addView(row);
        return f;
    }

    // ---- trying out, applying, going back ----

    boolean untouched() { return draft.sameAs(memory); }

    /** Something in the draft changed. */
    private void tried() {
        if (sure) { sure = false; reset.setText("Reset\u2026"); }
        preview();
        tell(null);
    }

    private void tell(String text) {
        boolean same = untouched();
        apply.setEnabled(!same);
        apply.setAlpha(same ? .45f : 1);
        news.setText(text != null ? text : same ? "The widget uses these settings." : "Not on the widget yet. Apply keeps it, Cancel leaves everything as it was.");
    }

    boolean applyNow() {
        boolean listening = draft.listen() != memory.listen();
        if (!memory.take(draft)) { tell("Couldn't save, so nothing has changed."); return false; }
        draft = memory.trial();
        if (listening) Keeper.follow(this);
        redraw();
        fill();
        preview();
        tell("Applied. The widget uses these settings now.");
        return true;
    }

    private void cancel() {
        if (untouched()) { finish(); return; }
        draft = memory.trial();
        brought = null;
        fill();
        preview();
        tell("Cancelled. The widget was not changed.");
    }

    private void reset() {
        if (!sure) { sure = true; reset.setText("Sure?"); news.setText("Tap again for the usual settings. Names, pictures and the mouse stay."); return; }
        draft.reset();
        fill();
        tried();
    }

    // ---- the preview ----

    private void chooseScene() {
        new AlertDialog.Builder(this).setTitle("What the preview shows").setSingleChoiceItems(SCENES, scene, new DialogInterface.OnClickListener() {
            @Override public void onClick(DialogInterface d, int i) { scene = i; preview(); d.dismiss(); }
        }).show();
    }

    private void preview() {
        which.setText("Preview: " + SCENES[scene] + "  \u25BE");
        which.setContentDescription("The preview shows: " + SCENES[scene] + ". Tap to change it. The percentage is a sample");
        stage.post(new Runnable() { @Override public void run() { if (!isDestroyed()) stage.show(draft, phone, scene, sample); } });
    }

    // ---- the pages ----

    private void open(int to) {
        page = to;
        title.setText(TITLES[to]);
        hint.setText(HINTS[to]);
        for (int i = 0; i < nav.length; i++) {
            nav[i].setBackground(ui.touch(ui.box(i == to ? "accent" : "back", 14)));
            nav[i].setTextColor(ui.colour(i == to ? "on" : "ink"));
            nav[i].setSelected(i == to);
        }
        final View chosen = nav[to];
        chosen.post(new Runnable() { @Override public void run() { chosen.requestRectangleOnScreen(new android.graphics.Rect(0, 0, chosen.getWidth(), chosen.getHeight()), true); } });
        if (to != PROFILES) brought = null;
        fill();
        scroll.scrollTo(0, 0);
        tell(null);
        preview();
    }

    private void fill() {
        body.removeAllViews();
        report = diary = null;
        if (page == APPEARANCE) appearance();
        else if (page == DEVICES) devices();
        else if (page == BEHAVIOUR) behaviour();
        else if (page == BATTERY) battery();
        else profiles();
    }

    private void appearance() {
        body.addView(ui.strong("Theme", 16, "ink"));
        int each = screenDp() >= 640 ? 3 : 2;
        LinearLayout row = null;
        int[] order = {1, 2, 3, 4, 0, 5};
        for (int i = 0; i < order.length; i++) {
            final int skin = order[i];
            if (i % each == 0) { row = ui.line(); ui.add(body, row, i == 0 ? 8 : 12); }
            LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(0, ui.dp(116), 1);
            if (i % each > 0) p.leftMargin = ui.dp(12);
            row.addView(ui.theme(draft, skin, draft.skin() == skin, new View.OnClickListener() { @Override public void onClick(View v) { chooseTheme(skin); } }), p);
        }
        group("Display");
        choose("Colours", new String[]{"Original", "System", "Light", "Dark"}, new int[]{Memory.ORIGINAL, Memory.SYSTEM, Memory.LIGHT, Memory.DARK}, "theme");
        choose("Card", new String[]{"Solid", "85%", "70%"}, new int[]{100, 85, 70}, "solid");
        if (phone) {
            choose("Largest layout", new String[]{"Mini", "Compact", "Expanded"}, new int[]{0, 1, 2}, "phone");
            card.addView(ui.words("The widget still gives way when you make it smaller on the Home screen.", 13, "quiet"));
        } else choose("Space above and below", new String[]{"None", "Small", "Normal", "Large"}, new int[]{0, 10, SwitchWidget.GAP, 30}, "gap");
        flip("Show the mouse picture", "picture");
        flip("Show the battery", "battery");
    }

    /** A new theme starts in the colours it was drawn in. Studio starts as Android is set. */
    void chooseTheme(int skin) {
        if (draft.skin() == skin) return;
        draft.choose("skin", skin);
        draft.choose("theme", skin == 0 ? Memory.SYSTEM : Memory.ORIGINAL);
        fill();
        tried();
    }

    private void devices() {
        if (oldApp()) {
            group("The first app is still here");
            card.addView(ui.words("Open the old Mouse Switcher and turn \"Listening for the mouse\" off, so only one app listens. Keep it until you like this one, then uninstall it.", 15, "ink"));
        }
        group(memory.known() ? "The mouse" : "Set up");
        ui.add(card, ui.button("Check the mouse (doesn't switch it)", !memory.known(), new View.OnClickListener() { @Override public void onClick(View v) { check(); } }), 0);
        report = ui.words(said, 15, "ink");
        report.setTextIsSelectable(true);
        ui.add(card, report, 12);
        LinearLayout two = ui.line();
        two.addView(ui.button("Add the widget", false, new View.OnClickListener() { @Override public void onClick(View v) { addWidget(); } }), new LinearLayout.LayoutParams(0, WRAP, 1));
        LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(0, WRAP, 1);
        p.leftMargin = ui.dp(10);
        two.addView(ui.button("Copy the report", false, new View.OnClickListener() {
            @Override public void onClick(View v) {
                ((ClipboardManager) getSystemService(Context.CLIPBOARD_SERVICE)).setPrimaryClip(ClipData.newPlainText("Mouse check", said + "\n\nWhat happened lately:\n" + Diary.read(MainActivity.this)));
                Toast.makeText(MainActivity.this, "Copied. It holds your device names.", Toast.LENGTH_LONG).show();
            }
        }), p);
        ui.add(card, two, 12);
        if (!memory.known()) return;
        for (int i = 0; i < Mouse.SLOTS; i++) if (memory.shown(i)) channel(i);
        ui.add(body, ui.words("Leave a name empty to use the one stored in the mouse. Names never change the pairing.", 13, "quiet"), 12);
    }

    private void channel(final int slot) {
        group("Channel " + (slot + 1) + (slot == memory.thisSlot() ? ", this device" : ""));
        final EditText e = new EditText(this);
        e.setText(draft.ownName(slot));
        e.setHint(memory.storedName(slot));
        e.setHintTextColor(ui.colour("quiet"));
        e.setSingleLine(true);
        e.setFilters(new InputFilter[]{new InputFilter.LengthFilter(40)});
        e.setInputType(InputType.TYPE_CLASS_TEXT | InputType.TYPE_TEXT_FLAG_CAP_WORDS);
        e.setTextSize(17);
        e.setTextColor(ui.colour("ink"));
        e.setBackground(ui.box("second", 14));
        e.setPadding(ui.dp(14), ui.dp(12), ui.dp(14), ui.dp(12));
        e.setMinHeight(ui.dp(48));
        e.setContentDescription("Name for channel " + (slot + 1));
        final LinearLayout icons = ui.line();
        e.addTextChangedListener(new TextWatcher() {
            @Override public void beforeTextChanged(CharSequence s, int a, int b, int c) { }
            @Override public void onTextChanged(CharSequence s, int a, int b, int c) { }
            @Override public void afterTextChanged(Editable s) {
                if (s.toString().trim().equals(draft.ownName(slot))) return;
                draft.rename(slot, s.toString());
                icons(icons, slot);                         // a guessed picture follows the name
                tried();
            }
        });
        icons(icons, slot);
        if (screenDp() >= 560) {
            LinearLayout row = ui.line();
            row.addView(e, new LinearLayout.LayoutParams(0, WRAP, 1));
            LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(WRAP, WRAP);
            p.leftMargin = ui.dp(12);
            row.addView(icons, p);
            card.addView(row);
        } else { ui.add(card, e, 0); ui.add(card, icons, 10); }
    }

    private void icons(final LinearLayout row, final int slot) {
        row.removeAllViews();
        for (int k : new int[]{Memory.MONITOR, Memory.LAPTOP, Memory.PHONE, Memory.TABLET, Memory.USB}) {
            final int icon = k;
            boolean on = draft.icon(slot) == icon;
            ImageView v = new ImageView(this);
            v.setPadding(ui.dp(11), ui.dp(11), ui.dp(11), ui.dp(11));
            v.setBackground(ui.touch(ui.box(on ? "accent" : "second", 14)));
            v.setImageTintList(ColorStateList.valueOf(ui.colour(on ? "on" : "ink")));
            v.setImageResource(SwitchWidget.res(this, "drawable", SwitchWidget.ICONS[icon]));
            v.setContentDescription("Picture for channel " + (slot + 1) + ": " + Profile.picture(icon));
            v.setSelected(on);
            v.setOnClickListener(new View.OnClickListener() { @Override public void onClick(View w) { draft.icon(slot, icon); icons(row, slot); tried(); } });
            LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(ui.dp(48), ui.dp(48));
            if (row.getChildCount() > 0) p.leftMargin = ui.dp(6);
            row.addView(v, p);
        }
    }

    private void behaviour() {
        group("Listening for the mouse");
        Switch s = ui.toggle("Listen while the screen is on", draft.listen());
        s.setOnCheckedChangeListener(new CompoundButton.OnCheckedChangeListener() { @Override public void onCheckedChanged(CompoundButton b, boolean on) { draft.listen(on); tried(); } });
        card.addView(s);
        ui.add(card, ui.words("Lets this device answer at once when another one sends the mouse. Android shows a small notification for it.", 13, "quiet"), 4);
        group("Size and place");
        card.addView(ui.words("Touch and hold the widget, then pull its edges. It rearranges itself to fit. Animations and the turning ring follow Android's own setting.", 15, "ink"));
        group("What happened lately");
        diary = ui.words("", 13, "quiet");
        diary.setTextIsSelectable(true);
        card.addView(diary);
        refresh();
    }

    private void battery() {
        group("Reading");
        choose("Read it again", new String[]{"Off", "On arrival", "15 min", "30 min", "60 min"}, Memory.REFRESH, "refresh");
        ui.add(card, ui.words("Read when the mouse arrives, then at this interval while the screen is on. If this device ever has trouble picking the mouse up, try Off first.", 13, "quiet"), 6);
        flip("Show the battery", "battery");
        group("Messages");
        flip("Tell me at 20%", "low");
        flip("Tell me at 10%", "critical");
        flip("Tell me when it is full", "full");
        group("Sample for the preview");
        final TextView now = ui.words(sample + "%", 15, "ink");
        SeekBar b = new SeekBar(this);
        b.setMax(100);
        b.setProgress(sample);
        b.setMinimumHeight(ui.dp(48));
        b.setContentDescription("Sample percentage for the preview");
        b.setOnSeekBarChangeListener(new SeekBar.OnSeekBarChangeListener() {
            @Override public void onProgressChanged(SeekBar s, int v, boolean user) { sample = v; now.setText(v + "%"); preview(); }
            @Override public void onStartTrackingTouch(SeekBar s) { }
            @Override public void onStopTrackingTouch(SeekBar s) { }
        });
        LinearLayout row = ui.line();
        row.addView(b, new LinearLayout.LayoutParams(0, WRAP, 1));
        row.addView(now, new LinearLayout.LayoutParams(ui.dp(48), WRAP));
        card.addView(row);
        card.addView(ui.words("Only for looking at the colours. It never reaches the widget.", 13, "quiet"));
    }

    // ---- profiles ----

    private void profiles() {
        if (brought != null) { summary(); return; }
        group("Export");
        card.addView(ui.words("One file for all six kinds of device. It holds your device names, so keep it to yourself.", 15, "ink"));
        ui.add(card, ui.button("Export\u2026", false, new View.OnClickListener() { @Override public void onClick(View v) { pick(true); } }), 12);
        group("Import");
        card.addView(ui.words("Checks the file and shows what would change. Nothing changes until you apply it.", 15, "ink"));
        ui.add(card, ui.button("Import\u2026", false, new View.OnClickListener() { @Override public void onClick(View v) { pick(false); } }), 12);
        if (memory.hasBeforeImport()) {
            group("Before the last import");
            card.addView(ui.words("Puts the settings you had back into the preview.", 15, "ink"));
            ui.add(card, ui.button("Bring back", false, new View.OnClickListener() { @Override public void onClick(View v) { draft.takeBeforeImport(); fill(); tried(); } }), 12);
        }
        ui.add(body, ui.words("Exports leave out the battery reading, the mouse's own details and what happened lately.", 13, "quiet"), 12);
    }

    private void summary() {
        Memory all = draft.trial();
        brought.takeAll(all, phone, withListening);
        List<String> changes = Profile.differences(draft, all);
        group("From the file");
        Memory look = draft.trial();
        brought.takeTheme(look);
        card.addView(ui.words("Theme in the file: " + SwitchWidget.SKIN_NAMES[look.skin()] + ", " + Profile.colours(look) + ".", 15, "ink"));
        ui.add(card, ui.words(changes.isEmpty() ? "Everything in it is already as you have it." : "Taking everything would change:\n\u2022 " + TextUtils.join("\n\u2022 ", changes), 15, "ink"), 8);
        if (brought.listen != draft.listen()) {
            Switch s = ui.toggle("Also turn listening " + (brought.listen ? "on" : "off"), withListening);
            s.setOnCheckedChangeListener(new CompoundButton.OnCheckedChangeListener() { @Override public void onCheckedChanged(CompoundButton b, boolean on) { withListening = on; fill(); } });
            card.addView(s);
        }
        ui.add(body, ui.button("Take everything", true, new View.OnClickListener() { @Override public void onClick(View v) { bring(true); } }), 14);
        ui.add(body, ui.button("Only the theme", false, new View.OnClickListener() { @Override public void onClick(View v) { bring(false); } }), 10);
        ui.add(body, ui.button("Leave it", false, new View.OnClickListener() { @Override public void onClick(View v) { brought = null; fill(); tell(null); } }), 10);
    }

    /** Into the preview, not yet onto the widget. */
    void bring(boolean everything) {
        memory.keepBeforeImport();
        if (everything) brought.takeAll(draft, phone, withListening); else brought.takeTheme(draft);
        brought = null;
        fill();
        tried();
        if (!untouched()) tell("In the preview now. Apply puts it on the widget, Cancel leaves the widget as it was.");
    }

    private void pick(boolean save) {
        Intent i = new Intent(save ? Intent.ACTION_CREATE_DOCUMENT : Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType(save ? "application/json" : "*/*");
        if (save) i.putExtra(Intent.EXTRA_TITLE, "MX-Bridge-profiles.json");
        try { startActivityForResult(i, save ? SAVE_FILE : OPEN_FILE); }
        catch (RuntimeException e) { tell("This device has no app to pick a file with."); }
    }

    @Override protected void onActivityResult(int code, int result, Intent i) {
        Uri at = result == RESULT_OK && i != null ? i.getData() : null;
        if (at == null) return;
        if (code == SAVE_FILE) {
            try (OutputStream o = getContentResolver().openOutputStream(at, "wt")) { o.write(Profile.export(memory, phone).getBytes(Charset.forName("UTF-8"))); tell("Exported. The file holds what the widget uses now."); }
            catch (IOException | RuntimeException e) { tell("Couldn't write the file."); }
        } else if (code == OPEN_FILE) {
            try (InputStream in = getContentResolver().openInputStream(at)) { take(text(in)); }
            catch (Profile.Refused e) { tell(e.getMessage() + " Nothing has changed."); }
            catch (CharacterCodingException e) { tell("Choose a valid JSON file. Nothing has changed."); }
            catch (IOException | RuntimeException e) { tell("Couldn't read the file. Nothing has changed."); }
        }
    }

    /** Checks a file's text and shows what it would change. */
    void take(String text) throws Profile.Refused {
        brought = Profile.read(text).get(phone ? "androidPhone" : "androidTablet");
        withListening = false;
        open(PROFILES);
    }

    private static String text(InputStream in) throws IOException, Profile.Refused {
        ByteArrayOutputStream all = new ByteArrayOutputStream();
        byte[] b = new byte[8192];
        for (int n; (n = in.read(b)) > 0; ) {
            all.write(b, 0, n);
            if (all.size() > 4 * Profile.LARGEST) throw new Profile.Refused("This file is too large for a profile export.");
        }
        return Charset.forName("UTF-8").newDecoder().decode(ByteBuffer.wrap(all.toByteArray())).toString();
    }

    // ---- what it does ----

    private void redraw() { SwitchWidget.show(this, null, SwitchWidget.NONE); }

    private void refresh() {
        int p = memory.percent();
        power.setText(p < 0 ? "Battery not read yet" : memory.stale() ? "Battery " + p + "%, older"
                : "Battery " + p + "%" + (memory.power() == Mouse.Power.CHARGING ? ", charging" : memory.power() == Mouse.Power.FULL ? ", full" : ""));
        if (diary == null) return;
        String d = Diary.read(this);
        String[] last = d.split("\n");
        diary.setText(d.length() == 0 ? "Nothing yet." : TextUtils.join("\n", java.util.Arrays.copyOfRange(last, Math.max(0, last.length - 8), last.length)));
    }

    private void readBattery() {
        final Context app = getApplicationContext();
        work(new Runnable() { @Override public void run() { Battery.read(app); } }, new Runnable() { @Override public void run() { refresh(); } });
    }

    private void check() {
        if (!Link.allowed(this)) { requestPermissions(new String[]{"android.permission.BLUETOOTH_CONNECT", "android.permission.POST_NOTIFICATIONS"}, 1); return; }
        say("Reading the mouse. Keep moving it a little\u2026");
        final Context app = getApplicationContext();
        final Job.Report[] r = new Job.Report[1];
        work(new Runnable() { @Override public void run() { r[0] = Job.read(app); } }, new Runnable() {
            @Override public void run() {
                said = r[0].text;
                if (page == DEVICES) fill();
                redraw();
                refresh();
                preview();
            }
        });
    }

    private void say(String s) { if (report != null) report.setText(s); }

    /** `job` off the main thread, then `after` on it. */
    private void work(final Runnable job, final Runnable after) {
        new Thread(new Runnable() {
            @Override public void run() {
                job.run();
                runOnUiThread(new Runnable() { @Override public void run() { if (!isDestroyed()) after.run(); } });
            }
        }).start();
    }

    @Override public void onRequestPermissionsResult(int code, String[] what, int[] given) {
        if (given.length > 0 && given[0] == PackageManager.PERMISSION_GRANTED) { Keeper.start(this); check(); }
        else say("The app needs the \"Nearby devices\" permission to talk to the mouse. Tap again to allow it, or turn it on in the app's settings.");
    }

    private void addWidget() {
        // Android 8 and later. Called by name because this is built against an older Android library.
        try {
            Object ok = AppWidgetManager.class.getMethod("requestPinAppWidget", ComponentName.class, Bundle.class, PendingIntent.class)
                    .invoke(AppWidgetManager.getInstance(this), new ComponentName(this, SwitchWidget.class), null, null);
            if (Boolean.TRUE.equals(ok)) return;
        } catch (ReflectiveOperationException e) { /* told below */ }
        Toast.makeText(this, "Touch and hold the Home screen, tap Widgets, and pick MX Bridge.", Toast.LENGTH_LONG).show();
    }

    private boolean oldApp() {
        if (getPackageName().equals(OLD_APP)) return false;
        try { getPackageManager().getPackageInfo(OLD_APP, 0); return true; } catch (PackageManager.NameNotFoundException e) { return false; }
    }

    private String version() { try { return getPackageManager().getPackageInfo(getPackageName(), 0).versionName; } catch (PackageManager.NameNotFoundException e) { return ""; } }

    // ---- the parts ----

    /** How wide a page is, in dp. */
    private int screenDp() { return getResources().getConfiguration().screenWidthDp - (wide ? 264 : 32); }

    /** Starts the next group. */
    private void group(String name) {
        ui.add(body, ui.strong(name, 16, "ink"), body.getChildCount() == 0 ? 0 : 22);
        card = ui.card();
        ui.add(body, card, 8);
    }

    private void flip(String s, final String key) {
        Switch w = ui.toggle(s, draft.on(key, Memory.usual(key) == 1));
        w.setOnCheckedChangeListener(new CompoundButton.OnCheckedChangeListener() { @Override public void onCheckedChanged(CompoundButton b, boolean on) { draft.choose(key, on ? 1 : 0); tried(); } });
        card.addView(w, new LinearLayout.LayoutParams(FILL, WRAP));
    }

    /** One of a few, side by side. */
    private void choose(String name, String[] what, int[] values, final String key) {
        ui.add(card, ui.words(name, 16, "ink"), card.getChildCount() == 0 ? 0 : 12);
        ui.add(card, ui.choice(name, what, values, key.equals("theme") ? draft.theme() : key.equals("skin") ? draft.skin() : draft.choice(key, Memory.usual(key)), screenDp() < 480, new Parts.Picked() {
            @Override public void picked(int v) { draft.choose(key, v); tried(); }
        }), 6);
    }
}
