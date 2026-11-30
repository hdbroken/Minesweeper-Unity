# Ejecutar y verificar

1. Abrir el checkout con Unity Hub usando la versión de [ProjectVersion.txt](../../ProjectSettings/ProjectVersion.txt), actualmente **6000.3.5f2**. Las dependencias están en [Packages/manifest.json](../../Packages/manifest.json).
2. Abrir [MainScene](../../Assets/Scenes/MainScene.unity), entrar en Play y pulsar inicio. Para verificar un tema, abrir [Beach](../../Assets/GeneratedThemes/Scenes/Beach.unity), [Forest](../../Assets/GeneratedThemes/Scenes/Forest.unity) o [Space](../../Assets/GeneratedThemes/Scenes/Space.unity) y entrar en Play.
3. Para un cambio en reglas o entrada, comprobar revelado, expansión de casillas vacías, victoria, derrota, reloj y reinicio. En temas, seleccionar bandera y duda por separado, alternar y reemplazar marcas y comprobar que solo la bandera cambia el contador.
4. Para un cambio de dimensiones, probar el tamaño original, 10×12 con 20 minas y una fila o columna. Comprobar que el tablero quede centrado y que el HUD conserve su posición. Para cambios visuales probar al menos una resolución vertical y una horizontal en Game View y revisar la consola.

## Pruebas de persistencia

Las pruebas de menú y ciclo de partida de `Minesweeper.EditModeTests` entran en Play Mode con un directorio absoluto y único por caso en `Temp/MinesweeperProfileTests/<GUID>`. Unity lee esa ruta antes de abrir el perfil y cargar la primera escena. El log registra cada ruta y la limpieza ocurre después de salir de Play Mode. Las pruebas unitarias de persistencia que abren el perfil directamente también usan directorios temporales propios.

Para verificar la preservación del perfil real, ejecutar el Editor en batch desde la raíz del proyecto con estos argumentos. `$unityEditor` debe apuntar al ejecutable de la versión indicada arriba.

```powershell
$project = (Get-Location).Path
$reports = Join-Path $project 'Logs/ProfileTests'
New-Item -ItemType Directory -Force -Path $reports | Out-Null
& $unityEditor -batchmode -projectPath $project -runTests -testPlatform EditMode `
    -assemblyNames Minesweeper.EditModeTests -testResults "$reports/EditMode.xml" `
    -perfTestResults "$reports/Performance.json" -logFile "$reports/Unity.log"
```

`-perfTestResults` redirige el guardado auxiliar del paquete de rendimiento. En modo interactivo, ese paquete puede actualizar `TestResults.xml` en el directorio de datos del juego. En la verificación batch, comparar los nombres, hashes SHA-256 y fechas de modificación del directorio de desarrollo antes y después de las pruebas. En Windows se encuentra en `%USERPROFILE%/AppData/LocalLow/DefaultCompany/Minesweeper`.

## Evidencia disponible

- La [guía de temas](../../Assets/GeneratedThemes/README.md#verificación) describe los recorridos previos de Unity CLI en las tres escenas y sus resoluciones de prueba.
- Los informes de [presentación](../../Assets/GeneratedThemes/Sources/validation-v2.json), [profundidad](../../Assets/GeneratedThemes/Sources/depth-validation.json) y [variantes de césped](../../Assets/GeneratedThemes/Sources/forest-six-sprites-validation.json) corresponden a revisiones anteriores de los temas. Reutilizar el informe si sus entradas y el alcance de la comprobación siguen vigentes.
- Para una edición solo documental, comprobar los enlaces locales, contrastar nombres y comportamiento con el checkout y ejecutar `git diff --check`.

## Verificación de ajustes offline (MIN-28 a MIN-31)

- **Unity Editor 6000.3.5f2.** `PlayerPreferencesTests`, `SceneFeedbackTests` y `SettingsViewTests` comprueban persistencia, aislamiento, notificaciones de entrada y los controles TMP de MainScene. `NewMatchDefaultsTests` comprueba la configuración de Play, Continue y Play Again, incluido el silencio durante la restauración.
- **Windows x64.** Unity compiló una build local de desarrollo. Una comprobación temporal del Player usó dos rutas distintas para perfil y preferencias antes de cargar la escena. Abrió Settings, modificó los controles y cerró el proceso. Una segunda ejecución leyó los ajustes guardados y usó Reset Settings. Ambas terminaron con código 0 y comprobaron que el archivo del invitado y su partida pendiente se preservaron. La comprobación invocó los controles de la escena de forma automatizada. Ambos cierres registraron un aviso de liberación de ComputeBuffer. Los registros locales están en `Logs/NewMatchDefaults/BuildWindows.log` y `Logs/NewMatchDefaults/Windows/{write,reopen}.log`.
- **Móvil físico.** La respuesta del motor de vibración y los gestos táctiles quedan sin verificar en dispositivo. La compilación de Windows y los recorridos en Unity no verifican ese comportamiento.
