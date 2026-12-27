// The remapping rules. No Windows API calls here, so the tests can drive it
// without touching the real keyboard.
using System;
using System.Collections.Generic;

namespace MacKeys
{
    public enum AppKind { Other, Browser, Explorer, Terminal }

    public enum SystemCommand { None, Minimize, Lock, NextWindow, PauseChanged }

    public struct KeyAction
    {
        public int Vk;
        public bool Down;
        public KeyAction(int vk, bool down) { Vk = vk; Down = down; }
    }

    public class Result
    {
        public bool Suppress;                       // swallow the real key press
        public List<KeyAction> Keys = new List<KeyAction>(); // keys to send instead
        public SystemCommand Command;
    }

    public static class Vk
    {
        public const int Back = 0x08, Tab = 0x09, Enter = 0x0D, Esc = 0x1B, Space = 0x20;
        public const int End = 0x23, Home = 0x24, Left = 0x25, Up = 0x26, Right = 0x27, Down = 0x28;
        public const int PrintScreen = 0x2C, Insert = 0x2D, Delete = 0x2E;
        public const int LWin = 0x5B, RWin = 0x5C, F4 = 0x73, F11 = 0x7A;
        public const int LShift = 0xA0, RShift = 0xA1, LCtrl = 0xA2, RCtrl = 0xA3, LAlt = 0xA4, RAlt = 0xA5;
        public const int Period = 0xBE, Backtick = 0xC0, LeftBracket = 0xDB, RightBracket = 0xDD;
        public const int Mask = 0xE8; // unassigned key; stops a lone Alt release from opening menus
    }

    public class Engine
    {
        private readonly HashSet<int> phys = new HashSet<int>();      // modifiers physically held
        private readonly List<int> sent = new List<int>();            // modifiers Windows believes are held
        private readonly HashSet<int> swallowed = new HashSet<int>(); // keys we replaced
        private readonly HashSet<int> passed = new HashSet<int>();    // keys we let through
        private bool switching;                                       // Cmd+Tab switcher is open

        public bool Paused;
        public Func<AppKind> GetApp = delegate { return AppKind.Other; };

        // Where the Mac keys sit on a PC keyboard.
        private bool Cmd { get { return phys.Contains(Vk.LAlt) || phys.Contains(Vk.RAlt); } }
        private bool Opt { get { return phys.Contains(Vk.LWin) || phys.Contains(Vk.RWin); } }
        private bool Ctrl { get { return phys.Contains(Vk.LCtrl) || phys.Contains(Vk.RCtrl); } }
        private bool Shift { get { return phys.Contains(Vk.LShift) || phys.Contains(Vk.RShift); } }

        private static bool IsModifier(int vk)
        {
            return vk == Vk.LWin || vk == Vk.RWin || (vk >= Vk.LShift && vk <= Vk.RAlt);
        }

        public Result Process(int vk, bool down)
        {
            Result r = new Result();
            if (IsModifier(vk)) Modifier(vk, down, r);
            else Key(vk, down, r);
            return r;
        }

        // Forget everything and release what we were holding (lock screen, exit, etc).
        public List<KeyAction> Reset()
        {
            Result r = new Result();
            Sync(new List<int>(), r);
            phys.Clear();
            swallowed.Clear();
            passed.Clear();
            switching = false;
            return r.Keys;
        }

        private void Modifier(int vk, bool down, Result r)
        {
            // Released a key we never saw pressed (held before we started): leave it alone.
            if (!down && !phys.Contains(vk)) return;

            if (down) phys.Add(vk); else phys.Remove(vk);
            if (Paused)
            {
                // Pass straight through, but remember it so resuming can't leave it stuck.
                if (!down) sent.Remove(vk);
                else if (!sent.Contains(vk)) sent.Add(vk);
                return;
            }
            bool closingSwitcher = switching && !Cmd;
            if (closingSwitcher) switching = false;

            Sync(Desired(), r, !closingSwitcher);

            if (r.Keys.Count == 1 && r.Keys[0].Vk == vk && r.Keys[0].Down == down)
                r.Keys.Clear(); // identical to the real press, so let that through
            else
                r.Suppress = true;
        }

        private List<int> Desired()
        {
            List<int> want = new List<int>();
            AddShifts(want);
            if (phys.Contains(Vk.LCtrl) || (Cmd && !switching)) want.Add(Vk.LCtrl);
            if (phys.Contains(Vk.RCtrl)) want.Add(Vk.RCtrl);
            if (Opt || switching) want.Add(Vk.LAlt);
            return want;
        }

