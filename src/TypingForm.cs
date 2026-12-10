using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

namespace BongoBro
{
    // Typing speed test: MainForm's global keyboard hook forwards every key here while
    // the window is open, so the player does not even need the window focused.
    public class TypingForm : CustomForm
    {
        public static TypingForm Active;   // the window MainForm feeds keys to

        enum St { Idle, Running, Result }

        static readonly string[] Words =
        {
            "привет", "клавиатура", "бонго", "кот", "музыка", "друг", "праздник", "сила",
            "смех", "мечта", "окно", "солнце", "река", "город", "работа", "победа",
            "игра", "книга", "кофе", "утро", "вечер", "звезда", "план", "день", "ночь",
            "свет", "мир", "код", "экран", "мышь", "кнопка", "сюрикен", "питомец", "лутбокс",
            "сосиска", "арбуз", "пиво", "суета", "ниндзя", "празднуем", "нажатие", "ритм",
            "барабан", "печать", "скорость", "тест", "банда", "гардероб"
        };

        St st = St.Idle;
        string text = "";
        bool[] wrong = new bool[0];
        int cursor, errors, startAt;
        int wpm;
        float acc;
        bool record;
        Font mono;

        public TypingForm() : base(720, 480, "BongoBro: скорость печати") { Active = this; }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (Active == this) Active = null;
            base.OnFormClosed(e);
        }

        Font Mono
        {
            get
            {
                if (mono == null) mono = new Font("Consolas", 24f * S, FontStyle.Bold, GraphicsUnit.Pixel);
                return mono;
            }
        }

