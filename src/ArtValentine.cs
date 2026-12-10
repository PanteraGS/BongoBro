using System.Drawing;
using System.Drawing.Drawing2D;

namespace BongoBro
{
    // Valentine event art: drifting hearts, event items and props.
    public static partial class Art
    {
        // a soft pink glow behind the character and a heart garland above
        static void LoveBack(Graphics g, float t)
        {
            Glow(g, 180, 200, 200, 170, Color.FromArgb(255, 110, 170), 46);
            using (Pen w = P(Color.FromArgb(170, 60, 90), 1.6f))
            {
                PointF[] pts = new PointF[9];
                for (int i = 0; i < pts.Length; i++)
                    pts[i] = new PointF(6 + i * 43.5f, 18 + (i % 2 == 0 ? 0 : 14) + Sin(t * 1.2f + i) * 1.5f);
                g.DrawCurve(w, pts, 0.6f);
                foreach (PointF pt in pts)
                    using (GraphicsPath h = HeartPath(pt.X, pt.Y + 9, 5))
                    {
                        Grad(g, h, Color.FromArgb(255, 150, 185), Color.FromArgb(220, 50, 100));
                        Stroke(g, Color.FromArgb(140, 20, 60), 1f, h);
                    }
            }
        }

        // hearts drifting down instead of snow
        static void HeartFall(Graphics g, float t)
        {
            for (int i = 0; i < 22; i++)
            {
                float speed = 0.05f + (i % 5) * 0.011f;
                float ph = (t * speed + i * 0.171f) % 1f;
                float x = (i * 53 + 29) % 360 + Sin(t * 0.9f + i) * 12;
                float y = -12 + ph * 380;
                float r = 2.2f + (i % 3) * 1.1f;
                int a = (int)(200 * System.Math.Min(1f, (1 - ph) * 4));
                using (GraphicsPath h = HeartPath(x, y, r))
                    Fill(g, A(a, i % 4 == 0 ? Color.FromArgb(255, 120, 160) : Color.FromArgb(255, 190, 210)), h);
            }
        }

        static GraphicsPath HeartPath(float x, float y, float s)
        {
            GraphicsPath h = new GraphicsPath();
            h.AddBezier(x - s, y - s * 0.4f, x - s, y - s, x, y - s * 1.3f, x, y - s * 0.55f);
            h.AddBezier(x, y - s * 0.55f, x, y - s * 1.3f, x + s, y - s, x + s, y - s * 0.4f);
            h.AddBezier(x + s, y - s * 0.4f, x + s, y + s * 0.4f, x, y + s, x, y + s);
            h.AddBezier(x, y + s, x - s, y + s * 0.4f, x - s, y - s * 0.4f, x - s, y - s * 0.4f);
            h.CloseFigure();
            return h;
        }

        // pink halo made of tiny hearts
        static void LoveHalo(Graphics g, float t)
        {
            Glow(g, 180, 34, 40, 12, Color.FromArgb(255, 130, 170), 130);
            using (Pen ring = P(Color.FromArgb(255, 210, 120), 3f))
                g.DrawEllipse(ring, 148, 26, 64, 18);
            for (int i = 0; i < 5; i++)
            {
                double a = t * 0.8 + i * System.Math.PI * 2 / 5;
                float x = 180 + (float)System.Math.Cos(a) * 34, y = 35 + (float)System.Math.Sin(a) * 9;
                using (GraphicsPath h = HeartPath(x, y, 3.4f))
                    Fill(g, Color.FromArgb(255, 120, 160), h);
            }
        }

        // a golden crown topped with a big ruby heart
        static void LoveCrown(Graphics g, float t)
        {
            Crown(g);
            using (GraphicsPath h = HeartPath(180, 44 + Sin(t * 2.4f) * 2, 13))
            {
                Grad(g, h, Color.FromArgb(255, 140, 175), Color.FromArgb(200, 30, 80));
                Stroke(g, Color.FromArgb(120, 10, 44), 1.6f, h);
            }
            Sparkle(g, 180, 36, 2.4f + Sin(t * 3) * 1f, Color.FromArgb(255, 240, 250));
        }

        // round glasses with a small rose on the right rim
        static void LoveGlasses(Graphics g)
        {
            GlRound(g);
            using (GraphicsPath h = HeartPath(226, 108, 8))
            {
                Grad(g, h, Color.FromArgb(255, 120, 150), Color.FromArgb(190, 30, 70));
                Stroke(g, Color.FromArgb(120, 12, 40), 1.2f, h);
            }
            using (Pen stem = P(Color.FromArgb(60, 140, 60), 1.6f)) g.DrawLine(stem, 226, 116, 222, 128);
        }

