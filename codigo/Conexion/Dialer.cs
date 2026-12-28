// Direcciones y apertura de conexiones.
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Jibur.Net
{
    /// <summary>A donde conectar: una direccion (nombre o IP, con o sin puerto) o el numero de un equipo.</summary>
    public sealed class Target
    {
        public string Host = "";
        public int Port;
        /// <summary>Numero de 9 cifras, o null si es una direccion.</summary>
        public string Id;

        public static Target Parse(string text, int defaultPort)
        {
            var t = new Target();
            text = (text ?? "").Trim();
            t.Port = defaultPort;
            var digits = new StringBuilder();
            bool number = text.Length > 0;
            foreach (char c in text) { if (c >= '0' && c <= '9') digits.Append(c); else if (c != ' ' && c != '-') number = false; }
            if (number && digits.Length == 9) { t.Id = digits.ToString(); return t; }
            if (number && digits.Length > 0) throw new FormatException(L.T("Los números Jibur tienen 9 cifras.", "A computer number has 9 digits."));

            if (text.StartsWith("["))
            {
                int close = text.IndexOf(']');
                if (close < 0) throw new FormatException(L.T("A la dirección le falta cerrar el corchete.", "The closing bracket is missing in the address."));
                t.Host = text.Substring(1, close - 1);
                if (close + 1 < text.Length) t.Port = ParsePort(text.Substring(close + 1).TrimStart(':'));
            }
            else
            {
                int first = text.IndexOf(':'), last = text.LastIndexOf(':');
                if (first >= 0 && first == last) { t.Host = text.Substring(0, first).Trim(); t.Port = ParsePort(text.Substring(first + 1)); }
                else t.Host = text; // sin puerto, o IPv6 sin corchetes
            }
            if (t.Host == "" || t.Host.IndexOf(' ') >= 0) throw new FormatException(L.T("Indica la dirección, el nombre o el número del otro equipo.", "Type the address, name or number of the other computer."));
            return t;
        }

        static int ParsePort(string s)
        {
            int p;
            if (!int.TryParse(s.Trim(), out p) || p < 1 || p > 65535) throw new FormatException(L.T("El puerto va de 1 a 65535.", "The port must be a number from 1 to 65535."));
            return p;
        }

        public static string FormatId(string id) { return id != null && id.Length == 9 ? id.Substring(0, 3) + " " + id.Substring(3, 3) + " " + id.Substring(6) : id; }

        public static bool IsId(string s)
        {
            if (s == null || s.Length != 9 || s[0] == '0') return false;
            foreach (char c in s) if (c < '0' || c > '9') return false;
            return true;
        }

        /// <summary>Un numero de equipo al azar. Hay 900 millones: que dos de los tuyos coincidan es casi imposible.</summary>
        public static string NewId() { return (100000000 + BitConverter.ToUInt32(Crypto.Random(4), 0) % 900000000).ToString(); }
    }

    public static class Dialer
    {
        public static List<IPEndPoint> Resolve(string host, int port)
        {
            var list = new List<IPEndPoint>();
            IPAddress ip;
            if (IPAddress.TryParse(host, out ip)) { list.Add(new IPEndPoint(ip, port)); return list; }
            IPAddress[] found = Dns.GetHostAddresses(host);
            // IPv4 primero dentro de la red local (el cortafuegos y los routers domesticos suelen llevarlo mejor).
            foreach (IPAddress a in found) if (a.AddressFamily == AddressFamily.InterNetwork) list.Add(new IPEndPoint(a, port));
            foreach (IPAddress a in found) if (a.AddressFamily == AddressFamily.InterNetworkV6) list.Add(new IPEndPoint(a, port));
            if (list.Count == 0) throw new SocketException((int)SocketError.HostNotFound);
            return list;
        }

        /// <summary>
        /// Prueba todas las direcciones, empezando una nueva cada 250 ms, y se queda con la primera que contesta.
        /// </summary>
        public static Socket Connect(IList<IPEndPoint> points, int timeoutMs, Func<bool> cancelled)
        {
            var gate = new object();
            Socket winner = null; bool over = false; int failed = 0, begun = 0;
            Exception last = null;
            double start = Clock.Ms;
            var open = new List<Socket>();
            lock (gate)
            {
                while (winner == null)
                {
                    double t = Clock.Ms - start;
                    if (cancelled != null && cancelled()) { last = new SocketException((int)SocketError.OperationAborted); break; }
                    if (t >= timeoutMs) { if (last == null) last = new SocketException((int)SocketError.TimedOut); break; }
                    if (begun < points.Count && (t >= begun * 250 || failed == begun))
                    {
                        IPEndPoint ep = points[begun++];
                        var s = new Socket(ep.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                        open.Add(s);
                        try
                        {
                            s.BeginConnect(ep, delegate(IAsyncResult r)
                            {
                                Exception error = null;
                                try { s.EndConnect(r); } catch (Exception e) { error = e; }
                                lock (gate)
                                {
                                    if (error == null && winner == null && !over) winner = s;
                                    else { s.Close(); if (error is SocketException) last = error; failed++; }
                                    Monitor.PulseAll(gate);
                                }
                            }, null);
                        }
                        catch (SocketException e) { last = e; failed++; s.Close(); }
                        continue;
                    }
                    if (failed == points.Count) break;
                    Monitor.Wait(gate, 50);
                }
                over = true;
            }
            foreach (Socket s in open) if (s != winner) s.Close();
            if (winner != null) return winner;
            throw last ?? new SocketException((int)SocketError.TimedOut);
        }

        /// <summary>
        /// Intenta a la vez varias maneras de conectar y se queda con la primera que lo consigue. Cada una recibe como saber si
        /// ya no hace falta, y puede devolver null. Si fallan todas, cuenta lo que le paso a la primera de la lista.
        /// </summary>
        public static Socket Race(Func<bool> cancelled, params Func<Func<bool>, Socket>[] ways)
        {
            var gate = new object(); var errors = new Exception[ways.Length];
            Socket winner = null; bool over = false; int left = ways.Length;
            for (int i = 0; i < ways.Length; i++)
            {
                int n = i;
                Util.Start("Conexión simultánea", ThreadPriority.Normal, delegate
                {
                    Socket s = null; Exception error = null;
                    try { s = ways[n](() => over || (cancelled != null && cancelled())); } catch (Exception e) { error = e; }
                    lock (gate)
                    {
                        left--; errors[n] = error;
                        if (s != null) { if (winner == null && !over) winner = s; else s.Close(); }
                        Monitor.PulseAll(gate);
                    }
                });
            }
            lock (gate)
            {
                while (winner == null && left > 0) Monitor.Wait(gate);
                over = true;
            }
            if (winner != null) return winner;
            foreach (Exception e in errors) if (e != null) throw e;
            throw new SocketException((int)SocketError.TimedOut);
        }
    }

    /// <summary>Conexion abierta con el equipo buscado y como se ha llegado a el.</summary>
    public sealed class Route
    {
        public Socket Socket;
        public bool Relayed;
        /// <summary>Etiqueta que debe presentar el equipo; null si no se conoce.</summary>
        public byte[] ExpectedTag;
        public string Text;
    }

    /// <summary>Abre el camino hasta una direccion, o hasta un numero a traves del servidor.</summary>
    public static class RouteFinder
    {
        const int TimeoutMs = 9000;

        /// <summary>Caminos posibles, en orden de preferencia. Quien llama cierra los que no use.</summary>
        public static List<Route> Open(Target t, string relay, string relayKey, byte[] tag, Func<bool> cancelled)
        {
            var routes = new List<Route>();
            if (t.Id == null)
            {
                IPAddress ip; TailscaleGate gate = IPAddress.TryParse(t.Host, out ip) ? Tailscale.Gateway(ip) : null;
                if (gate != null)
                {
                    try { routes.Add(New(gate.Connect(new IPEndPoint(ip, TailscaleNode.Port), 12000, cancelled), false, tag, L.T("Vía Tailscale", "Through Tailscale"))); return routes; }
                    catch (SocketException e) { if (e.SocketErrorCode != SocketError.OperationAborted && Discovery.Heard(ip)) throw new OldVersionException(); throw; }
                }
                List<IPEndPoint> at = Dialer.Resolve(t.Host, t.Port); IPEndPoint tail = at.Find(p => p.AddressFamily == AddressFamily.InterNetwork && Tailscale.Owns(p.Address));
                Socket s = tail == null ? Dialer.Connect(at, TimeoutMs, cancelled) : Dialer.Race(cancelled, stop => Dialer.Connect(at, TimeoutMs, stop), stop => Inside(tail.Address, stop));
                routes.Add(New(s, false, tag, tail != null || Tailscale.Owns(((IPEndPoint)s.RemoteEndPoint).Address) ? L.T("Vía Tailscale", "Through Tailscale") : L.T("Directa", "Direct")));
                return routes;
            }
            if (string.IsNullOrEmpty(relay)) throw new RelayException(L.T("En tu red no aparece el número ", "There is no computer on this network with the number ") + Target.FormatId(t.Id) + L.T(". Revisa el número y que Jibur esté abierto allí. ", ". Check the number and that Jibur is open on it. ") + Elsewhere(Tailscale.Read()), Advice.Internet);

            byte[] nonce; bool needsKey;
            Socket r, direct = null;
            try { r = RelayWire.Open(relay, relayKey, TimeoutMs, cancelled, out nonce, out needsKey); }
            catch (SocketException e) { throw new RelayException(L.T("Ese equipo no está en tu red. ", "That computer is not on this network. ") + RelayWire.Describe(e)); }
            try
            {
                if (needsKey && string.IsNullOrEmpty(relayKey)) throw new RelayException(L.T("Tu servidor pide clave. Ponla en Ajustes.", "Your server requires a password. Enter it in Settings."));
                RelayWire.Send(r, "op", "call", "id", t.Id, "mac", needsKey ? RelayWire.Mac(relayKey, nonce) : null);
                Dictionary<string, object> m = RelayWire.Receive(r);
                RelayWire.Check(m);
                byte[] hostTag = RelayWire.Bytes(m, "tag");
                if (hostTag.Length == 0) hostTag = tag;

                // Si los dos estan en la misma red, mejor sin dar la vuelta por Internet.
                var near = new List<IPEndPoint>();
                foreach (string ip in RelayWire.Texts(m, "ips")) { IPAddress a; if (IPAddress.TryParse(ip, out a) && RelayWire.Int(m, "port") > 0) near.Add(new IPEndPoint(a, RelayWire.Int(m, "port"))); }
                var done = new ManualResetEvent(near.Count == 0);
                bool late = false; var gate = new object();
                if (near.Count > 0) Util.Start("Camino directo", ThreadPriority.Normal, delegate
                {
                    try { Socket s = Dialer.Connect(near, 1500, cancelled); lock (gate) { if (late) s.Close(); else direct = s; } }
                    catch (SocketException) { }
                    finally { done.Set(); }
                });

                r.ReceiveTimeout = 22000;
                RelayWire.Check(RelayWire.Receive(r)); // {"go":true}
                done.WaitOne(300);
                lock (gate) late = true;
                if (direct != null) routes.Add(New(direct, false, hostTag, L.T("Directa en tu red", "Direct on the local network")));
                RelayWire.KeepAlive(r);
                routes.Add(New(r, true, hostTag, L.T("Por tu servidor", "Through your server")));
                return routes;
            }
            catch { r.Close(); if (direct != null) direct.Close(); throw; }
        }

        // Este equipo tiene Tailscale instalado en Windows, pero el otro puede tener el de Jibur, que no admite conexiones TCP.
        static Socket Inside(IPAddress to, Func<bool> stop)
        {
            for (double t = Clock.Ms; Clock.Ms - t < 300; Thread.Sleep(20)) if (stop()) return null;
            UdpLink l = PrivateDoor.Call(new UdpPort(Host.HostServer.LoopbackOnly), new Ep(to, Discovery.Port), TimeoutMs - 500, stop);
            if (l == null) throw new SocketException((int)SocketError.TimedOut);
            return l.Bridge();
        }

        /// <summary>Busca el numero en la red publica y abre un camino directo hasta el, sin servidor.</summary>
        public static List<Route> Internet(string number, byte[] tag, Func<bool> cancelled)
        {
            Ep remote;
            try { return new List<Route> { New(InternetCall.Open(number, cancelled, out remote), false, tag, L.T("Directa vía Internet", "Direct over the Internet")) }; }
            catch (SocketException e) { throw new RelayException(NetText.Describe(e)); }
        }

        // Que hacer si el equipo esta en otra red y ni se busca por Internet ni se usa ningun servidor.
        static string Elsewhere(Tailnet t)
        {
            switch (t.State)
            {
                case TailscaleState.Running:
                    return t.Peers.Count > 0 ? L.T("Tampoco respondió por Tailscale.", "It did not answer through Tailscale either.")
                        : L.T("En Tailscale no hay otro equipo Windows encendido: el otro debe estar conectado con la misma cuenta.", "No other Windows computer is on in Tailscale: the other one must be connected with the same account.");
                case TailscaleState.NeedsLogin: return t.Built ? L.T("Si está en otra red, inicia sesión en Tailscale desde Ajustes, «Conexión por Internet».", "If it is on another network, sign in to Tailscale in Settings, \"Internet connection\".") : L.T("Si está en otra red, búscalo en Internet o entra en Tailscale, instalado aquí pero sin cuenta.", "If it is on another network, search the Internet, or sign in to Tailscale, installed here without an account.");
                case TailscaleState.Stopped: return L.T("Si está en otra red, búscalo en Internet", "If it is on another network, search the Internet") + (t.Built ? "." : L.T(", o enciende Tailscale, instalado aquí pero apagado.", ", or turn on Tailscale, which is installed here but off."));
                default: return L.T("Si está en otra red, búscalo en Internet.", "If it is on another network, search the Internet.");
            }
        }

        static Route New(Socket s, bool relayed, byte[] tag, string text) { var r = new Route(); r.Socket = s; r.Relayed = relayed; r.ExpectedTag = tag; r.Text = text; return r; }
    }
}
