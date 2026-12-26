using System;
using System.Runtime.InteropServices;
using System.Windows.Input;

namespace JustFps
{
    /// <summary>A keyboard shortcut that works in any app. Written as "Ctrl+Shift+F10"; empty = none.</summary>
    public static class Hotkey
    {
        public const int Message = 0x312;
        const int Id = 1;

        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);

        /// <summary>Replaces the current shortcut. False when Windows or another app already uses it.</summary>
        public static bool Register(IntPtr window, string shortcut)
        {
            UnregisterHotKey(window, Id);
            Key key;
            ModifierKeys mods;
            if (!Parse(shortcut, out key, out mods)) return shortcut == "";
            const uint noRepeat = 0x4000; // holding the keys down toggles once
            return RegisterHotKey(window, Id, (uint)mods | noRepeat, (uint)KeyInterop.VirtualKeyFromKey(key));
        }

        public static bool IsModifier(Key k)
        {
            return k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftShift || k == Key.RightShift
                || k == Key.LeftAlt || k == Key.RightAlt || k == Key.LWin || k == Key.RWin || k == Key.None;
        }

        /// <summary>
        /// The shortcut stops the key from reaching other apps, so keys needed for typing and playing
        /// are only accepted together with Ctrl or Alt.
        /// </summary>
        public static bool IsAllowed(Key k, ModifierKeys mods)
        {
            if (IsModifier(k)) return false;
            if ((mods & (ModifierKeys.Control | ModifierKeys.Alt)) != 0) return true;
            return (k >= Key.F1 && k <= Key.F24) || k == Key.Pause || k == Key.Scroll || k == Key.Insert
                || k == Key.Home || k == Key.End || k == Key.PageUp || k == Key.PageDown;
        }

        public static string Write(Key k, ModifierKeys mods)
        {
            return ((mods & ModifierKeys.Control) != 0 ? "Ctrl+" : "") + ((mods & ModifierKeys.Alt) != 0 ? "Alt+" : "")
                + ((mods & ModifierKeys.Shift) != 0 ? "Shift+" : "") + ((mods & ModifierKeys.Windows) != 0 ? "Win+" : "") + k;
        }

        public static bool Parse(string text, out Key key, out ModifierKeys mods)
        {
            key = Key.None;
            mods = ModifierKeys.None;
            var parts = text.Split('+');
            for (int i = 0; i < parts.Length - 1; i++)
                switch (parts[i])
                {
                    case "Ctrl": mods |= ModifierKeys.Control; break;
                    case "Alt": mods |= ModifierKeys.Alt; break;
                    case "Shift": mods |= ModifierKeys.Shift; break;
                    case "Win": mods |= ModifierKeys.Windows; break;
                    default: return false;
                }
            return Enum.TryParse(parts[parts.Length - 1], out key) && Enum.IsDefined(typeof(Key), key) && IsAllowed(key, mods);
        }

        /// <summary>The shortcut as printed on the user's own keyboard, for example "Ctrl + Shift + 1".</summary>
        public static string Display(string text)
        {
            Key key;
            ModifierKeys mods;
            if (!Parse(text, out key, out mods)) return "Not set";
            string name = key.ToString();
            if (key >= Key.D0 && key <= Key.D9) name = name.Substring(1);
            else if (key == Key.PageDown) name = "PageDown"; // these keys have a second, odd name
            else if (key == Key.PageUp) name = "PageUp";
            else if (name.StartsWith("Oem"))
            {
                uint c = MapVirtualKey((uint)KeyInterop.VirtualKeyFromKey(key), 2) & 0xFFFF;
                if (c > 32) name = ((char)c).ToString();
            }
            string prefix = Write(Key.A, mods);
            return prefix.Substring(0, prefix.Length - 1).Replace("+", " + ") + name;
        }
    }
}
