using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace BongoBro
{
    // Pasha: a slightly chubby hustler in a teal hoodie — kangaroo pocket, drawstrings,
    // a hood resting behind his head, a short beard and tired eyes from all the deadlines.
    public static partial class Art
    {
        static GraphicsPath TorsoPathPasha()
        {
            GraphicsPath tp = new GraphicsPath();
            tp.AddBezier(42, 336, 44, 288, 62, 250, 138, 238);
            tp.AddLine(138, 238, 222, 238);
            tp.AddBezier(222, 238, 298, 250, 316, 288, 318, 336);
            tp.CloseFigure();
            return tp;
        }

        static void DrawBodyPasha(Graphics g, Pose p)
        {
            using (GraphicsPath tp = TorsoPathPasha())
            {
                Grad(g, tp, ShirtHi, Shirt);
                GraphicsState st = g.Save();
                g.SetClip(tp, CombineMode.Intersect);
                Glow(g, 88, 264, 36, 22, Color.White, 30);
                Glow(g, 272, 264, 36, 22, Color.White, 30);
                Glow(g, 180, 320, 70, 20, Mix(Shirt, Color.White, 0.2f), 60);
                using (Pen fold = P(A(140, Mix(Shirt, Color.Black, 0.5f)), 2f))
                {
                    g.DrawBezier(fold, 92, 254, 100, 272, 102, 292, 98, 322);
                    g.DrawBezier(fold, 268, 254, 260, 272, 258, 292, 262, 322);
                }
                g.Restore(st);
                Stroke(g, JacketInk, 3f, tp);
            }
            DrawNeck(g);
            // hood neckline with drawstrings hanging from it
            Bez(g, Mix(Shirt, Color.Black, 0.35f), 8f, 148, 238, 160, 262, 200, 262, 212, 238);
            Bez(g, A(60, Color.White), 1.4f, 152, 240, 164, 258, 196, 258, 208, 240);
            Color cord = Color.FromArgb(238, 238, 242);
            Bez(g, cord, 2.6f, 168, 258, 166, 270, 164, 280, 162, 292);
            Bez(g, cord, 2.6f, 192, 258, 194, 270, 196, 280, 198, 292);
            FillEl(g, Mix(cord, Color.Black, 0.2f), 160, 290, 4, 8);
            FillEl(g, Mix(cord, Color.Black, 0.2f), 196, 290, 4, 8);
            // kangaroo pocket
            using (GraphicsPath pk = new GraphicsPath())
            {
                pk.AddBezier(128, 336, 130, 310, 148, 296, 180, 296);
                pk.AddBezier(180, 296, 212, 296, 230, 310, 232, 336);
                pk.CloseFigure();
                Grad(g, pk, Mix(Shirt, Color.Black, 0.12f), Mix(Shirt, Color.Black, 0.3f));
                Stroke(g, A(180, JacketInk), 2f, pk);
            }
            using (Pen seam = P(A(120, Color.White), 1.4f))
            {
                g.DrawBezier(seam, 134, 330, 136, 312, 150, 300, 168, 298);
                g.DrawBezier(seam, 226, 330, 224, 312, 210, 300, 192, 298);
            }
            // ribbed hem
            using (Pen rib = P(A(150, Mix(Shirt, Color.Black, 0.45f)), 2f))
                for (float x = 56; x < 306; x += 10) g.DrawLine(rib, x, 328, x, 336);
        }

        // the hood resting behind his head and shoulders
        static void PashaHoodBack(Graphics g)
        {
            Color hood = Mix(Shirt, Color.Black, 0.25f);
            using (GraphicsPath hd = new GraphicsPath())
            {
                hd.AddBezier(180, 34, 118, 36, 96, 84, 98, 140);
                hd.AddBezier(98, 140, 100, 180, 112, 210, 130, 218);
                hd.AddBezier(130, 218, 140, 222, 146, 218, 148, 212);
                hd.AddLine(148, 212, 212, 212);
                hd.AddBezier(212, 212, 214, 218, 220, 222, 230, 218);
                hd.AddBezier(230, 218, 248, 210, 260, 180, 262, 140);
                hd.AddBezier(262, 140, 264, 84, 242, 36, 180, 34);
                hd.CloseFigure();
                Grad(g, hd, Mix(hood, Color.White, 0.1f), hood);
                Stroke(g, Mix(hood, Color.Black, 0.4f), 2.4f, hd);
            }
        }

        // short beard around the chin and a mustache, with the mouth strip left free
        static void PashaBeard(Graphics g)
        {
            using (GraphicsPath bd = new GraphicsPath())
            {
                bd.AddBezier(120, 166, 128, 196, 150, 212, 180, 216);
                bd.AddBezier(180, 216, 210, 212, 232, 196, 240, 166);
                bd.AddBezier(240, 166, 228, 176, 208, 180, 180, 180);
                bd.AddBezier(180, 180, 152, 180, 132, 176, 120, 166);
                bd.CloseFigure();
                Grad(g, bd, HairC, HairDark);
                Stroke(g, Mix(HairDark, Color.Black, 0.3f), 1.8f, bd);
            }
            using (GraphicsPath ms = new GraphicsPath())
            {
                ms.AddBezier(160, 176, 170, 170, 190, 170, 200, 176);
                ms.AddBezier(200, 176, 192, 180, 168, 180, 160, 176);
                ms.CloseFigure();
                Fill(g, HairC, ms);
            }
            using (Pen tx = P(A(110, HairLight), 1.4f))
            {
                g.DrawBezier(tx, 132, 180, 140, 196, 152, 204, 160, 208);
                g.DrawBezier(tx, 228, 180, 220, 196, 208, 204, 200, 208);
                g.DrawBezier(tx, 168, 196, 174, 204, 186, 204, 192, 196);
            }
        }

        // short messy hair with a few spikes on top
        static void PashaHair(Graphics g)
        {
            using (GraphicsPath h = new GraphicsPath())
            {
                h.AddBezier(180, 46, 148, 44, 118, 60, 114, 98);
                h.AddBezier(114, 98, 112, 110, 118, 116, 126, 112);
                h.AddBezier(126, 112, 124, 92, 140, 76, 180, 70);
                h.AddBezier(180, 70, 220, 76, 236, 92, 234, 112);
                h.AddBezier(234, 112, 242, 116, 248, 110, 246, 98);
                h.AddBezier(246, 98, 242, 60, 212, 44, 180, 46);
                h.CloseFigure();
                Grad(g, h, HairC, HairDark);
                Stroke(g, HairDark, 2.4f, h);
            }
            for (int i = 0; i < 5; i++)
            {
                float x = 150 + i * 15, dy = (i % 2) * 8;
                using (GraphicsPath spike = new GraphicsPath())
                {
                    spike.AddLines(new PointF[] { new PointF(x - 6, 52 - dy), new PointF(x, 36 - dy), new PointF(x + 6, 50 - dy) });
                    Fill(g, Mix(HairC, Color.Black, 0.15f), spike);
                }
            }
        }

        static void DrawHeadPasha(Graphics g, Pose p)
        {
            float t = p.T;
            if (p.Hat == "hat_halo") HaloBack(g, t);
            PashaHoodBack(g);
            DrawEar(g, 111, 150, false);
            DrawEar(g, 249, 150, true);
            using (GraphicsPath face = FacePath())
            {
                Fill(g, Skin, face);
                GraphicsState st = g.Save();
                g.SetClip(face, CombineMode.Intersect);
                Glow(g, 114, 156, 20, 60, SkinShade, 190);
                Glow(g, 246, 156, 20, 60, SkinShade, 190);
                Glow(g, 180, 104, 70, 14, SkinDeep, 70);
                Glow(g, 150, 168, 18, 12, SkinShade, 110);
                Glow(g, 210, 168, 18, 12, SkinShade, 110);
                // tired eyes from all the hustle
                Glow(g, EyeL, EyeY + 12, 16, 5, SkinDeep, 90);
                Glow(g, EyeR, EyeY + 12, 16, 5, SkinDeep, 90);
                FaceUnder(g, p);
                g.Restore(st);
                Stroke(g, Ink, 2.6f, face);
            }
            DrawEyes(g, p);
            DrawNose(g, p);
            PashaBeard(g);
            DrawMouth(g, p);
            FaceOver(g, p);
            PashaHair(g);
            DrawBrows(g, p);
            DrawGlasses(g, p.Glasses, t);
            DrawHat(g, p.Hat, t);
            MoodOverlay(g, p);
        }
    }
}
