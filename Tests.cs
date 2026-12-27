// Drives the engine with made-up key presses. Nothing is typed on the real keyboard.
using System;
using System.Collections.Generic;
using System.Text;
using MacKeys;

internal static class Tests
{
    private static int failures, total;

    // Plays a script such as "+cmd +left -left -cmd" and returns what Windows would receive.
    private static string Play(Engine e, string script)
    {
        StringBuilder seen = new StringBuilder();
        foreach (string step in script.Split(' '))
        {
            bool down = step[0] == '+';
            int vk = Code(step.Substring(1));
            Result r = e.Process(vk, down);
            foreach (KeyAction k in r.Keys)
                if (k.Vk != Vk.Mask) seen.Append((k.Down ? "+" : "-") + Name(k.Vk) + " ");
            if (!r.Suppress) seen.Append(step[0] + Name(vk) + " ");
            if (r.Command != SystemCommand.None) seen.Append(r.Command + " ");
        }
        return seen.ToString().Trim();
    }

    // Physical key names first, then the names Windows sees.
    private static readonly Dictionary<string, int> Names = new Dictionary<string, int>
    {
        { "ctrl", Vk.LCtrl }, { "rctrl", Vk.RCtrl }, { "alt", Vk.LAlt }, { "win", Vk.LWin }, { "shift", Vk.LShift },
        { "tab", Vk.Tab }, { "esc", Vk.Esc }, { "space", Vk.Space }, { "back", Vk.Back }, { "enter", Vk.Enter },
        { "left", Vk.Left }, { "right", Vk.Right }, { "up", Vk.Up }, { "down", Vk.Down },
        { "home", Vk.Home }, { "end", Vk.End }, { "ins", Vk.Insert }, { "del", Vk.Delete },
        { "f4", Vk.F4 }, { "prtsc", Vk.PrintScreen }, { "[", Vk.LeftBracket }, { "`", Vk.Backtick }
    };

    private static int Code(string name)
    {
        if (name == "cmd") return Vk.LAlt;   // physical Alt
        if (name == "opt") return Vk.LWin;   // physical Windows key
        int vk;
        return Names.TryGetValue(name, out vk) ? vk : name.ToUpperInvariant()[0];
    }

    private static string Name(int vk)
    {
        foreach (KeyValuePair<string, int> p in Names)
            if (p.Value == vk) return p.Key;
        return ((char)vk).ToString().ToLowerInvariant();
    }

    private static void Check(string label, AppKind app, string script, string expected)
    {
        Engine e = new Engine();
        e.GetApp = delegate { return app; };
        string actual = Play(e, script);
        total++;
        if (actual != expected)
        {
            failures++;
            Console.WriteLine("FAIL " + label + "\n  expected: " + expected + "\n  actual:   " + actual);
        }
    }

    // Random mashing: once every physical key is up, Windows must hold nothing.
    private static void Fuzz()
    {
        int[] keys = { Vk.LCtrl, Vk.RCtrl, Vk.LAlt, Vk.RAlt, Vk.LWin, Vk.RWin, Vk.LShift, Vk.RShift,
            Vk.Tab, Vk.Esc, Vk.Space, Vk.Back, Vk.Delete, Vk.Left, Vk.Right, Vk.Up, Vk.Down, 'C', 'V', 'Q', 'Z', 'M', 'T', 'I',
            '3', '4', Vk.LeftBracket, Vk.RightBracket, Vk.Backtick };

        for (int seed = 0; seed < 20000; seed++)
        {
            Random rand = new Random(seed);
            Engine e = new Engine();
            AppKind app = (AppKind)(seed % 4);
            e.GetApp = delegate { return app; };
            HashSet<int> held = new HashSet<int>(), windows = new HashSet<int>();
            bool locked = false;

            Action<int, bool> press = delegate(int vk, bool down)
            {
                Result r = e.Process(vk, down);
                foreach (KeyAction k in r.Keys)
                    if (k.Down) windows.Add(k.Vk); else windows.Remove(k.Vk);
                if (!r.Suppress) { if (down) windows.Add(vk); else windows.Remove(vk); }
                if (r.Command == SystemCommand.Lock) locked = true;
            };

            for (int i = 0; i < 40 && !locked; i++)
            {
                int vk = keys[rand.Next(i % 2 == 0 ? 8 : keys.Length)];
                bool down = !held.Contains(vk) || rand.Next(4) == 0; // sometimes auto-repeat
                if (down) held.Add(vk); else held.Remove(vk);
                press(vk, down);
            }
            // The lock screen takes the remaining releases, so there is nothing more to check.
            if (!locked)
                foreach (int vk in new List<int>(held)) press(vk, false);

            total++;
            if (windows.Count != 0 && !locked)
            {
                failures++;
                List<string> stuck = new List<string>();
                foreach (int vk in windows) stuck.Add(Name(vk));
                Console.WriteLine("FAIL fuzz seed " + seed + " stuck: " + string.Join(",", stuck.ToArray()));
                if (failures > 10) return;
            }
        }
    }

