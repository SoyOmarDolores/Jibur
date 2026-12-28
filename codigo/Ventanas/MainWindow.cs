// Ventana principal: datos para entrar en este equipo y lista de equipos a los que conectar.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Windows.Threading;
using Jibur.App;
using Jibur.Host;
using Jibur.Net;
using Jibur.Service;

namespace Jibur.UI
{
    public sealed class MainWindow : Window
    {
        readonly Shell shell;
        readonly FrameworkElement root;
        readonly DispatcherTimer timer;
        List<FoundHost> found = new List<FoundHost>();
        bool searching, searched;
        string shown;
        double nextSearch, nextFirewall, nextUpdate;
        FirewallState firewall = FirewallState.Unknown;
        readonly SignIn signIn = new SignIn(); Action idAction = delegate { };
        /// <summary>Solo para pruebas: equipos de ejemplo en lugar de buscar en la red.</summary>
        public static List<FoundHost> TestFound;

        public MainWindow(Shell shell)
        {
            this.shell = shell;
            Title = "Jibur"; Width = 1000; Height = 660; MinWidth = 800; MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            root = Ui.Fill(this, "Principal.xaml");

            Text("Computer").Text = Environment.MachineName;
            root.Get<Image>("Logo").Source = Ui.Logo();
            root.Get<Button>("Settings").Content = Ui.Labeled("\uE713", L.T("Ajustes", "Settings"));
            Click("Settings", delegate { shell.ShowSettings(0); });
            Click("UpdateButton", delegate { try { System.Diagnostics.Process.Start(Updates.Download); } catch (System.ComponentModel.Win32Exception) { Ui.Copy(Updates.Download); } });
            root.Get<Button>("About").Content = Ui.Labeled("\uE946", L.T("Acerca de", "About"));
            Click("About", delegate { new AboutWindow(this).ShowDialog(); });
            Copy("CopyAddress", () => Text("Address").Text);
            Copy("CopyPublic", () => shell.Access.State.PublicAddress);
            Copy("CopyId", () => Target.FormatId(shell.Access.State.Id));
            Click("IdLink", delegate { idAction(); });
            Copy("CopyPassword", () => shell.Access.State.Password);
            Click("NewPassword", delegate { shell.Access.Renew(); });
            CheckBox on = root.Get<CheckBox>("Enabled");
            on.Click += delegate { shell.Settings.AccessEnabled = on.IsChecked == true; shell.AccessSettingsChanged(true); };
            Click("WarningButton", FixWarning);

            TextBox to = root.Get<TextBox>("To");
            to.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) Connect(false); };
            to.TextChanged += delegate { Text("ToError").Show(false); };
            Click("Go", delegate { Connect(false); });
            root.Get<Button>("GoFiles").Content = Ui.Labeled("\uE8B7", L.T("Archivos", "Files"));
            Click("GoFiles", delegate { Connect(true); });
            Click("Search", Search);
            root.Get<ContentControl>("Searching").Content = Ui.Spinner(16);