        private void AddShifts(List<int> list)
        {
            if (phys.Contains(Vk.LShift)) list.Add(Vk.LShift);
            if (phys.Contains(Vk.RShift)) list.Add(Vk.RShift);
        }

        private void Sync(List<int> want, Result r)
        {
            Sync(want, r, true);
        }

        private void Sync(List<int> want, Result r, bool mask)
        {
            for (int i = sent.Count - 1; i >= 0; i--)
            {
                int m = sent[i];
                if (want.Contains(m)) continue;
                if (mask && !Paused && (m == Vk.LAlt || m == Vk.LWin)) Tap(Vk.Mask, r);
                r.Keys.Add(new KeyAction(m, false));
                sent.RemoveAt(i);
            }
            foreach (int m in want)
            {
                if (sent.Contains(m)) continue;
                r.Keys.Add(new KeyAction(m, true));
                sent.Add(m);
            }
        }

        private static void Tap(int vk, Result r)
        {
            r.Keys.Add(new KeyAction(vk, true));
            r.Keys.Add(new KeyAction(vk, false));
        }

        // Press a shortcut with exactly these modifiers, then go back to what was held.
        private void Chord(Result r, int key, params int[] mods)
        {
            Sync(new List<int>(mods), r);
            Tap(key, r);
            Sync(Desired(), r);
        }

        // Same, but Shift stays as the user has it (so it still selects text).
        private void Move(Result r, int key, params int[] mods)
        {
            List<int> want = new List<int>(mods);
            AddShifts(want);
            Sync(want, r);
            Tap(key, r);
            Sync(Desired(), r);
        }

        private void Key(int vk, bool down, Result r)
        {
            if (!down)
            {
                bool wasPassed = passed.Remove(vk);
                if (swallowed.Remove(vk) && !wasPassed) r.Suppress = true;
                return;
            }

            bool repeat = swallowed.Contains(vk);

            // Control + Command + Esc turns the remapping on and off.
            if (vk == Vk.Esc && Ctrl && Cmd && !Opt)
            {
                swallowed.Add(vk);
                r.Suppress = true;
                if (repeat) return;
                Sync(new List<int>(), r);
                switching = false;
                Paused = !Paused;
                r.Command = SystemCommand.PauseChanged;
                return;
            }

            if (!Paused && !switching && (Cmd || Opt || Ctrl) && Shortcut(vk, repeat, r))
            {
                swallowed.Add(vk);
                r.Suppress = true;
                return;
            }

            passed.Add(vk);
        }

        // Returns false to let the key through with whatever modifiers are already held.
        private bool Shortcut(int vk, bool repeat, Result r)
        {
            if (Cmd && !Opt && !Ctrl) return CommandShortcut(vk, repeat, r);
            if (Opt && !Cmd && !Ctrl) return OptionShortcut(vk, r);
            if (Ctrl && !Cmd && !Opt) return ControlShortcut(vk, r);
            if (Cmd && Ctrl && !Opt) return ControlCommandShortcut(vk, repeat, r);
            if (Cmd && Opt && !Ctrl) return CommandOptionShortcut(vk, r);
            return false;
        }

