// Une las piezas del programa: ventanas, icono junto al reloj, acceso a este equipo y sesiones abiertas.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using Jibur.App;
using Jibur.Host;
using Jibur.Native;
using Jibur.Net;
using Jibur.Service;
using Forms = System.Windows.Forms;

namespace Jibur.UI
{
    public sealed class Shell
    {
        public readonly Settings Settings;
        public readonly AddressBook Book;
        public IAccess Access { get; private set; }
        public bool Exiting { get; private set; }

        readonly Application app;
        readonly List<SessionWindow> sessions = new List<SessionWindow>();
        HostServer server;
        HostNotices notices;
        MainWindow main;
        SettingsWindow settingsWindow;
        Forms.NotifyIcon tray;
        bool changeQueued;

        public MainWindow Main { get { return main; } }
        public List<SessionWindow> Sessions { get { return sessions; } }

        public Shell(Application app, Settings settings, AddressBook book)
        {
            this.app = app; Settings = settings; Book = book;
        }

        public void Start(bool hidden, string connect, bool files = false)
        {
            OpenAccess();
            CreateTray();
            if (!hidden && connect == null) ShowMain();
            if (connect != null) Connect(connect, files);
        }

        // ------------------------------------------------------------ acceso a este equipo

        internal void OpenAccess()
        {
            if (Installer.Installed) Access = new PipeAccess(AgentPipe.NameFor(null));
            else
            {
                server = new HostServer(Settings, false);
                notices = new HostNotices(server);
                Access = new LocalAccess(server);
                server.Apply();
            }
            Access.Changed += OnAccessChanged;
        }

        /// <summary>El servicio se ha instalado, desinstalado o cambiado: decide de nuevo quien atiende las conexiones.</summary>
        public void ReopenAccess()
        {
            if (Installer.Installed == Access.Service) return;
            if (notices != null) { notices.Dispose(); notices = null; }
            Access.Changed -= OnAccessChanged;
            Access.Dispose(); server = null;
            OpenAccess();
            OnAccessChanged();
        }

        void OnAccessChanged()
        {
            if (changeQueued) return;
            changeQueued = true;
            app.Dispatcher.BeginInvoke(new Action(delegate { changeQueued = false; if (Exiting) return; if (main != null) main.Refresh(); UpdateTray(); }));
        }

        /// <summary>Han cambiado los ajustes de acceso de este usuario.</summary>
        public void AccessSettingsChanged(bool save)
        {
            if (save) Settings.Save();
            if (server == null) return;
            server.Apply();
            server.SettingsChanged();
        }

        /// <summary>Pregunta si usar los numeros por Internet y, si se acepta, lo activa. Con el servicio, solo para salir desde aqui.</summary>
        public bool AskInternet(Window owner)
        {
            if (!Dialogs.AskInternet(owner)) return false;
            Settings.ChooseInternet(true); AccessSettingsChanged(true);
            return true;
        }

        /// <summary>Al conectar desde aqui, buscar tambien por Internet. Con el servicio vale lo que digan sus ajustes, salvo que aqui se haya pedido.</summary>
        public bool SearchesInternet { get { return Datagrams.Allowed && (Access.State.InternetEnabled || (Settings.InternetEnabled && (Settings.InternetChosen || !Access.Service))); } }

        // ------------------------------------------------------------ ventanas

        public void ShowMain()
        {
            if (main == null) main = new MainWindow(this);
            main.BringUp();
        }

        public void ShowSettings(int page)
        {
            if (settingsWindow == null)
            {
                settingsWindow = new SettingsWindow(this);
                if (main != null && main.IsVisible) settingsWindow.Owner = main; else settingsWindow.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                settingsWindow.Closed += delegate { settingsWindow = null; };
            }
            settingsWindow.Select(page);
            settingsWindow.BringUp();
        }

        /// <summary>Delante de un equipo, cuando solo se quieren sus archivos.</summary>
        internal const string FilesWord = "archivos ";