    private static int Main()
    {
        AppKind o = AppKind.Other, b = AppKind.Browser, x = AppKind.Explorer, t = AppKind.Terminal;

        Check("copy", o, "+cmd +c -c -cmd", "+ctrl +c -c -ctrl");
        Check("option is alt", o, "+opt +f -f -opt", "+alt +f -f -alt");
        Check("real ctrl untouched", t, "+ctrl +c -c -ctrl", "+ctrl +c -c -ctrl");
        Check("line start", o, "+cmd +left -left -cmd", "+ctrl -ctrl +home -home +ctrl -ctrl");
        Check("select to line end", o, "+cmd +shift +right -right -shift -cmd", "+ctrl +shift -ctrl +end -end +ctrl -shift -ctrl");
        Check("word jump", o, "+opt +left -left -opt", "+alt -alt +ctrl +left -left -ctrl +alt -alt");
        Check("delete to line start", o, "+cmd +back -back -cmd",
            "+ctrl -ctrl +shift +home -home -shift +ctrl -ctrl +back -back +ctrl -ctrl");
        Check("app switcher", o, "+cmd +tab -tab +tab -tab -cmd", "+ctrl -ctrl +alt +tab -tab +tab -tab -alt");
        Check("quit", o, "+cmd +q -q -cmd", "+ctrl -ctrl +alt +f4 -f4 -alt +ctrl -ctrl");
        Check("redo", o, "+cmd +shift +z -z -shift -cmd", "+ctrl +shift -shift +y -y +shift -shift -ctrl");
        Check("clipboard history", o, "+cmd +shift +c -c -shift -cmd",
            "+ctrl +shift -shift -ctrl +win +v -v -win +shift +ctrl -shift -ctrl");
        Check("spotlight", o, "+cmd +space -space -cmd", "+ctrl -ctrl +win -win +ctrl -ctrl");
        Check("snip", o, "+cmd +shift +4 -4 -shift -cmd", "+ctrl +shift -ctrl +win +s -s -win +ctrl -shift -ctrl");
        Check("terminal copy", t, "+cmd +c -c -cmd", "+ctrl +ins -ins -ctrl");
        Check("terminal paste", t, "+cmd +v -v -cmd", "+ctrl -ctrl +shift +ins -ins -shift +ctrl -ctrl");
        Check("recycle", x, "+cmd +back -back -cmd", "+ctrl -ctrl +del -del +ctrl -ctrl");
        Check("browser back", b, "+cmd +[ -[ -cmd", "+ctrl -ctrl +alt +left -left -alt +ctrl -ctrl");
        Check("minimize", o, "+cmd +m +m -m -cmd", "+ctrl Minimize -ctrl");
        Check("next window", o, "+cmd +` -` -cmd", "+ctrl NextWindow -ctrl");
        Check("lock", o, "+ctrl +cmd +q -q -cmd -ctrl", "+ctrl -ctrl Lock -alt -ctrl");
        Check("desktop switch", o, "+ctrl +right -right -ctrl", "+ctrl +win +right -right -win -ctrl");
        Check("ctrl released during cmd", o, "+cmd +ctrl -ctrl +c -c -cmd", "+ctrl +c -c -ctrl");
        Check("pause restores alt", o, "+ctrl +cmd +esc -esc -cmd -ctrl +alt -alt",
            "+ctrl -ctrl PauseChanged -alt -ctrl +alt -alt");

        Fuzz();

        Console.WriteLine((total - failures) + " of " + total + " checks passed");
        return failures == 0 ? 0 : 1;
    }
}
