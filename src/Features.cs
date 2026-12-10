using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;

namespace BongoBro
{
    // A seasonal event: limited-time items dropping from special loot boxes during its period.
    public class SeasonEvent
    {
        public string Id;        // "ny", "love" — stored on items and boxes, never renamed
        public string Name;      // "Новый год"
        public string BoxAdj;    // "Новогодний" — adjective for "… лутбокс"
        public string Period;    // human-readable dates for balloons and footers
        public Color TabColor;   // wardrobe tab accent
        public Func<DateTime, bool> InSeason;
        public bool? DevOverride;   // developer mode can force it on or off

        public bool Active { get { return DevOverride.HasValue ? DevOverride.Value : InSeason(DateTime.Today); } }

        public SeasonEvent(string id, string name, string boxAdj, string period, Color tabColor, Func<DateTime, bool> inSeason)
        {
            Id = id; Name = name; BoxAdj = boxAdj; Period = period; TabColor = tabColor; InSeason = inSeason;
        }
    }

    // Registry of all seasonal events. NewYear stays as a shim over the "ny" entry.
    public static class Seasons
    {
        public static readonly SeasonEvent NewYearEv = new SeasonEvent("ny", "Новый год", "Новогодний", "с 15 декабря по 15 января",
            Color.FromArgb(236, 64, 70),
            d => (d.Month == 12 && d.Day >= 15) || (d.Month == 1 && d.Day <= 15));
        public static readonly SeasonEvent ValentineEv = new SeasonEvent("love", "День влюблённых", "Сердечный", "с 7 по 21 февраля",
            Color.FromArgb(255, 110, 170),
            d => d.Month == 2 && d.Day >= 7 && d.Day <= 21);
        public static readonly SeasonEvent[] All = { NewYearEv, ValentineEv };

        // the event running right now, or null
        public static SeasonEvent Current
        {
            get
            {
                foreach (SeasonEvent e in All) if (e.Active) return e;
                return null;
            }
        }

        public static SeasonEvent Get(string id)
        {
            foreach (SeasonEvent e in All) if (e.Id == id) return e;
            return null;
        }
    }

    // The New Year event runs from 15 December to 15 January.
    public static class NewYear
    {
        public static bool? DevOverride
        {
            get { return Seasons.NewYearEv.DevOverride; }
            set { Seasons.NewYearEv.DevOverride = value; }
        }

        public static bool Active { get { return Seasons.NewYearEv.Active; } }

        public const string Period = "с 15 декабря по 15 января";
    }

    public class Quest
    {
        public int Index;
        public string Text;
        public long Target;
        public Func<SaveData, long> Progress;
    }

    // Three random quests a day, the same for everybody on that date. Each one gives a loot box,
    // finishing all three gives one more.
    public static class Quests
    {
        public const int Count = 3, BonusBoxes = 1;

        // raised when a quest is finished (its reward is already granted); allDone = it was the last one
        public static event Action<Quest, bool> Completed;

        static string builtFor;
        static List<Quest> today = new List<Quest>();
        static string todayChar;

        static string TodayKey { get { return DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); } }

        public static List<Quest> Today { get { Build(); return today; } }

        // character of today's "play as" quest, or null
        public static string Character { get { Build(); return todayChar; } }

        public static DateTime ResetAt { get { return DateTime.Today.AddDays(1); } }

        static void Build()
        {
            string key = TodayKey;
            if (builtFor == key) return;
            builtFor = key;
            today = new List<Quest>();
            todayChar = null;
            DateTime d = DateTime.Today;
            Random rnd = new Random(d.Year * 10000 + d.Month * 100 + d.Day);
            List<int> kinds = new List<int> { 0, 1, 2, 3, 4 };
            for (int i = 0; i < Count; i++)
            {
                int k = kinds[rnd.Next(kinds.Count)];
                kinds.Remove(k);
                Quest q = new Quest();
                q.Index = i;
                switch (k)
                {
                    case 0:
                        q.Target = new[] { 3000, 5000, 8000 }[rnd.Next(3)];
                        q.Text = "Нажать " + Ui.Num(q.Target) + " клавиш";
                        q.Progress = s => s.QKeys;
                        break;
                    case 1:
                        q.Target = new[] { 300, 600, 1000 }[rnd.Next(3)];
                        q.Text = "Кликнуть мышью " + Ui.Num(q.Target) + " раз";
                        q.Progress = s => s.QClicks;
                        break;
                    case 2:
                        todayChar = Characters.Ids[rnd.Next(Characters.Ids.Length)];
                        q.Target = 1000;
                        q.Text = "Нажать 1 000 клавиш за " + Characters.NameWhom(todayChar);
                        q.Progress = s => s.QCharKeys;
                        break;
                    case 3:
                        q.Target = new[] { 150, 200, 250 }[rnd.Next(3)];
                        q.Text = "Разогнаться до " + q.Target + " нажатий в минуту";
                        q.Progress = s => s.QKpm;
                        break;
                    default:
                        q.Target = 1 + rnd.Next(2);
                        q.Text = q.Target == 1 ? "Открыть лутбокс" : "Открыть " + q.Target + " лутбокса";
                        q.Progress = s => s.QOpened;
                        break;
                }
                today.Add(q);
            }
        }

