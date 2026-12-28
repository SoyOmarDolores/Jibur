// Ventana de una sesion: pide la contrasena, muestra la pantalla del otro equipo, o solo sus archivos, y ofrece la barra de opciones.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Jibur.App;
using Jibur.Host;
using Jibur.Native;
using Jibur.Net;
using Jibur.Shared;
using Jibur.Viewer;

namespace Jibur.UI
{
    public sealed class SessionWindow : Window
    {
        readonly Shell shell;
        readonly SavedHost host;
        readonly VideoSurface surface = new VideoSurface(); // sin usar si solo se quieren los archivos
        readonly DispatcherTimer timer, topTimer;
        readonly FrameworkElement root;
        readonly Border barPlace, bar, videoPlace, popupPlace;
        readonly Popup barPopup, infoPopup;
        readonly StackPanel infoRows = new StackPanel();
        readonly Dictionary<string, TextBlock> infoValues = new Dictionary<string, TextBlock>();
        ViewOptions options;
        RemoteClient client, attached;
        FilesWindow files; // con la pantalla a la vista, los archivos van en otra ventana
        FilesView view;    // sin ella, en esta misma
        readonly List<string> dropped = new List<string>();
        string password = "";
        bool ready, everActive, lost, closing, finished, fullScreen, sized, refreshQueued, menuOpen, fit, typedPassword, extrasPending;
        bool hostFails; // el otro equipo lo intenta sin parar y no consigue enviar video
        WindowState before;
        double barUntil, wakingUntil, rate;
        int systemKeys, keyboardMode;
        volatile bool offered;

        public SavedHost Host { get { return host; } }
        public RemoteClient Client { get { return client; } }
        public VideoSurface Surface { get { return surface; } }
        /// <summary>No abre la pantalla del otro equipo: solo sus carpetas junto a las de este, para copiar de uno a otro.</summary>
        public readonly bool OnlyFiles;
        /// <summary>Con la pantalla ya abierta, los archivos pueden ir por la misma conexion.</summary>
        public bool CanOpenFiles { get { return !OnlyFiles && everActive && client != null && client.Phase != Phase.Ended && client.Host != null && (client.Host.Permissions & Allow.Files) != 0; } }

        public SessionWindow(Shell shell, SavedHost host, bool onlyFiles = false)
        {
            this.shell = shell; this.host = host; OnlyFiles = onlyFiles;
            Settings s = shell.Settings;
            fit = s.FitToWindow; systemKeys = s.SystemKeysMode; keyboardMode = s.KeyboardMode;
            options = new ViewOptions(); options.Fps = s.Fps; options.Quality = (QualityMode)Util.Clamp(s.Quality, 0, 2); options.Audio = s.Audio; options.Clipboard = s.Clipboard;

            ShowTitle(); Width = OnlyFiles ? 1040 : 1100; Height = 760; MinWidth = OnlyFiles ? 760 : 640; MinHeight = 420;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            root = Ui.Fill(this, "Sesion.xaml");
            barPlace = root.Get<Border>("BarPlace"); bar = root.Get<Border>("Bar"); videoPlace = root.Get<Border>("VideoPlace");
            surface.Visibility = Visibility.Hidden;
            if (OnlyFiles) videoPlace.SetResourceReference(Border.BackgroundProperty, "Bg"); else videoPlace.Child = surface;

            // Barra flotante para la pantalla completa.
            popupPlace = new Border(); popupPlace.CornerRadius = new CornerRadius(0, 0, 10, 10); popupPlace.Margin = new Thickness(16, 0, 16, 18); popupPlace.Width = 760; popupPlace.Padding = new Thickness(0, 2, 0, 2);
            popupPlace.SetResourceReference(Border.BackgroundProperty, "Side");
            var fx = new DropShadowEffect(); fx.BlurRadius = 16; fx.ShadowDepth = 3; fx.Opacity = 0.35; fx.Direction = 270; popupPlace.Effect = fx;
            Ui.Dress(popupPlace);
            barPopup = new Popup(); barPopup.PlacementTarget = root; barPopup.Placement = PlacementMode.Relative; barPopup.AllowsTransparency = true; barPopup.StaysOpen = true; barPopup.Child = popupPlace;

            var infoCard = new Border(); infoCard.CornerRadius = new CornerRadius(10); infoCard.BorderThickness = new Thickness(1); infoCard.Padding = new Thickness(18, 14, 18, 14); infoCard.Margin = new Thickness(8, 4, 8, 14); infoCard.Width = 390;
            infoCard.SetResourceReference(Border.BackgroundProperty, "Card"); infoCard.SetResourceReference(Border.BorderBrushProperty, "Line");
            var fx2 = new DropShadowEffect(); fx2.BlurRadius = 14; fx2.ShadowDepth = 3; fx2.Opacity = 0.22; fx2.Direction = 270; infoCard.Effect = fx2;
            infoCard.Child = infoRows; Ui.Dress(infoCard);
            infoPopup = new Popup(); infoPopup.PlacementTarget = Btn("Info"); infoPopup.Placement = PlacementMode.Bottom; infoPopup.HorizontalOffset = -8; infoPopup.AllowsTransparency = true; infoPopup.StaysOpen = false; infoPopup.Child = infoCard;
            infoPopup.Closed += delegate { FocusVideo(); };

            BuildBar();
            BuildPanel();

            timer = new DispatcherTimer(); timer.Interval = TimeSpan.FromMilliseconds(250); timer.Tick += delegate { Tick(); }; timer.Start();
            topTimer = new DispatcherTimer(); topTimer.Interval = TimeSpan.FromMilliseconds(350);
            topTimer.Tick += delegate { topTimer.Stop(); if (fullScreen && surface.AtTop) ShowBar(1500); };

            surface.Ready += delegate { ready = true; Begin(); };
            if (OnlyFiles) Loaded += delegate { if (!ready) { ready = true; Begin(); } };
            surface.LocalKeyPressed += OnLocalKey;
            surface.TopTouched += delegate { if (fullScreen && !barPopup.IsOpen && !topTimer.IsEnabled) topTimer.Start(); };
            surface.FilesDropped += Send;
            Activated += delegate { FocusVideo(); };
            Closing += OnClosing;
            UpdateBar(); Tick(); // mientras se pide la contrasena no hay conexion: nada que elegir en la barra
        }

