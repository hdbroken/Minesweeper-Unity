# MIN-51 · Verificación del historial en Windows Release

## Fuente y alcance

Unity 6000.3.5f2, Windows x64, Mono y URP. La fuente probada fue `24503ac97d42441b0e1e6564b91eeced0086903a`. Las cuatro escenas habilitadas se usaron para la Release del producto y la variante de verificación. El arnés de escritorio ejecuta el Player desde fuera del proceso de juego. La Release del producto quedó local y se abrió la variante aislada.

| Entrega | Commit | Archivos principales |
| --- | --- | --- |
| MIN-47, decisión de almacenamiento | `aeb62ec` | [Diseño](MIN-47-diseno-historial-local.md) |
| MIN-48, historial persistente y recuperación | `a38c455` | `GuestSnapshotStore.cs`, `MatchHistoryJournal.cs`, `GuestProfileSession.cs` y pruebas. [Informe](MIN-48-historial-local.md) |
| MIN-49, consultas de historial y récords | `10ecd5e` | `MatchHistoryQueries.cs` y sus pruebas |
| MIN-50, pantalla de Statistics | `24503ac` | `MainScene.unity`, `StatisticsResultRow.prefab`, `MatchHistoryView.cs`, `StatisticsView.cs` y pruebas. [Informe](MIN-50-historial-en-estadisticas.md) |
| MIN-51, verificación de Release | Commit de este informe | `Logs/MIN-51/` conserva los artefactos de verificación locales |

El esquema 3 mantiene la compatibilidad con perfiles 1 y 2 y conserva los totales oficiales heredados. El perfil confirma en conjunto el historial, los agregados y el tablero pendiente. Los récords agrupan por filas, columnas y minas exactas, y se ordenan por ticks, UTC e identidad. La interfaz conserva el estado temporal de cada fila. En el ensayo anterior de 100.000 filas, el p95 de checkpoint fue 23,397–24,913 ms y la apertura fue 290,921–297,090 ms. Son resultados de las fixtures aisladas del almacén, no una medición en el Player.

## Regresión y builds

- Las suites dirigidas previas ejercitaron persistencia, preferencias, consultas y la nueva pantalla. Se reutilizaron los 79/79 de MIN-48, 49/49 de MIN-49 y los ocho casos finales de MIN-50.
- Suite completa EditMode, que incluye recorridos de escenas en Play Mode. **189/189** casos pasaron, 0 fallados, 0 omitidos, PID 68812, 222,514 s de reloj y salida 0.
- Build de las dos variantes con `BuildOptions.None`, PID 39644, 61,789 s y salida 0. Cada BuildReport registró cuatro escenas, cero errores y cero advertencias. Se comprobó la cabecera PE x64, la igualdad de los binarios del juego y del motor y la ausencia de ensamblados, inicializadores y tipos del arnés de QA. El SHA-256 de `Minesweeper.Core.dll` es `70D31FD88079EB14C96C86114B39D53169C28BF099A89955B6535F818FE1B20C`. El paquete instalado de Performance Testing incluyó los mismos dos recursos de metadatos de compilación que se observaron en la Release de MIN-45. Los ejecutables quedaron en `Builds/MIN-51/Release/` y `Builds/MIN-51/IsolatedRelease/`.

## Player aislado

Se copiaron tres archivos del Player aislado de MIN-45, con esquema 2, Forest/Medium pendiente, marca, apertura y 6.180.000 ticks guardados. El perfil anterior tenía 3 inicios, 1 victoria, 1 derrota y 0 abandonos. Cada proceso arrancó el ejecutable aislado a 390 × 844 con D3D11. La verificación externa leyó cada ordinal, comprobó la cadena SHA-256 del prefijo confirmado y cotejó la identidad, semilla, versión de generación, configuración, apertura, tiempos y resultado con el tablero correspondiente.

| Proceso | Tiempo medido / salida | Resultado y estado confirmado |
| --- | --- | --- |
| 84480 | 15,343 s / 0 | Continue restauró Forest/Medium. La victoria conservó la identidad y 44.000.000 ticks. Play Again creó un nuevo Forest sin apertura y conservó 3/2/1/0 en inicios/victorias/derrotas/abandonos. Quedó una fila de historial. |
| 55272 | 3,094 s de continuación / 0 | Confirmó música al 69 % con Back. New Game descartó el Forest aún sin abrir y creó Space/Easy. La primera revelación protegida guardó Space y actualizó los totales a 4/2/1/0, con una fila. |
| 60336 | 6,563 s / 0 | Reabrió el Space pendiente. New Game confirmó el abandono de Space y creó Beach/Easy. Una apertura protegida y una mina dieron una derrota. Quedaron 5/2/2/1, tres filas y ningún pendiente. |
| 72784 | 7,860 s / 0 | Reabrió los mismos totales y filas. History indicó derrota, abandono y victoria en orden reciente. Records mostró 9 × 9 / 10 minas sin victorias y 12 × 12 / 25 minas con el puesto 1 en 4,400 s. Se recorrieron Statistics, Back, Account offline y Credits. |

Las filas quedaron en orden de confirmación con 44.000.000, 5.010.000 y 820.000 ticks, respectivamente. La victoria oficial Easy anterior conservó su mejor tiempo de 0,8 s en Totals. El intento inicial del arnés esperaba persistencia mientras Settings seguía abierto y expiró. Se preservaron el error y la captura del 69 % ya aplicado en la vista. La continuación pulsó Back, el punto de guardado existente, comprobó el archivo y terminó el mismo proceso.

## Aislamiento y límites

El inventario, los SHA-256, los mtime y las dos huellas de PlayerPrefs del producto real coincidieron tras Editor, build y Player. Los tres archivos de la fixture original de MIN-45 también conservaron SHA-256 y mtime. Las preferencias de la copia modificadas en Settings volvieron a abrirse byte a byte tras las escrituras del historial. Se restauraron los cambios generados por Unity en archivos de configuración y la solución.

El Editor y el build registraron al iniciar el aviso preexistente de actualización del token de licencia y terminaron con salida 0. Los cuatro procesos registraron una vez el aviso preexistente de cierre de `ComputeBuffer` investigado en MIN-43, sin excepciones del juego. Pillow registró su aviso de API obsoleta y el arnés conservó el timeout de Settings. Se guardaron en `Logs/MIN-51/` los XML, logs, PIDs, huellas, auditoría binaria, capturas y JSON de la prueba.

El historial sigue siendo local y manipulable. La evidencia cubre Windows x64 y reaperturas normales del Player. La terminación abrupta y el respaldo se probaron en las fixtures de MIN-48. No hubo corte físico de energía ni pruebas físicas móviles. No se publicó ningún ejecutable.
