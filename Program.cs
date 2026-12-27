// Windows side: keyboard hook, key sending and the tray icon.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MacKeys
{
    internal static class Native
    {
        public delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
        public delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Explicit)]
        public struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi; // sets the union's size
            [FieldOffset(0)] public KEYBDINPUT ki;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT { public uint type; public InputUnion u; }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] public static extern uint SendInput(uint count, INPUT[] inputs, int size);
        [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint type);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool LockWorkStation();
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    }

    internal class App : ApplicationContext
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private static readonly IntPtr Marker = new IntPtr(0x4D41434B); // tags our own key presses

        private readonly Engine engine = new Engine();
        private readonly Control ui = new Control();
        private readonly Native.HookProc proc; // kept in a field so it isn't garbage collected
        private readonly IntPtr hook;
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly MenuItem pauseItem, startupItem;
        private IntPtr lastWindow;
        private AppKind lastKind;
        private bool altGr;
        private Form help;

        public App(bool useWindowsLayout)
        {
            ui.CreateControl();
            IntPtr unused = ui.Handle;

            engine.GetApp = ForegroundKind;
            engine.Paused = useWindowsLayout;
            proc = Hook;
            hook = Native.SetWindowsHookEx(13, proc, Native.GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());

            ContextMenu menu = new ContextMenu();
            menu.MenuItems.Add("Shortcut list", delegate { ShowHelp(); });
            pauseItem = menu.MenuItems.Add("Use Windows layout  (Ctrl + Alt + Esc)", delegate { TogglePause(); });
            startupItem = menu.MenuItems.Add("Ask me when Windows starts", delegate { ToggleStartup(); });
            startupItem.Checked = StartupEnabled();
            menu.MenuItems.Add("-");
            menu.MenuItems.Add("Exit", delegate { ExitThread(); });

            tray.ContextMenu = menu;
            tray.DoubleClick += delegate { ShowHelp(); };
            UpdateTray();
            tray.Visible = true;
            tray.ShowBalloonTip(5000, useWindowsLayout ? "Windows layout" : "Mac layout",
                useWindowsLayout ? "Your keyboard works as usual. Press Ctrl + Alt + Esc to switch to Mac."
                    : "The Alt key next to Space now works like Command. Double-click the tray icon for the shortcut list.",
                ToolTipIcon.Info);

            SystemEvents.SessionSwitch += OnSessionSwitch;
        }

        protected override void ExitThreadCore()
        {
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            Native.UnhookWindowsHookEx(hook);
            Send(engine.Reset());
            tray.Visible = false;
            tray.Dispose();
            base.ExitThreadCore();
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            ui.BeginInvoke((MethodInvoker)delegate { Send(engine.Reset()); });
        }

        private IntPtr Hook(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                try
                {
                    Native.KBDLLHOOKSTRUCT k = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
                    int msg = wParam.ToInt32();
                    bool down = msg == 0x100 || msg == 0x104;

                    // Skip injected keys (ours and other programs') and AltGr, which
                    // arrives as a fake Ctrl (scan code 0x21D) followed by right Alt.
                    bool skip = (k.flags & 0x10) != 0;
                    if (!skip && k.scanCode == 0x21D) { altGr = down; skip = true; }
                    if (!skip && k.vkCode == Vk.RAlt && altGr) skip = true;

                    if (!skip)
                    {
                        Result r = engine.Process((int)k.vkCode, down);
                        Send(r.Keys);
                        if (r.Command != SystemCommand.None) Run(r.Command);
                        if (r.Suppress) return new IntPtr(1);
                    }
                }
                catch (Exception ex)
                {
                    // Never let an error leave keys stuck down.
                    Trace.WriteLine(ex.ToString());
                    Send(engine.Reset());
                }
            }
            return Native.CallNextHookEx(hook, code, wParam, lParam);
        }

        private static void Send(List<KeyAction> keys)
        {
            if (keys.Count == 0) return;
            Native.INPUT[] inputs = new Native.INPUT[keys.Count];
            for (int i = 0; i < keys.Count; i++)
            {
                int vk = keys[i].Vk;
                uint flags = keys[i].Down ? 0u : 2u;
                bool extended = (vk >= 0x21 && vk <= 0x28) || (vk >= 0x2C && vk <= 0x2E) ||
                                vk == Vk.LWin || vk == Vk.RWin || vk == Vk.RCtrl || vk == Vk.RAlt;
                if (extended) flags |= 1u;
                inputs[i].type = 1;
                inputs[i].u.ki.wVk = (ushort)vk;
                inputs[i].u.ki.wScan = (ushort)Native.MapVirtualKey((uint)vk, 0);
                inputs[i].u.ki.dwFlags = flags;
                inputs[i].u.ki.dwExtraInfo = Marker;
            }
            Native.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Native.INPUT)));
        }

        private AppKind ForegroundKind()
        {
            IntPtr hwnd = Native.GetForegroundWindow();
            if (hwnd == lastWindow) return lastKind;

            AppKind kind = AppKind.Other;
            try
            {
                uint pid;
                Native.GetWindowThreadProcessId(hwnd, out pid);
                using (Process p = Process.GetProcessById((int)pid))
                {
                    switch (p.ProcessName.ToLowerInvariant())
                    {
                        case "chrome": case "msedge": case "firefox": case "brave":
                        case "opera": case "vivaldi": case "arc":
                            kind = AppKind.Browser; break;
                        case "explorer":
                            kind = AppKind.Explorer; break;
                        case "windowsterminal": case "cmd": case "powershell": case "pwsh":
                        case "conhost": case "mintty": case "wezterm-gui": case "alacritty":
                            kind = AppKind.Terminal; break;
                    }
                }
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }

            lastWindow = hwnd;
            lastKind = kind;
            return kind;
        }

        private void Run(SystemCommand command)
        {
            // Done after the hook returns so typing is never held up.
            IntPtr hwnd = Native.GetForegroundWindow();
            ui.BeginInvoke((MethodInvoker)delegate
            {
                if (command == SystemCommand.Minimize) Native.ShowWindow(hwnd, 6);
                else if (command == SystemCommand.Lock) Native.LockWorkStation();
                else if (command == SystemCommand.NextWindow) NextWindow(hwnd);
                else if (command == SystemCommand.PauseChanged) UpdateTray();
            });
        }

        // Command+` : cycle through the windows of the current program.
        private static void NextWindow(IntPtr current)
        {
            uint pid;
            Native.GetWindowThreadProcessId(current, out pid);
            IntPtr target = IntPtr.Zero;
            Native.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                uint other;
                Native.GetWindowThreadProcessId(h, out other);
                if (h == current || other != pid || !Native.IsWindowVisible(h)) return true;
                if (Native.GetWindowTextLength(h) == 0 || (Native.GetWindowLong(h, -20) & 0x80) != 0) return true;
                StringBuilder cls = new StringBuilder(64);
                Native.GetClassName(h, cls, cls.Capacity);
                if (cls.ToString() == "Progman") return true; // the desktop
                target = h; // keep the last one: the least recently used
                return true;
            }, IntPtr.Zero);

            if (target == IntPtr.Zero) return;
            if (Native.IsIconic(target)) Native.ShowWindow(target, 9);
            Native.SetForegroundWindow(target);
        }

        private void TogglePause()
        {
            Send(engine.Reset());
            engine.Paused = !engine.Paused;
            UpdateTray();
        }

        private void UpdateTray()
        {
            pauseItem.Checked = engine.Paused;
            Icon old = tray.Icon;
            tray.Icon = MakeIcon(engine.Paused);
            if (old != null) old.Dispose();
            tray.Text = engine.Paused ? "MacKeys (Windows layout)" : "MacKeys (Mac layout)";
        }

        private static Icon MakeIcon(bool paused)
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            using (Font font = new Font("Segoe UI Symbol", 22, FontStyle.Bold, GraphicsUnit.Pixel))
            using (StringFormat center = new StringFormat())
            using (Brush back = new SolidBrush(paused ? Color.Gray : Color.FromArgb(0, 110, 230)))
            {
                center.Alignment = center.LineAlignment = StringAlignment.Center;
                g.FillRectangle(back, 0, 0, 32, 32);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.DrawString("\u2318", font, Brushes.White, new RectangleF(0, 0, 32, 32), center);
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        private static string InstalledPath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MacKeys", "MacKeys.exe");
        }

        internal static bool StartupEnabled()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
                return key != null && key.GetValue("MacKeys") != null;
        }

        // Copies the program somewhere permanent, so moving the download doesn't break startup.
        internal static void SetStartup(bool on)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (!on) key.DeleteValue("MacKeys", false);
                    else
                    {
                        string target = InstalledPath();
                        if (!string.Equals(Application.ExecutablePath, target, StringComparison.OrdinalIgnoreCase))
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(target));
                            File.Copy(Application.ExecutablePath, target, true);
                        }
                        key.SetValue("MacKeys", "\"" + target + "\"");
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Couldn't change the startup setting:\n" + ex.Message, "MacKeys");
            }
        }

        private void ToggleStartup()
        {
            SetStartup(!startupItem.Checked);
            startupItem.Checked = StartupEnabled();
        }

        private void ShowHelp()
        {
            if (help == null || help.IsDisposed)
            {
                help = new Form();
                help.Text = "MacKeys shortcuts";
                help.ClientSize = new Size(620, 640);
                help.StartPosition = FormStartPosition.CenterScreen;
                TextBox box = new TextBox();
                box.Multiline = true;
                box.ReadOnly = true;
                box.ScrollBars = ScrollBars.Vertical;
                box.Dock = DockStyle.Fill;
                box.Font = new Font("Consolas", 10);
                box.BackColor = Color.White;
                box.Text = HelpText.Replace("\r", "").Replace("\n", "\r\n");
                box.Select(0, 0);
                help.Controls.Add(box);
            }
            help.Show();
            help.Activate();
        }

        private const string HelpText =
