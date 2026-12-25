package com.soundbuff.android;

import android.content.Context;
import android.content.res.ColorStateList;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.RippleDrawable;
import android.view.Gravity;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.TextView;
import android.widget.SeekBar;

final class Ui {
    static final int MINT = Color.rgb(128,233,204);
    static final int INK = Color.rgb(243,246,253);
    static final int SUB = Color.rgb(177,192,213);
    static final int BG = Color.rgb(16,20,29);
    static final int CARD = Color.rgb(27,34,48);
    static final int BUTTON = Color.rgb(42,52,70);
    static final int RED = Color.rgb(255,116,126);
    final Context c;
    Ui(Context context) { c = context; }
    int dp(float v) { return Math.round(v*c.getResources().getDisplayMetrics().density); }

    GradientDrawable shape(int color, int radius) {
        GradientDrawable d = new GradientDrawable();
        d.setColor(color);
        d.setCornerRadius(dp(radius));
        return d;
    }
    TextView text(String value, int size, int color) {
        TextView t = new TextView(c);
        t.setText(value);
        t.setTextSize(size);
        t.setTextColor(color);
        t.setGravity(Gravity.CENTER_VERTICAL);
        return t;
    }
    TextView title(String value, int size) {
        TextView t = text(value, size, INK);
        t.setTypeface(Typeface.DEFAULT, Typeface.BOLD);
        return t;
    }
    LinearLayout column() {
        LinearLayout l = new LinearLayout(c);
        l.setOrientation(LinearLayout.VERTICAL);
        return l;
    }
    LinearLayout row() {
        LinearLayout l = new LinearLayout(c);
        l.setOrientation(LinearLayout.HORIZONTAL);
        l.setGravity(Gravity.CENTER_VERTICAL);
        return l;
    }
    void add(LinearLayout parent, android.view.View child) {
        parent.addView(child, new LinearLayout.LayoutParams(-1, -2));
    }
    void spacer(LinearLayout parent, int height) {
        parent.addView(new android.view.View(c), new LinearLayout.LayoutParams(1,dp(height)));
    }
    LinearLayout card(LinearLayout parent) {
        LinearLayout l = column();
        l.setPadding(dp(16),dp(15),dp(16),dp(15));
        l.setBackground(shape(CARD, 18));
        LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(-1,-2);
        p.bottomMargin = dp(12);
        parent.addView(l,p);
        return l;
    }
    Button button(String label, boolean accent, Runnable click) {
        Button b = new Button(c);
        b.setText(label);
        b.setTextSize(13);
        b.setTextColor(accent ? BG : INK);
        b.setAllCaps(false);
        b.setMinHeight(dp(44));
        b.setMinimumHeight(dp(44));
        b.setPadding(dp(10),0,dp(10),0);
        b.setBackground(new RippleDrawable(ColorStateList.valueOf(0x22ffffff),
                shape(accent ? MINT : BUTTON, 12), null));
        b.setOnClickListener(v -> click.run());
        return b;
    }
    void equal(LinearLayout parent, android.view.View child) {
        LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(0,-2,1);
        p.setMargins(dp(3),0,dp(3),0);
        parent.addView(child,p);
    }
    SeekBar seek(int max) {
        SeekBar b = new SeekBar(c);
        b.setMax(max);
        b.setProgressTintList(ColorStateList.valueOf(MINT));
        b.setThumbTintList(ColorStateList.valueOf(MINT));
        b.setProgressBackgroundTintList(ColorStateList.valueOf(0xff425069));
        b.setPadding(dp(8),dp(10),dp(8),dp(10));
        return b;
    }
}
