# MIN-63 · Línea base visual de Windows Player

La revisión de referencia es `ee707a9bf97120d92ef71731f4daf7f0db27ec75`. El inventario Release reutilizado por MIN-53 contiene 195 archivos y suma 167.684.704 bytes, incluidos los archivos auxiliares del inventario original. La sonda corresponde a una compilación diagnóstica separada.

## Repetición en MIN-62

Ejecutar desde el checkout, con la revisión que se quiera medir disponible en Git y el Editor de su `ProjectVersion.txt` instalado. Para comparar con MIN-63, mantener el equipo, la sesión gráfica, la resolución y la cantidad de repeticiones. Registrar cualquier diferencia de versión, configuración gráfica o fixture.

```powershell
& ./docs/profiling/Run-WindowsBaseline.ps1 -Revision ee707a9 -Repetitions 3
& ./docs/profiling/Run-WindowsBaseline.ps1 -Revision <SHA-final> -Repetitions 3
```

El script extrae los archivos rastreados de `Assets`, `Packages` y `ProjectSettings` a una copia sin Git bajo `Logs/wvp-*`. Unity compila esa copia para Windows x64 con Mono y D3D11. La copia contiene dos scripts de diagnóstico, una escena aislada de calibración, un nombre de producto exclusivo y las variantes de shader de depuración de URP. Las escenas de producción se toman del commit. El log del Editor, los logs independientes de Player, el ejecutable diagnóstico, los PNG y el JSON permanecen en el directorio de la corrida.

## Método

