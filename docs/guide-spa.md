# Light Dark Mode Toggle: guía rápida

_Escrito por Claude (Claude Sonnet 5.6) el 29 de diciembre de 2026, para Alex Larkin._
_Copyright © 2026 SIL Global. SPDX-License-Identifier: MIT_

## Qué hace

Presione sus teclas de atajo (**Ctrl + Alt + D**, a menos que las haya cambiado) para cambiar Windows entre el modo claro y el modo oscuro. El icono **Light Dark Mode Toggle** del escritorio y del menú Inicio hace lo mismo.

## Cómo cambiar los ajustes

Abra **Light Dark Mode Toggle Settings** desde el menú Inicio. Elija un color, marque los modos en los que la barra de tareas y las barras de título deben mostrarlo, o elija otras teclas. Luego haga clic en **Guardar**. **Probar** cambia de modo una vez, para que vea cómo quedan sus opciones.

## Qué cambia en su PC

Cambia el modo claro u oscuro de Windows y, según lo que elija, el color de énfasis. Agrega un icono en el escritorio, dos entradas en el menú Inicio, una entrada en las aplicaciones instaladas y unos pocos archivos, solo para su cuenta. En la ventana de ajustes, **Ver exactamente qué cambia** muestra la lista completa.

## Solución de problemas

**Una aplicación no cambia.** En los ajustes de esa aplicación, haga que su tema siga el de Windows (a menudo se llama «Sistema»). Cierre y vuelva a abrir las aplicaciones más antiguas.

**Las teclas de atajo no hacen nada.** Es posible que otro programa las use. Abra **Light Dark Mode Toggle Settings**, haga clic en el cuadro de las teclas, presione otras y haga clic en **Guardar**.

**El color no se muestra en la barra de tareas.** Abra **Light Dark Mode Toggle Settings**, marque **Modo oscuro**, **Modo claro** o ambos y haga clic en **Guardar**. Windows también puede colorear la barra de tareas en el modo claro.

**El archivo de ajustes tiene un error.** El atajo sigue cambiando de modo, pero no toca el color. Abra **Light Dark Mode Toggle Settings**: allí se indica la línea que está mal. Si guarda desde esa ventana, se reemplaza el archivo.

**Ocurre otro problema.** Los errores se anotan en un archivo de registro. Presione la **tecla Windows + R**, pegue la línea siguiente y presione **Entrar**:

`%LocalAppData%\LightDarkModeToggle\log.txt`

Si ese archivo no existe, no se ha anotado ningún error.

## Cómo desinstalar

Abra **Configuración > Aplicaciones > Aplicaciones instaladas** en Windows, busque **Light Dark Mode Toggle** y elija **Desinstalar**. O haga clic en **Desinstalar...** en la ventana de ajustes. Vuelve su color de énfasis original, a menos que haya cambiado el color en Windows desde entonces. Windows sigue en el modo claro u oscuro en que esté.

## Más ayuda

Las instrucciones completas están en <https://github.com/alex-larkin/light-dark-mode-toggle>
