# MIN-52 · Checkpoints del historial en Unity y Windows

## Alcance

Se midió el guardado de producción del commit `dfb79f0950faace2e663d1f00282f607a877a68c` en Unity 6000.3.5f2 sobre Windows. Las dos corridas usaron el mismo arnés temporal. La primera ejecutó el Editor en batch y entró en Play Mode con MainScene. La segunda ejecutó un Player nativo Windows x64 con Mono y D3D11. El Player fue una **build diagnóstica** compilada con `BuildOptions.None`, cuatro escenas, un nombre de producto aislado y el arnés incorporado temporalmente. La Release funcional de MIN-51 se reutilizó como evidencia de comportamiento y se conservó aparte.

## Método

- Se reprodujeron las dos fixtures de 80 casillas reveladas de MIN-48. Ambas usaron un tablero Difícil de 16 × 16 con 55 minas, semilla 12, apertura (0, 0) y 128 IDs recientes. Las historias tenían 0 y 100.000 filas confirmadas. La bitácora grande ocupó 11.200.000 bytes y alternó los tres temas.
- Cada entorno completó 15 checkpoints por perfil. Las dos series se intercalaron con un desfase de 2,5 s y un período de 5 s por perfil, igual al intervalo del grabador de producción. En cada llamada aumentaron 5 s los ticks del tablero. Las columnas `scheduled_ms` y `actual_ms` registran individualmente el plazo y el inicio real respecto al reloj de la corrida.
- `Stopwatch` delimitó la llamada síncrona a `GuestProfileSession.TrySavePendingMatch` en el hilo principal de Unity. Incluye validación, serialización, lecturas del almacén, escritura del temporal con `Flush(true)`, publicación atómica y comprobaciones del estado devuelto por el almacén. La construcción del checkpoint, la espera, la consulta de tamaños y la escritura del CSV quedaron fuera de ese intervalo. El ensayo invocó la misma operación que usa el grabador sin medir captura desde la escena, tiempo de fotograma ni interacción de la interfaz.
- Los bytes del perfil se midieron en el archivo publicado. El almacén escribe ese tamaño como carga útil del temporal y lo publica mediante reemplazo. La cifra excluye metadatos y amplificación del sistema de archivos. El código del checkpoint no llama a la operación de anexado y el arnés verificó longitud y mtime de la bitácora tras cada publicación. Se contabilizaron 0 bytes anexados durante los checkpoints.
- La apertura mide la llamada síncrona a `GuestProfileSession.Open` inmediatamente después de generar la fixture. La reapertura se efectuó tras la serie con una instancia nueva del almacén y comprobó historial, identidad de la partida y 75 s guardados. Hay una observación de apertura y otra de reapertura por fixture, con caché del sistema potencialmente caliente.

## Resultados

El p50 es la mediana y el p95 usa rango más cercano. Con 15 muestras, ese p95 coincide con el máximo. El total de guardado suma los 15 intervalos medidos y excluye el tiempo de espera entre checkpoints.

| Entorno | Filas | n | p50 / p95 (ms) | Total guardado (ms) | Bytes por checkpoint / total | Apertura / reapertura (ms) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Unity Editor, Play Mode | 0 | 15 | 17,358 / 26,678 | 271,369 | 6.609–6.611 / 99.163 | 12,052 / 2,805 |
| Unity Editor, Play Mode | 100.000 | 15 | 19,252 / 21,506 | 291,727 | 6.796–6.798 / 101.968 | 1230,203 / 1273,442 |
| Windows x64, Player diagnóstico | 0 | 15 | 18,973 / 24,576 | 277,360 | 6.609–6.611 / 99.163 | 20,647 / 2,216 |
| Windows x64, Player diagnóstico | 100.000 | 15 | 19,939 / 24,224 | 285,286 | 6.796–6.798 / 101.968 | 393,975 / 416,217 |
| .NET 8, MIN-48 | 0 | 15 | 14,226 / 19,226 | 214,630 | 6.609–6.611 / 99.163 | 30,728 / — |
| .NET 8, MIN-48 | 100.000 | 15 | 13,696 / 23,397 | 232,953 | 6.796–6.798 / 101.968 | 297,090 / — |

El retraso máximo sobre los plazos fue de 3,117 ms en el Editor y 8,797 ms en el Player. El perfil de 100.000 filas escribió 187 bytes adicionales por checkpoint y el total de bytes coincidió entre los tres entornos.

Con 100.000 filas, el p95 fue de 21,506 ms en Play Mode, 24,224 ms en el Player y 23,397 ms en .NET. El costo operativo de los checkpoints se mantuvo en el orden de decenas de milisegundos. Estos tiempos síncronos pueden superar el presupuesto de 16,7 ms de un fotograma a 60 Hz. Las 15 muestras por serie describen esta corrida y no establecen un límite de latencia para otras máquinas.

La mayor diferencia se observó al abrir 100.000 filas. La apertura fue de 1230,203 ms en el Editor, 393,975 ms en el Player y 297,090 ms en .NET. El costo comprende la lectura, validación e indexación del prefijo confirmado. La reapertura de Unity vuelve a crear el almacén y puede incluir la validación del respaldo generado durante el ensayo.

La comparación con MIN-48 usa únicamente las series de 80 casillas. MIN-48 ejecutó seis series intercaladas, por lo que los valores históricos incluyen una carga y un entorno de ejecución distintos.

## Evidencia y limpieza

- La compilación diagnóstica tardó 20,840 s y reportó 0 errores y 0 advertencias. Se verificó la cabecera PE x64 y el runtime Mono. El Editor (PID 52096, 99,190 s) y el Player (PID 28512, 83,200 s) terminaron con salida 0. Las duraciones de proceso incluyen arranque y preparación. El SHA-256 de `Minesweeper.Core.dll` del diagnóstico es `4c293caaeb4e642000fb11c662803d508075284abadcf61de9cc45600edc1d4f`. Los cuatro binarios auditados de cada variante de MIN-51 conservaron sus SHA-256 previos.

- Datos crudos de las corridas válidas. [Editor Play Mode](MIN-52-editor.csv), [Player Windows x64](MIN-52-player.csv).
- `Logs/MIN-52/` conserva fuentes temporales, logs completos, archivos de las fixtures, verificación, inventarios y salidas de proceso. El intento inicial del Editor compiló el Player pero salió al aplicar la CLI `-quit` antes de iniciar Play Mode. El Player de ese intento quedó detenido tras un checkpoint al ejecutarse oculto con `runInBackground` desactivado. Se preservó su CSV parcial y se terminó ese PID. La repetición usó el Editor directo sin `-quit` y un arnés que habilitó temporalmente el segundo plano en ambos entornos. Las muestras fallidas quedaron fuera de los percentiles.
- El arnés y sus metadatos se retiraron de `Assets`, se restauraron la configuración del proyecto y los cambios generados por el Editor, y la Release de MIN-51 quedó intacta. La build diagnóstica permaneció local en `Builds/MIN-52/Diagnostic-Retry/`. El inventario de archivos del perfil real conservó rutas, tamaños, SHA-256 y fechas de modificación. También coincidieron los digests del registro de PlayerPrefs del Editor y del Player. Las fixtures sintéticas se guardaron bajo `Logs/MIN-52/` y Unity usó nombres de producto exclusivos para el estado propio de cada proceso.
- El CSV y los logs de la medición anterior se conservaron en `Logs/MIN-48/` y la evidencia funcional de Windows en `Logs/MIN-51/`. [Informe MIN-48](MIN-48-historial-local.md), [informe MIN-51](MIN-51-verificacion-historial-release.md).
