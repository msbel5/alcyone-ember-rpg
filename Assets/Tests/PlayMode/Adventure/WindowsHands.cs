using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>
    /// The keyboard and the mouse of this computer, pressed through Windows. Only while the game is the window in front:
    /// another window or F12 ends the run.
    /// </summary>
    internal static class WindowsHands
    {
        public sealed class Stopped : Exception
        {
            public Stopped(string why) : base(why) { }
        }

        private static readonly HashSet<ButtonControl> Down = new HashSet<ButtonControl>();
        private static IntPtr s_game;

        public static void MustBeFree()
        {
            var front = GetForegroundWindow();
            GetWindowThreadProcessId(front, out uint owner);
            if (owner != GetCurrentProcessId()) throw new Stopped("another window came to the front");
            if (GetAsyncKeyState(0x7B) < 0) throw new Stopped("F12 was pressed");
            s_game = front;
        }

        public static void Press(ButtonControl button, bool down)
        {
            if (down) MustBeFree();
            if (down && !(button is KeyControl) && GetCursorPos(out var at) && WindowFromPoint(at) != s_game) throw new Stopped("another window covers the game");
            if (down) Down.Add(button);
            else Down.Remove(button);
            if (button is KeyControl key) Send(new Event { Type = 1, Scan = (ushort)key.scanCode, KeyFlags = down ? 8u : 10u }); // by its place on the board
            else if (button == Mouse.current.leftButton) Send(new Event { MouseFlags = down ? 2u : 4u });
            else if (button == Mouse.current.rightButton) Send(new Event { MouseFlags = down ? 8u : 16u });
            else throw new ArgumentException(button.name);
        }

        /// <summary>A letter as Windows hands it over, whatever the layout of the keyboard.</summary>
        public static void Type(char letter)
        {
            MustBeFree();
            Send(new Event { Type = 1, Scan = letter, KeyFlags = 4u });
            Send(new Event { Type = 1, Scan = letter, KeyFlags = 6u });
        }

        public static void LetGo()
        {
            foreach (var button in Down.ToList()) Press(button, false);
        }

        public static void Move(float right, float up)
        {
            MustBeFree();
            Send(new Event { Dx = Mathf.RoundToInt(right), Dy = -Mathf.RoundToInt(up), MouseFlags = 1u });
        }

        public static void Scroll(int notches)
        {
            MustBeFree();
            Send(new Event { Data = notches * 120, MouseFlags = 0x0800u });
        }

        public static void PointAt(Vector2 fromTheUpperLeft)
        {
            MustBeFree();
            var at = new Point { X = Mathf.RoundToInt(fromTheUpperLeft.x), Y = Mathf.RoundToInt(fromTheUpperLeft.y) };
            ClientToScreen(GetForegroundWindow(), ref at);
            SetCursorPos(at.X, at.Y);
        }

        /// <summary>Where Windows has the cursor, counted like the pages of the game.</summary>
        public static Vector2 Where()
        {
            GetCursorPos(out var at);
            var corner = new Point();
            ClientToScreen(GetForegroundWindow(), ref corner);
            return new Vector2(at.X - corner.X, at.Y - corner.Y);
        }

        /// <summary>The taskbar comes to the front, as after Alt and Tab. Keys that are down stay down.</summary>
        public static void LeaveTheGame()
        {
            MustBeFree();
            SetForegroundWindow(FindWindow("Shell_TrayWnd", null));
        }

        /// <summary>To the front with a click at the upper edge of the game's window, where no button is.</summary>
        public static void ComeBack()
        {
            if (s_game == IntPtr.Zero) s_game = FindWindow("UnityWndClass", Application.productName);
            var edge = new Point { X = Screen.width / 2, Y = 6 };
            ClientToScreen(s_game, ref edge);
            if (WindowFromPoint(edge) != s_game) throw new Stopped("another window covers the game");
            SetCursorPos(edge.X, edge.Y);
            Send(new Event { MouseFlags = 2u });
            Send(new Event { MouseFlags = 4u });
        }

        private static void Send(Event what)
        {
            if (SendInput(1u, new[] { what }, Marshal.SizeOf<Event>()) != 1u) throw new Stopped("Windows took no input");
        }

        // Windows' INPUT on 64 bits: a mouse event and a key event share the same place.
        [StructLayout(LayoutKind.Explicit, Size = 40)]
        private struct Event
        {
            [FieldOffset(0)] public uint Type;
            [FieldOffset(8)] public int Dx;
            [FieldOffset(12)] public int Dy;
            [FieldOffset(16)] public int Data;
            [FieldOffset(20)] public uint MouseFlags;
            [FieldOffset(10)] public ushort Scan;
            [FieldOffset(12)] public uint KeyFlags;
        }

        private struct Point { public int X, Y; }

        [DllImport("user32.dll")] private static extern uint SendInput(uint count, Event[] events, int size);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point at);
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point at);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Point point);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string kind, string title);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
    }
}