- Tres procesos a 390 × 844, en ventana visible, con el perfil invitado nuevo y preferencias por defecto. Se mide MainScene y luego Beach, Forest y Space, cargadas de forma directa para usar los tableros cerrados definidos por cada escena. El JSON registra filas, columnas y minas. No hay primera apertura ni generación de minas en la muestra.
- El primer tiempo va del callback de inicialización previo a la escena al final del primer fotograma. Los siguientes abarcan desde la solicitud asíncrona de escena hasta el primer fin de fotograma posterior a completar la carga. La caché de archivos del sistema no se vacía.
- Tras 60 cuadros de espera, se registran 30 muestras de duración de cuadro, draw calls y SetPass. El tiempo de cuadro de Unity incluye esperas de presentación y carga ajena. Los contadores proceden de `ProfilerRecorder`. El conjunto de trabajo y los bytes de memoria privada comprometida se consultan con la API de Windows `K32GetProcessMemoryInfo`. La memoria reservada, asignada y del controlador gráfico proviene de `UnityEngine.Profiling.Profiler`. El recuento de texturas incluye todos los objetos `Texture` cargados y el total suma sus estimaciones de memoria de Unity. [Contadores de proceso en Windows](https://learn.microsoft.com/en-us/windows/win32/api/psapi/ns-psapi-process_memory_counters_ex)
- Se cronometran 12 reconstrucciones sincrónicas de layout de los Canvas raíz con `LayoutRebuilder.ForceRebuildLayoutImmediate`, una por cuadro. El intervalo representa el trabajo de layout forzado en CPU. La activación del pulso usa el efecto decorativo de producción con estado `Playing`, y registra el costo sincrónico de arranque y 30 cuadros con el desplazamiento de escala para identificar el tramo activo.
- El modo Overdraw de URP se activa después del muestreo normal. La cámara efectiva de cada escena se renderiza a un RenderTexture de 390 × 844 mediante una solicitud explícita de URP. Se conservan el PNG y su histograma RGB completo, incluida la leyenda dibujada por URP. El rango del depurador se fija en ocho contribuciones antes de saturar. Los valores del PNG se conservan en su espacio de presentación. No se convierten directamente en recuentos de invocaciones de fragment shader ni en tiempo GPU.
- La calibración tiene dos sprites opacos blancos con intersección conocida, bajo el mismo renderer de cámara. Tres píxeles a la altura central comprueban fondo, una contribución y dos contribuciones. El inventario indica renderer, rectángulo y máscara de cada cámara, así como el modo y la cámara de los Canvas raíz. Se captura también una variante con los Canvas de cámara apagados para comprobar cobertura de UI. Las raíces Screen Space Overlay activas se excluyen de esta captura de cámara y quedan declaradas en el JSON.

## Resultados

Los datos por proceso, escena y cuadro están en [min-63-windows-results.json](min-63-windows-results.json). El [mosaico de overdraw](min-63-overdraw.png) presenta la calibración, MainScene, Beach, Forest y Space, en ese orden. Conserva cada panel de 390 × 844 sin reescalar.

La corrida del 1 de diciembre de 2026 usó Unity 6000.3.5f2, Intel Core i7-12650H, GeForce RTX 4060 Laptop, D3D11 nivel 11.1, calidad Ultra y VSync 1. Las tres ejecuciones completas duraron 11.039,078, 11.039,240 y 10.909,211 ms, incluidas las capturas. Las tres escenas de juego usaron 9 filas, 8 columnas y 10 minas.

| Escena | Carga por corrida (ms) | Texturas / bytes medianos | Draw calls / SetPass en reposo | Layout p50 (ms) | Inicio del pulso por corrida (ms) |
| --- | --- | --- | --- | --- | --- |
| MainScene | 1.226,771 / 1.197,723 / 1.230,931 | 87 / 13.426.355 | 5 / 4 | 0,010 | — |
| Beach | 118,677 / 100,928 / 79,177 | 109 / 22.813.901 | 180 / 8 | 0,011 | 9,978 / 7,741 / 9,807 |
| Forest | 90,605 / 101,098 / 81,615 | 111 / 59.847.093 | 181 / 10 | 0,011 | 0,015 / 0,015 / 0,014 |
| Space | 40,104 / 52,953 / 39,580 | 109 / 22.811.377 | 180 / 8 | 0,013 | 0,019 / 0,019 / 0,014 |

Los contadores en reposo son medianas de 90 cuadros por escena y el layout usa 36 reconstrucciones. El primer pulso del proceso se ejecutó en Beach, por lo que su tiempo incluye el arranque de la ruta del efecto. En los 90 cuadros muestreados del pulso por tema, la escala del objeto `Mascot` cambió y la mediana de draw calls y SetPass coincidió con la del reposo. La mediana de duración del cuadro redondeó a 8,326 ms en reposo y durante el pulso. Esta medición se hizo con VSync y no aísla tiempo GPU.

| Escena | Proceso, conjunto de trabajo / memoria privada (MiB) | Unity, asignada / reservada / controlador gráfico (MiB) |
| --- | --- | --- |
| MainScene | 366,11 / 583,77 | 160,40 / 306,08 / 15,01 |
| Beach | 401,09 / 639,53 | 160,83 / 310,08 / 23,96 |
| Forest | 421,61 / 698,45 | 161,27 / 310,08 / 59,27 |
| Space | 422,85 / 699,76 | 161,42 / 310,08 / 23,96 |

Las cifras de memoria son medianas de tres procesos. Las escenas se midieron en el mismo orden dentro de cada proceso, por lo que la memoria puede incluir recursos retenidos de escenas anteriores.

### Overdraw y cobertura

En las tres corridas, los píxeles de control dieron `#000000`, `#0000FF` y `#00EEFF` para fondo, un sprite y el solapamiento de dos sprites, respectivamente. El render de control sin depuración dio negro y dos muestras blancas. Se cotejaron los 15 histogramas del JSON con sus PNG.

Cada escena tenía una cámara efectiva `Renderer2D`, con rectángulo completo y máscara de capas `-1`. MainScene usó `Main Camera` y el Canvas `Canvas`. Beach, Forest y Space usaron `PortraitCamera` y el Canvas `HUD`. Todos esos Canvas estaban en Screen Space Camera. Al desactivar el Canvas de cámara cambiaron 318.995, 39.671, 41.005 y 34.697 píxeles, respectivamente, en las tres corridas. El recuento mide diferencias entre imágenes completas. Ninguna escena tenía raíces Screen Space Overlay activas, por lo que la serie no incluye una medición de overlay separada.

### Aislamiento y verificación

La build diagnóstica terminó con cero errores y cuatro avisos de compilación de variantes de depuración de URP. El Player registró el aviso de Unity sobre la liberación de un `ComputeBuffer` al cerrar. Las tres ejecuciones finales terminaron con código 0. La cabecera PE confirmó x64. La sonda verificó Mono, D3D11, resolución y su propio espacio de persistencia antes del muestreo.

La primera compilación conservó las huellas de producción, pero quedó fuera de la serie final porque Mono devolvió cero para los contadores de memoria del proceso. Durante el primer muestreo con el ejecutable corregido cambiaron las huellas del invitado real y de preferencias. El cambio del invitado ocurrió después de terminar la compilación, mientras el Player de diagnóstico reportaba su ruta exclusiva. Se conservaron las huellas en `Logs/wvp-eb2e880b/isolation-mismatch/` y se descartó esa serie. La repetición con el mismo ejecutable pasó la comparación exacta de huellas antes y después para archivos del perfil real, claves de preferencias y estado Git. La causa de la escritura observada sigue sin atribuirse.

Se eliminó la copia de proyecto diagnóstica del directorio de la corrida final y se verificó un diff vacío frente a `ee707a9` en `Assets`, `Packages` y `ProjectSettings`. `Logs/wvp-eb2e880b/` conserva el ejecutable, los logs, los PNG individuales y las huellas. Los tres scripts de la sonda viven en `docs/profiling/`.
