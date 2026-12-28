// Avisa cuando en GitHub hay una versión más nueva. Solo lee un número de versión: no descarga ni instala nada por su cuenta.
using System;
using System.IO;
using System.Net;
using System.Reflection;

namespace Jibur.App
{
    static class Updates
    {
        /// <summary>Lo escribe compilar.ps1 con la versión compilada.</summary>
        const string VersionFile = "https://raw.githubusercontent.com/SoyOmarDolores/Jibur/main/version.txt";
        /// <summary>Fija a propósito: del repositorio nunca se toma la dirección que se abre.</summary>
        public const string Download = "https://github.com/SoyOmarDolores/Jibur/raw/main/publicado/Jibur.exe";

        /// <summary>La versión publicada si es más nueva que la de este programa; si no, o si no se puede saber, null. Tarda: no llamar desde las ventanas.</summary>
        public static string Newer()
        {
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(VersionFile);
                request.UserAgent = "Jibur"; request.Timeout = request.ReadWriteTimeout = 8000;
                using (var response = request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream()))
                {
                    var text = new char[32];
                    return Compare(new string(text, 0, reader.ReadBlock(text, 0, text.Length)), Assembly.GetExecutingAssembly().GetName().Version);
                }
            }
            catch (WebException) { return null; }
            catch (IOException) { return null; }
        }

        /// <summary>"1.2" frente a la versión en marcha.</summary>
        public static string Compare(string published, Version running)
        {
            Version v;
            if (!Version.TryParse(published.Trim(), out v)) return null;
            return v.Major > running.Major || (v.Major == running.Major && v.Minor > running.Minor) ? v.Major + "." + v.Minor : null;
        }
    }
}
