// Resolución de las pantallas de este equipo, para quien lo controla. El cambio es temporal (CDS_FULLSCREEN): no se guarda en
// Windows, se deshace al terminar la sesión y, si el programa se cierra de golpe, lo deshace Windows.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;

namespace Jibur.Native
{
    public static class Resolution
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            public short SpecVersion, DriverVersion, Size, DriverExtra;
            public int Fields, PositionX, PositionY, Orientation, FixedOutput;
            public short Color, Duplex, YResolution, TTOption, Collate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
            public short LogPixels;
            public int BitsPerPel, PelsWidth, PelsHeight, DisplayFlags, DisplayFrequency, ICMMethod, ICMIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
        }

        const int Current = -1, Width = 0x80000, Height = 0x100000, Temporary = 4;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string device, int mode, ref DEVMODE dm);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string device, ref DEVMODE dm, IntPtr window, int flags, IntPtr param);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "ChangeDisplaySettingsEx")] static extern int RestoreDisplaySettings(string device, IntPtr dm, IntPtr window, int flags, IntPtr param);

        // Solo se ofrecen las de siempre (4K, 2K, Full HD, HD y las habituales de portátil), no todas las que anuncie el monitor.
        static readonly Size[] standard =
        {
            new Size(3840, 2160), new Size(2560, 1440), new Size(1920, 1200), new Size(1920, 1080), new Size(1600, 900),
            new Size(1366, 768), new Size(1280, 1024), new Size(1280, 720), new Size(1024, 768)
        };

        /// <summary>Solo para pruebas: resoluciones de una pantalla de mentira, y quién recibe los cambios (tamaño vacío = restaurar).</summary>
        public static List<Size> TestModes;
        public static Action<Size> TestChange;

        static DEVMODE Empty() { var dm = new DEVMODE(); dm.Size = (short)Marshal.SizeOf(typeof(DEVMODE)); return dm; }

        /// <summary>Las resoluciones estándar que admite la pantalla, de mayor a menor.</summary>
        public static List<Size> Modes(string device)
        {
            if (TestModes != null) return TestModes;
            var list = new List<Size>();
            DEVMODE now = Empty();
            if (!EnumDisplaySettings(device, Current, ref now)) return list;
            bool portrait = now.PelsHeight > now.PelsWidth;
            DEVMODE dm = Empty();
            for (int i = 0; EnumDisplaySettings(device, i, ref dm); i++)
            {
                var s = new Size(dm.PelsWidth, dm.PelsHeight);
                var landscape = portrait ? new Size(s.Height, s.Width) : s; // un monitor en vertical las da giradas
                if (dm.BitsPerPel == 32 && (s.Height > s.Width) == portrait && standard.Contains(landscape) && !list.Contains(s)) list.Add(s);
            }
            return list.OrderByDescending(s => s.Width).ThenByDescending(s => s.Height).ToList();
        }

        /// <summary>Cambia la resolución; solo admite las de Modes. Falso si Windows no la acepta.</summary>
        public static bool Change(string device, Size size)
        {
            if (!Modes(device).Contains(size)) return false;
            if (TestChange != null) { TestChange(size); return true; }
            DEVMODE dm = Empty();
            dm.Fields = Width | Height; dm.PelsWidth = size.Width; dm.PelsHeight = size.Height;
            return ChangeDisplaySettingsEx(device, ref dm, IntPtr.Zero, Temporary, IntPtr.Zero) == 0;
        }

        /// <summary>Vuelve a la que tiene guardada Windows.</summary>
        public static void Restore(string device)
        {
            if (TestChange != null) { TestChange(Size.Empty); return; }
            RestoreDisplaySettings(device, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
        }
    }
}