        void Start()
        {
            StringBuilder sb = new StringBuilder();
            while (sb.Length <= 38)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(Words[Game.Rnd.Next(Words.Length)]);
            }
            string t = sb.ToString();
            int cut = t.LastIndexOf(' ');
            text = cut > 20 ? t.Substring(0, cut) : t;
            wrong = new bool[text.Length];
            cursor = 0;
            errors = 0;
            startAt = 0;
            st = St.Running;
        }

        // Called by MainForm's low-level keyboard hook on every keydown.
        public void OnVk(int vk, int scan)
        {
            if (vk == 27) { Close(); return; }              // Esc closes the window
            if (vk == 13) { if (st != St.Running) Start(); return; }   // Enter starts/restarts
            if (st == St.Result) return;
            if (st == St.Running && vk == 8)                // Backspace undoes one wrong char
            {
                if (cursor > 0 && wrong[cursor - 1]) { wrong[cursor - 1] = false; cursor--; }
                return;
            }
            char c = Native.VkToChar(vk, scan);
            if (c == '\0') return;
            if (st == St.Idle) Start();                     // just start typing to begin
            if (cursor >= text.Length) return;
            if (startAt == 0) startAt = Environment.TickCount;
            if (char.ToLower(c) == text[cursor]) cursor++;
            else { wrong[cursor] = true; errors++; cursor++; }
            if (cursor >= text.Length) Finish();
        }

        void Finish()
        {
            int secs = Math.Max(1, (Environment.TickCount - startAt) / 1000);
            int finalErr = 0;
            foreach (bool b in wrong) if (b) finalErr++;
            int correct = text.Length - finalErr;
            wpm = Math.Max(1, (int)Math.Round(correct * 12.0 / secs));   // chars/5 per minute
            acc = Math.Max(0f, 1f - errors / (float)text.Length);
            record = wpm > Game.S.BestWpm;
            if (record) { Game.S.BestWpm = wpm; Game.Save(); }
            Game.CheckAchievements();
            Sound.Event(wpm >= 60 ? "rare" : "item");
            st = St.Result;
        }

        protected override void PaintUi(Graphics g, float t)
        {
            Art.Glow(g, 360, 240, 300, 180, Ui.Accent, 30);
            TitleBar(g, "СКОРОСТЬ ПЕЧАТИ");
            if (st == St.Idle) Idle(g, t);
            else if (st == St.Running) Running(g, t);
            else Result(g, t);
        }

        void Idle(Graphics g, float t)
        {
            Ui.TextC(g, "Проверь, с какой скоростью ты печатаешь", Ui.F(18, true), Ui.Fg, new RectangleF(0, 110, W, 30));
            Ui.TextC(g, "Просто начни печатать — тест сам запустится.", Ui.F(14, false), Ui.Sub, new RectangleF(0, 150, W, 24));
            Ui.TextC(g, "Ошибки можно исправлять Backspace.", Ui.F(14, false), Ui.Sub, new RectangleF(0, 176, W, 24));
            string best = Game.S.BestWpm > 0 ? "Твой рекорд: " + Game.S.BestWpm + " слов/мин" : "Рекорда пока нет";
            Ui.TextC(g, best, Ui.F(16, true), Ui.Gold, new RectangleF(0, 230, W, 26));
            Ui.TextC(g, "Достижения: 60 слов/мин и 90 слов/мин", Ui.F(13, false), Ui.Sub, new RectangleF(0, 262, W, 22));
            Button(g, new RectangleF(W / 2 - 120, 320, 240, 52), "НАЧАТЬ (Enter)", Ui.Accent, true, true, Start);
        }

        void Running(Graphics g, float t)
        {
            const float cw = 15f;
            float x0 = (W - text.Length * cw) / 2;
            RectangleF area = new RectangleF(24, 130, W - 48, 110);
            Ui.FillRR(g, area, 14, Ui.Panel);
            using (SolidBrush wbr = new SolidBrush(Color.FromArgb(200, 80, 80)))
                for (int i = 0; i < cursor; i++)
                    if (wrong[i]) g.FillRectangle(wbr, x0 + i * cw - 1, 165, cw + 1, 40);
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    Color col = i < cursor ? (wrong[i] ? Color.White : Ui.Fg) : Art.A(140, Ui.Sub);
                    using (SolidBrush b = new SolidBrush(col))
                        g.DrawString(c == ' ' ? "·" : c.ToString(), Mono, b, x0 + (i + 0.5f) * cw, 182, sf);
                }
            }
            // blinking caret under the current char
            if (cursor < text.Length && (int)(t * 2) % 2 == 0)
                using (Pen pen = new Pen(Ui.Gold, 2.4f)) g.DrawLine(pen, x0 + cursor * cw, 208, x0 + (cursor + 1) * cw, 208);

            int now = Environment.TickCount;
            int secs = startAt == 0 ? 0 : Math.Max(1, (now - startAt) / 1000);
            int typed = 0, correct = 0;
            for (int i = 0; i < cursor; i++) { typed++; if (!wrong[i]) correct++; }
            int live = startAt == 0 || secs < 2 ? 0 : Math.Max(0, (int)Math.Round(correct * 12.0 / secs));
            Ui.TextC(g, "Время: " + secs + " с", Ui.F(15, true), Ui.Fg, new RectangleF(0, 268, W / 3, 26));
            Ui.TextC(g, "Ошибки: " + errors, Ui.F(15, true), errors > 0 ? Ui.Bad : Ui.Fg, new RectangleF(W / 3, 268, W / 3, 26));
            Ui.TextC(g, "Скорость: " + live, Ui.F(15, true), Ui.Gold, new RectangleF(2 * W / 3, 268, W / 3, 26));
            Ui.Progress(g, new RectangleF(160, 310, 400, 8), cursor / (float)text.Length, Ui.Accent);
            Ui.TextC(g, "Backspace — исправить ошибку  •  Esc — закрыть", Ui.F(12, false), Ui.Sub, new RectangleF(0, 340, W, 22));
        }

        void Result(Graphics g, float t)
        {
            Color c = record ? Ui.Gold : Ui.Accent;
            Art.Glow(g, 360, 200, 220, 150, c, 80);
            Ui.TextC(g, wpm.ToString(), Ui.F(72, true), c, new RectangleF(0, 110, W, 90));
            Ui.TextC(g, "слов в минуту", Ui.F(17, true), Ui.Fg, new RectangleF(0, 206, W, 26));
            if (record) Ui.TextC(g, "НОВЫЙ РЕКОРД!", Ui.F(20, true), Ui.Gold, new RectangleF(0, 244, W, 30));
            Ui.TextC(g, "Точность: " + (int)Math.Round(acc * 100) + "%   •   Ошибок: " + errors + "   •   Рекорд: " + Game.S.BestWpm,
                Ui.F(14, false), Ui.Sub, new RectangleF(0, 290, W, 24));
            Button(g, new RectangleF(W / 2 - 230, 350, 220, 50), "ЕЩЁ РАЗ (Enter)", Ui.Accent, true, true, Start);
            Button(g, new RectangleF(W / 2 + 10, 350, 220, 50), "ЗАКРЫТЬ (Esc)", Ui.Sub, false, true, Close);
        }
    }
}
