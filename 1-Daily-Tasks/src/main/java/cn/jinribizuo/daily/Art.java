package cn.jinribizuo.daily;

import android.content.Context;
import android.graphics.*;
import android.view.View;

final class Art extends View {
    static final int CLOCK = 0, TUNE = 1, BOX = 2, CHECK = 3, EDIT = 4, TIMER = 5;
    final Paint p = new Paint(Paint.ANTI_ALIAS_FLAG);
    final int kind;
    final int ink = 0xff28254d, gold = 0xffffcd58, lilac = 0xffc4bcff, white = Color.WHITE;

    Art(Context c, int k) {
        super(c);
        kind = k;
        p.setStrokeCap(Paint.Cap.ROUND);
        p.setStrokeJoin(Paint.Join.ROUND);
    }

    void pen(int color, float width) {
        p.setColor(color);
        p.setStrokeWidth(width);
        p.setStyle(width > 0 ? Paint.Style.STROKE : Paint.Style.FILL);
    }

    void line(Canvas c, float x, float y, float a, float b) {
        c.drawLine(x, y, a, b, p);
    }

    void sparkle(Canvas c, int x, int y, int s) {
        pen(gold, 0);
        Path a = new Path();
        a.moveTo(x, y - s);
        a.quadTo(x + 1, y - 1, x + s, y);
        a.quadTo(x + 1, y + 1, x, y + s);
        a.quadTo(x - 1, y + 1, x - s, y);
        a.quadTo(x - 1, y - 1, x, y - s);
        c.drawPath(a, p);
    }

    void bell(Canvas c, int sign) {
        c.save();
        c.scale(sign, 1);
        c.translate(26, -31);
        c.rotate(35);
        pen(ink, 4);
        line(c, 0, -12, 0, 14);
        RectF arc = new RectF(-17, -12, 17, 13);
        pen(gold, 0);
        c.drawArc(arc, 180, 180, true, p);
        pen(ink, 3);
        c.drawArc(arc, 180, 180, true, p);
        c.restore();
    }

    @Override
    protected void onDraw(Canvas c) {
        c.translate(getWidth() / 2f, getHeight() / 2f);
        float s = Math.min(getWidth(), getHeight()) / (kind == CLOCK ? 132f : 48f);
        c.scale(s, s);
        switch (kind) {
            case TUNE:
                pen(ink, 2.2f);
                for (int y = -8; y <= 8; y += 8) {
                    line(c, -10, y, 10, y);
                    int x = y == 0 ? 5 : -4;
                    pen(white, 0);
                    c.drawCircle(x, y, 2.8f, p);
                    pen(ink, 2.2f);
                    c.drawCircle(x, y, 2.8f, p);
                }
                break;
            case BOX:
            case CHECK:
                pen(kind == CHECK ? 0xff5146d8 : 0xffaaa9c6, kind == CHECK ? 0 : 2);
                c.drawRoundRect(-12, -12, 12, 12, 8, 8, p);
                if (kind == CHECK) {
                    pen(white, 2.5f);
                    line(c, -6, 0, -2, 4);
                    line(c, -2, 4, 6, -5);
                }
                break;
            case EDIT:
                pen(0xff85849f, 0);
                for (int x = -7; x <= 7; x += 7) c.drawCircle(x, 0, 2, p);
                break;
            case TIMER:
                pen(0xff6257db, 4);
                c.drawCircle(0, 0, 18, p);
                line(c, 0, -9, 0, 0);
                line(c, 0, 0, 7, 4);
                break;
            default:
                pen(0x28302a86, 0);
                c.drawOval(-37, 49, 39, 57, p);
                sparkle(c, -51, -22, 8);
                sparkle(c, 50, 18, 7);
                sparkle(c, 37, -47, 5);
                c.translate(0, 2);
                c.rotate(10);
                pen(lilac, 3);
                line(c, -50, -35, -57, -41);
                line(c, 45, -33, 51, -39);
                line(c, 49, -26, 57, -28);
                pen(ink, 6);
                line(c, -17, 27, -27, 44);
                line(c, 17, 27, 30, 40);
                bell(c, -1);
                bell(c, 1);
                pen(0xffffa348, 0);
                c.drawCircle(0, 2, 37, p);
                pen(ink, 3);
                c.drawCircle(0, 2, 37, p);
                pen(gold, 0);
                c.drawCircle(0, -1, 35, p);
                pen(0xfffff9e8, 0);
                c.drawCircle(0, 0, 29, p);
                pen(ink, 2.5f);
                c.drawCircle(0, 0, 29, p);
                pen(ink, 4);
                line(c, -10, -4, -10, 1);
                line(c, 10, -4, 10, 1);
                pen(0xffff927b, 0);
                c.drawOval(-21, 3, -12, 8, p);
                c.drawOval(12, 3, 21, 8, p);
                pen(ink, 2.6f);
                c.drawArc(-6, 2, 6, 13, 12, 156, false, p);
                pen(ink, 2);
                line(c, 0, -24, 0, -20);
                line(c, -24, 0, -21, 0);
                line(c, 24, 0, 21, 0);
                line(c, 0, 24, 0, 21);
        }
    }
}
