# Light Dark Mode Toggle

_README escrito por Claude (Claude Sonnet 5.6) el 29 de diciembre de 2026, para Alex Larkin. Código escrito por Claude (Claude Sonnet 5.6) el 28 y 29 de diciembre de 2026._
_Copyright © 2026 SIL Global. SPDX-License-Identifier: MIT_

[English](README.md) | **Español**

Cambie Windows 11 entre el modo claro y el modo oscuro con un solo atajo de teclado. También puede elegir un color para la barra de tareas y las barras de título.

<img src="docs/images/compact-light-spa-200.png" width="486" alt="La ventana de instalación de Light Dark Mode Toggle. Muestra una vista previa del modo claro y otra del modo oscuro, el color, el icono del escritorio y el atajo Ctrl + Alt + D. Abajo están los botones Personalizar, Probar, Instalar y Solución de problemas y LÉAME.">

- Presione **Ctrl + Alt + D** (o las teclas que elija) para cambiar de modo.
- Elija un color o conserve el que Windows ya usa.
- Disponible en español y en inglés. Sigue el idioma de Windows.
- No pide contraseña de administrador. Se instala solo para su cuenta.

Está hecho para Windows 11. No se ha probado en Windows 10.

## Descargar e instalar

1. Abra la [página de versiones publicadas](https://github.com/alex-larkin/light-dark-mode-toggle/releases) (la página está en inglés). Debajo de **Assets**, descargue **LightDarkModeToggle.exe**. Es posible que su navegador retenga el archivo y avise que no se descarga con frecuencia, porque la aplicación es nueva y no está firmada. En Microsoft Edge, haga clic en los tres puntos (**...**) junto a la descarga y elija la opción para conservar el archivo. Si vuelve a preguntar, haga clic en la opción para mostrar más y elija conservarlo de todos modos. Hágalo solo si confía en la fuente. Otros navegadores tienen algo parecido.
2. Haga doble clic en el archivo descargado.
3. Es probable que Windows le muestre una advertencia. Vea [la advertencia más abajo](#la-advertencia-de-windows).
4. Se abre una ventana. Presione **Probar** para ver el cambio, o **Personalizar...** para elegir un color y las teclas.
5. Presione **Instalar**.

Después de instalar, puede borrar el archivo descargado. La aplicación guarda su propia copia.

**Probar** e **Instalar** cambian de inmediato los ajustes de Windows. Si presiona **Probar** y luego cierra la ventana sin instalar, el modo y los colores vuelven a como estaban. Si mientras tanto eligió un color en la Configuración de Windows, ese color se conserva.

El botón **Solución de problemas y LÉAME** abre una guía de una página en PDF.

### La advertencia de Windows

Esta aplicación **no está firmada**. La firma es la manera en que un editor demuestra quién hizo un programa. Por eso Windows no la conoce y puede mostrar un recuadro azul con el título **Windows protegió su PC**. Para continuar, haga clic en **Más información** y luego en **Ejecutar de todas formas**. Hágalo solo si confía en la fuente. En [¿Es segura?](#es-segura) se explica cómo comprobarlo.

Algunas PC con Windows 11 tienen activado el **Control Inteligente de Aplicaciones**. En esas PC, es probable que Windows bloquee por completo esta aplicación. No hay manera de permitir solo esta aplicación.

### Actualizar

Descargue la versión nueva y haga doble clic en ella. El botón dice **Actualizar**. Sus opciones se conservan.

## Cómo se usa

- Para cambiar de modo, presione las teclas de atajo o haga doble clic en el icono **Light Dark Mode Toggle**.
- Para cambiar el color o las teclas, abra **Light Dark Mode Toggle Settings** desde el menú Inicio. Elija sus opciones y haga clic en **Guardar**.
- Un atajo necesita al menos dos de las teclas Ctrl, Alt y Mayús, junto con una letra, un número o de F1 a F11.
- Si otro acceso directo u otro programa ya usa sus teclas, la ventana le pide que elija otras. No siempre puede detectarlo.
- Si las teclas de atajo no hacen nada, cierre la sesión de Windows y vuelva a iniciarla. Eso puede hacer que funcionen.

## Qué cambia en su PC

Todo es solo para su cuenta. En la ventana, **Ver exactamente qué cambia** también muestra esta lista.

### Configuración de Windows

Windows guarda su configuración en el **Registro**. Estos son los valores que la aplicación cambia, todos dentro de `HKEY_CURRENT_USER`:

| Qué es | Clave | Valor |
|---|---|---|
| Modo claro u oscuro de las aplicaciones y de Windows | `SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize` | `AppsUseLightTheme`, `SystemUsesLightTheme` |
| Color en Inicio y en la barra de tareas (activado o no) | la misma clave | `ColorPrevalence` |
| Color en las barras de título (activado o no) | `SOFTWARE\Microsoft\Windows\DWM` | `ColorPrevalence` |
| El color de las barras de título | `SOFTWARE\Microsoft\Windows\DWM` | `AccentColor`, `AccentColorInactive` |
| El color y sus tonos | `SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Accent` | `AccentPalette`, `AccentColorMenu`, `StartColorMenu` |
| Si Windows toma el color del fondo de pantalla | `Control Panel\Desktop` | `AutoColorization` |

Conviene saber:

- Los valores del color y `AutoColorization` cambian solo si usted **elige un color**. En ese caso, ese color pasa a ser el color de énfasis de Windows. Eso también cambia **botones, vínculos y resaltados** en Windows y en algunas aplicaciones, en ambos modos.
- La barra de tareas y las barras de título muestran el color solo en los modos que usted marque. Esto también funciona en el modo claro.

La aplicación agrega además dos claves propias:

- `Software\LightDarkModeToggle`: una copia de su configuración original, hecha antes del primer cambio.
- `Software\Microsoft\Windows\CurrentVersion\Uninstall\LightDarkModeToggle`: la entrada en **Aplicaciones instaladas**.

### Archivos y accesos directos

| Qué es | Dónde está |
|---|---|
| La aplicación | `%LocalAppData%\Programs\LightDarkModeToggle\LightDarkModeToggle.exe` |
| Sus opciones | `%AppData%\LightDarkModeToggle\settings.yaml` |
| El registro de errores (`log.txt`) y la guía, si la abre | `%LocalAppData%\LightDarkModeToggle\` |
| **Light Dark Mode Toggle** (con las teclas de atajo) y **Light Dark Mode Toggle Settings** | Menú Inicio |
| Icono **Light Dark Mode Toggle** | Escritorio |

**Al instalar se reemplaza cualquier acceso directo del escritorio que ya se llame «Light Dark Mode Toggle».** El icono del escritorio se agrega solo al instalar. Si lo borra, guardar o actualizar no lo vuelve a crear.

Una guía abierta antes de instalar se guarda en `%TEMP%\LightDarkModeToggle\`.

## Cómo desinstalar

Abra **Configuración > Aplicaciones > Aplicaciones instaladas** en Windows, busque **Light Dark Mode Toggle** y elija **Desinstalar**. O haga clic en **Desinstalar...** en la ventana de ajustes de la aplicación. Si tiene la guía abierta en una aplicación para PDF, ciérrela antes.

Al desinstalar se quitan la aplicación, sus accesos directos, sus opciones, el registro de errores y la guía. Además:

- el color en la barra de tareas y en las barras de título queda activado o desactivado como estaba antes;
- vuelve su color original, **a menos que el color se haya cambiado en la Configuración de Windows después de que la aplicación lo puso por última vez**. En ese caso, ese color no se toca;
- Windows se queda en el modo claro u oscuro en que está ahora.

Algunos archivos quedan en su carpeta temporal (`%TEMP%`): una guía abierta antes de instalar y la copia de la aplicación que hizo la desinstalación. Esa copia siempre queda. Su nombre es `LightDarkModeToggle-uninstall-`, seguido de letras y números, y termina en `.exe`. Puede borrar estos archivos.

Si la aplicación ya no está pero **Aplicaciones instaladas** todavía la muestra, vuelva a ejecutar el archivo que descargó, haga clic en **Instalar** y luego desinstálela.

## Editar el archivo de ajustes

No es necesario. La ventana hace lo mismo. Pero si lo desea, haga clic en **Abrir el archivo de ajustes** en la ventana de ajustes. Se abre en el Bloc de notas:

```yaml
accent_color: "#E81123"        # or "windows" to keep the current Windows accent
dark_mode_use_accent: true
light_mode_use_accent: false
```

- `accent_color`: un color como `"#E81123"`, o la palabra `windows` para conservar el color de Windows.
- `dark_mode_use_accent` (modo oscuro) y `light_mode_use_accent` (modo claro): `true` (sí) o `false` (no).
- Las tres líneas tienen que estar.
- Si cambia el color a `windows` en este archivo, el color actual se queda como está. Para recuperar su color original, elija **Usar mi color de Windows** en la ventana y haga clic en **Guardar**.

Guarde el archivo. El cambio se aplica la próxima vez que cambie de modo.

**Al guardar desde la ventana se vuelve a escribir este archivo, así que se pierden los comentarios que usted haya agregado.**

Si el archivo tiene un error, el atajo sigue cambiando de modo, pero no toca el color. Abra la ventana de ajustes para ver qué línea está mal.

## ¿Es segura?

El código fuente es público, así que cualquiera puede revisarlo. Usted también puede comprobar que su descarga es el archivo que se publicó.

### Comprobar la suma de verificación

Una suma de verificación es un código largo que se calcula a partir de un archivo. Si el archivo cambia, el código cambia. Abra **PowerShell** desde el menú Inicio y pegue estas dos líneas:

```powershell
Get-FileHash -LiteralPath "$HOME\Downloads\LightDarkModeToggle.exe" -Algorithm SHA256
Get-Content -LiteralPath "$HOME\Downloads\LightDarkModeToggle.exe.sha256"
```

Para la segunda línea, descargue también **LightDarkModeToggle.exe.sha256** de la misma versión publicada. Los dos códigos largos deben coincidir. No importa si las letras están en mayúsculas o minúsculas.

Un archivo que haya descargado más de una vez puede tener un número en el nombre, como `LightDarkModeToggle (1).exe`. En estos comandos, y en el de la sección siguiente, use el nombre del archivo que descargó.

### Comprobar dónde se construyó

Cada versión publicada tiene una **atestación**: un registro firmado por GitHub que indica que GitHub construyó el archivo a partir del código de este proyecto. Para comprobarla necesita la [GitHub CLI](https://cli.github.com/), una herramienta de línea de comandos. Inicie sesión con `gh auth login` si se le pide. Luego ejecute:

```powershell
gh attestation verify "$HOME\Downloads\LightDarkModeToggle.exe" --repo alex-larkin/light-dark-mode-toggle
```

Estas comprobaciones muestran de dónde salió el archivo. No demuestran que el código sea inofensivo.

### Pedir a una IA que revise el código

Pegue esto en un asistente de IA que pueda leer páginas web:

```text
Revise el código fuente en https://github.com/alex-larkin/light-dark-mode-toggle
antes de que yo ejecute su programa en mi PC con Windows. Es una aplicación
pequeña que cambia entre el modo claro y el modo oscuro. Compruebe qué cambia
en el Registro y en mis archivos, si usa la red, si inicia otros programas, cómo
se desinstala y si los flujos de compilación publican exactamente lo que
construye el código fuente. Avíseme de cualquier cosa riesgosa o sorprendente y
dígame qué no pudo comprobar.
```

## Privacidad

Este programa no transferirá ninguna información a otros sistemas en red, a menos que lo solicite expresamente el usuario o la persona que lo instala o lo maneja.

Texto oficial en inglés: «This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.»

## Línea de comandos (para scripts)

| Comando | Qué hace |
|---|---|
| `LightDarkModeToggle.exe` o `--settings` | Abre la ventana. |
| `--toggle` | Cambia de modo una vez. |
| `--install --quiet` | Instala, o actualiza, sin ninguna ventana. |
| `--uninstall --quiet` | Desinstala sin preguntar. |

Sin `--quiet`, `--uninstall` pregunta primero. Es lo que usa **Aplicaciones instaladas**.

**Códigos de salida:** `0` si todo salió bien, `1` si falló, `2` si no se reconocen los argumentos. Es un programa de ventanas, así que un script debe esperarlo para obtener el código:

```powershell
$run = Start-Process -FilePath ".\LightDarkModeToggle.exe" -ArgumentList "--install", "--quiet" -Wait -PassThru
$run.ExitCode
```

**Una instalación silenciosa no cambia nada y devuelve `1`** cuando:

- ya está instalada una versión más reciente;
- el archivo de ajustes tiene un error;
- la aplicación está ocupada o todavía abierta;
- no hay teclas de atajo de antes que conservar y otro acceso directo ya usa Ctrl + Alt + D. (No comprueba las teclas que haya tomado un programa en ejecución.)

Una primera instalación silenciosa usa su color de Windows y Ctrl + Alt + D. Si quedó de antes un archivo de ajustes o el acceso directo de la aplicación en el menú Inicio, conserva esos ajustes o teclas. Una actualización conserva sus ajustes y teclas.

**`--uninstall --quiet` devuelve `0` en cuanto se inicia su copia temporal.** Un script no puede ver un fallo posterior; revise `%LocalAppData%\LightDarkModeToggle\log.txt`. La copia temporal (`LightDarkModeToggle-uninstall-*.exe`) siempre queda en `%TEMP%`. Puede borrarla.

## Agregar un idioma

Todo el texto de la aplicación está en `src/LightDarkToggle/LightDarkToggle_String_ID_Translations.yaml`.

1. Debajo de `meta:` > `fallbacks:`, agregue el código de tres letras (ISO 639-3) del idioma y el idioma que se usa cuando falta un texto, como `fra: eng`.
2. Debajo de cada cadena, agregue una línea con ese código y la traducción.
3. Conserve el formato: sangría de dos espacios y valores de una sola línea. Ponga un valor entre comillas dobles si contiene `: ` o empieza con un símbolo. Use `\n` para un salto de línea.
4. Ejecute las pruebas y luego compile.

La guía en PDF es aparte. Existe en español y en inglés, y los demás idiomas reciben la inglesa. Para agregar una guía hay que cambiar el código en `UI/GuideOpener.cs`.

## Compilar desde el código fuente

Necesita Windows y el [SDK de .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0). La aplicación usa .NET Framework 4.8, que viene con Windows 11.

```powershell
dotnet build --configuration Release
dotnet test --configuration Release
```

La aplicación es un solo archivo: `src\LightDarkToggle\bin\Release\net48\LightDarkModeToggle.exe`. Las pruebas usan sustitutos y carpetas temporales, así que no cambian su tema.

Las guías de `src/LightDarkToggle/Assets/` son copias en PDF de `docs/guide-eng.md` y `docs/guide-spa.md` (A4, una página cada una). Vuelva a generarlas después de editar esos archivos.

## Licencia

[MIT](LICENSE). Copyright © 2026 SIL Global.
