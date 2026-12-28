// Ajustes. Los cambios se guardan y se aplican al momento.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Jibur.App;
using Jibur.Host;
using Jibur.Net;
using Jibur.Service;

namespace Jibur.UI
{
    public sealed class SettingsWindow : Window
    {
        readonly Shell shell;       // null si se editan los ajustes del servicio
        readonly Settings settings;
        readonly IAccess service;   // en ese caso, el estado del servicio
        readonly FrameworkElement root;
        readonly ListBox nav;
        bool relayBusy, serviceBusy, tailBusy, tailKnown, outdated = Installer.Outdated;
        double tailNext;
        readonly SignIn signIn = new SignIn();
        string relayTest = "", relayColor = "Dim";

        /// <summary>Los ajustes de este usuario.</summary>
        public SettingsWindow(Shell shell) : this(shell, shell.Settings, null) { }
        /// <summary>Los del servicio, que valen para todo el equipo.</summary>
        public SettingsWindow(Settings settings, IAccess service) : this(null, settings, service) { }

        SettingsWindow(Shell shell, Settings settings, IAccess service)
        {
            this.shell = shell; this.settings = settings; this.service = service;
            Title = shell == null ? L.T("Ajustes del servicio Jibur", "Jibur service settings") : L.T("Ajustes — Jibur", "Settings — Jibur"); Width = 880; Height = 700; MinWidth = 700; MinHeight = 420;
            WindowStartupLocation = shell == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
            root = Ui.Fill(this, "Ajustes.xaml");
            nav = root.Get<ListBox>("Nav");
            Section("\uE72E", L.T("Quién entra a tu PC", "Access to your PC"), 0); Section("\uE774", L.T("Conexión por Internet", "Internet connection"), 1);
            if (shell != null) { Section("\uE7F4", L.T("Cuando yo me conecto", "When I connect"), 2); Section("\uE713", L.T("Aplicación", "Application"), 3); }
            nav.SelectionChanged += delegate { ShowPage(); };
            nav.SelectedIndex = 0; ShowPage();

            Switch("AllowControl", () => settings.AllowControl, v => settings.AllowControl = v, true);
            Switch("AllowClipboard", () => settings.AllowClipboard, v => settings.AllowClipboard = v, true);
            Switch("AllowFiles", () => settings.AllowFiles, v => settings.AllowFiles = v, true);
            Switch("AllowAudio", () => settings.AllowAudio, v => settings.AllowAudio = v, true);
            Switch("AskFirst", () => settings.AskFirst, v => settings.AskFirst = v, true);
            Switch("Discoverable", () => settings.Discoverable, v => settings.Discoverable = v, true);
            Switch("OpenRouter", () => settings.OpenRouter, v => settings.OpenRouter = v, true);
            Btn("PermanentSet").Click += delegate { string p = Dialogs.NewPassword(this); if (p != null) { settings.SetPermanentPassword(p); Save(true); Refresh(); } };
            Btn("PermanentRemove").Click += delegate { if (Dialogs.Confirm(this, L.T("¿Borrar la clave fija?", "Remove the permanent password?"), L.T("Desde ahora solo servirá la clave de un solo uso.", "From now on only the temporary one will work."), L.T("Borrar", "Remove"))) { settings.SetPermanentPassword(""); Save(true); Refresh(); } };
            TextBox port = root.Get<TextBox>("Port");
            port.Text = settings.Port.ToString();
            port.LostKeyboardFocus += delegate { ChangePort(port.Text); };
            port.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) ChangePort(port.Text); };

