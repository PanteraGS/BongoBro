using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BongoBro
{
    public class MainForm : Form
    {
        const int WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_SYSKEYDOWN = 0x104, WM_SYSKEYUP = 0x105;
        const int WM_MOUSEMOVE = 0x200, WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202, WM_RBUTTONDOWN = 0x204, WM_RBUTTONUP = 0x205,
                  WM_MBUTTONDOWN = 0x207, WM_MBUTTONUP = 0x208, WM_MOUSEWHEEL = 0x20A;

        public const float MinScale = 0.15f, MaxScale = 1.5f, MinCounterScale = 0.5f, MaxCounterScale = 2f;

        readonly Pose pose = new Pose();
        readonly Random rnd = new Random();
        readonly Dictionary<int, bool> held = new Dictionary<int, bool>();
        Bitmap canvas;
        float scale;
        readonly Timer timer;
        NotifyIcon tray;
        ContextMenuStrip menu;
        ToolStripMenuItem miBox, miAch, miUpdate, miChar, miDev, miQuests;
        UpdateForm upd;
        int lastUpdateCheck;
        string notifiedVersion, balloonKind;
        MenuSlider charSlider, counterSlider;
        CounterForm counter;
        Native.HookProc kbProc, msProc;
        IntPtr kbHook = IntPtr.Zero, msHook = IntPtr.Zero;
        bool nextRight, mouseDown, shown = true;
        int leftPress = -100000, rightPress = -100000, lastMouse = -100000, lastKey = -100000;
        int blinkUntil, nextBlink, boxFxUntil = -100000, lastSave;
        string lastSig = "", fxText = "";
        readonly Queue<int> keyTimes = new Queue<int>();
        int lastDayCheck;
        AchievementsForm ach;
        QuestsForm quests;
        StatsForm stats;
        LeaderboardForm lb;
        TypingForm typing;
        DevForm dev;
        // reactions: pet hop, joy after rewards, waking up, occasional yawns
        int petHopAt = -100000, happyUntil = -100000, wokeUntil = -100000, yawnUntil = -100000, nextYawn, frame;
        readonly int startTick = Environment.TickCount;
        bool wasAsleep;
        int lastLbSubmit = Environment.TickCount - Leaderboard.SubmitEveryMs + 20000; // first report ~20 s after start
        ShopForm shop;
        LootForm loot;

        public MainForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Text = "BongoBro";
            if (Program.AppIcon != null) Icon = Program.AppIcon;
            TopMost = Game.S.TopMost;
            if (Game.S.Scale < MinScale) Game.S.Scale = MinScale;
            if (Game.S.Scale > MaxScale) Game.S.Scale = MaxScale;
            scale = Game.S.Scale * Ui.Dpi;
            int sz = CanvasPx();
            Size = new Size(sz, sz);
            Point loc = new Point(Game.S.X, Game.S.Y);
            if (Game.S.X == int.MinValue || !OnScreen(loc, sz)) loc = DefaultLocation(sz);
            Location = loc;
            BuildMenu();
            BuildTray();
            timer = new Timer();
            timer.Interval = 33;
            timer.Tick += OnTick;
            nextBlink = Environment.TickCount + 3000;
            lastSave = Environment.TickCount;
        }

        int CanvasPx() { return (int)Math.Ceiling(360 * scale); }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80000 | 0x80 | 0x08000000; // layered | toolwindow | noactivate
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            kbProc = KbHook;
            msProc = MsHook;
            IntPtr mod = Native.GetModuleHandle(null);
            kbHook = Native.SetWindowsHookEx(13, kbProc, mod, 0);
            msHook = Native.SetWindowsHookEx(14, msProc, mod, 0);
            Game.Unlocked += OnUnlocked;
            Quests.Completed += OnQuestDone;
            WeeklyQuests.Completed += OnWeeklyQuestDone;
            PetLevels.LevelUp += OnPetLevelUp;
            Game.StreakDay += OnStreakDay;
            Game.TouchDay();
            Quests.Refresh(Game.S);
            WeeklyQuests.Refresh(Game.S);
            Game.CheckAchievements();
            lastDayCheck = Environment.TickCount;
            counter = new CounterForm(this);
            PositionCounter();
            counter.Show();
            LocationChanged += delegate
            {
                Game.S.X = Left; Game.S.Y = Top; Game.Dirty = true;
                PositionCounter();
            };
            Render();
            timer.Start();
            if (Program.Updated) Balloon("loot", "BongoBro обновлён", "Установлена версия " + Program.Version + ". Прогресс на месте.");
            CheckForUpdates();
            // test hook: exit the way the updater does, to check shutdown is clean
            int exitAfter;
            if (int.TryParse(Environment.GetEnvironmentVariable("BONGO_SELFTEST_EXIT"), out exitAfter))
            {
                Timer quit = new Timer();
                quit.Interval = exitAfter;
                quit.Tick += delegate { quit.Stop(); Application.Exit(); };
                quit.Start();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            timer.Stop();
            if (kbHook != IntPtr.Zero) Native.UnhookWindowsHookEx(kbHook);
            if (msHook != IntPtr.Zero) Native.UnhookWindowsHookEx(msHook);
            kbHook = msHook = IntPtr.Zero;
            Game.Save();
            tray.Visible = false;
            tray.Dispose();
            // Do not close other forms here: Application.Exit() enumerates the open forms while
            // raising FormClosing, and closing one of them now throws "collection was modified".
            if (counter != null) counter.Hide();
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (counter != null) counter.Dispose();
            base.OnFormClosed(e);
        }

        // ---------------- input hooks ----------------
        IntPtr KbHook(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                int msg = w.ToInt32();
                int vk = Marshal.ReadInt32(l);
                if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                {
                    if (TypingForm.Active != null) TypingForm.Active.OnVk(vk, Marshal.ReadInt32(l, 4));
                    if (!held.ContainsKey(vk))
                    {
                        bool right = nextRight;
                        nextRight = !nextRight;
                        held[vk] = right;
                        int now = Environment.TickCount;
                        if (right) rightPress = now; else leftPress = now;
                        lastKey = now;
                        pose.LitKey = (vk * 7 + rnd.Next(3)) % Art.KeyCount;
                        Sound.Key(right);
                        petHopAt = now;
                        if (Game.AddKey(vk)) OnBoxEarned();
                        keyTimes.Enqueue(now);
                        while (now - keyTimes.Peek() > 60000) keyTimes.Dequeue();
                        Game.ReportKpm(keyTimes.Count);
                    }
                }
                else if (msg == WM_KEYUP || msg == WM_SYSKEYUP) held.Remove(vk);
            }
            return Native.CallNextHookEx(kbHook, code, w, l);
        }

        IntPtr MsHook(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                int msg = w.ToInt32();
                switch (msg)
                {
                    case WM_LBUTTONDOWN:
                    case WM_RBUTTONDOWN:
                    case WM_MBUTTONDOWN:
                        mouseDown = true;
                        lastMouse = Environment.TickCount;
                        Game.AddClick();
                        Sound.Click();
                        break;
                    case WM_LBUTTONUP:
                    case WM_RBUTTONUP:
                    case WM_MBUTTONUP:
                        mouseDown = false;
                        lastMouse = Environment.TickCount;
                        break;
                    case WM_MOUSEMOVE:
                    case WM_MOUSEWHEEL:
                        lastMouse = Environment.TickCount;
                        break;
                }
            }
            return Native.CallNextHookEx(msHook, code, w, l);
        }

        void OnBoxEarned()
        {
            SeasonEvent ev = Game.LastBoxEvent;
            fxText = ev != null ? "+1 " + ev.BoxAdj.ToUpper() + "!" : "+1 ЛУТБОКС!";
            Sound.Event("box");
            happyUntil = Environment.TickCount + 3000;
            boxFxUntil = Environment.TickCount + 3000;
            if (Game.LastBoxBurned) Balloon("loot", "Лутбокс сгорел!", "Хранится не больше " + Game.MaxBoxes + " лутбоксов каждого вида. Сначала открой накопленные!");
            else if (ev != null) Balloon("loot", ev.BoxAdj + " лутбокс!", "В нём вещи, которые выпадают только " + ev.Period + ".");
            else Balloon("loot", "Новый лутбокс!", "Ещё " + Ui.Num(Game.BoxEvery) + " нажатий позади. Открой лутбокс в меню персонажа.");
        }

        void OnQuestDone(Quest q, bool all)
        {
            fxText = "ЗАДАНИЕ!";
            Sound.Event("ach");
            happyUntil = Environment.TickCount + 3000;
            boxFxUntil = Environment.TickCount + 3000;
            Balloon("quests", all ? "Все задания дня выполнены!" : "Задание выполнено", q.Text + "\nНаграда: 1 лутбокс" + (all ? " и ещё +" + Quests.BonusBoxes + " за все три" : ""));
        }

        void OnWeeklyQuestDone(Quest q, bool all)
        {
            fxText = "НЕДЕЛЬНОЕ!";
            Sound.Event("ach");
            happyUntil = Environment.TickCount + 3000;
            boxFxUntil = Environment.TickCount + 3000;
            Balloon("wquests", all ? "Все задания недели выполнены!" : "Недельное задание выполнено", q.Text + "\nНаграда: 2 лутбокса" + (all ? " и золотой лутбокс за все три" : ""));
        }

        void OnPetLevelUp(string pet, int level)
        {
            Item it = Items.Get(pet);
            fxText = "ПИТОМЕЦ ВЫРОС!";
            Sound.Event("rare");
            petHopAt = Environment.TickCount;
            happyUntil = Environment.TickCount + 3000;
            boxFxUntil = Environment.TickCount + 3000;
            Balloon("shop", (it != null ? it.Name : "Питомец") + " вырос!", "Теперь уровень " + level + ": " + PetLevels.Name(level) + ".");
        }

        void OnUnlocked(Achievement a)
        {
            fxText = "ДОСТИЖЕНИЕ!";
            Sound.Event("ach");
            happyUntil = Environment.TickCount + 3500;
            boxFxUntil = Environment.TickCount + 3500;
            Balloon("loot", "Достижение: " + a.Name, a.Desc + "\nНаграда: " + a.RewardText());
        }

        // a box for every day in a row, a gold one every 7th (granted by Game.TouchDay)
        void OnStreakDay(int days, int boxes, int gold)
        {
            fxText = "СТРИК " + days + "!";
            Sound.Event("box");
            happyUntil = Environment.TickCount + 3000;
            boxFxUntil = Environment.TickCount + 3000;
            Balloon("loot", "Стрик: " + days + " " + DaysWord(days) + " подряд!",
                "Награда за ежедневный заход: +1 лутбокс" + (gold > 0 ? " и золотой лутбокс" : "") + ".");
        }

        static string DaysWord(int n)
        {
            int m = n % 100, d = n % 10;
            if (m >= 11 && m <= 14) return "дней";
            return d == 1 ? "день" : d >= 2 && d <= 4 ? "дня" : "дней";
        }

        // shown in the quests window under the daily quests
        public static string StreakWord(int n) { return DaysWord(n); }

        // kind decides what a click on the balloon opens
        void Balloon(string kind, string title, string text)
        {
            balloonKind = kind;
            try { tray.ShowBalloonTip(5000, title, text, ToolTipIcon.Info); } catch { }
        }

        void CheckForUpdates()
        {
            lastUpdateCheck = Environment.TickCount;
            Updater.CheckAsync(this, ok =>
            {
                if (!ok || !Updater.Available || notifiedVersion == Updater.LatestVersion) return;
                notifiedVersion = Updater.LatestVersion;
                Balloon("update", "Доступно обновление " + Updater.LatestVersion, "Нажми, чтобы обновить BongoBro. Прогресс сохранится.");
            });
        }

        public void OpenUpdate()
        {
            if (upd == null || upd.IsDisposed) upd = new UpdateForm();
            ShowForm(upd);
        }

        // asks for the code first; once in developer mode opens the test panel directly
        public void OpenDev()
        {
            if (!Game.DevMode) { ShowForm(new DevCodeForm(this)); return; }
            if (dev == null || dev.IsDisposed) dev = new DevForm(this);
            ShowForm(dev);
        }

        public void OpenLeaderboard()
        {
            if (lb == null || lb.IsDisposed) lb = new LeaderboardForm();
            ShowForm(lb);
        }

        public void OpenAchievements()
        {
            if (ach == null || ach.IsDisposed) ach = new AchievementsForm();
            ShowForm(ach);
        }

        public void OpenQuests()
        {
            if (quests == null || quests.IsDisposed) quests = new QuestsForm();
            ShowForm(quests);
        }

        public void OpenTyping()
        {
            if (typing == null || typing.IsDisposed) typing = new TypingForm();
            ShowForm(typing);
        }

        public void OpenStats()
        {
            if (stats == null || stats.IsDisposed) stats = new StatsForm();
            ShowForm(stats);
        }

        // ---------------- loop ----------------
        void OnTick(object sender, EventArgs e)
        {
            int now = Environment.TickCount;
            if (held.Count > 0 && now - lastKey > 400)
            {
                List<int> stale = null;
                foreach (int vk in held.Keys)
                    if ((Native.GetAsyncKeyState(vk) & 0x8000) == 0)
                    {
                        if (stale == null) stale = new List<int>();
                        stale.Add(vk);
                    }
                if (stale != null) foreach (int vk in stale) held.Remove(vk);
            }
            bool lh = false, rh = false;
            foreach (bool r in held.Values) { if (r) rh = true; else lh = true; }
            pose.LeftDown = lh || now - leftPress < 90;
            pose.RightDown = rh || now - rightPress < 90;
            // his right hand (viewer's left) is the mouse hand
            pose.OnMouse = !pose.LeftDown && now - leftPress > 250 && now - lastMouse < 1500;
            pose.MouseDown = mouseDown;
            if (held.Count == 0 && now - lastKey > 140) pose.LitKey = -1;
            if (now - nextBlink >= 0) { blinkUntil = now + 150; nextBlink = now + 2200 + rnd.Next(4000); }
            pose.Blink = now - blinkUntil < 0;
            Point c = Cursor.Position;
            Rectangle sb = Screen.FromPoint(c).Bounds;
            pose.MouseDX = (float)Math.Round(((c.X - sb.Left) / (float)sb.Width - 0.5f) * 10f);
            pose.MouseDY = (float)Math.Round(((c.Y - sb.Top) / (float)sb.Height - 0.5f) * 8f);
            pose.Hat = Game.S.Hat;
            pose.Glasses = Game.S.Glasses;
            pose.Gloves = Game.S.Gloves;
            pose.Face = Game.S.Face;
            pose.Theme = Game.S.Theme;
            pose.Character = Game.S.Character;
            pose.Pet = Game.S.Pet;
            pose.T = Art.Now;
            pose.Mood = CurrentMood(now);
            pose.Day = CurrentDay();
            pose.PetHop = Math.Max(0f, 1f - (now - petHopAt) / 260f);
            pose.PetLevel = PetLevels.LevelOf(Game.S, Game.S.Pet);
            pose.NewYear = NewYear.Active;
            pose.Love = Seasons.ValentineEv.Active;

            // full frame rate for glowing items, set effects and hops; half rate for calm idle motion
            bool anim = Art.IsAnimated(pose) || pose.ActiveSet != null || pose.PetHop > 0 || pose.Mood != Mood.Normal;
            bool calm = pose.Pet != null || pose.NewYear || pose.Love || pose.Day == DayPhase.Morning || pose.Day == DayPhase.Night;
            frame++;
            string sig = string.Concat(new object[] {
                pose.LeftDown, pose.RightDown, pose.OnMouse, pose.MouseDown, pose.Blink, pose.LitKey,
                pose.MouseDX, pose.MouseDY, pose.Hat, pose.Glasses, pose.Gloves, pose.Face, pose.Theme, pose.Character,
                pose.Pet, pose.PetLevel, pose.Mood, pose.Day, pose.NewYear, pose.Love, Game.DevMode, scale });
            if (shown && (anim || (calm && frame % 2 == 0) || sig != lastSig))
            {
                lastSig = sig;
                Render();
            }
            Item th = Items.Get(Game.S.Theme);
            if (counter != null) counter.Tick(boxFxUntil, fxText, pose.T, th != null && th.Rarity == Rarity.Immortal);
            if (now - lastDayCheck > 60000) { lastDayCheck = now; Game.TouchDay(); }
            if (now - lastUpdateCheck > 6 * 3600 * 1000) CheckForUpdates();
            if (Game.S.Nick != null && now - lastLbSubmit > Leaderboard.SubmitEveryMs && Game.S.Keys != Leaderboard.LastSubmittedKeys)
            {
                lastLbSubmit = now;
                Leaderboard.SubmitAsync(this, Game.S.Nick, err => { });
            }
            if (Game.Dirty && now - lastSave > 15000)
            {
                Game.Save();
                lastSave = now;
            }
        }

        Mood CurrentMood(int now)
        {
            if (Game.DevMood.HasValue) return Game.DevMood.Value;
            int idle = now - Math.Max(startTick, Math.Max(lastKey, lastMouse));
            if (idle > 5 * 60 * 1000) { wasAsleep = true; return Mood.Sleep; }
            if (wasAsleep) { wasAsleep = false; wokeUntil = now + 1400; }
            if (idle > 45 * 1000 && now - nextYawn >= 0)
            {
                yawnUntil = now + 1600;
                nextYawn = now + (CurrentDay() == DayPhase.Night ? 9000 : 18000) + rnd.Next(12000);
            }
            if (now - wokeUntil < 0) return Mood.Surprised;
            if (now - happyUntil < 0) return Mood.Happy;
            if (now - yawnUntil < 0) return Mood.Yawn;
            int recent = 0;
            foreach (int k in keyTimes) if (now - k < 5000) recent++;
            return recent >= 30 ? Mood.Focused : Mood.Normal;   // 30 keys in 5 s = 360 per minute
        }

        DayPhase CurrentDay()
        {
            if (Game.DevDay.HasValue) return Game.DevDay.Value;
            if (!Game.S.DayPhases) return DayPhase.Day;
            int h = DateTime.Now.Hour;
            if (h >= 23 || h < 6) return DayPhase.Night;
            if (h < 11) return DayPhase.Morning;
            if (h >= 18) return DayPhase.Evening;
            return DayPhase.Day;
        }

        // dims and tints the whole character for the evening and night
        public static ImageAttributes DayTint(DayPhase d)
        {
            float r, g, b;
            if (d == DayPhase.Night) { r = 0.70f; g = 0.76f; b = 0.98f; }
            else if (d == DayPhase.Evening) { r = 1.02f; g = 0.90f; b = 0.80f; }
            else return null;
            ImageAttributes ia = new ImageAttributes();
            ia.SetColorMatrix(new ColorMatrix(new float[][] {
                new float[] { r, 0, 0, 0, 0 }, new float[] { 0, g, 0, 0, 0 }, new float[] { 0, 0, b, 0, 0 },
                new float[] { 0, 0, 0, 1, 0 }, new float[] { 0, 0, 0, 0, 1 } }));
            return ia;
        }

        // hooks for the developer panel
        public void TestLootFx() { OnBoxEarned(); }
        public void TestAchFx() { fxText = "ДОСТИЖЕНИЕ!"; boxFxUntil = Environment.TickCount + 3500; happyUntil = boxFxUntil; Sound.Event("ach"); }
        public void TestPetHop() { petHopAt = Environment.TickCount; }

        void Render()
        {
            int px = CanvasPx();
            if (canvas == null || canvas.Width != px)
            {
                if (canvas != null) canvas.Dispose();
                canvas = new Bitmap(px, px, PixelFormat.Format32bppArgb);
                Size = new Size(px, px);
            }
            using (Graphics g = Graphics.FromImage(canvas))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.ScaleTransform(scale, scale);
                Art.DrawCharacter(g, pose);
            }
            using (ImageAttributes tint = DayTint(pose.Day))
                if (tint != null)
                    using (Bitmap copy = new Bitmap(canvas))
                    using (Graphics g = Graphics.FromImage(canvas))
                    {
                        g.Clear(Color.Transparent);
                        g.DrawImage(copy, new Rectangle(0, 0, canvas.Width, canvas.Height), 0, 0, canvas.Width, canvas.Height, GraphicsUnit.Pixel, tint);
                    }
            if (Game.DevMode)
                using (Graphics g = Graphics.FromImage(canvas))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(scale, scale);
                    Ui.FillRR(g, new RectangleF(4, 4, 46, 20), 6, Color.FromArgb(230, 239, 68, 68));
                    Ui.TextC(g, "DEV", Ui.F(13, true), Color.White, new RectangleF(4, 4, 46, 20));
                }
            Native.SetLayeredBitmap(this, canvas);
        }

        // ---------------- counter placement ----------------
        // The counter is anchored to the top of his head, so it stays next to him at any size.
        Point HeadAnchor() { return new Point(Left + Width / 2, Top + (int)(Height * 0.25f)); }

        void PositionCounter()
        {
            if (counter == null) return;
            Point a = HeadAnchor();
            int dx = Game.S.CounterDX, dy = Game.S.CounterDY;
            if (dx == int.MinValue || dy == int.MinValue)
            {
                Size cs = counter.PxSize();
                dx = -(int)(Width * 0.16f) - cs.Width;
                dy = (int)(Height * 0.12f) - cs.Height;
            }
            counter.PlaceAt(new Point(a.X + dx, a.Y + dy));
        }

        // Called when the user drags the counter (or it is resized): remember its offset.
        public void CounterDragged(Point loc)
        {
            Point a = HeadAnchor();
            Game.S.CounterDX = loc.X - a.X;
            Game.S.CounterDY = loc.Y - a.Y;
            Game.Dirty = true;
        }

        // ---------------- window behaviour ----------------
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) Native.DragWindow(this);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right) ShowMenu();
        }

        public void ShowMenu() { menu.Show(Cursor.Position); }

        static bool OnScreen(Point loc, int sz)
        {
            Rectangle r = new Rectangle(loc.X + sz / 4, loc.Y + sz / 4, sz / 2, sz / 2);
            foreach (Screen s in Screen.AllScreens) if (s.WorkingArea.IntersectsWith(r)) return true;
            return false;
        }

        static Point DefaultLocation(int sz)
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            return new Point(wa.Right - sz - 16, wa.Bottom - sz);
        }

        // Resizes around the bottom-right corner (the desk stays where it was).
        void SetScale(float s)
        {
            int oldPx = CanvasPx();
            int right = Left + oldPx, bottom = Top + oldPx;
            Game.S.Scale = s;
            scale = s * Ui.Dpi;
            int px = CanvasPx();
            Location = new Point(right - px, bottom - px);
            Game.Dirty = true;
            Render();
            PositionCounter();
        }

        void ResetPosition()
        {
            Game.S.CounterDX = Game.S.CounterDY = int.MinValue;
            Location = DefaultLocation(CanvasPx());
            PositionCounter();
            Render();
        }

        void SetShown(bool v)
        {
            shown = v;
            if (v) { Show(); Render(); } else Hide();
        }

        public static void SetCharacter(string id)
        {
            Game.S.Character = Characters.Normalize(id);
            Game.Save();
        }

        public void OpenLoot()
        {
            if (loot == null || loot.IsDisposed) loot = new LootForm();
            ShowForm(loot);
        }

        public void OpenShop()
        {
            if (shop == null || shop.IsDisposed) shop = new ShopForm();
            ShowForm(shop);
        }

        static void ShowForm(Form f)
        {
            f.Show();
            if (f.WindowState == FormWindowState.Minimized) f.WindowState = FormWindowState.Normal;
            f.Activate();
        }

        // ---------------- menu & tray ----------------
        void BuildMenu()
        {
            int ip = (int)(20 * Ui.Dpi);
            menu = new ContextMenuStrip();
            menu.Renderer = new MenuRenderer();
            menu.Font = new Font("Segoe UI", 10f);
            menu.ImageScalingSize = new Size(ip, ip);
            menu.BackColor = Ui.Panel;
            menu.ForeColor = Ui.Fg;
            menu.Padding = new Padding(2, 4, 2, 4);

            HeaderItem header = new HeaderItem();
            header.Click += delegate { OpenShop(); };
            miBox = new ToolStripMenuItem("Открыть лутбокс", Ui.MenuIcon("gift", ip), delegate { OpenLoot(); });
            ToolStripMenuItem miShop = new ToolStripMenuItem("Гардероб и коллекция", Ui.MenuIcon("shirt", ip), delegate { OpenShop(); });
            miAch = new ToolStripMenuItem("Достижения", Ui.MenuIcon("trophy", ip), delegate { OpenAchievements(); });
            ToolStripMenuItem miBoard = new ToolStripMenuItem("Лидерборд", Ui.MenuIcon("podium", ip), delegate { OpenLeaderboard(); });
            miQuests = new ToolStripMenuItem("Задания дня", Ui.MenuIcon("quest", ip), delegate { OpenQuests(); });
            ToolStripMenuItem miType = new ToolStripMenuItem("Скорость печати", Ui.MenuIcon("type", ip), delegate { OpenTyping(); });
            ToolStripMenuItem miStats = new ToolStripMenuItem("Статистика", Ui.MenuIcon("chart", ip), delegate { OpenStats(); });
            miChar = new ToolStripMenuItem("Персонаж", Ui.MenuIcon("user", ip));
            foreach (string id in Characters.Ids)
            {
                string who = id;
                ToolStripMenuItem it = new ToolStripMenuItem(Characters.Name(who));
                it.Tag = who;
                it.Click += delegate { SetCharacter(who); };
                miChar.DropDownItems.Add(it);
            }
            miChar.DropDown.Renderer = menu.Renderer;
            miChar.DropDown.BackColor = Ui.Panel;
            miChar.DropDown.Font = menu.Font;
            ((ToolStripDropDownMenu)miChar.DropDown).ShowImageMargin = false;
            ((ToolStripDropDownMenu)miChar.DropDown).ShowCheckMargin = true;
            miChar.DropDownOpening += delegate
            {
                foreach (ToolStripItem it in miChar.DropDownItems)
                {
                    ToolStripMenuItem mi = it as ToolStripMenuItem;
                    if (mi != null) mi.Checked = (string)mi.Tag == Game.S.Character;
                }
            };

            charSlider = new MenuSlider("Размер персонажа", MinScale, MaxScale, Game.S.Scale);
            charSlider.ValueChanged += SetScale;
            charSlider.Committed += Game.Save;
            counterSlider = new MenuSlider("Размер счётчика", MinCounterScale, MaxCounterScale, Game.S.CounterScale);
            counterSlider.ValueChanged += v => counter.SetScale(v);
            counterSlider.Committed += Game.Save;

            ToggleItem tAuto = new ToggleItem("Автозапуск с Windows", Ui.MenuIcon("power", ip), AutoStart.IsOn, v =>
            {
                try { AutoStart.Set(v); }
                catch (Exception ex) { MessageBox.Show("Не удалось изменить автозапуск: " + ex.Message, "BongoBro"); }
            });
            ToggleItem tTop = new ToggleItem("Поверх всех окон", Ui.MenuIcon("pin", ip), () => Game.S.TopMost, v =>
            {
                Game.S.TopMost = v;
                TopMost = v;
                counter.TopMost = v;
                Game.Save();
            });
            ToggleItem tCounter = new ToggleItem("Показывать счётчик", Ui.MenuIcon("counter", ip), () => Game.S.ShowCounter, v => { Game.S.ShowCounter = v; Game.Save(); });
            ToggleItem tShown = new ToggleItem("Показывать персонажа", Ui.MenuIcon("user", ip), () => shown, SetShown);
            ToggleItem tDay = new ToggleItem("Время суток", Ui.MenuIcon("sun", ip), () => Game.S.DayPhases, v => { Game.S.DayPhases = v; Game.Save(); });

            // sounds: key sound mode (radio), volume slider, event jingles
            ToolStripMenuItem miSound = new ToolStripMenuItem("Звуки", Ui.MenuIcon("sound", ip));
            foreach (string m in Sound.Modes)
            {
                string mode = m;
                string pack = Sound.PackItem(mode);
                ToolStripMenuItem it = new ToolStripMenuItem(Sound.ModeName(mode));
                it.Tag = mode;
                if (pack != null)
                {
                    // loot-box packs stay locked until they drop
                    bool owned = Game.S.Owned.Contains(pack);
                    it.Enabled = owned;
                    if (!owned) it.Text += "  (из лутбокса)";
                }
                it.Click += delegate { Game.S.SoundMode = mode; Game.Save(); Sound.Key(true); };
                miSound.DropDownItems.Add(it);
            }
            miSound.DropDownItems.Add(new ToolStripSeparator());
            MenuSlider volSlider = new MenuSlider("Громкость", 0f, 1f, Game.S.Volume);
            volSlider.ValueChanged += v => { Game.S.Volume = v; };
            volSlider.Committed += () => { Game.Save(); if (Game.S.SoundMode != "off") Sound.Key(true); else Sound.Event("item"); };
            miSound.DropDownItems.Add(volSlider.Host);
            miSound.DropDownItems.Add(new ToggleItem("Звуки лутбоксов и достижений", null, () => Game.S.EventSounds, v => { Game.S.EventSounds = v; Game.Save(); }));
            miSound.DropDown.Renderer = menu.Renderer;
            miSound.DropDown.BackColor = Ui.Panel;
            miSound.DropDown.Font = menu.Font;
            ((ToolStripDropDownMenu)miSound.DropDown).ShowImageMargin = false;
            ((ToolStripDropDownMenu)miSound.DropDown).ShowCheckMargin = true;
            miSound.DropDownOpening += delegate
            {
                volSlider.SetValue(Game.S.Volume);
                foreach (ToolStripItem it in miSound.DropDownItems)
                {
                    ToolStripMenuItem mi = it as ToolStripMenuItem;
                    if (mi != null && mi.Tag is string) mi.Checked = (string)mi.Tag == Game.S.SoundMode;
                }
            };

            miDev = new ToolStripMenuItem("Код разработчика…", Ui.MenuIcon("dev", ip), delegate { OpenDev(); });
            miUpdate = new ToolStripMenuItem("Проверить обновления", Ui.MenuIcon("update", ip), delegate { OpenUpdate(); });
            ToolStripMenuItem miReset = new ToolStripMenuItem("Вернуть в угол экрана", Ui.MenuIcon("reset", ip), delegate { SetShown(true); ResetPosition(); });
            ToolStripMenuItem miExit = new ToolStripMenuItem("Выход", Ui.MenuIcon("exit", ip), delegate { Close(); });

            menu.Items.AddRange(new ToolStripItem[] {
                header, new ToolStripSeparator(), miChar, miBox, miShop, miQuests, miType, miAch, miStats, miBoard, new ToolStripSeparator(),
                charSlider.Host, counterSlider.Host, new ToolStripSeparator(),
                miSound, tDay, tAuto, tTop, tCounter, tShown, miReset, new ToolStripSeparator(), miUpdate, miDev, miExit });

            menu.Opening += delegate
            {
                int n = Game.S.Boxes, gold = Game.S.GoldBoxes, ny = Game.S.NyBoxes;
                miBox.Text = Game.TotalBoxes == 0 ? "Лутбоксы"
                    : "Открыть лутбокс  (" + n + (gold > 0 ? " + " + gold + " зол." : "") + (ny > 0 ? " + " + ny + " нов." : "") + ")";
                miQuests.Text = "Задания дня  (" + Quests.DoneCount(Game.S) + "/" + Quests.Count + ")";
                miAch.Text = "Достижения  (" + Game.S.Achieved.Count + "/" + Achievement.All.Count + ")";
                miChar.Text = "Персонаж: " + Characters.Name(Game.S.Character);
                miDev.Text = Game.DevMode ? "Режим разработчика (вкл)" : "Код разработчика…";
                miUpdate.Text = Updater.Available ? "Обновить до версии " + Updater.LatestVersion : "Проверить обновления  (v" + Program.Version + ")";
                charSlider.SetValue(Game.S.Scale);
                counterSlider.SetValue(Game.S.CounterScale);
            };
            menu.Opened += delegate
            {
                using (GraphicsPath p = Art.RR(new RectangleF(0, 0, menu.Width, menu.Height), 10 * Ui.Dpi)) menu.Region = new Region(p);
            };
        }

        void BuildTray()
        {
            tray = new NotifyIcon();
            tray.Icon = Program.TrayIcon ?? SystemIcons.Application;
            tray.Text = "BongoBro";
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
            tray.DoubleClick += delegate { SetShown(!shown); };
            tray.BalloonTipClicked += delegate
            {
                if (balloonKind == "update") OpenUpdate();
                else if (balloonKind == "quests") OpenQuests();
                else if (balloonKind == "shop") OpenShop();
                else OpenLoot();
            };
        }
    }
}