        /// <summary>Han vuelto a abrir Jibur, con un equipo al que conectar o sin nada.</summary>
        public void Told(string text)
        {
            if (Exiting || text == "-") return;
            if (text.StartsWith(FilesWord, StringComparison.Ordinal)) { Connect(text.Substring(FilesWord.Length), true); return; }
            if (text != "") Connect(text); else ShowMain();
        }

        /// <summary>Por que no se puede conectar a lo que se ha escrito, o null. Un numero lo deja sin espacios.</summary>
        public string Check(ref string address)
        {
            try
            {
                Target t = Target.Parse(address, 21900);
                if (t.Id == null) return null;
                address = t.Id;
                return t.Id == Access.State.Id ? L.T("Ese es tu propio número. Escribe el del otro equipo: aparece en su ventana de Jibur.", "That is this computer's own number. Type the other one: it shows in its Jibur window.") : null;
            }
            catch (FormatException e) { return e.Message; }
        }

        public void Connect(string address, bool files = false)
        {
            string problem = Check(ref address);
            if (problem != null) { ShowMain(); Dialogs.Tell(main, L.T("No es posible conectar", "Cannot connect"), problem); return; }
            SavedHost h = Book.Find(address);
            if (h == null) { h = new SavedHost(); h.Address = address; }
            Connect(h, files);
        }

        /// <summary>Abre la pantalla de un equipo, o solo sus archivos. Si ya estaba abierto, lo trae al frente.</summary>
        public SessionWindow Connect(SavedHost h, bool files = false)
        {
            List<SessionWindow> open = sessions.FindAll(x => x.Host == h || string.Equals(x.Host.Address, h.Address, StringComparison.OrdinalIgnoreCase));
            SessionWindow w = open.Find(x => x.OnlyFiles == files);
            if (w != null) { w.BringUp(); return w; }
            w = files ? open.Find(x => x.CanOpenFiles) : null;
            if (w != null) { w.OpenFiles(); return w; }
            w = new SessionWindow(this, h, files);
            sessions.Add(w);
            w.Show(); w.Activate();
            return w;
        }

        /// <summary>Envia archivos al escritorio de un equipo, conectando antes con el si hace falta.</summary>
        public void Send(SavedHost h, string[] paths) { Connect(h, true).Send(paths); }

        public void SessionClosed(SessionWindow w)
        {
            sessions.Remove(w);
            if (main != null && main.IsVisible) main.RefreshHosts();
            MaybeExit();
        }

        public void HostsChanged() { if (main != null && main.IsVisible) main.RefreshHosts(); }

        public void Wake(SavedHost h)
        {
            List<byte[]> macs = h.Macs.Select(m => m.Split('-').Select(x => Convert.ToByte(x, 16)).ToArray()).Where(m => m.Length == 6).ToList();
            Util.Start(L.T("Encendido", "Wake"), ThreadPriority.Normal, delegate { try { Discovery.Wake(macs); } catch (System.Net.Sockets.SocketException e) { Log.Warn(L.T("Encendido por red: ", "Wake-on-LAN: ") + e.Message); } });
        }

        // ------------------------------------------------------------ icono junto al reloj

        void CreateTray()
        {
            tray = new Forms.NotifyIcon();
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("jibur.ico")) if (s != null) tray.Icon = new System.Drawing.Icon(s, Forms.SystemInformation.SmallIconSize);
            tray.MouseUp += delegate(object o, Forms.MouseEventArgs e)
            {
                if (e.Button == Forms.MouseButtons.Left) ShowMain();
                if (e.Button == Forms.MouseButtons.Right) TrayMenu();
            };
            tray.BalloonTipClicked += delegate { ShowMain(); };
            UpdateTray();
            tray.Visible = true;
        }

        void UpdateTray()
        {
            if (tray == null) return;
            AccessState a = Access.State;
            string t = "Jibur" + (!a.Enabled ? L.T(": conexiones desactivadas", ": not accepting connections") : a.Error != "" ? L.T(": no puede recibir conexiones", ": cannot receive connections") : a.InSession ? ": " + a.Who() : L.T(": preparado", ": ready"));
            tray.Text = t.Length > 63 ? t.Substring(0, 62) + "…" : t;
        }