        void ShowTitle() { Title = (OnlyFiles ? "Archivos: " : "") + NameOf(host) + " — Jibur"; }
        static string NameOf(SavedHost h) { return h.Name != "" ? h.Name : Target.IsId(h.Address) ? Target.FormatId(h.Address) : h.Address; }
        Button Btn(string name) { return root.Get<Button>(name); }
        TextBlock Txt(string name) { return root.Get<TextBlock>(name); }

        // ------------------------------------------------------------ barra

        void BuildBar()
        {
            Label("Screens", "\uE7F4", L.T("Monitor", "Screen"), L.T("Cambiar de monitor", "Choose screen"));
            Label("View", "\uE890", L.T("Imagen", "View"), L.T("Tamaño y nitidez", "Picture size and quality"));
            Label("Actions", "\uE765", L.T("Herramientas", "Actions"), L.T("Atajos de teclado y más acciones", "Key combinations and other actions"));
            Label("Files", "\uE8B7", L.T("Archivos", "Files"), L.T("Transferir archivos entre ambos", "Copy files between both computers"));
            Label("Close", "\uE711", L.T("Cortar conexión", "Disconnect"), L.T("Finalizar sesión", "End session"));
            foreach (string n in new[] { "BarLine", "Screens", "View", "Actions", "Files", "Full", "Sound" }) root.Get<FrameworkElement>(n).Show(!OnlyFiles);
            Btn("Info").Click += delegate { infoPopup.IsOpen = !infoPopup.IsOpen; };
            Btn("Screens").Click += delegate { Open(ScreensMenu(), Btn("Screens")); };
            Btn("View").Click += delegate { Open(ViewMenu(), Btn("View")); };
            Btn("Actions").Click += delegate { Open(ActionsMenu(), Btn("Actions")); };
            Btn("Files").Click += delegate { OpenFiles(); };
            Btn("Close").Click += delegate { Close(); };
            Btn("Sound").Click += delegate { options.Audio = !options.Audio; SendOptions(); UpdateBar(); FocusVideo(); };
            Btn("Full").Click += delegate { SetFullScreen(!fullScreen); };
            Btn("NoticeButton").Click += delegate { if (client != null) client.RetryNow(); };
            bar.PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) { e.Handled = true; barPopup.IsOpen = false; FocusVideo(); } };
        }

        void Label(string name, string glyph, string text, string tip)
        {
            Button b = Btn(name); b.Content = Ui.Labeled(glyph, text); b.ToolTip = tip; AutomationProperties.SetName(b, text);
        }

        void UpdateBar()
        {
            if (OnlyFiles) return; // solo tiene los detalles y desconectar
            bool active = client != null && client.Phase == Phase.Active;
            Btn("Screens").Show(client != null && client.Screens.Count > 1);
            if (client != null && client.Screens.Count > 1) Label("Screens", "\uE7F4", L.T("Monitor ", "Screen ") + (client.CurrentScreen + 1), L.T("Cambiar de monitor", "Choose screen"));
            foreach (string n in new[] { "Screens", "View", "Actions" }) Btn(n).IsEnabled = active;
            Btn("Files").IsEnabled = CanOpenFiles;
            bool sound = active && (client.Host.Permissions & Allow.Audio) != 0;
            Btn("Sound").Show(sound);
            Set(Btn("Sound"), options.Audio ? "\uE767" : "\uE74F", options.Audio ? L.T("Apagar el audio remoto", "Mute the other computer") : L.T("Escuchar el audio remoto", "Hear the other computer"));
            Set(Btn("Full"), fullScreen ? "\uE73F" : "\uE740", (fullScreen ? L.T("Salir de pantalla completa", "Exit full screen") : L.T("Pantalla completa", "Full screen")) + " (Ctrl+Alt+Intro)");
        }
        static void Set(Button b, string glyph, string tip) { b.Content = glyph; b.ToolTip = tip; AutomationProperties.SetName(b, tip); }

        void Open(ContextMenu m, FrameworkElement under)
        {
            menuOpen = true;
            m.Closed += delegate { menuOpen = false; barUntil = Clock.Ms + 600; FocusVideo(); };
            m.OpenUnder(under);
        }

        static MenuItem Heading(string text) { var m = new MenuItem(); m.Header = text; m.SetResourceReference(StyleProperty, "MenuHeading"); return m; }
        static MenuItem Choice(string text, bool on, Action click) { MenuItem m = Ui.Item(text, null, click); m.IsChecked = on; return m; }

        internal ContextMenu ScreensMenu()
        {
            var m = new ContextMenu();
            for (int i = 0; i < client.Screens.Count; i++)
            {
                int n = i; ScreenInfo s = client.Screens[i];
                m.Items.Add(Choice(L.T("Monitor ", "Screen ") + (i + 1) + (s.Primary ? " (principal)" : "") + ", " + s.Width + " × " + s.Height, i == client.CurrentScreen, delegate { options.Monitor = n; SendOptions(); }));
            }
            return m;
        }

        internal ContextMenu ViewMenu()
        {
            var m = new ContextMenu();
            m.Items.Add(Choice(L.T("Adaptar a la ventana", "Fit to window"), fit, delegate { SetFit(true); }));
            m.Items.Add(Choice(L.T("Tamaño original", "Actual size"), !fit, delegate { SetFit(false); }));
            MenuItem full = Choice(L.T("Pantalla completa", "Full screen"), fullScreen, delegate { SetFullScreen(!fullScreen); }); full.InputGestureText = "Ctrl+Alt+Intro"; m.Items.Add(full);
            m.Items.Add(new Separator());
            m.Items.Add(Heading(L.T("Calidad de imagen", "Picture quality")));
            string[] q = { L.T("Automática", "Automatic"), L.T("Máxima", "Best possible"), L.T("Económica, consume menos datos", "Light, uses less data") };
            for (int i = 0; i < 3; i++) { int n = i; m.Items.Add(Choice(q[i], (int)options.Quality == i, delegate { options.Quality = (QualityMode)n; SendOptions(); })); }
            m.Items.Add(new Separator());
            m.Items.Add(Heading(L.T("Velocidad máxima de cuadros", "Maximum frame rate")));
            foreach (int f in new[] { 30, 60, 120 }) { int n = f; m.Items.Add(Choice(f + L.T(" cuadros por segundo", " frames per second"), options.Fps == f, delegate { options.Fps = n; SendOptions(); })); }
            if (client != null && client.CanControl && client.Modes.Count > 0)
            {
                m.Items.Add(new Separator());
                string now = client.CurrentMode.Width + " × " + client.CurrentMode.Height;
                // En otro menú, que se abre cuando este termina de cerrarse: la lista es larga.
                m.Items.Add(Ui.Item(L.T("Resolución del otro equipo: ", "Their resolution: ") + now + "…", "\uE7F4", delegate { this.Post(delegate { Open(ResolutionMenu(), Btn("View")); }); }));
            }
            return m;
        }

        internal ContextMenu ResolutionMenu()
        {
            var m = new ContextMenu();
            m.Items.Add(Ui.Item(L.T("Restaurar la suya", "Restore theirs"), "\uE777", delegate { client.SetResolution(0, 0); }));
            m.Items.Add(new Separator());
            foreach (System.Drawing.Size size in client.Modes.Take(14))
            {
                System.Drawing.Size z = size;
                m.Items.Add(Choice(z.Width + " × " + z.Height, z == client.CurrentMode, delegate { client.SetResolution(z.Width, z.Height); }));
            }
            return m;
        }

        internal ContextMenu ActionsMenu()
        {
            var m = new ContextMenu();
            bool control = client.CanControl, service = client.Host.Service;
            MenuItem cad = Ui.Item("Ctrl+Alt+Supr", "\uE72E", CtrlAltDel); cad.InputGestureText = "Ctrl+Alt+Fin"; cad.IsEnabled = control && service;
            if (!service) { cad.ToolTip = L.T("Windows solo lo admite si el otro equipo tiene instalado el servicio de Jibur.", "Windows only allows this if the Jibur service is installed on the other computer."); ToolTipService.SetShowOnDisabled(cad, true); }
            m.Items.Add(cad);
            MenuItem tm = Ui.Item(L.T("Administrador de tareas", "Task Manager"), "\uE9D9", delegate { client.Command(HostCommand.TaskManager); }); tm.IsEnabled = control; m.Items.Add(tm);
            MenuItem lk = Ui.Item(L.T("Bloquear el equipo remoto", "Lock the other computer"), "\uE785", delegate { client.Command(HostCommand.Lock); }); lk.IsEnabled = control; m.Items.Add(lk);
            MenuItem ty = Ui.Item(L.T("Teclear el texto copiado", "Type the copied text"), "\uE77F", TypeClipboard); ty.IsEnabled = control; ty.ToolTip = L.T("Lo escribe tecla por tecla. Sirve donde no deja pegar, como en claves.", "Types it key by key. Useful where pasting is blocked, such as password boxes."); m.Items.Add(ty);
            m.Items.Add(Choice(L.T("Usar el portapapeles en común", "Share the clipboard"), options.Clipboard, delegate { options.Clipboard = !options.Clipboard; SendOptions(); }));
            m.Items.Add(new Separator());
            m.Items.Add(Heading(L.T("Alt+Tab, tecla Windows y parecidas", "Alt+Tab, Windows key and the like")));
            string[] k = { L.T("Al otro equipo solo en pantalla completa", "To the other computer only in full screen"), L.T("Siempre al equipo remoto", "Always to the other computer"), L.T("Siempre a este", "Always to this one") };
            for (int i = 0; i < 3; i++) { int n = i; m.Items.Add(Choice(k[i], systemKeys == i, delegate { systemKeys = n; UpdateKeys(); })); }
            m.Items.Add(new Separator());
            m.Items.Add(Heading(L.T("Teclado", "Keyboard")));
            string[] l = { L.T("Automático", "Automatic"), L.T("Según la posición de la tecla", "By key position"), L.T("Según el carácter", "By typed character") };
            for (int i = 0; i < 3; i++) { int n = i; m.Items.Add(Choice(l[i], keyboardMode == i, delegate { keyboardMode = n; UpdateKeys(); })); }
            return m;
        }

        void SendOptions() { if (client != null) client.SetOptions(options.Copy()); }
        void SetFit(bool value) { fit = value; surface.SetFit(value); }

        void CtrlAltDel() { if (client != null && client.Phase == Phase.Active && client.Host.Service) client.Command(HostCommand.CtrlAltDel); }

        void TypeClipboard()
        {
            string s = "";
            try { s = Clipboard.GetText(); } catch (System.Runtime.InteropServices.COMException) { }
            if (s.Length > 2000) { Dialogs.Tell(this, L.T("Texto muy largo", "Too much text"), L.T("Máximo 2000 caracteres por vez.", "Only up to 2000 characters can be typed at once.")); return; }
            s = s.Replace("\r\n", "\n");
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\n' || s[i] == '\t') { int vk = s[i] == '\n' ? 0x0D : 0x09, scan = s[i] == '\n' ? 0x1C : 0x0F; client.Key(vk, scan, 0, 0); client.Key(vk, scan, Win32.KEY_UP, 0); }
                else if (s[i] >= ' ') client.Text(s[i].ToString());
            }
        }

        // ------------------------------------------------------------ teclado

        void UpdateKeys()
        {
            surface.Keys.GrabSystem = systemKeys == 1 || (systemKeys == 0 && fullScreen);
            surface.Keys.ByCharacter = keyboardMode == 2 || (keyboardMode == 0 && client != null && client.Host != null && DifferentLayout((int)((long)Win32.GetKeyboardLayout(0) & 0xFFFFFFFF), client.Host.KeyboardLayout));
        }

        /// <summary>Compara la disposicion de las teclas, no el idioma (el espanol tiene dos codigos con el mismo teclado).</summary>
        public static bool DifferentLayout(int a, int b)
        {
            int x = a >> 16 & 0xFFFF, y = b >> 16 & 0xFFFF;
            if (x == 0x040A) x = 0x0C0A;
            if (y == 0x040A) y = 0x0C0A;
            return x != y && x != 0 && y != 0;
        }

        void OnLocalKey(LocalKey k)
        {
            switch (k)
            {
                case LocalKey.FullScreen: SetFullScreen(!fullScreen); break;
                case LocalKey.CtrlAltDel: CtrlAltDel(); break;
                case LocalKey.Toolbar: if (fullScreen) ShowBar(8000); Btn("Info").Focus(); Keyboard.Focus(Btn("Info")); break;
                case LocalKey.WindowsL:
                    // Si Windows ha bloqueado este equipo, era para el; si no, se bloquea el otro.
                    var t = new DispatcherTimer(); t.Interval = TimeSpan.FromMilliseconds(500);
                    t.Tick += delegate { t.Stop(); if (surface.Keys.GrabSystem && IsActive && !Desktop.InputIsOutOfReach() && client != null) client.Command(HostCommand.Lock); };
                    t.Start();
                    break;
            }
        }

        void FocusVideo()
        {
            if (closing || !everActive || surface.Visibility != Visibility.Visible) return;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { if (IsActive && !menuOpen && !infoPopup.IsOpen && OwnedWindows.Count == 0) surface.TakeFocus(); }));
        }

        // ------------------------------------------------------------ pantalla completa

        internal bool FullScreen { get { return fullScreen; } }
        internal bool BarShown { get { return fullScreen ? barPopup.IsOpen : bar.IsVisible; } }

        internal void SetFullScreen(bool on)
        {
            if (on == fullScreen) return;
            fullScreen = on;
            topTimer.Stop();
            if (on)
            {
                before = WindowState;
                barPlace.Child = null; barPlace.Show(false);
                bar.BorderThickness = new Thickness(0); bar.Background = Brushes.Transparent; popupPlace.Child = bar;
                if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
                WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; WindowState = WindowState.Maximized;
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate { ShowBar(3500); }));
            }
            else
            {
                barPopup.IsOpen = false; popupPlace.Child = null;
                bar.BorderThickness = new Thickness(0, 0, 0, 1); bar.SetResourceReference(Border.BackgroundProperty, "Side"); barPlace.Child = bar; barPlace.Show(true);
                WindowState = WindowState.Normal; WindowStyle = WindowStyle.SingleBorderWindow; ResizeMode = ResizeMode.CanResize; WindowState = before;
            }
            UpdateBar(); UpdateKeys(); FocusVideo();
        }

        void ShowBar(double ms)
        {
            if (!fullScreen) return;
            barUntil = Clock.Ms + ms;
            barPopup.HorizontalOffset = Math.Max(0, (root.ActualWidth - popupPlace.Width - 32) / 2);
            barPopup.IsOpen = true;
        }

        // ------------------------------------------------------------ panel central

        void BuildPanel()
        {
            root.Get<ContentControl>("Spin").Content = Ui.Spinner(38);
            Btn("Again").Click += delegate { if (typedPassword && client != null && client.PasswordRejected) AskPassword(""); else { if (offered) { host.Tag = ""; host.Others.Clear(); offered = false; } Begin(); } };
            Btn("Advice").Click += delegate { if (advice == Advice.Tailscale) shell.ShowSettings(1); else if (shell.AskInternet(this)) Begin(); };
            Btn("Leave").Click += delegate { Close(); };
            Btn("WakeUp").Click += delegate { shell.Wake(host); wakingUntil = Clock.Ms + 150000; Begin(); };
            Btn("Enter").Click += delegate { Submit(); };
            root.Get<PasswordBox>("Secret").KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) Submit(); };
        }

        void Panel(bool busy, string icon, string title, string text)
        {
            surface.Visibility = Visibility.Hidden; if (view != null) view.Root.Show(false);
            root.Get<FrameworkElement>("Panel").Show(true);
            root.Get<FrameworkElement>("Spin").Show(busy);
            Txt("PanelIcon").Show(!busy && icon != null); Txt("PanelIcon").Text = icon ?? "";
            Txt("PanelTitle").Text = title;
            Txt("PanelText").Text = text; Txt("PanelText").Show(text != "");
            root.Get<FrameworkElement>("Form").Show(false);
            root.Get<FrameworkElement>("Buttons").Show(false);
            advice = Advice.None;
        }

        void Offer(string again, bool wake, string leave)
        {
            root.Get<FrameworkElement>("Buttons").Show(true);
            bool tip = advice != Advice.None;
            Btn("Advice").Show(tip); Btn("Advice").Content = advice == Advice.Tailscale ? L.T("Probar Tailscale…", "Use Tailscale…") : L.T("Buscar en Internet", "Search the Internet");
            Btn("Again").Show(again != null && !(tip && wake)); Btn("Again").Content = again; Btn("Again").Margin = new Thickness(tip ? 8 : 0, 0, 0, 0);
            Btn("Again").SetResourceReference(StyleProperty, tip ? typeof(Button) : (object)"Primary");
            Btn("WakeUp").Show(wake);
            Btn("Leave").Content = leave; Btn("Leave").Margin = new Thickness(again == null && !wake && !tip ? 0 : 8, 0, 0, 0);
        }
        Advice advice; // que se ofrece para llegar a un equipo que no aparece

        void AskPassword(string error)
        {
            Panel(false, "\uE72E", NameOf(host), L.T("Introduce su clave para entrar.", "Type its password to get in."));
            root.Get<FrameworkElement>("Form").Show(true);
            Txt("FormError").Text = error; Txt("FormError").Show(error != "");
            PasswordBox p = root.Get<PasswordBox>("Secret");
            p.Password = "";
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { p.Focus(); }));
        }

        void Submit()
        {
            PasswordBox p = root.Get<PasswordBox>("Secret");
            if (p.Password == "") { p.Focus(); return; }
            typedPassword = true;
            Start(p.Password);
            p.Password = "";
        }

        // ------------------------------------------------------------ conexion

        void Begin()
        {
            if (!ready || closing) return;
            if (password == "" && host.Password != "") password = shell.Settings.UnprotectText(host.Password);
            if (password == "") AskPassword(""); else Start(password);
        }

        void Start(string pw)
        {
            password = pw;
            RemoteClient old = client;
            if (old != null) { surface.Attach(null); old.Changed -= OnChanged; client = null; Util.Start("Cierre", ThreadPriority.Normal, old.Dispose); }
            Settings s = shell.Settings; AccessState here = shell.Access.State;
            var a = new RemoteClient.Access();
            a.Address = host.Address; a.Password = pw;
            // El mismo servidor con el que se deja encontrar este equipo; con el servicio, el suyo.
            if (here.Meeting != "") { a.Relay = here.Meeting; a.RelayKey = here.MeetingKey; } else { a.Relay = s.RelayAddress; a.RelayKey = s.UnprotectText(s.RelayKey); }
            a.Internet = shell.SearchesInternet;
            if (host.Tag != "") a.Tag = Convert.FromBase64String(host.Tag);
            string tag = host.Tag;
            if (tag != "") a.Locate = () => Discovery.Locate(tag);
            a.Others = new List<string>(host.Others);
            client = new RemoteClient(a, options.Copy(), surface.Player);
            client.Files.AskReplace = AskReplace;
            client.Changed += OnChanged;
            if (!OnlyFiles)
            {
                surface.Player.SizeChanged = delegate(int w, int h) { this.Post(delegate { FitWindow(w, h); }); };
                surface.Player.Failed = delegate(string why) { this.Post(delegate { Panel(false, "\uE783", L.T("Imposible mostrar la imagen", "The picture cannot be shown"), why); Offer(null, false, L.T("Cerrar", "Close")); }); };
                surface.Attach(client);
                surface.SetFit(fit);
            }
            Refresh();
        }

        void OnChanged()
        {
            if (refreshQueued) return;
            refreshQueued = true;
            Dispatcher.BeginInvoke(new Action(delegate { refreshQueued = false; Refresh(); }));
        }

        void Refresh()
        {
            if (closing || client == null) return;
            string name = NameOf(host);
            switch (client.Phase)
            {
                case Phase.Connecting:
                    if (Clock.Ms < wakingUntil) Panel(true, null, L.T("Despertando ", "Waking ") + name + "…", L.T("Puede demorar un par de minutos. La sesión se abrirá en cuanto responda.", "It may take a couple of minutes. The session will open as soon as it answers."));
                    else Panel(true, null, L.T("Enlazando con ", "Connecting to ") + name + "…", client.Detail);
                    Offer(null, false, L.T("Cancelar", "Cancel")); break;
                case Phase.Checking: Panel(true, null, L.T("Verificando la clave…", "Checking the password…"), ""); Offer(null, false, L.T("Cancelar", "Cancel")); break;
                case Phase.Waiting: Panel(true, null, L.T("Esperando aprobación", "Waiting for permission"), L.T("Alguien debe aceptar la conexión en la pantalla de ", "Someone has to accept the connection on the screen of ") + name + "."); Offer(null, false, L.T("Cancelar", "Cancel")); break;
                case Phase.Active: ShowRemote(); break;
                case Phase.Reconnecting: lost = true; break;
                case Phase.Ended: ShowEnd(); break;
            }
            UpdateBar(); UpdateNotice(); Tick();
        }

        // Ya se ha entrado: a la vista, la pantalla del otro equipo o sus archivos.
        void ShowRemote()
        {
            wakingUntil = 0;
            if (!everActive || extrasPending) { everActive = true; extrasPending = false; Save(); }
            if (OnlyFiles && view == null) { view = new FilesView(NameOf(host)); view.Root.Show(false); videoPlace.Child = view.Root; }
            if (attached != client || lost)
            {
                attached = client; lost = false;
                if (files != null) files.View.Attach(client);
                if (view != null) view.Attach(client);
            }
            if (dropped.Count > 0) this.Post(delegate { Send(new string[0]); });
            UpdateKeys();
            UIElement place = OnlyFiles ? (UIElement)view.Root : surface;
            if (place.Visibility == Visibility.Visible) return;
            root.Get<FrameworkElement>("Panel").Show(false);
            place.Visibility = Visibility.Visible;
            if (OnlyFiles) { Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(view.TakeFocus)); return; }
            surface.RefreshKeys();
            FocusVideo();
        }

        void ShowEnd()
        {
            extrasPending = true;
            if (client.PasswordRejected)
            {
                bool saved = !typedPassword;
                password = "";
                if (saved && host.Password != "") { host.Password = ""; if (shell.Book.Hosts.Contains(host)) shell.Book.Save(); }
                AskPassword(saved ? L.T("La clave guardada ya no sirve.", "The saved password no longer works.") : client.Detail);
                return;
            }
            if (Clock.Ms < wakingUntil)
            {
                // Aun esta arrancando: se vuelve a probar dentro de unos segundos.
                var t = new DispatcherTimer(); t.Interval = TimeSpan.FromSeconds(4); RemoteClient c = client;
                t.Tick += delegate { t.Stop(); if (!closing && client == c) Start(password); };
                t.Start();
                Panel(true, null, L.T("Despertando ", "Waking ") + NameOf(host) + "…", L.T("Puede demorar un par de minutos. La sesión se abrirá en cuanto responda.", "It may take a couple of minutes. The session will open as soon as it answers."));
                Offer(null, false, L.T("Cancelar", "Cancel"));
                return;
            }
            offered = client.DifferentHost;
            Panel(false, everActive ? "\uE8D8" : "\uE783", everActive ? L.T("Sesión finalizada", "Session ended") : L.T("No fue posible conectar", "Could not connect"), client.Detail);
            // Se ofrece lo que aun no esta activado: buscarlo por Internet y, si eso no basta, Tailscale.
            if (!everActive) advice = client.Advice == Advice.Internet && Tailscale.Last.State == TailscaleState.NeedsLogin && Tailscale.Last.Built ? Advice.Tailscale : client.Advice;
            Offer(offered ? L.T("Es otro equipo, entrar de todos modos", "It is a different computer, connect anyway") : everActive ? L.T("Conectar de nuevo", "Connect again") : L.T("Reintentar", "Retry"), !everActive && client.Unreachable && host.Macs.Count > 0, L.T("Cerrar", "Close"));
            if (offered) { password = ""; host.Password = ""; } // la contrasena guardada era del otro
        }

        // Guarda el equipo en la lista la primera vez que se entra, y lo pone al dia despues.
        void Save()
        {
            HostInfo h = client.Host;
            string tag = client.HostTag == null ? "" : Convert.ToBase64String(client.HostTag);
            List<SavedHost> all = shell.Book.Hosts;
            if (!all.Contains(host))
            {
                SavedHost same = all.Find(x => (tag != "" && x.Tag == tag) || string.Equals(x.Address, host.Address, StringComparison.OrdinalIgnoreCase));
                if (same != null) { host.Name = same.Name; host.Password = same.Password; all.Remove(same); }
                all.Add(host);
            }
            if (host.Name == "" || host.Name == host.Address) host.Name = h.Computer;
            host.Address = client.Address; host.Tag = tag; host.LastUsed = DateTime.Now.ToString("s");
            if (h.Addresses.Count > 0) host.Others = h.Addresses;
            string number = h.Addresses.Find(Target.IsId);
            if (number != null && Target.IsId(host.Address)) host.Address = number; // puede haber cambiado de numero
            if (h.Macs.Count > 0) host.Macs = h.Macs.Select(m => BitConverter.ToString(m)).ToList();
            if (typedPassword) host.Password = root.Get<CheckBox>("Remember").IsChecked == true ? shell.Settings.Protect(password) : "";
            shell.Book.Save();
            shell.HostsChanged();
            ShowTitle();
            BuildInfo(h);
        }

        void FitWindow(int w, int h)
        {
            if (sized || fullScreen || WindowState != WindowState.Normal) { sized = true; return; }
            sized = true;
            PresentationSource source = PresentationSource.FromVisual(this);
            if (source == null) return;
            double s = source.CompositionTarget.TransformToDevice.M11;
            Rect area = SystemParameters.WorkArea;
            double chromeW = ActualWidth - videoPlace.ActualWidth, chromeH = ActualHeight - videoPlace.ActualHeight;
            double k = Math.Min(1, Math.Min((area.Width * 0.92 - chromeW) * s / w, (area.Height * 0.92 - chromeH) * s / h));
            Width = Math.Max(MinWidth, w * k / s + chromeW); Height = Math.Max(MinHeight, h * k / s + chromeH);
            Left = area.Left + Math.Max(0, (area.Width - Width) / 2); Top = area.Top + Math.Max(0, (area.Height - Height) / 2);
        }

        // ------------------------------------------------------------ avisos y detalles

        void UpdateNotice()
        {
            string text = null; bool retry = false;
            if (client != null && everActive)
            {
                if (client.Phase == Phase.Reconnecting) { text = L.T("Reconectando… ", "Reconnecting… ") + client.Detail; retry = true; }
                else if (client.Phase == Phase.Active && !OnlyFiles)
                {
                    bool service = client.Host.Service;
                    if (hostFails && client.Status != HostStatus.Trouble) text = L.T("El codificador de vídeo del otro equipo falla y solo llegan partes de su pantalla. Actualiza Jibur allí.", "The other computer's video encoder is failing and only parts of its screen arrive. Update Jibur there.");
                    else switch (client.Status)
                    {
                        case HostStatus.SecureDesktop: text = L.T("El otro equipo está en una pantalla protegida (bloqueo, inicio de sesión o permiso de administrador).", "The other computer is showing a protected screen (lock, sign-in or administrator prompt).") + (service ? "" : L.T(" Para verla desde aquí, instala allí el servicio de Jibur.", " To see it from here, install the Jibur service there.")); break;
                        case HostStatus.NoScreen: text = L.T("El otro equipo no tiene monitor conectado.", "The other computer has no screen connected."); break;
                        case HostStatus.Trouble: text = L.T("El otro equipo no logra enviar su pantalla: ", "The other computer cannot send its screen: ") + client.StatusText; break;
                        case HostStatus.ControlDenied: text = L.T("La ventana activa del otro equipo es de administrador y Windows no permite manejarla. Con el servicio de Jibur allí, sí podrás.", "The active window on the other computer runs as administrator and Windows will not let you control it. With the Jibur service there, you can."); break;
                        default: if (!client.CanControl) text = L.T("Modo solo lectura: el otro equipo no permite usar ratón ni teclado.", "View only: the other computer does not allow mouse or keyboard."); break;
                    }
                }
            }
            root.Get<FrameworkElement>("Notice").Show(text != null);
            if (text != null) Txt("NoticeText").Text = text;
            Btn("NoticeButton").Show(retry); Btn("NoticeButton").Content = L.T("Intentar ya", "Try now");
        }

        void Tick()
        {
            if (closing) return;
            bool active = client != null && client.Phase == Phase.Active;
            string color = "Dim", text = NameOf(host);
            if (active)
            {
                double r = client.Rtt;
                color = r < 0 ? "Dim" : r < 60 ? "Good" : r < 150 ? "Warn" : "Bad";
                if (r >= 0) text += "  ·  " + Math.Max(1, Math.Round(r)) + L.T(" ms", " ms");
            }
            root.Get<Ellipse>("InfoDot").SetResourceReference(Shape.FillProperty, color);
            if (Txt("InfoText").Text != text) Txt("InfoText").Text = text;
            Btn("Info").IsEnabled = active || everActive;
            bool fails = active && surface.Player != null && surface.Player.HostFails;
            if (fails != hostFails) { hostFails = fails; UpdateNotice(); }
            if (infoPopup.IsOpen) UpdateInfo(); else if (client != null) rate = rate * 0.7 + client.TakeRate() * 0.3;
            if (barPopup.IsOpen && !menuOpen && !infoPopup.IsOpen && !popupPlace.IsMouseOver && !bar.IsKeyboardFocusWithin && Clock.Ms > barUntil) barPopup.IsOpen = false;
        }

        void Row(string key, string label)
        {
            var g = new DockPanel(); g.Margin = new Thickness(0, 3, 0, 3);
            TextBlock l = Ui.Text(label, "Small"); l.Width = 158; g.Children.Add(l);
            var v = new TextBlock(); v.TextWrapping = TextWrapping.Wrap; v.FontSize = 13; g.Children.Add(v);
            infoValues[key] = v; infoRows.Children.Add(g);
        }

        void BuildInfo(HostInfo h)
        {
            infoRows.Children.Clear(); infoValues.Clear();
            var t = Ui.Text(h.Computer, "Heading"); infoRows.Children.Add(t);
            TextBlock d = Ui.Text(h.System + (h.User == "" ? "" : L.T(", sesión de ", ", session time ") + h.User), "Small"); d.Margin = new Thickness(0, 2, 0, 10); infoRows.Children.Add(d);
            Row("route", L.T("Enlace", "Connection")); Row("rtt", L.T("Latencia", "Round trip"));
            if (!OnlyFiles) { Row("delay", L.T("De su pantalla a la tuya", "From its screen to yours")); Row("image", L.T("Calidad de imagen", "Picture quality")); Row("exact", L.T("Igual al original", "Identical to the original")); }
            Row("rate", L.T("Datos descargados", "Data received"));
            if (!OnlyFiles) Row("codec", L.T("Vídeo", "Video"));
        }

        void UpdateInfo()
        {
            if (client == null || infoValues.Count == 0) return;
            rate = rate * 0.7 + client.TakeRate() * 0.3;
            infoValues["route"].Text = client.RouteText + L.T(", cifrado de punta a punta", ", end-to-end encrypted");
            infoValues["rtt"].Text = client.Rtt < 0 ? "…" : client.Rtt.ToString("0.0") + L.T(" ms", " ms");
            infoValues["rate"].Text = rate < 0.1 ? L.T("Casi nada", "Almost nothing") : rate.ToString("0.0") + " Mb/s";
            if (OnlyFiles) return;
            VideoStats s = surface.Player.Stats();
            infoValues["delay"].Text = s.Fps == 0 ? L.T("La imagen no cambia", "No picture changes") : s.LatencyMs.ToString("0") + L.T(" ms", " ms");
            infoValues["image"].Text = s.Width + " × " + s.Height + ", " + s.Fps + L.T(" por segundo", " per second") + (s.StreamWidth < s.Width && s.StreamWidth > 0 ? L.T(" (reducida por tu conexión)", " (reduced by the connection)") : "");
            infoValues["exact"].Text = Math.Floor(s.ExactShare * 100) + " %";
            infoValues["codec"].Text = "Codifica: " + s.Encoder + "\nDecodifica: " + s.Decoder;
        }

        // ------------------------------------------------------------ archivos

        internal FrameworkElement InfoCard() { UpdateInfo(); return (FrameworkElement)infoPopup.Child; }

        internal FilesWindow OpenFiles()
        {
            if (files == null) { files = new FilesWindow(NameOf(host)); files.View.Attach(client); }
            files.BringUp();
            return files;
        }

        /// <summary>Envia archivos al escritorio del otro equipo; si aun no se ha entrado en el, en cuanto se entre.</summary>
        public void Send(string[] paths)
        {
            dropped.AddRange(paths);
            if (closing || dropped.Count == 0 || client == null || client.Phase != Phase.Active || (OnlyFiles && view == null)) return;
            string[] all = dropped.ToArray(); dropped.Clear();
            if ((client.Host.Permissions & Allow.Files) == 0) { Dialogs.Tell(this, L.T("Imposible enviar archivos", "Files cannot be sent"), L.T("El otro equipo los tiene desactivados.", "They are turned off on the other computer.")); return; }
            RemoteClient c = client; FilesView v = OnlyFiles ? view : OpenFiles().View;
            Util.Start(L.T("Suelta los archivos", "Drop files"), ThreadPriority.Normal, delegate
            {
                try
                {
                    FileEntry desk = c.Files.List("").Find(e => e.Label == L.T("Escritorio", "Desktop"));
                    if (desk == null) throw new IOException(L.T("No se localiza el escritorio remoto.", "The other computer's desktop was not found."));
                    foreach (string p in all) c.Files.Copy(true, p, desk.Name);
                    this.Post(delegate { v.ShowRemote(desk.Name); });
                }
                catch (IOException e) { this.Post(delegate { Dialogs.Tell(this, L.T("No fue posible enviar los archivos", "The files could not be sent"), e.Message); }); }
            });
        }

        // Llega desde el hilo de copias.
        IfExists? AskReplace(CopyJob job, string target)
        {
            int n = -1;
            Dispatcher.Invoke(new Action(delegate
            {
                Window owner = files != null && files.IsVisible ? (Window)files : this;
                n = Dialogs.Choose(owner, L.T("Ya hay un «", "There is already a \"") + System.IO.Path.GetFileName(target) + "»", job.Files > 1 ? L.T("Tu respuesta se aplica a todos los archivos de esta transferencia.", "Your answer applies to every file in this copy.") : L.T("¿Qué hago con el que está en el destino?", "What should happen to the one at the destination?"), L.T("Sustituir", "Replace"), L.T("Conservar ambos", "Keep both"), L.T("Anular la copia", "Cancel copy"));
            }));
            return n == 0 ? IfExists.Replace : n == 1 ? IfExists.KeepBoth : (IfExists?)null;
        }

        // ------------------------------------------------------------ cierre

        void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (finished) return;
            e.Cancel = true;
            if (closing) return;
            if (!shell.Exiting && client != null && client.Files.Jobs.Exists(j => j.State == CopyState.Running || j.State == CopyState.Waiting)
                && !Dialogs.Confirm(this, L.T("Quedan copias pendientes", "Copies are not finished"), L.T("Si cierras ahora quedarán incompletas. Otro día puedes repetir la copia para continuar.", "If you close now they will be left halfway. Repeat the copy another day to continue."), L.T("Cerrar", "Close"))) return;
            closing = true;
            timer.Stop(); topTimer.Stop(); barPopup.IsOpen = false; infoPopup.IsOpen = false;
            if (files != null) files.CloseForGood();
            Hide();
            RemoteClient c = client; VideoPlayer p = surface.Player;
            surface.Attach(null);
            // Cerrar la conexion puede tardar un momento: que no se note en la ventana.
            Util.Start(L.T("Sesión cerrada", "Session closed"), ThreadPriority.Normal, delegate
            {
                if (c != null) c.Dispose();
                if (p != null) p.Dispose();
                Dispatcher.BeginInvoke(new Action(delegate { finished = true; Close(); shell.SessionClosed(this); }));
            });
        }
    }
}
