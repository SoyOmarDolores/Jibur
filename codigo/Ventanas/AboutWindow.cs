// Ventana «Acerca de»: qué es Jibur y quién lo hace.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Jibur.App;

namespace Jibur.UI
{
    sealed class AboutWindow : Window
    {
        const string Web = "https://omardolores.com", GitHub = "https://github.com/SoyOmarDolores/Jibur";

        public AboutWindow(Window owner)
        {
            Title = L.T("Acerca de Jibur", "About Jibur");
            Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Width = 440; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false;
            FrameworkElement root = Ui.Fill(this, "Acerca.xaml");
            SetResourceReference(BackgroundProperty, "Navy");

            root.Get<Image>("Logo").Source = Ui.Logo();
            root.Get<TextBlock>("Version").Text = L.T("Versión ", "Version ") + Program.VersionText;
            root.Get<TextBlock>("Tagline").Text = L.T("Escritorio remoto gratis para la comunidad.", "Free remote desktop for the community.");
            root.Get<TextBlock>("Author").Text = L.T("Creado por Omar Dolores", "Created by Omar Dolores");
            root.Get<TextBlock>("License").Text = L.T("Código abierto bajo licencia MIT.\nLos avisos de terceros están en Ajustes, «Licencias».",
                                                       "Open source under the MIT license.\nThird-party notices are in Settings, \"Licenses\".");

            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("autor.png"))
            {
                var photo = new ImageBrush(BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad));
                root.Get<Ellipse>("Photo").Fill = photo;
            }

            Button web = root.Get<Button>("Web");
            web.Content = "omardolores.com";
            web.Click += delegate { Open(Web); };
            Button code = root.Get<Button>("Code");
            code.Content = L.T("Código en GitHub", "Code on GitHub");
            code.Click += delegate { Open(GitHub); };
            Button close = root.Get<Button>("CloseAbout");
            close.Content = L.T("Cerrar", "Close");
            close.IsCancel = true;
            close.Click += delegate { Close(); };
        }

        // Sin navegador que la abra, la dirección queda en el portapapeles.
        static void Open(string url) { try { Process.Start(url); } catch (Win32Exception) { Ui.Copy(url); } }
    }
}