            timer = new DispatcherTimer(); timer.Interval = TimeSpan.FromSeconds(1); timer.Tick += delegate { Tick(); };
            IsVisibleChanged += delegate { if (IsVisible) { timer.Start(); nextSearch = nextFirewall = 0; Refresh(); RefreshHosts(); Tick(); } else timer.Stop(); };
            Loaded += delegate { to.Focus(); };
            Closing += delegate(object s, System.ComponentModel.CancelEventArgs e) { if (!shell.Exiting) { e.Cancel = true; Hide(); shell.MainHidden(); } };
        }

        TextBlock Text(string name) { return root.Get<TextBlock>(name); }
        void Click(string name, Action a) { root.Get<Button>(name).Click += delegate { a(); }; }

        void Copy(string name, Func<string> text)
        {
            Button b = root.Get<Button>(name);
            b.Click += delegate
            {
                Ui.Copy(text());
                b.Content = "\uE73E"; // visto bueno durante un momento
                var t = new DispatcherTimer(); t.Interval = TimeSpan.FromSeconds(1.2);
                t.Tick += delegate { t.Stop(); b.Content = "\uE8C8"; };
                t.Start();
            };
        }

        void Tick()
        {
            double now = Clock.Ms;
            if (now >= nextSearch && WindowState != WindowState.Minimized) Search();
            if (now >= nextUpdate && TestFound == null)
            {
                nextUpdate = now + 6 * 3600 * 1000; // al abrir y cada seis horas
                Util.Start("Actualizaciones", ThreadPriority.BelowNormal, delegate
                {
                    string version = Updates.Newer();
                    if (version != null) this.Post(delegate { ShowUpdate(version); });
                });
            }
            if (now >= nextFirewall && !shell.Access.Service && shell.Settings.AccessEnabled && TestFound == null)
            {
                nextFirewall = double.MaxValue;
                Util.Start("Cortafuegos", ThreadPriority.BelowNormal, delegate
                {
                    FirewallState f = Firewall.Check(System.Reflection.Assembly.GetExecutingAssembly().Location);
                    this.Post(delegate { firewall = f; nextFirewall = Clock.Ms + (f == FirewallState.Allowed || f == FirewallState.Unknown ? 120000 : 5000); Refresh(); });
                });
            }
        }

        void ShowUpdate(string version)
        {
            Text("UpdateText").Text = L.T("Hay una versión nueva de Jibur: ", "A new version of Jibur is available: ") + version + L.T(". Descárgala, cierra Jibur y sustituye el archivo.", ". Download it, close Jibur and replace the file.");
            root.Get<Button>("UpdateButton").Content = L.T("Descargar", "Download");
            root.Get<FrameworkElement>("Update").Show(true);
        }

        // ------------------------------------------------------------ este equipo

        /// <summary>Muestra el estado actual del acceso a este equipo.</summary>
        public void Refresh()
        {
            AccessState a = shell.Access.State;
            string color, text;
            if (!a.Enabled) { color = "Dim"; text = L.T("Conexiones desactivadas", "Not accepting connections"); }
            else if (a.Error != "") { color = "Bad"; text = L.T("Imposible recibir conexiones. ", "Cannot receive connections. ") + a.Error; }
            else if (a.InSession) { color = "Accent"; text = a.Who(L.T("está dentro ahora", "is connected now"), L.T("están dentro ahora", "are connected now")) + (a.FilesOnly ? L.T(", solo para transferir archivos", ", only to copy files") : ""); }
            else { color = "Good"; text = shell.Access.Service ? L.T("Preparado para recibirte, incluso sin iniciar sesión", "Ready to receive connections, even before sign-in") : L.T("Preparado para recibir conexiones", "Ready to receive connections"); }
            root.Get<Ellipse>("StateDot").SetResourceReference(Shape.FillProperty, color);
            Text("StateText").Text = text;

            root.Get<FrameworkElement>("Data").Show(a.Enabled);
            List<IPAddress> ips = TestFound != null ? new List<IPAddress> { IPAddress.Parse("192.168.1.34") } : HostServer.LocalAddresses();
            string port = a.Port == 21900 || a.Port == 0 ? "" : ":" + a.Port;
            TextBlock address = Text("Address");
            address.Text = ips.Count == 0 ? L.T("Sin conexión de red", "No network") : ips[0] + port;
            address.ToolTip = ips.Count > 1 ? L.T("Otras: ", "Also: ") + string.Join(", ", ips.Skip(1).Select(x => x + port)) : null;
            root.Get<Button>("CopyAddress").Show(ips.Count > 0);

            root.Get<FrameworkElement>("PublicBlock").Show(a.RouterEnabled);
            bool open = a.PublicAddress != "";
            Text("Public").Text = open ? a.PublicAddress : "…";
            root.Get<Button>("CopyPublic").Show(open);
            Text("PublicNote").Text = a.RouterError == "" ? L.T("Consultando al router…", "Asking the router…") : a.RouterError;
            Text("PublicNote").Show(!open);

            Text("Id").Text = a.Id == "" ? "…" : Target.FormatId(a.Id);
            root.Get<Button>("CopyId").Show(a.Id != "");
            signIn.Check(this, shell.Access);
            string link; Text("IdNote").Text = Reach(a, out link);
            Text("IdNote").ToolTip = a.InternetEnabled ? L.T("Te localizan en la red pública de BitTorrent. Allí se ve la IP pública\nde este equipo, no su número ni su nombre. Se desactiva en Ajustes, «Conexión por Internet».", "Others find it on the public BitTorrent network. It shows this computer's public IP,\nnot its number or name. Turn it off in Settings, \"Internet connection\".") : null;
            root.Get<Button>("IdLink").Show(link != null); root.Get<Button>("IdLink").Content = link;

            string p = a.Password;
            Text("Password").Text = p.Length == 8 ? p.Substring(0, 4) + " " + p.Substring(4) : p;
            Text("PasswordNote").Text = (shell.Access.Service ? L.T("Se renueva al reiniciar el equipo.", "Changes when the computer restarts.") : L.T("Se renueva cada vez que abres Jibur.", "Changes every time you open Jibur.")) + (a.HasPermanent ? L.T(" La clave fija también sirve.", " The permanent one works too.") : "");

            bool blocked = a.Enabled && !shell.Access.Service && (firewall == FirewallState.Missing || firewall == FirewallState.Blocked);
            root.Get<FrameworkElement>("Warning").Show(blocked);
            Text("WarningText").Text = L.T("El cortafuegos de Windows está impidiendo que otros lleguen a Jibur.", "Windows Firewall is stopping other computers from reaching Jibur.");
            root.Get<Button>("WarningButton").Content = Ui.Labeled("\uEA18", L.T("Aceptar", "Allow"));

            CheckBox on = root.Get<CheckBox>("Enabled");
            on.Show(!shell.Access.Service);
            on.IsChecked = shell.Settings.AccessEnabled;
        }

        // Desde donde se llega a este equipo con su numero, y que se puede hacer para que sea desde mas sitios (null si nada).
        string Reach(AccessState a, out string link)
        {
            string Here = L.T("Disponible en tu red", "Works on this network");
            idAction = delegate { shell.ShowSettings(1); }; link = null;
            // Si el servidor es este mismo equipo, estar conectado a el no quiere decir que se llegue desde fuera.
            if ((a.RelayOnline && (!a.ServerEnabled || a.Invitation != "")) || (a.InternetReady && !a.InternetHard)) return Here + L.T(" y por Internet.", " and over the Internet.");
            bool tail = Tailscale.Last.State == TailscaleState.Running;
            if (a.RelayEnabled || a.ServerEnabled)
            {
                link = L.T("Comprobar el servidor", "Check the server");
                return Here + (tail ? L.T(" y vía Tailscale. ", " and through Tailscale. ") : ". ") + (a.RelayOnline ? L.T("Tu servidor aún no es accesible desde Internet.", "Your server cannot be reached from the Internet yet.") : a.RelayError != "" ? a.RelayError : L.T("Enlazando con tu servidor…", "Connecting to your server…"));
            }
            if (tail) return Here + L.T(" y en tus equipos Tailscale, donde estén.", " and on your Tailscale computers, wherever they are.");
            if (a.TailEnabled && a.TailState == TailscaleState.NeedsLogin && !a.TailApproval)
            {
                link = L.T("Entrar en Tailscale", "Sign in to Tailscale"); idAction = delegate { signIn.Press(this, shell.Access); };
                return Here + L.T(". Para usar Tailscale falta iniciar sesión.", ". Sign in to use it with Tailscale.");
            }
            if (a.TailEnabled && a.TailState == TailscaleState.Starting) return Here + L.T(". Arrancando Tailscale…", ". Starting Tailscale…");
            if (!a.InternetEnabled)
            {
                link = L.T("Activar también por Internet", "Use it over the Internet too");
                if (!shell.Access.Service) idAction = delegate { if (shell.AskInternet(this)) Refresh(); };
                return Here + L.T(", sin ajustes.", ", with no setup.");
            }
            if (!a.InternetReady && !a.InternetFailed) return Here + L.T(". Alistando el acceso por Internet…", ". Getting ready for the Internet…");
            link = L.T("Sumar Tailscale", "Use Tailscale too");
            return Here + (a.InternetFailed ? L.T(". Por Internet no disponible: falta conexión o esta red lo impide.", ". Not available over the Internet now: no connection, or this network blocks it.") : L.T(" y por Internet, aunque no desde cualquier red: el router local lo complica.", " and over the Internet, though not from every network: the router here makes it hard."));
        }

        void FixWarning()
        {
            // Windows pide confirmacion de administrador antes de cambiar el cortafuegos.
            Util.Start("Cortafuegos", ThreadPriority.Normal, delegate { Installer.RunElevated("--cortafuegos"); this.Post(delegate { nextFirewall = 0; Tick(); }); });
        }

        // ------------------------------------------------------------ otros equipos

        void Connect(bool files)
        {
            TextBox to = root.Get<TextBox>("To");
            string text = to.Text.Trim(), problem = shell.Check(ref text);
            if (problem != null) { Text("ToError").Text = problem; Text("ToError").Show(true); to.Focus(); return; }
            to.Text = "";
            shell.Connect(text, files);
        }

        void Search()
        {
            nextSearch = Clock.Ms + 20000;
            if (TestFound != null) { found = TestFound; searched = true; RefreshHosts(); return; }
            if (searching) return;
            searching = true; RefreshHosts();
            string own = shell.Settings.DeviceTag;
            Util.Start("Búsqueda", ThreadPriority.BelowNormal, delegate
            {
                List<FoundHost> list = null;
                // Con Tailscale dura varios segundos: los que contestan se van viendo, sin quitar aun a los de la vez anterior.
                try { list = Discovery.Search(1500, own, delegate(List<FoundHost> some) { this.Post(delegate { found = some.Concat(found.Where(x => !some.Exists(y => y.Tag == x.Tag))).ToList(); RefreshHosts(); }); }); }
                catch (System.Net.Sockets.SocketException e) { Log.Warn(L.T("Error al buscar en la red: ", "Network search: ") + e.Message); }
                this.Post(delegate { searching = false; searched = true; if (list != null) found = list; Refresh(); RefreshHosts(); });
            });
        }

        public void RefreshHosts()
        {
            var saved = root.Get<WrapPanel>("Saved"); var near = root.Get<WrapPanel>("Found");
            List<SavedHost> mine = shell.Book.Hosts.OrderByDescending(x => x.LastUsed, StringComparer.Ordinal).ToList();
            List<FoundHost> others = found.Where(f => !mine.Exists(h => Same(h, f))).ToList();
            bool changed = false, tail = Tailscale.Last.State == TailscaleState.Running;
            foreach (SavedHost h in mine)
            {
                // El router puede haberle dado otra direccion.
                FoundHost f = found.Find(x => Same(h, x));
                if (f != null && h.Tag == f.Tag && f.Where != h.Address && Discovery.IsLan(h.Address) && Discovery.IsLan(f.Address)) { h.Address = f.Where; changed = true; }
            }
            if (changed) shell.Book.Save();

            root.Get<FrameworkElement>("SavedBlock").Show(mine.Count > 0);
            root.Get<FrameworkElement>("Searching").Show(searching);
            Text("NearTitle").Text = tail ? L.T("En tu red y en Tailscale", "On this network and Tailscale") : L.T("En tu red", "On this network");
            TextBlock none = Text("NoneFound");
            none.Show(others.Count == 0 && searched);
            none.Text = found.Count > 0 ? L.T("Nadie más tiene Jibur abierto.", "No other computers with Jibur open.")
                : (tail ? L.T("No hay otros equipos con Jibur en tu red ni en tu Tailscale.", "No other computer on this network or your Tailscale has Jibur open.") : L.T("No hay otros equipos con Jibur en tu red.", "No other computer on this network has Jibur open.")) + L.T(" Lleva Jibur.exe al otro equipo y ábrelo: saldrá aquí. Si está en otra red, escribe su número arriba.", " Copy Jibur.exe to the other computer and open it: it will show up here. If it is on another network, type its number above.");

            // Las tarjetas solo se rehacen si cambia algo: hacerlo en cada busqueda quitaria el foco, y a veces un clic a medias.
            string now = string.Join("\n", mine.Select(h => string.Join("|", System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(h), h.Name, h.Address, string.Join(",", h.Others), found.Exists(x => Same(h, x))))) + "\n\n" + string.Join("\n", others.Select(x => string.Join("|", x.Name, x.Id, x.Where, x.Tag)));
            if (now == shown) return;
            shown = now;
            saved.Children.Clear(); near.Children.Clear();
            foreach (SavedHost h in mine) saved.Children.Add(Card(h, found.Find(x => Same(h, x))));
            foreach (FoundHost f in others)
            {
                FoundHost x = f;
                // Mejor su numero que su direccion: vale tambien desde otra red. Las versiones anteriores no lo dicen.
                near.Children.Add(Card(x.Name, x.Id != "" ? Target.FormatId(x.Id) : x.Where, x.Where, true, null, delegate { var h = new SavedHost(); h.Name = x.Name; h.Address = x.Id != "" ? x.Id : x.Where; h.Others.Add(x.Where); h.Tag = x.Tag; return h; }));
            }
        }

        static bool Same(SavedHost h, FoundHost f) { return h.Tag != "" ? h.Tag == f.Tag : h.Address == f.Where || (f.Id != "" && f.Id == h.Number()); }

        UIElement Card(SavedHost h, FoundHost near)
        {
            string id = h.Number(), line = id != "" ? Target.FormatId(id) : h.Address;
            string known = string.Join(", ", new[] { h.Address }.Concat(h.Others).Where(x => !Target.IsId(x)).Distinct());
            return Card(h.Name == "" ? line : h.Name, line, known, near != null, () => Menu(h), () => h);
        }

        internal ContextMenu Menu(SavedHost h)
        {
            var m = new ContextMenu();
            m.Items.Add(Ui.Item(L.T("Conectar", "Connect"), "\uE8AF", delegate { shell.Connect(h); }));
            m.Items.Add(Ui.Item(L.T("Transferir archivos", "Copy files"), "\uE8B7", delegate { shell.Connect(h, true); }));
            if (h.Macs.Count > 0) m.Items.Add(Ui.Item(L.T("Despertar", "Wake up"), "\uE7E8", delegate { shell.Wake(h); Dialogs.Tell(this, L.T("Orden de encendido enviada", "Wake-up signal sent"), L.T("Si el equipo acepta Wake-on-LAN y está en tu red, aparecerá en unos momentos.", "If that computer supports Wake-on-LAN and is on this network, it will appear shortly.")); }));
            m.Items.Add(new Separator());
            m.Items.Add(Ui.Item(L.T("Renombrar…", "Rename…"), "\uE8AC", delegate
            {
                string n = Dialogs.Ask(this, L.T("Nombre del equipo", "Computer name"), h.Name, L.T("Guardar", "Save"), x => x == "" ? L.T("Pon un nombre.", "Type a name.") : null);
                if (n != null) { h.Name = n; shell.Book.Save(); RefreshHosts(); }
            }));
            if (h.Password != "") m.Items.Add(Ui.Item(L.T("Borrar la clave guardada", "Forget the password"), "\uE72E", delegate { h.Password = ""; shell.Book.Save(); RefreshHosts(); }));
            m.Items.Add(Ui.Item(L.T("Sacar de la lista", "Remove from list"), "\uE74D", delegate { shell.Book.Hosts.Remove(h); shell.Book.Save(); RefreshHosts(); }));
            return m;
        }

        UIElement Card(string name, string line, string addresses, bool near, Func<ContextMenu> menu, Func<SavedHost> host)
        {
            var g = new Grid();
            foreach (GridLength w in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
            var badge = new Border(); badge.Width = badge.Height = 40; badge.CornerRadius = new CornerRadius(20); badge.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
            badge.Child = Ui.Glyph("\uE7F4", 17, "Accent");
            g.Children.Add(badge);
            var texts = new StackPanel(); texts.VerticalAlignment = VerticalAlignment.Center; texts.Margin = new Thickness(12, 0, 6, 0);
            var t = new TextBlock(); t.Text = name; t.FontWeight = FontWeights.SemiBold; t.TextTrimming = TextTrimming.CharacterEllipsis; if (name.Length > 16) t.ToolTip = name;
            texts.Children.Add(t);
            var second = new StackPanel(); second.Orientation = Orientation.Horizontal; second.Margin = new Thickness(0, 2, 0, 0);
            if (near) { var dot = new Ellipse(); dot.Width = dot.Height = 7; dot.Margin = new Thickness(0, 2, 6, 0); dot.SetResourceReference(Shape.FillProperty, "Good"); dot.ToolTip = L.T("Activo y con Jibur abierto", "On, with Jibur open"); second.Children.Add(dot); }
            TextBlock d = Ui.Text(line, "Small"); d.TextWrapping = TextWrapping.NoWrap; d.TextTrimming = TextTrimming.CharacterEllipsis;
            if (addresses != "" && addresses != line) d.ToolTip = addresses;
            second.Children.Add(d); texts.Children.Add(second);
            Grid.SetColumn(texts, 1); g.Children.Add(texts);

            var b = new Button(); b.SetResourceReference(StyleProperty, "CardButton"); b.Content = g; b.Width = 292; b.Margin = new Thickness(0, 0, 10, 10);
            AutomationProperties.SetName(b, L.T("Conectar con ", "Connect to ") + name + ", " + line);
            b.Click += delegate { shell.Connect(host()); };
            Button files = Small("\uE8B7", L.T("Transferir archivos con ", "Copy files with ") + name, L.T("Transferir archivos sin ver la pantalla. Arrástralos aquí para enviarlos.", "Copy files between both computers. Drag them here to send them."));
            files.Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; shell.Connect(host(), true); };
            Grid.SetColumn(files, 2); g.Children.Add(files);
            b.AllowDrop = true;
            b.DragOver += delegate(object s, DragEventArgs e)
            {
                bool ok = e.Data.GetDataPresent(DataFormats.FileDrop); e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true;
                if (ok) b.SetResourceReference(BorderBrushProperty, "Accent");
            };
            b.DragLeave += delegate { b.ClearValue(BorderBrushProperty); };
            b.Drop += delegate(object s, DragEventArgs e)
            {
                b.ClearValue(BorderBrushProperty); e.Handled = true;
                var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (paths != null) this.Post(delegate { shell.Send(host(), paths); }); // sin hacer esperar al programa desde el que se arrastra
            };
            if (menu != null)
            {
                Button more = Small("\uE712", L.T("Opciones de ", "More options for ") + name, L.T("Opciones", "More options"));
                more.Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; menu().OpenUnder(more); };
                Grid.SetColumn(more, 3); g.Children.Add(more);
                b.ContextMenuOpening += delegate(object s, ContextMenuEventArgs e) { e.Handled = true; ContextMenu m = menu(); m.PlacementTarget = b; m.IsOpen = true; };
                b.ContextMenu = new ContextMenu();
            }
            return b;
        }

        static Button Small(string glyph, string name, string tip) { Button b = Ui.IconButton(glyph, name); b.ToolTip = tip; b.Width = b.Height = b.MinHeight = 32; return b; }
    }
}
