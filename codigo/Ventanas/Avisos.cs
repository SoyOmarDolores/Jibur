// Preguntas breves y avisos en el equipo controlado (quien esta conectado y peticion de permiso).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Media;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Jibur.Host;
using Jibur.Net;

namespace Jibur.UI
{
    /// <summary>Abre en el navegador la pagina para iniciar sesion en Tailscale; si aun no la hay, la pide y la abre en cuanto llega.</summary>
    sealed class SignIn
    {
        /// <summary>Solo para pruebas: en lugar de abrir el navegador.</summary>
        public static Action<string> TestOpen;
        double until;

        public void Press(Window w, IAccess a) { if (!Open(w, a)) { until = Clock.Ms + 25000; a.TailLogin(); } }
        public void Check(Window w, IAccess a) { if (Clock.Ms < until && Open(w, a)) until = 0; }

        static bool Open(Window w, IAccess a)
        {
            string url = a.State.TailLogin;
            if (!TailscaleNode.IsLogin(url)) return false;
            if (TestOpen != null) { TestOpen(url); return true; }
            // Desde los ajustes del servicio, que se abren como administrador, el navegador no debe heredar ese permiso.
            try { if (Service.Installer.IsAdmin) Process.Start("explorer.exe", "\"" + url + "\""); else Process.Start(url); }
            catch (System.ComponentModel.Win32Exception) { Dialogs.Tell(w, L.T("No fue posible abrir el navegador", "The browser could not be opened"), L.T("La página de acceso es ", "The sign-in page is ") + url); }
            return true;
        }
    }

    public static class Dialogs
    {
        public static Window Make(Window owner, string title, StackPanel body)
        {
            var w = new Window();
            Ui.Prepare(w);
            w.Title = "Jibur"; w.SizeToContent = SizeToContent.WidthAndHeight; w.ResizeMode = ResizeMode.NoResize;
            if (owner != null && owner.IsVisible) { w.Owner = owner; w.WindowStartupLocation = WindowStartupLocation.CenterOwner; w.ShowInTaskbar = false; }
            else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            body.Margin = new Thickness(24, 20, 24, 20); body.MinWidth = 340; body.MaxWidth = 440;
            TextBlock t = Ui.Text(title, "Heading"); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 0, 0, 8);
            body.Children.Insert(0, t);
            w.Content = body;
            return w;
        }

        public static TextBlock Paragraph(string text) { var t = new TextBlock(); t.Text = text; t.TextWrapping = TextWrapping.Wrap; t.SetResourceReference(TextBlock.ForegroundProperty, "Dim"); return t; }

        public static StackPanel Buttons(params Button[] list)
        {
            var p = new StackPanel(); p.Orientation = Orientation.Horizontal; p.HorizontalAlignment = HorizontalAlignment.Right; p.Margin = new Thickness(0, 20, 0, 0);
            foreach (Button b in list) { if (p.Children.Count > 0) b.Margin = new Thickness(8, 0, 0, 0); b.MinWidth = 92; p.Children.Add(b); }
            return p;
        }

        public static Button Button(string text, string style, Action click)
        {
            var b = new Button(); b.Content = text;
            if (style != null) b.SetResourceReference(FrameworkElement.StyleProperty, style);
            b.Click += delegate { click(); };
            return b;
        }

