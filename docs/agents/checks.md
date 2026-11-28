# Ejecutar y verificar

1. Abrir el checkout con Unity Hub usando la versión de [ProjectVersion.txt](../../ProjectSettings/ProjectVersion.txt), actualmente **6000.3.5f2**. Las dependencias están en [Packages/manifest.json](../../Packages/manifest.json).
2. Abrir [MainScene](../../Assets/Scenes/MainScene.unity), entrar en Play y pulsar inicio. Para verificar un tema, abrir [Beach](../../Assets/GeneratedThemes/Scenes/Beach.unity), [Forest](../../Assets/GeneratedThemes/Scenes/Forest.unity) o [Space](../../Assets/GeneratedThemes/Scenes/Space.unity) y entrar en Play.
3. Para un cambio en reglas o entrada, comprobar revelado, expansión de casillas vacías, victoria, derrota, reloj y reinicio. En temas, seleccionar bandera y duda por separado, alternar y reemplazar marcas y comprobar que solo la bandera cambia el contador.
4. Para un cambio de dimensiones, probar el tamaño original, 10×12 con 20 minas y una fila o columna. Comprobar que el tablero quede centrado y que el HUD conserve su posición. Para cambios visuales probar al menos una resolución vertical y una horizontal en Game View y revisar la consola.

## Evidencia disponible

- La [guía de temas](../../Assets/GeneratedThemes/README.md#verificación) describe los recorridos previos de Unity CLI en las tres escenas y sus resoluciones de prueba.
- Los informes de [presentación](../../Assets/GeneratedThemes/Sources/validation-v2.json), [profundidad](../../Assets/GeneratedThemes/Sources/depth-validation.json) y [variantes de césped](../../Assets/GeneratedThemes/Sources/forest-six-sprites-validation.json) corresponden a revisiones anteriores de los temas. Reutilizar el informe si sus entradas y el alcance de la comprobación siguen vigentes.
- Para una edición solo documental, comprobar los enlaces locales, contrastar nombres y comportamiento con el checkout y ejecutar `git diff --check`.
