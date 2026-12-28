<p align="center">
  <img src="Branding/logo-jibur-corregido.svg" alt="Jibur" width="300">
</p>

<p align="center">Escritorio remoto gratis para la comunidad.</p>

<p align="center"><a href="https://github.com/SoyOmarDolores/Jibur/raw/main/publicado/Jibur.exe"><strong>⬇ Descargar para Windows</strong></a></p>

<p align="center">Versión <!--version-->1.1<!--/version--></p>

# Jibur

App gratuita para controlar otro PC y copiar archivos entre equipos Windows, con un número y una clave. Es portable: un solo archivo que se abre sin instalar. Disponible en español e inglés.

![Ventana principal de Jibur](capturas/principal.png)

*Los nombres, números y claves de la imagen son de ejemplo.*

## Funciones

**Control remoto**
- Ver y manejar otro PC, con audio y portapapeles compartido.
- Pantalla completa, cambio de monitor y ajuste de calidad y fluidez.
- Cambiar la resolución de la otra PC mientras la ayudas; al cerrar la sesión vuelve a la suya (desde la 1.1, en los dos equipos).

**Archivos**
- Copiar archivos y carpetas en los dos sentidos, también sin abrir la pantalla del otro.
- Si la conexión se corta, la copia continúa donde quedó.

**Conexión**
- Con el número de 9 cifras, en la misma red o por Internet.
- Para las redes que no permitan la conexión directa: Tailscale o un servidor propio.

**Acceso sin nadie delante**
- Clave fija y servicio de Windows opcional.

## Descargar y abrir en Windows

1. Descarga [Jibur.exe](https://github.com/SoyOmarDolores/Jibur/raw/main/publicado/Jibur.exe) en los dos equipos y guárdalo en una carpeta fija.
2. Ábrelo. No hay que instalar nada.
3. Si Windows pregunta por el cortafuegos, permite el acceso.

> **Aviso:** el programa no tiene firma digital. Windows puede advertir de "editor desconocido" la primera vez; pulsa **Más información** y **Ejecutar de todas formas** solo si lo descargaste desde este repositorio. Con **Smart App Control** activado puede quedar bloqueado. No recomendamos desactivar protecciones de tu equipo solo para usarlo.

Requiere Windows de 64 bits. Probado en Windows 11.

## Cómo se usa

1. Abre Jibur en los dos equipos, con la misma versión.
2. En el equipo que recibe ayuda, mira **Mi número Jibur** y la **clave de un solo uso**.
3. En el tuyo, escribe ese número, pulsa **Conectar** y pon la clave.

Para entrar cuando no haya nadie delante, abre en ese equipo **Ajustes → Quién entra a tu PC**, crea una clave fija e instala el servicio.

El idioma se cambia en **Ajustes → Aplicación**. Más detalles en la [guía completa](LEEME.md).

## Actualizaciones

Cuando hay una versión nueva, Jibur muestra un aviso con el botón **Descargar**. Cierra el programa y sustituye el archivo.

## Seguridad

- La clave no viaja por la red (SRP-6a) y todo va cifrado (AES-256-GCM).
- Tras varios intentos fallidos hay que esperar para volver a probar.
- Comparte tu número y tu clave solo con personas de confianza.
- Mientras Jibur está abierto, la IP pública del equipo se ve en la red pública de BitTorrent (no su número ni su nombre). Se desactiva en **Ajustes → Conexión por Internet**.
- El código no ha sido auditado y no hay segundo factor.

## Compilar desde el código

No hace falta instalar nada: se usa el compilador de C# que trae Windows.

```powershell
powershell -ExecutionPolicy Bypass -File .\compilar.ps1
```

Genera `publicado\Jibur.exe`.

## Estructura del proyecto

- `codigo/`: la aplicación (`Ventanas/`, `Conexion/`, `Anfitrion/`, `Visor/`, `Imagen/`, `Sonido/`)
- `servidor/`: servidor propio opcional para Linux
- `verificacion/`: pruebas automáticas
- `publicado/`: el programa compilado
- `Branding/`: logo e icono

## Autor

Creado por **Omar Dolores** · [omardolores.com](https://omardolores.com) · [@SoyOmarDolores](https://github.com/SoyOmarDolores)

## Licencia

El código de Jibur se publica bajo licencia [MIT](LICENSE). El nombre, el logo y la marca Jibur (`Branding/` y `codigo/jibur.ico`) y la foto de Omar Dolores (`codigo/autor.png`) no están cubiertos por esa licencia: todos los derechos reservados.

Las partes de terceros conservan sus [licencias](codigo/LICENCIAS.txt). Jibur no tiene relación con Tailscale Inc.