        public static bool IsDone(SaveData s, Quest q) { return (s.QDone & (1 << q.Index)) != 0; }

        public static int DoneCount(SaveData s)
        {
            Refresh(s);
            int n = 0;
            foreach (Quest q in Today) if (IsDone(s, q)) n++;
            return n;
        }

        // starts a new set of quests when the date changes
        public static void Refresh(SaveData s)
        {
            Build();
            if (s.QDay == builtFor) return;
            s.QDay = builtFor;
            s.QKeys = s.QClicks = s.QCharKeys = 0;
            s.QKpm = s.QOpened = s.QDone = 0;
            Game.Dirty = true;
        }

        public static void OnKey(SaveData s)
        {
            Refresh(s);
            s.QKeys++;
            if (s.Character == todayChar) s.QCharKeys++;
            Check(s);
        }

        public static void OnClick(SaveData s) { Refresh(s); s.QClicks++; Check(s); }

        public static void OnKpm(SaveData s, int kpm)
        {
            Refresh(s);
            if (kpm <= s.QKpm) return;
            s.QKpm = kpm;
            Check(s);
        }

        public static void OnBoxOpened(SaveData s) { Refresh(s); s.QOpened++; Check(s); }

        static void Check(SaveData s)
        {
            foreach (Quest q in today)
            {
                if (IsDone(s, q) || q.Progress(s) < q.Target) continue;
                s.QDone |= 1 << q.Index;
                s.Boxes++;
                bool all = (s.QDone & ((1 << Count) - 1)) == (1 << Count) - 1;
                if (all) s.Boxes += BonusBoxes;
                Game.ClampBoxes();
                Game.Save();
                if (Completed != null) Completed(q, all);
            }
        }