            Switch("Hub", () => settings.ServerEnabled, v => settings.ServerEnabled = v, true);
            TextBox name = root.Get<TextBox>("HubName");
            name.Text = settings.ServerName;
            name.LostKeyboardFocus += delegate { ChangeHubName(name.Text); };
            name.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) ChangeHubName(name.Text); };
            Btn("HubCopy").Click += delegate { Ui.Copy(Access.State.Invitation); };
            Btn("HubRenew").Click += delegate
            {
                if (!Dialogs.Confirm(this, L.T("¿Generar otro código?", "Change the code?"), L.T("Los equipos que usan tu servidor dejarán de hallarlo hasta que les pongas el nuevo.", "Computers using your server will stop finding it until you give them the new code."), L.T("Renombrar", "Rename"))) return;
                if (shell == null) settings.KeepIdentity();
                settings.OwnKey(true); Save(true); Refresh();
            };

            TextBox relay = root.Get<TextBox>("Relay");
            root.Get<CheckBox>("RelayHost").IsChecked = settings.RelayEnabled || settings.RelayAddress == "";
            ShowRelay(new ServerCode(settings.RelayAddress, settings.UnprotectText(settings.RelayKey)));
            DataObject.AddPastingHandler(relay, delegate(object s, DataObjectPastingEventArgs e)
            {
                ServerCode c = ServerCode.Parse(e.DataObject.GetData(DataFormats.UnicodeText) as string);
                if (c == null || c.Key == "") return;
                e.CancelCommand(); ShowRelay(c);
            });
            root.Get<ContentControl>("RelaySpin").Content = Ui.Spinner(18);
            Btn("RelaySave").Click += delegate { SaveRelay(); };
            Btn("InternetService").Click += delegate { ServiceAction(); };
            Switch("Internet", () => settings.InternetEnabled, v => settings.ChooseInternet(v), true);
            CheckBox tail = root.Get<CheckBox>("Tail");
            tail.IsChecked = settings.TailscaleEnabled;
            tail.Click += delegate
            {
                bool leave = tail.IsChecked != true && Access.State.TailState == TailscaleState.Running;
                if (leave && !Dialogs.Confirm(this, L.T("¿Desactivar Tailscale?", "Stop using Tailscale?"), L.T("Este equipo saldrá de tu cuenta de Tailscale. Para volver tendrás que iniciar sesión de nuevo.", "This computer will leave your Tailscale account. To turn it on again you must sign in again."), L.T("Desactivarlo", "Stop using it"))) { tail.IsChecked = true; return; }
                settings.TailscaleEnabled = tail.IsChecked == true; Save(true); Refresh();
            };
            Btn("TailLogin").Click += delegate { signIn.Press(this, Access); };

            if (shell != null)
            {
                Choice("Quality", new[] { L.T("Automática", "Automatic"), L.T("Máxima", "Best possible"), L.T("Económica, consume menos datos", "Light, uses less data") }, () => settings.Quality, v => settings.Quality = v);
                int[] fps = { 30, 60, 120 };
                Choice("Fps", new[] { L.T("30 por segundo", "30 per second"), L.T("60 por segundo", "60 per second"), L.T("120 por segundo", "120 per second") }, () => Math.Max(0, Array.IndexOf(fps, settings.Fps)), v => settings.Fps = fps[v]);
                Choice("SystemKeys", new[] { L.T("Al remoto, en pantalla completa", "To the other one, in full screen"), L.T("Siempre al equipo remoto", "Always to the other computer"), L.T("Siempre a este equipo", "Always to this computer") }, () => settings.SystemKeysMode, v => settings.SystemKeysMode = v);
                Choice("Keyboard", new[] { L.T("Automático", "Automatic"), L.T("Según la posición de la tecla", "By key position"), L.T("Según el carácter", "By typed character") }, () => settings.KeyboardMode, v => settings.KeyboardMode = v);
                string[] themes = { "auto", "claro", "oscuro" };
                Choice("Theme", new[] { L.T("Igual que Windows", "Same as Windows"), L.T("Claro", "Light"), L.T("Oscuro", "Dark") }, () => Math.Max(0, Array.IndexOf(themes, settings.Theme)), v => { settings.Theme = themes[v]; Ui.ApplyTheme(settings.Theme); });
                Switch("Fit", () => settings.FitToWindow, v => settings.FitToWindow = v, false);
                Switch("Audio", () => settings.Audio, v => settings.Audio = v, false);
                Switch("Clipboard", () => settings.Clipboard, v => settings.Clipboard = v, false);
                string[] languages = { "auto", "es", "en" };
                Choice("Language", new[] { L.T("Como Windows", "Same as Windows"), "Español", "English" }, () => Math.Max(0, Array.IndexOf(languages, settings.Language)), v =>
                {
                    settings.Language = languages[v];
                    bool was = L.English; L.Set(settings.Language);
                    TextBlock note = root.Get<TextBlock>("LanguageNote");
                    note.Text = L.T("Cierra Jibur y ábrelo de nuevo para ver el cambio.", "Close Jibur and open it again to see the change.");
                    note.Show(true); L.English = was; // hasta entonces, las ventanas siguen en el idioma anterior
                });
                Switch("CloseToTray", () => settings.CloseToTray, v => settings.CloseToTray = v, false);
                Switch("Autostart", () => Autostart.Enabled, v => Autostart.Enabled = v, false);
                root.Get<TextBlock>("About").Text = "Jibur " + Program.VersionText + L.T("\nAutor: Omar Dolores · omardolores.com\nTus ajustes y contactos están en ", "\nAuthor: Omar Dolores · omardolores.com\nYour settings and computers are saved in ") + settings.Folder;
                Btn("Licenses").Click += delegate { ShowLicenses(); };
                Btn("OpenLog").Click += delegate { try { Process.Start("explorer.exe", "\"" + settings.Folder + "\""); } catch (System.ComponentModel.Win32Exception) { } };
            }
            Btn("ServiceInstall").Click += delegate { ServiceAction(); };
            Btn("ServiceRemove").Click += delegate
            {
                if (Dialogs.Confirm(this, L.T("¿Desinstalar el servicio?", "Uninstall the service?"), L.T("Solo podrás entrar en este equipo con sesión iniciada y Jibur abierto. También se borran los ajustes de acceso del servicio.", "You will only be able to get into this computer with a signed-in session and Jibur open. The service access settings are deleted too."), L.T("Desinstalar", "Uninstall"))) Elevated("--desinstalar");
            };

            var timer = new DispatcherTimer(); timer.Interval = TimeSpan.FromSeconds(1); timer.Tick += delegate { Refresh(); }; timer.Start();
            Closed += delegate { timer.Stop(); };
            PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) Close(); };
            Refresh();
        }

        Button Btn(string name) { return root.Get<Button>(name); }

        void Section(string glyph, string text, int page)
        {
            var i = new ListBoxItem(); i.Content = Ui.Labeled(glyph, text); i.Tag = page; i.Padding = new Thickness(0); i.MinHeight = 36; AutomationProperties.SetName(i, text);
            nav.Items.Add(i);
        }

        public void Select(int page) { foreach (ListBoxItem i in nav.Items) if ((int)i.Tag == page) nav.SelectedItem = i; }

        void ShowPage()
        {
            var item = nav.SelectedItem as ListBoxItem;
            if (item == null) return;
            for (int i = 0; i < 4; i++) root.Get<FrameworkElement>("Page" + i).Show(i == (int)item.Tag);
            root.Get<ScrollViewer>("Scroll").ScrollToTop();
            if ((int)item.Tag == 1) AskTailscale();
        }

        void Save(bool access)
        {
            if (shell == null) settings.KeepIdentity();
            settings.Save();
            if (access && shell != null) shell.AccessSettingsChanged(false); // el servicio lo nota en el archivo
        }

        IAccess Access { get { return shell != null ? shell.Access : service; } }

        void Switch(string name, Func<bool> get, Action<bool> set, bool access)
        {
            CheckBox c = root.Get<CheckBox>(name);
            c.IsChecked = get();
            c.Click += delegate { set(c.IsChecked == true); Save(access); if (access) Refresh(); };
        }

        void Choice(string name, string[] options, Func<int> get, Action<int> set)
        {
            ComboBox c = root.Get<ComboBox>(name);
            foreach (string o in options) c.Items.Add(o);
            c.SelectedIndex = Util.Clamp(get(), 0, options.Length - 1);
            c.SelectionChanged += delegate { set(c.SelectedIndex); Save(false); };
        }

        // ------------------------------------------------------------ acceso

        void ChangePort(string text)
        {
            TextBlock error = root.Get<TextBlock>("PortError");
            int p;
            if (!int.TryParse(text.Trim(), out p) || p < 1 || p > 65535) { error.Text = L.T("Pon un número del 1 al 65535.", "Type a number from 1 to 65535."); error.Show(true); return; }
            error.Show(false);
            if (p == settings.Port) return;
            settings.Port = p; Save(true); Refresh();
        }

        internal void Refresh()
        {
            bool byService = shell != null && shell.Access.Service, installed = Installer.Installed;
            root.Get<FrameworkElement>("AccessBlock").Show(!byService);
            root.Get<FrameworkElement>("ServiceNote").Show(byService);
            root.Get<TextBlock>("ServiceNoteText").Text = L.T("El servicio de Jibur atiende las conexiones de este equipo. Como afectan a todos sus usuarios, se cambian como administrador.", "The Jibur service handles connections to this computer. Since they apply to all its users, its settings need administrator permission.");

            bool has = settings.PermanentVerifier != "";
            root.Get<TextBlock>("PermanentText").Text = has ? L.T("Activada. Permite entrar aunque no haya nadie, además de la clave de un solo uso.", "Set. It lets you in even when nobody is there, besides the temporary one.") : L.T("No definida. Créala para entrar cuando nadie pueda darte la clave temporal.", "Not set. Create one to get in when nobody can read you the temporary one.");
            Btn("PermanentSet").Content = has ? L.T("Modificar…", "Change…") : L.T("Crear clave fija…", "Set password…");
            Btn("PermanentRemove").Show(has);

            TextBlock pe = root.Get<TextBlock>("PortError");
            AccessState st = Access.State;
            if (shell != null && st.Error != "" && !pe.IsVisible) { pe.Text = st.Error; pe.Show(true); }
            else if (pe.Text == "" || (st.Error == "" && !pe.Text.StartsWith("Escribe"))) pe.Show(false);

            root.Get<TextBlock>("ServiceText").Text = shell == null ? L.T("Ajustes del servicio de Jibur en este equipo.", "These are the Jibur service settings on this computer.")
                : installed && outdated ? L.T("El servicio instalado es de otra versión. Actualízalo para que coincida con este programa.", "The installed service is another version of Jibur. Update it to match this program.")
                : installed ? L.T("Servicio instalado: puedes entrar sin sesión iniciada, atender avisos de administrador y usar Ctrl+Alt+Supr.", "The service is installed: you can get in before anyone signs in, handle administrator prompts and use Ctrl+Alt+Del.")
                : L.T("Instala el servicio de Jibur para entrar antes del inicio de sesión, atender avisos de administrador y usar Ctrl+Alt+Supr. Windows pedirá permiso de administrador.", "Install the Jibur service to get in before anyone signs in, handle administrator prompts and use Ctrl+Alt+Del. Windows will ask for administrator permission.");
            Btn("ServiceInstall").Show(shell != null); Btn("ServiceInstall").IsEnabled = Btn("ServiceRemove").IsEnabled = Btn("InternetService").IsEnabled = !serviceBusy;
            string action = !installed ? L.T("Instalar servicio", "Install service") : outdated ? L.T("Actualizar servicio", "Update service") : L.T("Modificar ajustes de acceso…", "Change access settings…");
            Btn("ServiceInstall").Content = Ui.Labeled("\uEA18", action); Btn("InternetService").Content = Ui.Labeled("\uEA18", action);
            Btn("ServiceRemove").Show(shell != null && installed);

            // Por Internet. Con el servicio, aqui solo se ve lo que se ha elegido en sus ajustes.
            bool hub = byService ? st.ServerEnabled : settings.ServerEnabled;
            root.Get<FrameworkElement>("InternetNote").Show(byService);
            root.Get<FrameworkElement>("Hub").Show(!byService);
            root.Get<FrameworkElement>("HubBlock").Show(hub);
            if (hub) RefreshHub(st, !byService);
            root.Get<FrameworkElement>("RelayBlock").Show(!hub && (!byService || st.Meeting == ""));
            root.Get<CheckBox>("RelayHost").Show(!byService);
            root.Get<FrameworkElement>("RelaySpin").Show(relayBusy); Btn("RelaySave").IsEnabled = !relayBusy;
            string text = relayTest, color = relayColor;
            if (!relayBusy && st.RelayEnabled && relayColor != "Bad")
            {
                if (st.RelayOnline) { text = L.T("Enlazado con tu servidor. Este equipo figura con el número ", "Connected to your server. This computer appears there with the number ") + Target.FormatId(st.Id) + "."; color = "Good"; }
                else if (st.RelayError != "") { text = st.RelayError; color = "Bad"; }
                else { text = L.T("Enlazando con tu servidor…", "Connecting to your server…"); color = "Dim"; }
            }
            Say("RelayState", hub ? "" : text, color);

            root.Get<FrameworkElement>("Internet").Show(!byService);
            string how = !st.InternetEnabled ? (byService ? L.T("Desactivado.", "Not turned on.") : "") : st.InternetFailed ? L.T("Esta red no alcanza la red pública; quizá la bloquea. Seguiremos intentando; mientras, puedes usar Tailscale.", "The public network cannot be reached from here; it may be blocked. It will keep trying; meanwhile you can use Tailscale.")
                : !st.InternetReady ? L.T("Accediendo a la red pública…", "Joining the public network…") : st.InternetHard ? L.T("Preparado. El router cambia de puerto en cada conexión, así que desde algunas redes no se podrá llegar. Con Tailscale, sí.", "Ready. The router here changes ports on each connection, so some networks will not reach this computer. With Tailscale they will.")
                : L.T("Preparado: tu número ya funciona desde Internet.", "Ready: this computer can be reached from the Internet with its number.");
            Say("InternetState", how, st.InternetFailed ? "Bad" : st.InternetReady && !st.InternetHard ? "Good" : "Dim");
            AskTailscale(); RefreshTailscale();
            root.Get<FrameworkElement>("RouterBlock").Show(!byService);
            Say("RouterState", !st.RouterEnabled || byService ? "" : st.PublicAddress != "" ? L.T("Puerto abierto. Desde fuera, usa ", "Open. From outside, connect to ") + st.PublicAddress : st.RouterError != "" ? st.RouterError : L.T("Consultando al router…", "Asking the router…"),
                st.PublicAddress != "" ? "Good" : st.RouterError != "" ? "Bad" : "Dim");
        }

        void Say(string name, string text, string color)
        {
            TextBlock t = root.Get<TextBlock>(name);
            t.Text = text; t.SetResourceReference(TextBlock.ForegroundProperty, color); t.Show(text != "");
        }

        // Se le pregunta de vez en cuando, mientras se mira la pagina: el usuario lo estara instalando o iniciando sesion.
        void AskTailscale()
        {
            if (shell == null || tailBusy || Clock.Ms < tailNext || root.Get<FrameworkElement>("Page1").Visibility != Visibility.Visible) return;
            tailBusy = true;
            Util.Start("Tailscale", ThreadPriority.BelowNormal, delegate
            {
                Tailscale.Read();
                this.Post(delegate { tailBusy = false; tailKnown = true; tailNext = Clock.Ms + 4000; RefreshTailscale(); });
            });
        }

        void RefreshTailscale()
        {
            AccessState st = Access.State; Tailnet t = Tailscale.Last; string text = "", color = "Dim";
            bool byService = shell != null && shell.Access.Service, installed = tailKnown && Tailscale.Installed;
            signIn.Check(this, Access);
            if (installed || (st.TailEnabled && st.TailState == TailscaleState.Running))
            {
                color = "Good";
                List<string> names = (installed ? t.Names : st.TailNames).ConvertAll(n => n.EndsWith(TailscaleNode.Suffix, StringComparison.OrdinalIgnoreCase) ? n.Substring(0, n.Length - TailscaleNode.Suffix.Length) : n).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                text = (installed ? L.T("Ya tienes Tailscale funcionando aquí y Jibur lo aprovecha. ", "Tailscale is already installed and running here, and Jibur uses it. ") : L.T("Funcionando en este equipo. ", "Running on this computer. ")) + (names.Count == 0 ? L.T("No hay otro equipo Windows encendido en tu cuenta.", "No other Windows computer in your account is on right now.") : names.Count == 1 ? L.T("Activo en tu cuenta: ", "On now in your account: ") + names[0] + "."
                    : L.T("Activos en tu cuenta: ", "On now in your account: ") + string.Join(", ", names.GetRange(0, Math.Min(6, names.Count))) + (names.Count > 6 ? L.T(" y ", " and ") + (names.Count - 6) + L.T(" más.", " more.") : "."));
            }
            else if (!st.TailEnabled) text = byService ? L.T("Desactivado.", "Not turned on.") : "";
            else if (st.TailApproval) { text = L.T("Falta que el administrador de la cuenta de Tailscale autorice este equipo.", "The Tailscale account administrator still has to approve this computer."); color = "Bad"; }
            else if (st.TailState == TailscaleState.NeedsLogin) text = L.T("Falta iniciar sesión. Se abrirá Tailscale en el navegador: usa la misma cuenta en todos.", "Sign-in needed. The Tailscale page will open in your browser: use the same account on all computers.");
            else if (st.TailError != "") { text = L.T("No fue posible arrancarlo. ", "It could not be started. ") + st.TailError; color = "Bad"; }
            else text = L.T("Arrancando…", "Starting…");
            Say("TailscaleState", text, color);
            root.Get<FrameworkElement>("Tail").Show(!byService && (settings.TailscaleEnabled || !installed));
            Btn("TailLogin").Show(!installed && st.TailEnabled && st.TailState == TailscaleState.NeedsLogin && !st.TailApproval);
            root.Get<TextBlock>("TailscaleNote").Text = L.T("Tailscale es un servicio de terceros, gratis para uso personal. Pide reingresar cada 180 días; se evita en su web con «Disable key expiry».", "Tailscale is a third-party service, free for personal use. It asks you to sign in every 180 days; avoid it on their website with \"Disable key expiry\".")
                + (installed ? L.T(" En el equipo al que entrarás sin nadie delante, activa «Run unattended» en Tailscale o se desconectará al reiniciar.", " On a computer you will reach unattended, turn on \"Run unattended\" in Tailscale, or it disconnects after a restart.") : "");
        }

        void ShowLicenses()
        {
            string path = System.IO.Path.Combine(settings.Folder, "LICENCIAS.txt");
            try { System.IO.File.WriteAllBytes(path, TailscaleNode.Licenses()); Process.Start("notepad.exe", "\"" + path + "\""); }
            catch (System.IO.IOException e) { Dialogs.Tell(this, L.T("Imposible abrir las licencias", "The licenses cannot be opened"), e.Message); }
            catch (UnauthorizedAccessException e) { Dialogs.Tell(this, L.T("Imposible abrir las licencias", "The licenses cannot be opened"), e.Message); }
            catch (System.ComponentModel.Win32Exception) { Dialogs.Tell(this, L.T("No fue posible abrir el Bloc de notas", "Notepad could not be opened"), L.T("Las licencias están en ", "The licenses are in ") + path); }
        }

        void RefreshHub(AccessState st, bool edit)
        {
            string text, color = "Dim", named = edit ? settings.ServerName : "";
            if (st.ServerError != "") { text = L.T("Detenido. ", "Not running. ") + st.ServerError; color = "Bad"; }
            else if (!st.ServerOn) text = L.T("Arrancando…", "Starting…");
            else if (st.ServerAddress != "") { text = L.T("Funcionando. El router abrió el puerto; la IP pública de este PC es ", "Running. The router opened the port, and this PC's Internet address is ") + st.ServerAddress + "."; color = "Good"; }
            else if (st.ServerRouterError == "") text = L.T("Funcionando. Consultando al router…", "Running. Asking the router…");
            else if (st.Invitation != "") text = L.T("Funcionando. El puerto ", "Running. Port ") + st.ServerPort + L.T(" debes abrirlo tú en el router hacia este equipo, porque Jibur no pudo: ", " must be opened by you on the router, toward this computer, because Jibur could not: ") + st.ServerRouterError;
            else { text = L.T("Funcionando, pero aún no se alcanza desde Internet. ", "Running, but not reachable from the Internet yet. ") + st.ServerRouterError; color = "Bad"; }
            Say("HubState", text, color);
            root.Get<FrameworkElement>("HubNameBlock").Show(edit); Btn("HubRenew").Show(edit);
            root.Get<TextBox>("HubName").Tag = st.ServerAddress != "" ? st.ServerAddress : L.T("La que indique el router", "Whatever the router reports");
            root.Get<FrameworkElement>("HubCodeBlock").Show(st.Invitation != "");
            TextBox code = root.Get<TextBox>("HubCode");
            if (code.Text != st.Invitation) code.Text = st.Invitation;
        }

        void ChangeHubName(string text)
        {
            text = text.Trim();
            string bad = null;
            if (text != "") try { if (Target.Parse(text, RelayWire.DefaultPort).Id != null) bad = L.T("Eso es un número de equipo. Aquí va un nombre o una IP.", "That is a computer number. Type a name or an IP address here."); } catch (FormatException e) { bad = e.Message; }
            root.Get<TextBlock>("HubNameError").Text = bad ?? ""; root.Get<TextBlock>("HubNameError").Show(bad != null);
            if (bad != null || text == settings.ServerName) return;
            settings.ServerName = text; Save(true); Refresh();
        }

        void ServiceAction() { Elevated(Installer.Installed && !outdated ? "--ajustes-servicio" : "--instalar \"" + settings.Folder.TrimEnd('\\') + "\""); }

        void Elevated(string arguments)
        {
            serviceBusy = true; Refresh();
            TextBlock error = root.Get<TextBlock>("ServiceError"); error.Text = "";
            Util.Start(L.T("Administrador", "Administrator"), ThreadPriority.Normal, delegate
            {
                int code = Installer.RunElevated(arguments);
                this.Post(delegate
                {
                    serviceBusy = false; outdated = Installer.Outdated;
                    if (code > 0) error.Text = Installer.Explain(code);
                    shell.ReopenAccess();
                    Refresh();
                });
            });
        }

        // ------------------------------------------------------------ servidor de otro sitio

        void ShowRelay(ServerCode c) { root.Get<TextBox>("Relay").Text = c.Address; root.Get<PasswordBox>("RelayKey").Password = c.Key; }

        void SaveRelay()
        {
            ServerCode typed = ServerCode.Parse(root.Get<TextBox>("Relay").Text);
            if (typed != null) ShowRelay(typed);
            string address = root.Get<TextBox>("Relay").Text.Trim(), key = root.Get<PasswordBox>("RelayKey").Password;
            bool host = root.Get<CheckBox>("RelayHost").IsChecked == true;
            if (address == "")
            {
                settings.RelayAddress = ""; settings.RelayKey = ""; settings.RelayEnabled = false; root.Get<PasswordBox>("RelayKey").Password = "";
                relayTest = L.T("Guardado sin servidor.", "Saved, with no server."); relayColor = "Dim"; Save(true); Refresh(); return;
            }
            try { if (Target.Parse(address, 1).Id != null) throw new FormatException(L.T("Eso es un número de equipo. Aquí va el código o la dirección del servidor.", "That is a computer number. Type the server code or address here.")); }
            catch (FormatException e) { relayTest = e.Message; relayColor = "Bad"; Refresh(); return; }
            settings.RelayAddress = address; settings.RelayKey = key == "" ? "" : settings.Protect(key); settings.RelayEnabled = host;
            relayBusy = true; relayTest = L.T("Comprobando…", "Testing…"); relayColor = "Dim"; Refresh();
            Save(true);
            Util.Start(L.T("Test del servidor", "Server test"), ThreadPriority.Normal, delegate
            {
                string error = RelayWire.Test(address, key);
                this.Post(delegate
                {
                    relayBusy = false;
                    relayTest = error ?? L.T("El servidor responde y la clave es correcta.", "Your server answers and the password is correct."); relayColor = error == null ? "Good" : "Bad";
                    Refresh();
                });
            });
        }
    }
}