        /// <summary>Muestra las opciones y devuelve cual se ha elegido; -1 si se cierra. La primera es la principal.</summary>
        public static int Choose(Window owner, string title, string text, params string[] options)
        {
            int result = -1;
            var body = new StackPanel(); body.Children.Add(Paragraph(text));
            Window w = null;
            var list = new List<Button>();
            for (int i = options.Length - 1; i >= 0; i--) { int n = i; Button b = Button(options[i], i == 0 ? "Primary" : null, delegate { result = n; w.Close(); }); if (i == 0) b.IsDefault = true; list.Add(b); }
            body.Children.Add(Buttons(list.ToArray()));
            w = Make(owner, title, body);
            w.PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) w.Close(); };
            w.ShowDialog();
            return result;
        }

        public static bool Confirm(Window owner, string title, string text, string yes) { return Choose(owner, title, text, yes, L.T("Cancelar", "Cancel")) == 0; }
        public static void Tell(Window owner, string title, string text) { Choose(owner, title, text, L.T("Listo", "Got it")); }

        /// <summary>Explica que es usar los numeros por Internet y pregunta si activarlo.</summary>
        public static bool AskInternet(Window owner)
        {
            return Confirm(owner, L.T("¿Permitir tu número también por Internet?", "Let your number work over the Internet too?"), L.T("Los equipos se ubicarán en la red pública de BitTorrent y se unirán directamente, sin cuentas ni servidores. Debe estar activo en ambos, como viene de inicio.\n\n", "Computers will find each other on the public BitTorrent network and connect directly, with no accounts or servers. It must be on at both ends, as it is by default.\n\n")
                + L.T("Esa red verá la IP pública de este equipo, no su número ni su nombre. No todas lo toleran: en el trabajo, consulta antes.", "That network will see this computer's public IP, not its number or name. Not every network allows it: at work, ask first."), L.T("Activar", "Turn on"));
        }

        /// <summary>Pide un texto. check devuelve el motivo por el que no vale, o null.</summary>
        public static string Ask(Window owner, string title, string value, string yes, Func<string, string> check)
        {
            string result = null;
            var body = new StackPanel(); var box = new TextBox(); box.Text = value; box.MinWidth = 340;
            AutomationProperties.SetName(box, title);
            TextBlock error = Error();
            Window w = null;
            Button ok = Button(yes, "Primary", delegate
            {
                string bad = check == null ? null : check(box.Text.Trim());
                if (bad != null) { error.Text = bad; error.Show(true); return; }
                result = box.Text.Trim(); w.Close();
            });
            ok.IsDefault = true;
            Button no = Button(L.T("Cancelar", "Cancel"), null, delegate { w.Close(); }); no.IsCancel = true;
            body.Children.Add(box); body.Children.Add(error); body.Children.Add(Buttons(no, ok));
            w = Make(owner, title, body);
            w.Loaded += delegate { box.Focus(); box.SelectAll(); };
            w.ShowDialog();
            return result;
        }

        static TextBlock Error() { var t = new TextBlock(); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(2, 8, 0, 0); t.SetResourceReference(TextBlock.ForegroundProperty, "Bad"); t.Show(false); return t; }

        /// <summary>Pide una contrasena nueva dos veces. Null si se cancela.</summary>
        public static string NewPassword(Window owner)
        {
            string result = null;
            var body = new StackPanel();
            body.Children.Add(Paragraph(L.T("Con ella se podrá entrar en este equipo sin que nadie acepte. Mejor una frase de varias palabras.", "With it, anyone can get into this computer without someone accepting. A phrase of several words is best.")));
            var one = new PasswordBox(); var two = new PasswordBox();
            var l1 = new TextBlock(); l1.Text = L.T("Clave", "Password"); l1.Margin = new Thickness(0, 16, 0, 6);
            var l2 = new TextBlock(); l2.Text = L.T("Repite la clave", "Repeat it"); l2.Margin = new Thickness(0, 12, 0, 6);
            AutomationProperties.SetName(one, l1.Text); AutomationProperties.SetName(two, l2.Text);
            TextBlock error = Error();
            Window w = null;
            Button ok = Button(L.T("Guardar", "Save"), "Primary", delegate
            {
                string bad = PasswordProblem(one.Password) ?? (one.Password != two.Password ? L.T("No coinciden.", "They do not match.") : null);
                if (bad != null) { error.Text = bad; error.Show(true); return; }
                result = one.Password; w.Close();
            });
            ok.IsDefault = true;
            Button no = Button(L.T("Cancelar", "Cancel"), null, delegate { w.Close(); }); no.IsCancel = true;
            foreach (UIElement e in new UIElement[] { l1, one, l2, two, error, Buttons(no, ok) }) body.Children.Add(e);
            w = Make(owner, L.T("Clave fija", "Permanent password"), body);
            w.Loaded += delegate { one.Focus(); };
            w.ShowDialog();
            return result;
        }

        /// <summary>Motivo por el que una contrasena permanente es demasiado debil, o null.</summary>
        public static string PasswordProblem(string p)
        {
            if (p.Length < 8) return L.T("Debe tener 8 caracteres o más.", "Use at least 8 characters.");
            var different = new HashSet<char>(p);
            if (different.Count < 5) return L.T("Muy débil: usa caracteres más variados.", "Too easy: it repeats very few characters.");
            int steps = 0;
            for (int i = 1; i < p.Length; i++) if (Math.Abs(p[i] - p[i - 1]) <= 1) steps++;
            if (steps >= p.Length - 2) return L.T("Muy débil: son caracteres en secuencia.", "Too easy: the characters are in sequence.");
            foreach (string c in new[] { "password", "contrase", "qwerty", "asdfgh", "admin123", "abc123" }) if (p.ToLowerInvariant().Contains(c) && p.Length < 14) return L.T("Esa es demasiado común. Elige otra.", "Anyone would try that one. Choose another.");
            return null;
        }
    }

    /// <summary>Avisos en la pantalla del equipo controlado. Siempre se ve quien esta conectado: no hay modo oculto.</summary>
    public sealed class HostNotices : IDisposable
    {
        readonly HostServer server;
        readonly Dispatcher ui;
        Banner banner;
        List<HostSession> shown = new List<HostSession>();

        public HostNotices(HostServer server)
        {
            this.server = server; ui = Dispatcher.CurrentDispatcher;
            server.Approver = Approve;
            server.Changed += OnChanged;
        }

        void OnChanged() { ui.Post(Update); }

        void Update()
        {
            List<HostSession> now = server.Sessions;
            if (now.SequenceEqual(shown)) return;
            shown = now;
            if (now.Count == 0) { if (banner != null) banner.Close(); banner = null; return; }
            bool first = banner == null;
            if (first) banner = new Banner();
            banner.Fill(now);
            if (first) banner.Show();
        }

        bool Approve(HostSession s)
        {
            bool result = false;
            var done = new ManualResetEvent(false);
            ui.Post(delegate { new ApprovalWindow(s, server.Settings.Permissions, delegate(bool ok) { result = ok; done.Set(); }).Show(); });
            done.WaitOne(40000);
            return result;
        }

        public void Dispose() { server.Changed -= OnChanged; server.Approver = null; if (banner != null) banner.Close(); }
    }

    sealed class Banner : Window
    {
        readonly StackPanel rows = new StackPanel();
        bool moved;

        public Banner()
        {
            Ui.Prepare(this);
            Title = L.T("Jibur: alguien maneja este equipo", "Jibur: this computer is being controlled");
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false; ShowActivated = false; Topmost = true; SizeToContent = SizeToContent.WidthAndHeight;

            var card = new Border(); card.CornerRadius = new CornerRadius(10); card.BorderThickness = new Thickness(1); card.Padding = new Thickness(14, 5, 6, 5); card.Margin = new Thickness(14, 8, 14, 16);
            card.SetResourceReference(Border.BackgroundProperty, "Card"); card.SetResourceReference(Border.BorderBrushProperty, "Line");
            var fx = new DropShadowEffect(); fx.BlurRadius = 14; fx.ShadowDepth = 2; fx.Opacity = 0.3; fx.Direction = 270; card.Effect = fx;
            card.Child = rows; card.Cursor = Cursors.SizeAll;
            card.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { if (e.ButtonState == MouseButtonState.Pressed) { moved = true; DragMove(); } };
            Content = card;
            Loaded += delegate { Center(); }; SizeChanged += delegate { if (!moved) Center(); };
        }

        void Center() { Left = SystemParameters.WorkArea.Left + (SystemParameters.WorkArea.Width - ActualWidth) / 2; Top = SystemParameters.WorkArea.Top; }

        /// <summary>Una linea por cada conexion, con su boton para cortarla.</summary>
        public void Fill(List<HostSession> sessions)
        {
            rows.Children.Clear();
            foreach (HostSession one in sessions)
            {
                HostSession s = one;
                var row = new DockPanel(); row.Margin = new Thickness(0, rows.Children.Count > 0 ? 4 : 0, 0, 0);
                var dot = new Ellipse(); dot.Width = dot.Height = 9; dot.Margin = new Thickness(0, 1, 10, 0); dot.SetResourceReference(Shape.FillProperty, "Bad");
                row.Children.Add(dot);
                Button end = Dialogs.Button(L.T("Cortar conexión", "Disconnect"), "Danger", delegate { s.End(ByeReason.Closed); });
                end.MinHeight = 28; end.Padding = new Thickness(12, 0, 12, 0); end.Margin = new Thickness(16, 0, 0, 0); end.Focusable = false;
                DockPanel.SetDock(end, Dock.Right); row.Children.Add(end);
                var t = new TextBlock(); t.VerticalAlignment = VerticalAlignment.Center;
                t.Inlines.Add(new System.Windows.Documents.Bold(new System.Windows.Documents.Run(s.ViewerName)));
                t.Inlines.Add((s.FilesOnly ? L.T(" puede ver los archivos de este equipo desde las ", " has access to this computer's files since ") : L.T(" está dentro de este equipo desde las ", " has been connected to this computer since ")) + s.Since.ToString("HH:mm"));
                t.ToolTip = L.T("Desde ", "From ") + s.Address + (s.Relayed ? L.T(", usando tu servidor", ", through your server") : "");
                row.Children.Add(t);
                rows.Children.Add(row);
            }
        }
    }

    sealed class ApprovalWindow : Window
    {
        const int Seconds = 30;
        readonly Action<bool> answer;
        bool answered;

        public ApprovalWindow(HostSession s, Allow allowed, Action<bool> answer)
        {
            this.answer = answer;
            var body = new StackPanel();
            var can = new List<string>();
            can.Add(L.T("ver tu pantalla", "see the screen"));
            if ((allowed & Allow.Control) != 0) can.Add(L.T("manejar ratón y teclado", "use mouse and keyboard"));
            if ((allowed & Allow.Files) != 0) can.Add(L.T("gestionar archivos", "manage files"));
            if ((allowed & Allow.Clipboard) != 0) can.Add(L.T("usar el portapapeles", "share the clipboard"));
            if ((allowed & Allow.Audio) != 0) can.Add(L.T("escuchar el audio", "hear the sound"));
            string last = can[can.Count - 1]; can.RemoveAt(can.Count - 1);
            body.Children.Add(Dialogs.Paragraph(L.T("Clave correcta desde ", "The right password was typed from ") + s.Address + (s.Relayed ? L.T(" (vía Internet)", " (over the Internet)") : "") + L.T(". Podrá ", ". They will be able to ") + (s.FilesOnly ? L.T("ver, copiar y eliminar archivos, pero no ver tu pantalla.", "view, copy and delete files, but not see your screen.")
                : (can.Count > 0 ? string.Join(", ", can) + L.T(" y ", " and ") : "") + last + ".")));
            TextBlock left = Dialogs.Paragraph(""); left.Margin = new Thickness(0, 12, 0, 0);
            body.Children.Add(left);
            Button no = Dialogs.Button(L.T("No permitir", "Reject"), null, delegate { Answer(false); }), yes = Dialogs.Button(L.T("Aceptar", "Allow"), "Primary", delegate { Answer(true); });
            body.Children.Add(Dialogs.Buttons(no, yes));
            Window w = Dialogs.Make(null, "«" + s.ViewerName + L.T("» desea ", "\" wants to ") + (s.FilesOnly ? L.T("transferir archivos con este equipo", "copy files with this computer") : L.T("entrar en este equipo", "connect to this computer")), body);
            object content = w.Content; w.Content = null; Content = content;
            Ui.Prepare(this);
            Title = "Jibur"; SizeToContent = SizeToContent.WidthAndHeight; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterScreen; Topmost = true;

            double limit = Clock.Ms + Seconds * 1000;
            var timer = new DispatcherTimer(); timer.Interval = TimeSpan.FromMilliseconds(250);
            EventHandler tick = delegate
            {
                int n = (int)Math.Ceiling((limit - Clock.Ms) / 1000);
                left.Text = L.T("Sin respuesta, se rechaza en ", "If nobody answers, it will be rejected in ") + Util.Duration(Math.Max(0, n)) + ".";
                if (n <= 0 || s.Ended) Answer(false);
            };
            timer.Tick += tick; tick(null, null); timer.Start();
            Loaded += delegate { no.Focus(); Activate(); if (!HostServer.LoopbackOnly) SystemSounds.Exclamation.Play(); }; // el foco en Rechazar: un Intro suelto no abre la puerta
            Closed += delegate { timer.Stop(); Answer(false); };
        }

        void Answer(bool ok)
        {
            if (answered) return;
            answered = true;
            answer(ok);
            Dispatcher.BeginInvoke(new Action(Close));
        }
    }
}