        // developer mode: finish every quest of the day
        public static void CompleteAll(SaveData s)
        {
            Refresh(s);
            s.QKeys = s.QClicks = s.QCharKeys = 1000000;
            s.QKpm = 10000;
            s.QOpened = 100;
            Check(s);
        }
    }

    // Three bigger quests a week (Monday to Sunday), the same for everybody that week.
    // Each one pays two loot boxes, finishing all three pays a gold box.
    public static class WeeklyQuests
    {
        public const int Count = 3;

        // raised when a weekly quest is finished (its reward is already granted); allDone = it was the last one
        public static event Action<Quest, bool> Completed;

        static string builtFor;
        static List<Quest> week = new List<Quest>();
        static string weekChar;

        static string WeekKey
        {
            get
            {
                DateTime d = DateTime.Today;
                int w = CultureInfo.InvariantCulture.Calendar.GetWeekOfYear(d, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
                return d.Year + "-W" + w;
            }
        }

        public static List<Quest> ThisWeek { get { Build(); return week; } }

        // character of this week's "play as" quest, or null
        public static string Character { get { Build(); return weekChar; } }

        public static DateTime ResetAt
        {
            get
            {
                DateTime d = DateTime.Today;
                return d.AddDays(7 - ((int)d.DayOfWeek + 6) % 7).Date;
            }
        }

        static void Build()
        {
            string key = WeekKey;
            if (builtFor == key) return;
            builtFor = key;
            week = new List<Quest>();
            weekChar = null;
            DateTime d = DateTime.Today;
            int w = CultureInfo.InvariantCulture.Calendar.GetWeekOfYear(d, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
            Random rnd = new Random(d.Year * 1000 + w);
            List<int> kinds = new List<int> { 0, 1, 2, 3, 4 };
            for (int i = 0; i < Count; i++)
            {
                int k = kinds[rnd.Next(kinds.Count)];
                kinds.Remove(k);
                Quest q = new Quest();
                q.Index = i;
                switch (k)
                {
                    case 0:
                        q.Target = new[] { 20000, 35000, 50000 }[rnd.Next(3)];
                        q.Text = "Нажать " + Ui.Num(q.Target) + " клавиш";
                        q.Progress = s => s.WKeys;
                        break;
                    case 1:
                        q.Target = new[] { 1500, 2500, 4000 }[rnd.Next(3)];
                        q.Text = "Кликнуть мышью " + Ui.Num(q.Target) + " раз";
                        q.Progress = s => s.WClicks;
                        break;
                    case 2:
                        weekChar = Characters.Ids[rnd.Next(Characters.Ids.Length)];
                        q.Target = 5000;
                        q.Text = "Нажать 5 000 клавиш за " + Characters.NameWhom(weekChar);
                        q.Progress = s => s.WCharKeys;
                        break;
                    case 3:
                        q.Target = new[] { 250, 300, 350 }[rnd.Next(3)];
                        q.Text = "Разогнаться до " + q.Target + " нажатий в минуту";
                        q.Progress = s => s.WKpm;
                        break;
                    default:
                        q.Target = 2 + rnd.Next(2);
                        q.Text = "Открыть " + q.Target + " лутбокса";
                        q.Progress = s => s.WOpened;
                        break;
                }
                week.Add(q);
            }
        }

        public static bool IsDone(SaveData s, Quest q) { return (s.WDone & (1 << q.Index)) != 0; }

        public static int DoneCount(SaveData s)
        {
            Refresh(s);
            int n = 0;
            foreach (Quest q in ThisWeek) if (IsDone(s, q)) n++;
            return n;
        }

        // starts a new set of quests when the week changes
        public static void Refresh(SaveData s)
        {
            Build();
            if (s.WWeek == builtFor) return;
            s.WWeek = builtFor;
            s.WKeys = s.WClicks = s.WCharKeys = 0;
            s.WKpm = s.WOpened = s.WDone = 0;
            Game.Dirty = true;
        }

        public static void OnKey(SaveData s)
        {
            Refresh(s);
            s.WKeys++;
            if (s.Character == weekChar) s.WCharKeys++;
            Check(s);
        }

        public static void OnClick(SaveData s) { Refresh(s); s.WClicks++; Check(s); }

        public static void OnKpm(SaveData s, int kpm)
        {
            Refresh(s);
            if (kpm <= s.WKpm) return;
            s.WKpm = kpm;
            Check(s);
        }

        public static void OnBoxOpened(SaveData s) { Refresh(s); s.WOpened++; Check(s); }

        static void Check(SaveData s)
        {
            foreach (Quest q in week)
            {
                if (IsDone(s, q) || q.Progress(s) < q.Target) continue;
                s.WDone |= 1 << q.Index;
                s.Boxes += 2;
                bool all = (s.WDone & ((1 << Count) - 1)) == (1 << Count) - 1;
                if (all) s.GoldBoxes++;
                Game.ClampBoxes();
                Game.Save();
                if (Completed != null) Completed(q, all);
            }
        }

        // developer mode: finish every quest of the week
        public static void CompleteAll(SaveData s)
        {
            Refresh(s);
            s.WKeys = s.WClicks = s.WCharKeys = 1000000;
            s.WKpm = 10000;
            s.WOpened = 100;
            Check(s);
        }
    }

    // Pets grow while they are worn: one experience point per key press.
    public static class PetLevels
    {
        public const int Max = 3;
        static readonly long[] Need = { 0, 5000, 20000 };
        static readonly string[] Names = { "Малыш", "Подросток", "Взрослый" };

        public static event Action<string, int> LevelUp;

        public static long Xp(SaveData s, string pet)
        {
            long x;
            return pet != null && s.PetXp.TryGetValue(pet, out x) ? x : 0;
        }

        public static int Level(long xp)
        {
            int l = 1;
            for (int i = 1; i < Need.Length; i++) if (xp >= Need[i]) l = i + 1;
            return l;
        }

        public static int LevelOf(SaveData s, string pet) { return Level(Xp(s, pet)); }

        public static string Name(int level) { return Names[Math.Max(1, Math.Min(Max, level)) - 1]; }

        // 0..1 towards the next level, 1 at the top level
        public static float Progress(long xp)
        {
            int l = Level(xp);
            if (l >= Max) return 1f;
            return (xp - Need[l - 1]) / (float)(Need[l] - Need[l - 1]);
        }

        public static long ToNext(long xp)
        {
            int l = Level(xp);
            return l >= Max ? 0 : Need[l] - xp;
        }

        public static void AddXp(SaveData s)
        {
            if (s.Pet == null) return;
            long x = Xp(s, s.Pet);
            int before = Level(x);
            s.PetXp[s.Pet] = x + 1;
            int after = Level(x + 1);
            if (after > before && LevelUp != null) LevelUp(s.Pet, after);
        }

        // developer mode helper
        public static void Give(SaveData s, string pet, long xp)
        {
            if (pet == null) return;
            long x = Xp(s, pet);
            int before = Level(x);
            s.PetXp[pet] = x + xp;
            if (Level(x + xp) > before && LevelUp != null) LevelUp(pet, Level(x + xp));
        }
    }

    // Keys per day and per key, for the statistics window. Only counts are kept, never the order of keys.
    public static class Stats
    {
        static DateTime day;
        static string dayKey;

        public static string DayKey(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

        public static void CountKey(SaveData s, int vk)
        {
            if (DateTime.Today != day) { day = DateTime.Today; dayKey = DayKey(day); }
            long n;
            s.History.TryGetValue(dayKey, out n);
            s.History[dayKey] = n + 1;
            s.KeyCounts.TryGetValue(vk, out n);
            s.KeyCounts[vk] = n + 1;
        }

        public static long KeysOn(SaveData s, DateTime d)
        {
            long n;
            return s.History.TryGetValue(DayKey(d), out n) ? n : 0;
        }
    }
}