        void TrayMenu()
        {
            AccessState a = Access.State;
            var m = new ContextMenu();
            m.Items.Add(Ui.Item(L.T("Mostrar Jibur", "Open Jibur"), "\uE8A7", ShowMain));
            if (a.Enabled && a.Id != "") m.Items.Add(Ui.Item(L.T("Copiar mi número", "Copy this computer's number"), "\uE8C8", delegate { Ui.Copy(Target.FormatId(Access.State.Id)); }));
            if (a.Enabled && a.Password != "") m.Items.Add(Ui.Item(L.T("Copiar clave de un solo uso", "Copy temporary password"), "\uE8D7", delegate { Ui.Copy(Access.State.Password); }));
            if (a.InSession) m.Items.Add(Ui.Item(L.T("Desconectar a ", "Disconnect ") + a.Names(), "\uE711", delegate { Access.Disconnect(); }));
            if (!Access.Service)
            {
                MenuItem on = Ui.Item(L.T("Aceptar conexiones", "Allow connections"), null, delegate { Settings.AccessEnabled = !Settings.AccessEnabled; AccessSettingsChanged(true); });
                on.IsChecked = Settings.AccessEnabled; m.Items.Add(on);
            }
            m.Items.Add(Ui.Item(L.T("Ajustes", "Settings"), "\uE713", delegate { ShowSettings(0); }));
            m.Items.Add(new Separator());
            m.Items.Add(Ui.Item(L.T("Cerrar Jibur", "Exit"), "\uE7E8", AskExit));
            m.Placement = PlacementMode.MousePoint;
            m.IsOpen = true;
            // Sin esto, el menu no se cerraria al pulsar fuera.
            var source = PresentationSource.FromVisual(m) as HwndSource;
            if (source != null) Win32.SetForegroundWindow(source.Handle);
        }

        // ------------------------------------------------------------ salida

        bool StaysInTray { get { return Settings.CloseToTray && !Access.Service && (Settings.AccessEnabled || Settings.ServerEnabled); } }

        public void MainHidden()
        {
            if (tray != null && StaysInTray && !Settings.TrayHintShown)
            {
                Settings.TrayHintShown = true; Settings.Save();
                tray.ShowBalloonTip(8000, L.T("Jibur sigue activo", "Jibur is still available"), L.T("Podrán entrar en este equipo mientras no cierres desde este icono.", "This computer can be reached until you exit from this icon."), Forms.ToolTipIcon.None);
            }
            MaybeExit();
        }

        // Sin ventanas abiertas y sin nada que atender, no tiene sentido seguir en marcha.
        void MaybeExit() { if (!Exiting && sessions.Count == 0 && (main == null || !main.IsVisible) && !StaysInTray) Exit(); }

        void AskExit()
        {
            AccessState a = Access.State;
            if (!Access.Service && a.InSession && !Dialogs.Confirm(main, L.T("¿Cerrar Jibur?", "Exit Jibur?"), a.Who(L.T("está dentro de este equipo y se desconectará.", "is connected to this computer and will lose the connection."), L.T("están dentro de este equipo y se desconectarán.", "are connected to this computer and will lose the connection.")), L.T("Cerrar Jibur", "Exit"))) return;
            Exit();
        }

        public void Exit()
        {
            if (Exiting) return;
            Exiting = true;
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            if (settingsWindow != null) settingsWindow.Close();
            if (main != null) main.Hide();
            foreach (SessionWindow w in sessions.ToArray()) w.Close();
            if (notices != null) notices.Dispose();
            IAccess access = Access;
            // Se da tiempo a despedirse de los otros equipos antes de terminar.
            Util.Start("Salida", ThreadPriority.Normal, delegate
            {
                access.Dispose();
                RouterPort.Finish(3000);
                double limit = Clock.Ms + 4000;
                Thread.Sleep(150);
                while (sessions.Count > 0 && Clock.Ms < limit) Thread.Sleep(20);
                app.Dispatcher.BeginInvoke(new Action(app.Shutdown));
            });
        }
    }
}