@"WHERE THE KEYS ARE (your keyboard -> acts as on a Mac)
  Alt  (next to Space)   Command
  Windows key            Option
  Ctrl                   Control

EVERYDAY
  Cmd + C V X Z A S F    copy, paste, cut, undo, select all, save, find
  Cmd + T W N R L        new tab, close tab, new window, reload, address bar
  Cmd + Shift + Z        redo
  Cmd + Shift + C        clipboard history
  Cmd + click            Ctrl + click

APPS AND WINDOWS
  Cmd + Tab              switch apps
  Cmd + `                next window of the same app
  Cmd + Q                quit
  Cmd + M  or  Cmd + H   minimize
  Cmd + Space            Start search (like Spotlight)
  Ctrl + Up              Task View (like Mission Control)
  Ctrl + Left / Right    previous / next virtual desktop
  Cmd + Option + Esc     Task Manager
  Ctrl + Cmd + Q         lock screen
  Ctrl + Cmd + F         full screen
  Ctrl + Cmd + Space     emoji picker

TEXT  (add Shift to select)
  Cmd + Left / Right     start / end of line
  Cmd + Up / Down        top / bottom of document
  Option + Left / Right  jump by word
  Option + Backspace     delete word
  Cmd + Backspace        delete to start of line

SCREENSHOTS
  Cmd + Shift + 3        whole screen, saved to Pictures\Screenshots
  Cmd + Shift + 4 or 5   snip a region

FILE EXPLORER
  Cmd + Backspace        move to Recycle Bin
  Cmd + Up / Down        parent folder / open
  Cmd + [ / ]            back / forward

BROWSERS
  Cmd + [ / ]            back / forward
  Cmd + Shift + [ / ]    previous / next tab
  Cmd + Option + I       developer tools

TERMINAL
  Cmd + C / V            copy / paste
  Ctrl + C               still interrupts

MACKEYS
  Ctrl + Cmd + Esc       switch between Mac and Windows layout
";

        [STAThread]
        private static int Main(string[] args)
        {
            // --check: confirm the keyboard hook can be installed, then quit.
            if (args.Length == 1 && args[0] == "--check")
            {
                Native.HookProc pass = delegate(int c, IntPtr w, IntPtr l) { return Native.CallNextHookEx(IntPtr.Zero, c, w, l); };
                IntPtr h = Native.SetWindowsHookEx(13, pass, Native.GetModuleHandle(null), 0);
                if (h == IntPtr.Zero) return 1;
                Native.UnhookWindowsHookEx(h);
                return Marshal.SizeOf(typeof(Native.INPUT)) == (IntPtr.Size == 8 ? 40 : 28) ? 0 : 2;
            }

            bool first;
            using (Mutex mutex = new Mutex(true, "MacKeys.SingleInstance", out first))
            {
                if (!first)
                {
                    MessageBox.Show("MacKeys is already running. Look for the \u2318 icon near the clock.", "MacKeys");
                    return 0;
                }
                Native.SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                // Windows layout unless Mac is picked, so closing the window changes nothing.
                bool useWindowsLayout;
                using (Chooser chooser = new Chooser())
                {
                    DialogResult choice = chooser.ShowDialog();
                    useWindowsLayout = choice != DialogResult.Yes;
                    if (choice != DialogResult.Cancel) App.SetStartup(chooser.AskAtStartup);
                }
                Application.Run(new App(useWindowsLayout));
                return 0;
            }
        }
    }
}