        // two blush hearts on the cheeks
        static void LoveCheeks(Graphics g)
        {
            Glow(g, 128, 158, 10, 7, Color.FromArgb(255, 120, 150), 150);
            Glow(g, 232, 158, 10, 7, Color.FromArgb(255, 120, 150), 150);
            foreach (float x in new float[] { 128, 232 })
                using (GraphicsPath h = HeartPath(x, 156, 6))
                {
                    Grad(g, h, Color.FromArgb(255, 130, 165), Color.FromArgb(215, 45, 95));
                    Stroke(g, Color.FromArgb(150, 25, 60), 1f, h);
                }
        }

        // glossy red lips over the mouth
        static void LoveLips(Graphics g)
        {
            using (GraphicsPath l = new GraphicsPath())
            {
                l.AddBezier(166, 190, 172, 186, 176, 187, 180, 190);
                l.AddBezier(180, 190, 184, 187, 188, 186, 194, 190);
                l.AddBezier(194, 190, 190, 199, 180, 201, 166, 190);
                l.CloseFigure();
                Grad(g, l, Color.FromArgb(255, 90, 120), Color.FromArgb(190, 20, 60));
                Stroke(g, Color.FromArgb(120, 10, 36), 1.4f, l);
            }
            Line(g, Color.FromArgb(120, 10, 36), 1.2f, 168, 191, 192, 191);
            FillEl(g, A(200, Color.White), 172, 189, 8, 3);
        }

        // white gloves with a red heart on the back
        static void LoveGloves(Graphics g, float tx)
        {
            Color d = Color.FromArgb(150, 120, 140);
            using (LinearGradientBrush b = VBrush(Color.White, Color.FromArgb(235, 200, 215))) HandShape(g, tx, b, d, 2.2f);
            FingerLines(g, d, 1.4f);
            using (GraphicsPath h = HeartPath(0, -2, 7))
            {
                Grad(g, h, Color.FromArgb(255, 110, 145), Color.FromArgb(200, 30, 75));
                Stroke(g, Color.FromArgb(140, 15, 45), 1.4f, h);
            }
            Cuff(g, Color.FromArgb(255, 130, 165), Color.FromArgb(200, 40, 90), 10);
        }

        // a chubby cupid with little wings and a bow
        static void Cupid(Graphics g, float t, bool sleep)
        {
            Color skin = Color.FromArgb(255, 224, 190);
            float flap = sleep ? 0 : Sin(t * 6) * 6;
            using (GraphicsPath wl = new GraphicsPath())
            {
                wl.AddBezier(-10, -30, -30 - flap, -40, -36 - flap, -22, -12, -16);
                wl.AddBezier(-12, -16, -18, -24, -16, -28, -10, -30);
                Grad(g, wl, Color.White, Color.FromArgb(210, 215, 225));
                Stroke(g, PetInk, 1.5f, wl);
            }
            using (GraphicsPath wr = new GraphicsPath())
            {
                wr.AddBezier(10, -30, 30 + flap, -40, 36 + flap, -22, 12, -16);
                wr.AddBezier(12, -16, 18, -24, 16, -28, 10, -30);
                Grad(g, wr, Color.White, Color.FromArgb(210, 215, 225));
                Stroke(g, PetInk, 1.5f, wr);
            }
            using (GraphicsPath body = new GraphicsPath())
            {
                body.AddEllipse(-16, -44, 32, 38);
                Grad(g, body, Mix(skin, Color.White, 0.25f), Mix(skin, Color.FromArgb(230, 150, 120), 0.4f));
                Stroke(g, PetInk, 1.8f, body);
            }
            // cloth wrap
            using (GraphicsPath wrap = new GraphicsPath())
            {
                wrap.AddBezier(-15, -16, 0, -8, 0, -8, 15, -16);
                wrap.AddLine(15, -16, 12, -6);
                wrap.AddBezier(12, -6, 0, -2, 0, -2, -12, -6);
                wrap.CloseFigure();
                Grad(g, wrap, Color.White, Color.FromArgb(220, 222, 230));
                Stroke(g, PetInk, 1.2f, wrap);
            }
            // golden curls
            using (SolidBrush hair = new SolidBrush(Color.FromArgb(255, 200, 90)))
            {
                g.FillEllipse(hair, -10, -46, 8, 8);
                g.FillEllipse(hair, 2, -46, 8, 8);
                g.FillEllipse(hair, -4, -50, 8, 8);
            }
            // tiny bow in hands
            using (Pen bow = P(Color.FromArgb(180, 90, 40), 1.8f))
            {
                g.DrawArc(bow, 8, -22, 12, 10, 0, 180);
                g.DrawLine(bow, 8, -22, 20, -18);
            }
            PetEyes(g, -6, 6, -26, sleep, 2.2f);
            Cheeks(g, -9, 9, -20);
            SmallMouth(g, 0, -20);
        }
    }
}
