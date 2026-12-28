# Jibur

**Autor:** Omar Dolores · [omardolores.com](https://omardolores.com)

Escritorio remoto y copia de archivos entre equipos con Windows. Es un solo archivo, [Jibur.exe](https://github.com/SoyOmarDolores/Jibur/raw/main/publicado/Jibur.exe), de 0,9 MB, que no se instala. Sirve para las dos partes: el equipo al que entras y el equipo desde el que entras.

## Empezar

1. Copia `Jibur.exe` a una carpeta fija de cada equipo y ábrelo en los dos. No está firmado, así que Windows puede avisar la primera vez: pulsa «Más información» y «Ejecutar de todas formas».
2. En el equipo al que quieres entrar, si Windows pregunta por el cortafuegos, permite el acceso. Si es Jibur quien avisa de que el cortafuegos no deja llegar a otros equipos, pulsa **Permitir**.
3. En el otro equipo, escribe el **número de 9 cifras** que muestra el primero, pulsa **Conectar** y pon su contraseña temporal. Si están en la misma red, también puedes elegirlo en «En esta red».

El número de cada equipo es siempre el mismo, aunque cambie su dirección. Funciona en la misma red y también [desde Internet](#entrar-desde-internet), sin configurar nada.

Mientras alguien está conectado, el equipo controlado enseña siempre un aviso con un botón para desconectarlo.

## Copiar archivos sin abrir la pantalla

1. Escribe el número del otro equipo y pulsa **Archivos** en lugar de **Conectar**. Si ya lo tienes en tu lista, pulsa la carpeta de su tarjeta.
2. A la izquierda están las carpetas de este equipo y a la derecha las del otro. Selecciona lo que quieras y pulsa la flecha, o arrástralo de un lado a otro.

Para algo rápido, arrastra los archivos desde el Explorador hasta la tarjeta del equipo: llegan a su escritorio.

- Ni se ve la pantalla del otro equipo ni se desconecta a quien la esté usando. Pueden copiar hasta ocho equipos a la vez.
- Si se corta la conexión, la copia sigue sola donde estaba. Si copias otra vez una carpeta, lo que ya está igual no se envía de nuevo.
- Si algo no se puede copiar, se copia lo demás y se dice qué falta y por qué. Los enlaces a otras carpetas no se siguen.
- En el otro equipo sale el aviso de que estás conectado. Allí se puede impedir en **Ajustes → Acceso a este equipo**, con «Ver, copiar y borrar archivos».
- En un acceso directo sirve `Jibur.exe --archivos` seguido del número.

## Entrar cuando no hay nadie delante

En el equipo al que quieres entrar, abre **Ajustes → Acceso a este equipo**:

1. Pulsa **Poner contraseña…** y elige una permanente. La temporal cambia cada vez que se abre Jibur.
2. Pulsa **Instalar el servicio**. Permite entrar antes de iniciar sesión, manejar los avisos de administrador y usar Ctrl+Alt+Supr.

Sin el servicio también puedes activar **Ajustes → Programa → Abrir Jibur al iniciar sesión**. En ese caso solo podrás entrar con la sesión ya iniciada, y no podrás manejar las ventanas abiertas como administrador.

El equipo tiene que estar encendido y no suspendido. Si admite el encendido por red, puedes encenderlo desde el menú de su tarjeta, estando en su misma red.

## Entrar desde Internet

El número también sirve desde fuera de tu red. La primera manera viene activada y las demás se añaden en **Ajustes → Por Internet**. Puedes tener varias a la vez: Jibur usa la que funcione.

### Sin cuentas ni servidores

Conecta o copia archivos con el número, igual que en casa. Los equipos se localizan en la red pública de BitTorrent, se abren paso por los routers sin cambiar nada en ellos y se conectan directamente.

- **Qué se ve de tu equipo.** Mientras Jibur está abierto, en esa red se ve su dirección de Internet, pero no su número ni su nombre.
- **Qué gasta.** Unos 4 MB de datos por hora, aunque no se conecte nadie.
- **Cómo se apaga.** En **Ajustes → Por Internet**, con **Usar los números también por Internet**. Hazlo si tienes los datos contados o si en tu trabajo no se permite BitTorrent: si no lo sabes, pregunta antes.

No hay servidor de reserva, así que no funciona siempre. Puede fallar con datos móviles, en redes de empresa y con algunos operadores. En ese caso Jibur lo dice y te ofrece Tailscale.

### Con Tailscale

Tailscale es un servicio de otra empresa, gratis para uso personal. Si no se puede abrir un camino directo, los datos pasan cifrados por sus servidores, así que conecta casi siempre. No hay que instalar nada: Jibur ya sabe entrar en su red.

1. Activa **Usar Tailscale en este equipo** y pulsa **Iniciar sesión en el navegador…**.
2. Haz lo mismo en el otro equipo, con la misma cuenta. Desde entonces el número funciona en los dos.

- Solo hay que iniciar sesión una vez en cada equipo. Al desactivarlo, el equipo sale de tu cuenta.
- Cada 180 días Tailscale pide entrar otra vez. [Se evita en su página web](https://tailscale.com/kb/1028/key-expiry), en **Machines**, con **Disable key expiry** en el menú de ese equipo.
- Los dos equipos tienen que usar la misma versión de Jibur.
- Si ya tienes Tailscale instalado, Jibur usa ese mientras esté en marcha. En el equipo al que entres sin nadie delante, activa en él **Preferences → Run unattended**: si no, [se desconecta al reiniciar](https://tailscale.com/kb/1088/run-unattended).

Si tienes instalado el servicio de Jibur, tanto Tailscale como lo anterior se encienden y se apagan en sus ajustes, que piden permiso de administrador.

### Con uno de tus PC como servidor

Es la manera de AnyDesk y RustDesk, pero con un servidor tuyo. Por él solo pasan datos cifrados, que no puede leer.

1. En un PC que suela estar encendido, activa **Ajustes → Por Internet → Usar este PC como servidor**. Puede ser el mismo al que quieres entrar. Jibur pide al router que abra el puerto TCP 21910.
2. Cuando diga «En marcha», copia el código `jibur://…` y pégalo en **Ajustes → Por Internet** del otro PC.
3. Desde entonces, el número de cada equipo sirve desde cualquier sitio.

El código lleva la clave de tu servidor, así que no lo compartas. Con él se puede usar el servidor, pero no entrar en tus equipos sin su contraseña.

- **El router no deja abrir el puerto.** Activa UPnP en él, o abre tú el puerto TCP 21910 hacia ese PC y escribe tu dirección en **Dirección de este PC desde Internet**.
- **Jibur dice que tu router no tiene una dirección pública propia.** Ese PC no puede ser el servidor: pon uno en otro sitio o usa Tailscale.
- **Tu operador te cambia la dirección de vez en cuando.** Los demás equipos dejarían de encontrar el servidor. Se evita escribiendo ahí un nombre de DNS dinámico.

### Con un servidor aparte

En un Linux con systemd y Python 3.8 o posterior, copia [rele.py](servidor/rele.py) y ejecuta:

```bash
sudo python3 rele.py --instalar
```

Queda siempre en marcha y muestra el código para tus equipos. En un PC con Windows, `.\Jibur.exe --rele` hace de servidor mientras su ventana esté abierta.

### Por dirección

También puedes escribir la dirección del otro equipo en lugar de su número:

| Manera | Qué hacer |
|---|---|
| Otra red privada, como WireGuard o ZeroTier | Conecta con la dirección que esa red da al otro equipo |
| Puerto en el router | Activa **Ajustes → Por Internet → Abrir en el router el puerto de este equipo**, o abre tú el puerto TCP 21900 hacia ese equipo |

## Durante la sesión

| Teclas | Qué hacen |
|---|---|
| Ctrl+Alt+Intro | Pantalla completa |
| Ctrl+Alt+Inicio | Ir a la barra de la sesión |
| Ctrl+Alt+Fin | Ctrl+Alt+Supr en el otro equipo (necesita el servicio) |

- **Imagen** cambia el tamaño, la calidad, la fluidez y la resolución del otro equipo, que vuelve a la suya al cerrar la sesión.
- **Acciones** tiene Ctrl+Alt+Supr, el administrador de tareas, el bloqueo y las opciones del teclado.
- **Archivos** abre la misma ventana de copia, sin cerrar la pantalla.
- El texto y las imágenes que copies en un equipo se pegan en el otro. Los archivos no: para eso está la ventana de archivos.
- A pantalla completa, Alt+Tab y la tecla Windows van al otro equipo.

## Seguridad

- La contraseña no viaja por la red. Los dos extremos demuestran que la conocen (SRP-6a) y todo va cifrado con AES-256-GCM.
- El número no es secreto y por sí solo no da acceso: siempre hace falta la contraseña.
- Tras cinco fallos hay que esperar, cada vez más. Tras diez, la contraseña temporal cambia.
- Si en la dirección de un equipo guardado contesta otro, Jibur avisa antes de enviar nada.
- En **Ajustes → Acceso a este equipo** puedes quitar el control, el portapapeles, los archivos o el sonido, o pedir confirmación en cada conexión.
- Quien sepa tu número llega desde Internet hasta la petición de contraseña, igual que con AnyDesk. Si pones una permanente, que sea larga.
- Nadie ha auditado el código y no hay segundo factor. Lo más prudente para dejar un equipo accesible desde Internet es apagar en él los números por Internet y usar solo Tailscale: ahí únicamente llegan los equipos de tu cuenta.

## Rendimiento medido

Medido con los dos extremos en el mismo PC (Ryzen AI MAX+ 395) y conexiones simuladas. Entre dos equipos reales cambiará.

| Conexión, y retardo en cada sentido | Una ventana en movimiento | Página de texto desplazándose |
|---|---|---|
| Sin límite | 60 imágenes/s, 8 ms | 60 imágenes/s, 10 ms |
| 50 Mb/s, 10 ms | 60 imágenes/s, 18 ms | 60 imágenes/s, 26 ms |
| 20 Mb/s, 20 ms | 60 imágenes/s, 28 ms | 60 imágenes/s, 49 ms |
| 6 Mb/s, 30 ms | 57 imágenes/s, 40 ms | 47 imágenes/s, 74 ms |
| 2 Mb/s, 40 ms | 47 imágenes/s, 61 ms | 49 imágenes/s, 103 ms |
| 0,7 Mb/s, 60 ms | 16 imágenes/s, 111 ms | 30 imágenes/s, 343 ms; pasados unos 10 segundos, 58 imágenes/s, 87 ms |

Los milisegundos van de la captura en un equipo a la imagen en el otro. Con 2 Mb/s o menos, el movimiento se envía a la mitad de tamaño para que siga siendo fluido. Cuando la imagen se detiene, en todos los casos acaba siendo idéntica a la original.

Copiar archivos no frena la pantalla: con una copia a 249 MB/s sigue a 60 imágenes/s. Por Internet sin servidores, en una línea simulada de 40 Mb/s copia a 4,4 MB/s. En reposo, el programa ocupa unos 42 MB de memoria, apenas usa procesador (menos del 0,1 % de un núcleo) y gasta unos 4 MB de datos por hora para que lo encuentren desde Internet.

## Límites

- Entre dos PC reales funciona en la misma red, con la pantalla y la ventana de archivos. Lo demás se ha probado en un solo equipo con Windows 11, con los routers y las líneas simulados. Faltan por probar lo que necesita permiso de administrador (el servicio y el botón **Permitir** del cortafuegos), un servidor Linux de verdad y carpetas de OneDrive. En Windows 10 debería funcionar, pero no lo he comprobado.
- La conexión directa por Internet ha funcionado entre dos PC en redes distintas, por IPv6. Por IPv4 solo está probada con routers simulados.
- De las tarjetas gráficas, la única probada a fondo es una AMD. Las demás se han probado simulando cómo trabajan y cómo fallan sus codificadores de vídeo.
- La parte de Tailscale está escrita de nuevo a partir de su código publicado. La he probado contra su programa oficial, con un servidor de pruebas en este PC y routers simulados. Con su servicio de verdad solo he comprobado que da la página para iniciar sesión y que sus servidores de reserva admiten la conexión: falta probarla con una cuenta. Si te fallara, instala [Tailscale](https://tailscale.com/download/windows) en los dos equipos: Jibur también lo usa.
- Jibur no admite las cuentas de Tailscale que exigen equipos firmados (Tailnet Lock), que es una opción apagada de serie.
- Solo Windows de 64 bits, y se ve una pantalla cada vez.
- El equipo controlado necesita un monitor conectado o un adaptador que lo simule.
- No sirve bien para juegos que capturan el ratón.
- En una wifi que pierda muchos paquetes habrá tirones.
- Si cambia la dirección pública del PC que hace de servidor, hay que llevar el código nuevo a los demás, salvo que uses un nombre de DNS dinámico.

## Si algo falla

- **El equipo no aparece en la lista.** Comprueba que los dos estén en la misma red y que no sea una wifi de invitados. Prueba a escribir su dirección a mano.
- **«…no aparece ni en esta red ni por Internet».** Comprueba el número, y que el otro equipo esté encendido, con Jibur abierto y sin el aviso del cortafuegos. Si debajo de su número pone **Usarlo también desde Internet**, púlsalo.
- **«…los routers no dejan abrir un camino directo».** Activa Tailscale en los dos equipos, con la misma cuenta.
- **«…desde aquí no se le puede buscar por Internet» o «Desde Internet ahora no».** O no hay conexión a Internet, o la red en la que estás bloquea BitTorrent. Con Tailscale en los dos equipos suele funcionar.
- **«En esta red no hay ningún equipo con el número…».** Has apagado los números por Internet y solo se ha buscado en tu red. Si el equipo está en otra, pulsa **Buscarlo por Internet**.
- **Abres la versión nueva y sale la antigua, sin número.** La antigua seguía abierta: sal desde su icono, junto al reloj, y vuelve a abrir la nueva.
- **«El equipo no responde».** Casi siempre es el cortafuegos: pulsa **Permitir** en el otro equipo.
- **«Todo copiado menos…».** Suele ser un archivo abierto en otro programa. Ciérralo y pulsa la flecha circular de esa copia: solo se envía lo que falta.
- **Windows lo borra o dice que es un virus.** Es una falsa alarma: Windows desconfía de los programas nuevos sin firmar, y más si manejan otro equipo. Si vuelve a pasar, [envía el archivo a Microsoft](https://www.microsoft.com/wdsi/filesubmission) como «Software developer» y elige «Incorrectly detected as malware/malicious». No desactives el antivirus.
- **«…contesta por Tailscale, pero no deja conectar».** El otro equipo tiene una versión anterior de Jibur: pon la misma en los dos.
- **La imagen se ve, pero los clics no hacen nada en algunas ventanas.** Son ventanas abiertas como administrador: instala el servicio.
- **Cualquier otra cosa.** El registro está en **Ajustes → Programa → Abrir la carpeta de datos y registro**.

## Publicar una versión nueva

1. Sube el número en `codigo\Inicio\AssemblyInfo.cs` (por ejemplo, de 1.0 a 1.1).
2. Ejecuta `compilar.ps1`: genera `publicado\Jibur.exe` y actualiza `version.txt`.
3. Sube los cambios a GitHub.

Quien tenga una versión anterior verá el aviso al abrir Jibur.

## Actualizar o quitar

- Para actualizar, cierra Jibur desde el menú de su icono junto al reloj y sustituye `Jibur.exe`. Usa la misma versión en los dos equipos. Si tienes el servicio, pulsa después **Actualizar el servicio** en Ajustes.
- Para quitarlo, desactiva Tailscale en Ajustes para que el equipo salga de tu cuenta, desinstala el servicio desde ahí mismo y borra `Jibur.exe` y la carpeta `%LOCALAPPDATA%\Jibur`. Si permitiste el acceso en el cortafuegos, borra también sus reglas: «Jibur» si fue en el aviso de Windows, «Jibur (escritorio remoto)» si fue en el de Jibur.

## Compilar y probar

Se compila con el compilador de C# que ya trae Windows, sin instalar nada:

```powershell
powershell -ExecutionPolicy Bypass -File .\compilar.ps1 -Pruebas
```

Y varias pruebas a la vez:

```powershell
powershell -ExecutionPolicy Bypass -File .\probar.ps1 "red" "sesion numero" "sesion archivos" "sesion copias"
```

Cada vez que se compila sale un archivo distinto, desconocido para el antivirus. Por eso conviene copiar siempre el mismo a tus equipos, en lugar de compilar en cada uno.

Las pruebas `nodo` y `tailscale` necesitan además dos programas de prueba, que no forman parte de Jibur: el cliente oficial de Tailscale y una red de Tailscale entera dentro del PC. Se compilan con [Go](https://go.dev/dl), que descarga el resto:

```powershell
powershell -ExecutionPolicy Bypass -File .\verificacion\laboratorio\compilar.ps1 -Go C:\go\bin\go.exe
```

| Carpeta | Qué contiene |
|---|---|
| `codigo\Imagen` | Captura, codificación, cuadros exactos y dibujo |
| `codigo\Conexion` | Cifrado, contraseñas, números, servidor, router, conexión directa por Internet y Tailscale |
| `codigo\Anfitrion` | El equipo controlado: permisos, envío de pantalla, ratón y teclado |
| `codigo\Visor` | El equipo desde el que se controla |
| `codigo\Servicio` | Servicio de Windows y cortafuegos |
| `codigo\Compartido`, `codigo\Sonido` | Archivos, portapapeles y sonido |
| `codigo\Ventanas`, `codigo\Inicio` | Ventanas, ajustes y arranque |
| `verificacion` | Pruebas automáticas; en `verificacion\laboratorio`, los programas para probar Tailscale |
| `servidor` | Servidor (relé) para Linux |
