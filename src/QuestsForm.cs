using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace BongoBro
{
    // Today's and this week's quests, their progress and rewards.
    public class QuestsForm : CustomForm
    {
        public bool Weekly;

        public QuestsForm() : base(680, 472, "BongoBro: задания") { }

        protected override void PaintUi(Graphics g, float t)
        {
            SaveData s = Game.S;
            Quests.Refresh(s);
            WeeklyQuests.Refresh(s);
            TitleBar(g, Weekly ? "ЗАДАНИЯ НЕДЕЛИ" : "ЗАДАНИЯ ДНЯ");
            DateTime reset = Weekly ? WeeklyQuests.ResetAt : Quests.ResetAt;
            TimeSpan left = reset - DateTime.Now;
            string leftText = left.TotalHours >= 24
                ? "Новые через " + (int)left.TotalDays + " дн " + left.Hours + " ч"
                : "Новые через " + (int)left.TotalHours + " ч " + left.Minutes + " мин";
            Ui.TextR(g, leftText, Ui.F(13, true), Color.FromArgb(255, 220, 120), new RectangleF(W - 330, 12, 270, 30));
            Button(g, new RectangleF(16, 46, 110, 32), "День", Ui.Accent, !Weekly, true, () => Weekly = false);
            Button(g, new RectangleF(134, 46, 110, 32), "Неделя", Ui.Accent, Weekly, true, () => Weekly = true);

            var quests = Weekly ? WeeklyQuests.ThisWeek : Quests.Today;
            int done = 0;
            for (int i = 0; i < quests.Count; i++)
            {
                Quest q = quests[i];
                bool ok = Weekly ? WeeklyQuests.IsDone(s, q) : Quests.IsDone(s, q);
                if (ok) done++;
                long cur = Math.Min(q.Progress(s), q.Target);
                RectangleF r = new RectangleF(16, 88 + i * 80, W - 32, 72);
                using (GraphicsPath p = Art.RR(r, 12))
                {
                    using (SolidBrush b = new SolidBrush(ok ? Art.Mix(Ui.Panel, Ui.Good, 0.16f) : Ui.Panel)) g.FillPath(b, p);
                    using (Pen pen = new Pen(ok ? Art.A(200, Ui.Good) : Ui.Border, 1.4f)) g.DrawPath(pen, p);
                }
                // check mark circle
                RectangleF c = new RectangleF(r.X + 16, r.Y + 20, 32, 32);
                using (SolidBrush b = new SolidBrush(ok ? Ui.Good : Art.Mix(Ui.Panel, Color.White, 0.08f))) g.FillEllipse(b, c);
                Ui.TextC(g, ok ? "✓" : (i + 1).ToString(), Ui.F(15, true), ok ? Color.White : Ui.Sub, c);

                Ui.TextL(g, q.Text, Ui.F(16, true), ok ? Color.White : Ui.Fg, r.X + 62, r.Y + 10);
                RectangleF bar = new RectangleF(r.X + 64, r.Y + 46, 300, 8);
                Ui.Progress(g, bar, cur / (float)q.Target, ok ? Ui.Good : Ui.Accent);
                Ui.TextL(g, ok ? "Готово" : Ui.Num(cur) + " / " + Ui.Num(q.Target), Ui.F(12, true), ok ? Ui.Good : Ui.Sub, bar.Right + 12, r.Y + 40);

                float bx = r.Right - 190;
                Art.DrawLootBox(g, bx + 18, r.Y + 36, 34, t, !ok, false);
                Ui.TextL(g, Weekly ? "2 лутбокса" : "1 лутбокс", Ui.F(13, true), Color.FromArgb(200, 184, 255), bx + 44, r.Y + 24);
            }

            // bonus for finishing all three
            RectangleF br = new RectangleF(16, 336, W - 32, 76);
            bool all = done == Quests.Count;
            using (GraphicsPath p = Art.RR(br, 12))
            {
                if (all) Art.GlowPath(g, p, Ui.Gold, 0.4f + 0.15f * Art.Sin(t * 3));
                using (SolidBrush b = new SolidBrush(Art.Mix(Ui.Panel, Ui.Gold, all ? 0.18f : 0.07f))) g.FillPath(b, p);
                using (Pen pen = new Pen(Art.A(all ? 220 : 120, Ui.Gold), 1.4f)) g.DrawPath(pen, p);
            }
            string head = all ? "Все задания выполнены!" : Weekly ? "Выполни все три задания недели" : "Выполни все три задания";
            string sub = all
                ? Weekly ? "Бонус получен. Новые задания в понедельник." : "Бонус получен. Новые задания появятся в полночь."
                : Weekly ? "и получи золотой лутбокс сверху" : "и получи ещё +" + Quests.BonusBoxes + " лутбокс сверху";
            Ui.TextL(g, head, Ui.F(16, true), all ? Ui.Gold : Ui.Fg, br.X + 20, br.Y + 14);
            Ui.TextL(g, sub, Ui.F(12.5f, false), Ui.Sub, br.X + 20, br.Y + 44);
            for (int i = 0; i < Quests.Count; i++)
                using (SolidBrush b = new SolidBrush(i < done ? Ui.Gold : Art.Mix(Ui.Panel, Color.White, 0.12f)))
                    g.FillEllipse(b, br.Right - 210 + i * 24, br.Y + 32, 16, 16);
            Art.DrawLootBox(g, br.Right - 100, br.Y + 44, 44, t, all, Weekly);
            Ui.TextC(g, Weekly ? "золотой" : "+" + Quests.BonusBoxes, Ui.F(14, true), Ui.Gold, new RectangleF(br.Right - 86, br.Y + 28, 80, 24));

            // daily streak: a box for every day in a row, a gold one every 7th
            RectangleF sr = new RectangleF(16, 420, W - 32, 42);
            using (GraphicsPath p = Art.RR(sr, 12))
            {
                using (SolidBrush b = new SolidBrush(Art.Mix(Ui.Panel, Ui.Accent, 0.08f))) g.FillPath(b, p);
                using (Pen pen = new Pen(Ui.Border, 1.4f)) g.DrawPath(pen, p);
            }
            Ui.TextL(g, "Стрик: " + s.Streak + " " + MainForm.StreakWord(s.Streak), Ui.F(14, true), Ui.Fg, sr.X + 18, sr.Y + 4);
            Ui.TextL(g, "Заходи каждый день: +1 лутбокс, а каждый 7-й день — ещё и золотой", Ui.F(11.5f, false), Ui.Sub, sr.X + 18, sr.Y + 24);
            int cyc = s.Streak % 7;
            for (int i = 1; i <= 7; i++)
            {
                bool on = i <= cyc || s.Streak > 0 && cyc == 0;
                Color c = i == 7 ? (on ? Ui.Gold : Art.Mix(Ui.Panel, Ui.Gold, 0.35f)) : on ? Ui.Accent : Art.Mix(Ui.Panel, Color.White, 0.12f);
                using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, sr.Right - 196 + i * 24, sr.Y + 13, 15, 15);
            }
        }
    }
}