        private bool CommandShortcut(int vk, bool repeat, Result r)
        {
            AppKind app = GetApp();
            bool shift = Shift;

            if (vk == Vk.Tab)
            {
                switching = true;
                Sync(Desired(), r); // swaps the held Ctrl for Alt until Command is released
                Tap(Vk.Tab, r);
                return true;
            }

            if (shift)
            {
                if (vk == 'Z') { Chord(r, 'Y', Vk.LCtrl); return true; }
                if (vk == 'C') { if (!repeat) Chord(r, 'V', Vk.LWin); return true; } // clipboard history
                if (vk == '3') { Chord(r, Vk.PrintScreen, Vk.LWin); return true; }
                if (vk == '4' || vk == '5') { Chord(r, 'S', Vk.LWin, Vk.LShift); return true; }
                if (app == AppKind.Browser || app == AppKind.Terminal)
                {
                    if (vk == Vk.LeftBracket) { Chord(r, Vk.Tab, Vk.LCtrl, Vk.LShift); return true; }
                    if (vk == Vk.RightBracket) { Chord(r, Vk.Tab, Vk.LCtrl); return true; }
                }
            }
            else
            {
                if (vk == Vk.Space) { if (!repeat) Chord(r, Vk.LWin); return true; }
                if (vk == 'Q') { if (!repeat) Chord(r, Vk.F4, Vk.LAlt); return true; }
                if (vk == 'H' || vk == 'M') { if (!repeat) r.Command = SystemCommand.Minimize; return true; }
                if (vk == Vk.Backtick) { if (!repeat) r.Command = SystemCommand.NextWindow; return true; }

                if (app == AppKind.Terminal)
                {
                    // Command copies and pastes; the real Control+C still interrupts.
                    if (vk == 'C') { Chord(r, Vk.Insert, Vk.LCtrl); return true; }
                    if (vk == 'V') { Chord(r, Vk.Insert, Vk.LShift); return true; }
                    if (vk == 'T' || vk == 'W' || vk == 'N' || vk == 'F') { Chord(r, vk, Vk.LCtrl, Vk.LShift); return true; }
                }
                if (app == AppKind.Explorer)
                {
                    if (vk == Vk.Back) { Chord(r, Vk.Delete); return true; }
                    if (vk == Vk.Up) { Chord(r, Vk.Up, Vk.LAlt); return true; }
                    if (vk == Vk.Down) { Chord(r, Vk.Enter); return true; }
                }
                if (app == AppKind.Browser || app == AppKind.Explorer)
                {
                    if (vk == Vk.LeftBracket) { Chord(r, Vk.Left, Vk.LAlt); return true; }
                    if (vk == Vk.RightBracket) { Chord(r, Vk.Right, Vk.LAlt); return true; }
                }
            }

            if (vk == Vk.Left) { Move(r, Vk.Home); return true; }
            if (vk == Vk.Right) { Move(r, Vk.End); return true; }
            if (vk == Vk.Up) { Move(r, Vk.Home, Vk.LCtrl); return true; }
            if (vk == Vk.Down) { Move(r, Vk.End, Vk.LCtrl); return true; }
            if (vk == Vk.Back)
            {
                if (app == AppKind.Terminal) Chord(r, Vk.Home, Vk.LCtrl); // PowerShell: delete to line start
                else
                {
                    Chord(r, Vk.Home, Vk.LShift);
                    Chord(r, Vk.Back);
                }
                return true;
            }
            return false;
        }

        private bool OptionShortcut(int vk, Result r)
        {
            if (vk == Vk.Left || vk == Vk.Right) { Move(r, vk, Vk.LCtrl); return true; }
            if (vk == Vk.Back || vk == Vk.Delete) { Chord(r, vk, Vk.LCtrl); return true; }
            return false;
        }

        private bool ControlShortcut(int vk, Result r)
        {
            if (Shift) return false;
            if (vk == Vk.Left || vk == Vk.Right) { Chord(r, vk, Vk.LWin, Vk.LCtrl); return true; }
            if (vk == Vk.Up) { Chord(r, Vk.Tab, Vk.LWin); return true; }
            return false;
        }

        private bool ControlCommandShortcut(int vk, bool repeat, Result r)
        {
            if (vk == 'Q')
            {
                if (!repeat)
                {
                    // The key releases happen on the lock screen where we can't see them.
                    r.Keys.AddRange(Reset());
                    r.Command = SystemCommand.Lock;
                }
                return true;
            }
            if (vk == Vk.Space) { if (!repeat) Chord(r, Vk.Period, Vk.LWin); return true; }
            if (vk == 'F') { if (!repeat) Chord(r, Vk.F11); return true; }
            return false;
        }

        private bool CommandOptionShortcut(int vk, Result r)
        {
            AppKind app = GetApp();
            if (vk == Vk.Esc) { Chord(r, Vk.Esc, Vk.LCtrl, Vk.LShift); return true; }
            if (app == AppKind.Browser && (vk == 'I' || vk == 'J')) { Chord(r, vk, Vk.LCtrl, Vk.LShift); return true; }
            if (app == AppKind.Browser || app == AppKind.Terminal)
            {
                if (vk == Vk.Left) { Chord(r, Vk.Tab, Vk.LCtrl, Vk.LShift); return true; }
                if (vk == Vk.Right) { Chord(r, Vk.Tab, Vk.LCtrl); return true; }
            }
            return false;
        }
    }
}
