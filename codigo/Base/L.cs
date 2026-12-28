// Idiomas de Jibur: cada frase lleva su versión en español y en inglés.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security;
using System.Text.RegularExpressions;

namespace Jibur
{
    public static class L
    {
        /// <summary>Con "auto" se usa el idioma de Windows: español, o inglés en cualquier otro caso.</summary>
        public static bool English = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "es";

        public static void Set(string language)
        {
            English = language == "en" || (language != "es" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "es");
        }

        public static string T(string es, string en) { return English ? en : es; }

        // Textos escritos en las ventanas (.xaml): tal como están allí, en español y en inglés.
        static readonly string[] windows =
        {
            "Secciones", "Apartados", "Sections",
            "Acceso a este equipo", "Quién entra a tu PC", "Access to your PC",
            "Contraseña permanente", "Clave fija", "Permanent password",
            "Quitar", "Borrar", "Remove",
            "Quien se conecte puede", "La persona conectada podrá", "Whoever connects can",
            "Usar el ratón y el teclado", "Manejar ratón y teclado", "Control mouse and keyboard",
            "Compartir el portapapeles", "Usar el portapapeles en común", "Share the clipboard",
            "Ver, copiar y borrar archivos", "Abrir, copiar y eliminar archivos", "View, copy and delete files",
            "Oír el sonido", "Escuchar el audio", "Hear the sound",
            "Seguridad y red", "Protección y red", "Security and network",
            "Preguntar antes de dejar entrar", "Pedir tu permiso en cada visita", "Ask for your permission every time",
            "Aunque la contraseña sea correcta, alguien tiene que aceptar en esta pantalla.", "Aun con la clave correcta, hará falta aceptar desde esta pantalla.", "Even with the right password, someone must accept on this screen.",
            "Aparecer en la lista de equipos de la red", "Mostrarme en la lista de la red", "Show me in the network list",
            "Los demás equipos con Jibur verán su nombre.", "Otros equipos con Jibur verán cómo se llama este.", "Other computers with Jibur will see this computer's name.",
            "Puerto", "Puerto", "Port",
            "El habitual es 21900. Cámbialo solo si otro programa lo usa.", "Lo normal es 21900. Modifícalo solo si otro programa lo ocupa.", "The default is 21900. Change it only if another program uses it.",
            "Acceso en todo momento", "Disponible siempre", "Unattended access",
            "Desinstalar", "Desinstalar", "Uninstall",
            "Conectar por Internet", "Conexión por Internet", "Internet connection",
            "El número de cada equipo funciona en su red y también desde otras, sin configurar nada. Para las redes donde no baste hay otras maneras de llegar: actívalas aquí, igual en los dos equipos.", "Con tu número te encuentran en tu red y fuera de ella, sin ajustes. Si en alguna red no basta, activa aquí otra vía en los dos equipos.", "Your number works on your network and outside it, with no setup. If that is not enough on some network, turn on another route here on both computers.",
            "Las conexiones a este equipo las atiende el servicio de Jibur. Cómo se llega a él desde Internet se elige en sus ajustes, con permiso de administrador.", "El servicio de Jibur atiende las conexiones de este equipo. La forma de llegar desde Internet se configura en sus ajustes, como administrador.", "The Jibur service handles connections to this computer. How to reach it from the Internet is set in the service settings, as administrator.",
            "Sin cuentas ni servidores", "Directo, sin cuentas", "Direct, no accounts",
            "Usar los números también por Internet", "Permitir mi número también por Internet", "Let my number work over the Internet too",
            "Los equipos se localizan en la red pública de BitTorrent, se abren paso por sus routers y se conectan directamente entre ellos. Viene activado, y tiene que estarlo en los dos.", "Los equipos se ubican en la red pública de BitTorrent, atraviesan sus routers y hablan entre sí directamente. Viene encendido y debe estarlo en ambos.", "Computers find each other on the public BitTorrent network, get through their routers and talk directly. It is on by default and must be on at both ends.",
            "En esa red se ve la dirección de Internet de este equipo, pero no su número ni su nombre, y por ella no pasa nada de lo que hagas al conectarte. Hay redes de trabajo que no la permiten: ahí, pregunta antes o apágalo.", "Esa red ve la IP pública de este equipo, nunca su número ni su nombre, y nada de tu sesión pasa por ella. Algunos trabajos la prohíben: consulta antes o desactívalo.", "That network sees this computer's public IP, never its number or name, and nothing from your session goes through it. Some workplaces forbid it: ask first or turn it off.",
            "Con Tailscale", "Mediante Tailscale", "Through Tailscale",
            "Usar Tailscale en este equipo", "Activar Tailscale aquí", "Turn on Tailscale here",
            "Para cuando no se pueda abrir un camino directo: entonces pasa, cifrado, por sus servidores. No hay que instalar nada más. Solo hay que iniciar sesión una vez en cada equipo, con la misma cuenta.", "Útil cuando no hay camino directo: los datos pasan cifrados por sus servidores. No instalas nada; inicia sesión una vez en cada equipo con la misma cuenta.", "Useful when there is no direct route: data goes encrypted through their servers. Nothing to install; sign in once on each computer with the same account.",
            "Iniciar sesión en el navegador…", "Entrar con el navegador…", "Sign in with the browser…",
            "Con un servidor tuyo", "Con servidor propio", "With your own server",
            "Los equipos se encuentran en él, como hacen AnyDesk y RustDesk con los suyos. Por él solo pasan datos cifrados que no puede leer.", "Los equipos se reúnen en él. Solo ve datos cifrados que no puede leer.", "Computers meet on it. It only sees encrypted data it cannot read.",
            "Usar este PC como servidor", "Convertir este PC en servidor", "Use this PC as the server",
            "Los demás equipos se encontrarán a través de él mientras esté encendido y con Jibur abierto. Se pedirá al router que abra un puerto para que lleguen desde Internet.", "Mientras esté encendido y con Jibur abierto, los demás se encontrarán por él. Se pedirá al router abrir un puerto para recibirlos desde Internet.", "While it is on with Jibur open, the others will meet through it. The router will be asked to open a port so they can arrive from the Internet.",
            "Dirección de este PC desde Internet", "Dirección pública de este PC", "Public address of this PC",
            "Si la dejas vacía se usa la que diga el router. Escríbela si has abierto tú el puerto en el router, o si tienes un nombre fijo (DNS dinámico) porque tu operador la cambia de vez en cuando.", "Vacía: se toma la que indique el router. Rellénala si abriste el puerto a mano o tienes un nombre fijo (DNS dinámico).", "Leave empty to use the one the router reports. Fill it in if you opened the port yourself or have a fixed name (dynamic DNS).",
            "Código para tus otros equipos", "Código para tus demás equipos", "Code for your other computers",
            "Copiar el código", "Copiar código", "Copy code",
            "Cópialo y pégalo en ellos, en esta misma página de los ajustes. Quien tenga el código podrá usar tu servidor, pero no entrar en tus equipos sin su contraseña.", "Pégalo en ellos, en esta misma página. Quien lo tenga puede usar tu servidor, pero sin la clave no entra en tus equipos.", "Paste it on them, on this same page. Whoever has it can use your server, but cannot get into your computers without their password.",
            "Cambiar el código…", "Generar otro código…", "New code…",
            "Código o dirección del servidor", "Código o dirección de tu servidor", "Server code or address",
            "jibur://… o servidor.midominio.com", "jibur://… o servidor.midominio.com", "jibur://… or server.mydomain.com",
            "Clave", "Clave", "Password",
            "Clave del servidor", "Clave del servidor", "Server password",
            "Si pegas el código que da el servidor, la dirección y la clave se rellenan solas.", "Al pegar el código del servidor, dirección y clave se completan solas.", "Pasting the server code fills in the address and password.",
            "Dejar que encuentren este equipo por su número", "Permitir que me localicen por mi número", "Let others find this computer by its number",
            "Quien entre seguirá necesitando la contraseña.", "Aun así hará falta la clave para entrar.", "They will still need the password.",
            "Guardar", "Guardar", "Save",
            "Por dirección", "Usando la dirección", "By address",
            "También puedes escribir la dirección del otro equipo en lugar de su número. Jibur recuerda las de cada equipo en el que entras y usa la que funcione en cada sitio.", "En vez del número puedes escribir la dirección del otro equipo. Jibur guarda las que conoce y elige la que responda.", "Instead of the number you can type the other computer's address. Jibur remembers them and uses whichever answers.",
            "Abrir en el router el puerto de este equipo", "Abrir en el router el puerto de este PC", "Open this PC's port on the router",
            "Si el router lo admite (UPnP) y tu operador te da una dirección pública, se podrá entrar con ella desde Internet. Cualquiera podrá intentarlo: pon una buena contraseña permanente.", "Con UPnP e IP pública, se podrá entrar desde Internet por esa dirección. Cualquiera podrá probar: usa una clave fija robusta.", "With UPnP and a public IP, it can be reached from the Internet. Anyone can try: use a strong permanent password.",
            "Si los dos equipos están en otra red privada, como WireGuard o ZeroTier, no hay que configurar nada aquí: conecta con la dirección que esa red da al otro equipo.", "Si ambos están en una red privada como WireGuard o ZeroTier, no toques nada: usa la dirección que esa red asigna.", "If both are on a private network such as WireGuard or ZeroTier, set nothing here: use the address that network gives.",
            "Al conectarme a otros", "Cuando yo me conecto", "When I connect",
            "Se usa al abrir cada conexión. Durante la sesión se puede cambiar desde su barra.", "Valores iniciales de cada conexión; puedes cambiarlos desde la barra de la sesión.", "Starting values for each connection; you can change them from the session bar.",
            "Imagen", "Calidad de imagen", "Picture quality",
            "Fluidez máxima", "Velocidad máxima de cuadros", "Maximum frame rate",
            "Alt+Tab, tecla Windows y similares", "Alt+Tab, tecla Windows y parecidas", "Alt+Tab, Windows key and the like",
            "Teclado", "Teclado", "Keyboard",
            "Importa si los dos equipos tienen teclados de idiomas distintos.", "Tenlo en cuenta si cada equipo usa un idioma de teclado distinto.", "Matters if the two computers use different keyboard layouts.",
            "Ajustar la imagen a la ventana", "Adaptar la imagen a mi ventana", "Fit the picture to my window",
            "Oír el sonido del otro equipo", "Escuchar el audio remoto", "Hear the remote sound",
            "Lo que copies en un equipo se podrá pegar en el otro.", "Lo que copies en uno podrás pegarlo en el otro.", "What you copy on one can be pasted on the other.",
            "Programa", "Aplicación", "Application",
            "Aspecto", "Apariencia", "Appearance",
            "Abrir Jibur al iniciar sesión", "Arrancar Jibur con Windows", "Start Jibur with Windows",
            "Empieza oculto, junto al reloj, para que puedas entrar a este equipo.", "Se abre escondido junto al reloj, listo para recibirte.", "Starts hidden by the clock, ready for you to connect.",
            "Seguir disponible al cerrar la ventana", "Quedar activo al cerrar la ventana", "Stay available when the window closes",
            "Jibur queda junto al reloj. Para cerrarlo del todo, usa el menú de su icono.", "Jibur permanece junto al reloj. Para salir del todo, usa el menú de su icono.", "Jibur stays by the clock. To quit, use its icon menu.",
            "Acerca de", "Sobre Jibur", "About Jibur",
            "Licencias de Tailscale y WireGuard", "Licencias", "Licenses",
            "Abrir la carpeta de datos y registro", "Ver carpeta de datos y registro", "Open data and log folder",
            "Enviar lo seleccionado al otro equipo", "Mandar la selección al otro equipo", "Send selection to the other computer",
            "Traer lo seleccionado a este equipo", "Traer la selección a este equipo", "Bring selection to this computer",
            "Copias", "Transferencias", "Transfers",
            "Quitar las terminadas", "Limpiar las finalizadas", "Clear finished",
            "Carpeta superior (Retroceso)", "Subir un nivel (Retroceso)", "Parent folder (Backspace)",
            "Carpeta superior", "Subir un nivel", "Parent folder",
            "Nueva carpeta", "Crear carpeta", "New folder",
            "Actualizar (F5)", "Recargar (F5)", "Refresh (F5)",
            "Actualizar", "Recargar", "Refresh",
            "Carpeta", "Carpeta", "Folder",
            "Suelta para copiar aquí", "Suelta aquí para copiar", "Drop here to copy",
            "Permitir control remoto", "Recibir ayuda", "Allow remote control",
            "Tu número", "Mi número Jibur", "Your Jibur number",
            "Copiar el número", "Copiar número", "Copy number",
            "Contraseña temporal", "Clave de un solo uso", "Temporary password",
            "Crear otra contraseña", "Generar otra clave", "New password",
            "Copiar la contraseña", "Copiar clave", "Copy password",
            "Dirección en esta red", "IP en tu red", "Address on this network",
            "Copiar la dirección", "Copiar dirección", "Copy address",
            "Dirección desde Internet", "IP pública", "Internet address",
            "Copiar la dirección desde Internet", "Copiar IP pública", "Copy Internet address",
            "Permitir conexiones", "Aceptar conexiones", "Allow connections",
            "Controlar un equipo remoto", "Ayudar a otro equipo", "Control a remote computer",
            "Escribe el número del otro equipo", "Número Jibur de la otra persona", "Type the other computer's number",
            "Número, nombre o dirección del equipo", "Número, nombre o dirección", "Number, name or address",
            "Conectar", "Conectar", "Connect",
            "Ver y manejar su pantalla", "Ver y controlar su pantalla", "See and control its screen",
            "Copiar archivos entre los dos equipos, sin abrir la pantalla del otro", "Transferir archivos sin abrir su pantalla", "Copy files without opening its screen",
            "Archivos", "Archivos", "Files",
            "Tus equipos", "Mis contactos", "Your computers",
            "En esta red", "En tu red", "On this network",
            "Buscar otra vez", "Buscar de nuevo", "Search again",
            "Detalles de la conexión", "Información de la conexión", "Connection details",
            "Contraseña del otro equipo", "Clave del otro equipo", "The other computer's password",
            "Recordarla en este equipo", "Recordar en este PC", "Remember on this PC",
            "Es la contraseña temporal que muestra Jibur en el otro equipo, o la permanente si le has puesto una.", "Escribe la clave de un solo uso que muestra Jibur en el otro equipo, o su clave fija si la tiene.", "Use the temporary password Jibur shows on the other computer, or its permanent one.",
            "Encender el equipo", "Despertar el equipo", "Wake the computer",
        };

        public static string Xaml(string xaml)
        {
            var map = new Dictionary<string, string>();
            for (int i = 0; i < windows.Length; i += 3) map[windows[i]] = SecurityElement.Escape(T(windows[i + 1], windows[i + 2]));
            return Regex.Replace(xaml, "\\b(Text|Content|Tag|ToolTip|AutomationProperties\\.Name|Header|Title)=\"([^\"{][^\"]*)\"",
                m => { string v; return map.TryGetValue(m.Groups[2].Value, out v) ? m.Groups[1].Value + "=\"" + v + "\"" : m.Value; });
        }
    }
}
