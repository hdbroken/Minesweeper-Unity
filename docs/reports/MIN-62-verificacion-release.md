# MIN-62 · Verificación y entrega de los nueve temas

**Candidata integrada** `a5cb705`, Unity 6000.3.5f2, URP 2D, uGUI y TMP. La matriz visual y la comparación diagnóstica corresponden a `43d834b`. Los cambios posteriores se limitan a pruebas y reemplazo atómico de archivos. El alcance abarca presentación, navegación y verificación de los flujos existentes de partida, guardado y perfil invitado.

## Trazabilidad visual

| Tarea y commit | Entrega y evidencia |
| --- | --- |
| MIN-53 · `b8f5e94` | Dirección de arte, contraste, capas, tipografía y 9-slice. Las seis referencias del usuario figuran por nombre y composición. La hoja local `Logs/MIN-53/references.png` reúne las propuestas iniciales. [Guía visual](MIN-53-direccion-visual-y-linea-base.md) |
| MIN-54 · `0df0739` | Variantes y decoraciones por coordenada y semilla visual. El dibujo conserva la identidad de la partida al restaurarla y es independiente de la ubicación de las minas. [Arquitectura visual](../agents/visual-theme-architecture.md) |
| MIN-55 · `a3bfcbe`, MIN-64 · `78ddc73` | Kit de panel y acciones, Main Menu y Pause. `Logs/MIN-55/review-concept.png`, `review-assets.png` y `review-unity.png` documentan las etapas. [Prefab compartido](../../Assets/Prefabs/MenuKit.prefab) |
| MIN-56 · `5346095` | New Game, carrusel, Random y preferencias. Se ajustaron cifras de los presets, recorte de miniaturas, abreviación de rótulos largos y mensaje de densidad de Custom. El icono de Random sustituyó el interrogante inicial. [Aprobaciones y capturas](MIN-56-new-game.md) |
| MIN-57 · `235b33e` | Settings, Statistics, Account, Credits y resultados. Se reutilizó el kit y se revisaron desplazamiento, estados largos y confirmaciones. [Revisión de paneles](MIN-57-secondary-panels.md) |
| MIN-58 · `e9dd9f4` | Beach, Forest y Space reutilizan fondos, herramientas y decoraciones. Se ajustaron contraste de rótulos en Beach, recorte de su miniatura, insignias de resultado y representación de marcas incorrectas. [Revisión por tema](MIN-58-original-themes.md) |
| MIN-59 · `1167c68` | Frozen establece el patrón para los seis temas nuevos. Arte importado por capas, miniatura dedicada y pruebas de integración. [Aprobaciones](MIN-59-frozen.md) · [Hoja de revisión](MIN-59-frozen-review.jpg) |
| MIN-60 · `5b0f6b1` | Volcano y Underwater reutilizan las herramientas y los paneles del flujo temático. Sus informes documentan fuentes, correcciones y validación. [Volcano](MIN-60-volcano.md) · [Underwater](MIN-60-underwater.md) |
| MIN-61 · `43d834b` | Desert, Crystal Cave y Ancient Ruins completan el catálogo. Las revisiones registran ajustes del contraste, decoraciones y recortes de miniatura junto a las capturas de Unity. [Desert](MIN-61-desert.md) · [Crystal Cave](MIN-61-crystalcave.md) · [Ancient Ruins](MIN-61-ancientruins.md) |
| MIN-63 · `1c60953` | Medición comparable sobre el árbol de producción `ee707a9`, con un ejecutable diagnóstico separado del Release. [Línea base Windows](min-63-windows-baseline.md) |
| MIN-70 · `241c30c` | Actualización de pruebas del catálogo, Random, navegación y distintivo de Beach para los nueve temas. |
| MIN-71 · `efa333f` | Corrección del reemplazo atómico en Windows. Tres repeticiones de los tres casos de persistencia y 83 pruebas dirigidas de persistencia pasaron. Evidencia local en `Logs/MIN-71`. |
| MIN-74 · `a5cb705` | Reproducción controlada con un archivo abierto y ajuste de la espera del reemplazo atómico. Pasaron 89 pruebas dirigidas y las 195 de EditMode. Evidencia local en `Logs/MIN-74`. |

Las aprobaciones son las registradas por los revisores de cada entrega. Los manifiestos de [Sources](../../Assets/GeneratedThemes/Sources/) guardan prompts, recortes, procedencia y hashes de los temas nuevos. Los informes enlazados distinguen conceptos, piezas exportadas y capturas de Unity. La [guía de incorporación](../../Assets/GeneratedThemes/README.md#catálogo-de-producción-y-décimo-tema) describe la escena, los prefabs y la entrada de datos necesarios para el ID 9.

## Verificación integrada

La evidencia de MIN-62 se guarda localmente en `Logs/MIN-62`. Se usaron copias de `43d834b` con nombres de producto distintos para aislar los perfiles. La comparación de rendimiento usa la sonda de MIN-63 en una copia diagnóstica y el Editor del checkout quedó intacto.

Se inspeccionaron 45 capturas de las entregas MIN-58–61, agrupadas en `Logs/MIN-62/producer-review-1.jpg` a `producer-review-3.jpg`. Cubren los nueve temas en tablero abierto, Pause, Continue, victoria y derrota. En esa serie se distinguen las insignias por tema, la miniatura de Continue y las acciones de pausa y resultado. Las capturas corresponden a la revisión de cada entrega.

Unity importó los nueve sprites de catálogo a 128 × 256. Cada entrada apunta a su propio `SelectionPreview.png` y las nueve escenas están habilitadas. Los PNG suman 464.741 bytes en origen. La serialización de Editor conserva un enlace a cada SceneAsset. Ese campo se excluye del Player, donde el catálogo conserva la ruta y la miniatura. Al seguir las dependencias de MainScene en Unity y detenerse en esos nueve destinos, se encontraron las nueve miniaturas y tres sprites temáticos reutilizados en el menú. Ninguno es un fondo completo. Los inventarios están en `catalog-assets.json`, `menu-dependencies.json` y `player-menu-dependencies.json`. La retención efectiva de las texturas se mide aparte.

| Entorno | Alcance y estado |
| --- | --- |
| Automatización | EditMode final en copia aislada: 195 aprobadas de 195 y cero omitidas. El XML de PlayMode contiene cero casos y la única asamblea de tests del repositorio es de EditMode. |
| Unity Editor | 414 capturas válidas en la matriz y 12 adicionales de desplazamiento. Se recapturaron los cinco estados faltantes de Ancient Ruins a 960 × 600. El registro de Play Mode contiene 54 recorridos de partida completos. |
| Simulación | Se aplicaron márgenes de área segura y texto largo de Account por código. Se desplazó el carrusel a su extremo en Custom y se simuló la rueda sobre Statistics > Totals hasta el final en las seis resoluciones. Las verificaciones de botones y casillas usaron raycasts y llamadas de QA al controlador. |
| Windows x64 | Build Release integrado correcto, PE x64 verificado y tres procesos diagnósticos completos a 390 × 844. Las mediciones y sus límites se detallan abajo. [Muestras de referencia](min-63-windows-results.json) |
| Android | ADB consultado de nuevo con las herramientas de 6000.3.5f2, sin dispositivos conectados. La exportación Gradle falló porque Unity seleccionó una ruta de SDK de 2022.3.22f1 sin `cmdline-tools/latest/bin/sdkmanager.bat`. El intento con `ANDROID_SDK_ROOT` mantuvo esa ruta. El SDK de Unity 6000.3.5f2 contiene `sdkmanager.bat` bajo `cmdline-tools/16.0`. No se obtuvo un ejecutable Android. |
| Dispositivo físico | Pendientes la precisión de toque, el máximo 16 × 16 y la vibración. |

### Suite existente

La primera corrida, en `EditMode.xml`, registró 186 aprobadas de 193. MIN-70 actualizó cuatro expectativas para el catálogo real y MIN-71 corrigió el reemplazo atómico. Los casos originalmente fallidos de persistencia aprobaron las repeticiones dirigidas de MIN-71.

En `efa333f` pasaron 193 de 194 casos. En `MatchStatisticsTests.OnlyTheMostRecentResolvedIdentitiesAreRetained`, el tercer inicio devolvió `StorageUnavailable`, el archivo pendiente seguía siendo válido y la limpieza registró acceso denegado al directorio temporal. La evidencia histórica está en `Logs/MIN-62/EditMode-final.xml` y su log.

MIN-74 reprodujo con un archivo abierto el error `0x80070497` de `File.Replace` y el acceso denegado al mover el directorio. Los tres archivos conservaron sus bytes durante el rechazo y las dos operaciones funcionaron al liberar el archivo. El dueño del bloqueo de la corrida original quedó sin identificar. El reemplazo conserva la comprobación de archivos intactos y ahora permite seis intentos, con hasta 300 ms de espera total para los dos códigos transitorios de Windows ya contemplados.

Los informes NUnit de Unity 6000.3.5f2 registran 89/89 en `Logs/MIN-74/targeted.xml` y 195/195 en `Logs/MIN-74/full.xml`, sin fallos ni omisiones. La prueba de retención de identidades pasó en ambas corridas. La verificación de MIN-74 cotejó los 1.142 archivos versionados de Assets, Packages y ProjectSettings de la copia aislada. Los dos archivos modificados por la corrección coinciden byte por byte con esta candidata.


### Matriz visual y geometría de entrada

Se revisaron 69 PNG por tamaño móvil en `Logs/MIN-62/matrix`. Los mosaicos muestran las variantes de New Game, el carrusel en Custom 16 × 16 con 76 minas, Settings y su confirmación, los tres paneles de Statistics, Account, Credits y seis estados por tema. Los bordes de los paneles y los botones principales se distinguen en los cinco tamaños. La matriz de 960 × 600 se completó con Partial, Pause, Continue, Loss y Win de Ancient Ruins. El mosaico `matrix-final/ancient-desktop.jpg` permite revisar el encuadre del fondo, el tablero, las herramientas, la miniatura de Continue y los paneles de resultado. Statistics > Totals respondió a eventos simulados de rueda y llegó al final en las seis resoluciones, con desplazamientos de 109,91 a 261,93 unidades locales. Las 12 capturas de `matrix-scroll/totals-scroll.jpg` muestran las primeras y últimas filas, el recorte dentro del viewport, la barra de desplazamiento y el botón Back fijo. La matriz también muestra el historial vacío y poblado y el extremo del carrusel. La herramienta de QA de Game View emitió errores de índice al gestionar tamaños temporales en el Editor aislado. Los PNG usados en la revisión final pasaron la comprobación de dimensiones.

El registro `matrix/matrix.log` termina en `MATRIX COMPLETE`. Sus 54 recorridos comprobaron carga de escena y configuración, primera apertura segura con expansión, restauración de ambas marcas y de la composición visual, bloqueo durante Pause, derrota provocada, Play Again con otra identidad y las mismas vistas del pool, victoria y retorno a MainScene. Las acciones se invocaron en Play Mode con datos aislados. La simulación de área segura y de texto largo se aplicó a los componentes directamente.

Las 54 cuadrículas pasaron el control de separación cuadrada y ajuste en pantalla, con comprobación física 2D en el centro de una casilla por tablero. Los 216 raycasts de centro para Options, Reveal, Mark y Question alcanzaron su botón. A 360 × 640, Options midió 33,08 px por lado y las tres herramientas 52,47 px. A 960 × 600 midieron 31,01 y 49,19 px, respectivamente. En los tableros 16 × 16 se obtuvo el siguiente ancho de colisionador por casilla, de frente al tablero, en píxeles de render.

| Resolución | Paso entre centros | Colisionador |
| --- | ---: | ---: |
| 360 × 640 | 16,36 px | 16,22 px |
| 360 × 800 | 20,17–20,18 px | 20,00 px |
| 390 × 844 | 21,58 px | 21,39 px |
| 430 × 932 | 23,83 px | 23,62 px |
| 360 × 840 | 20,17–20,18 px | 20,00 px |
| 960 × 600 | 15,34 px | 15,21 px |

La geometría reduce el margen de error táctil en 16 × 16, especialmente a 360 × 640. El centro acertó en la simulación. Precisión de dedo, tamaño físico y vibración siguen pendientes de una prueba en dispositivo.

## Windows x64

Unity 6000.3.5f2 terminó la compilación Release con código de salida 0 y el encabezado PE de `Minesweeper.exe` indicó AMD64. El árbol completo local suma 182.293.140 bytes en 214 archivos frente a 167.684.704 bytes en 195 archivos de la referencia, un aumento de 14.608.436 bytes (8,7 %). El inventario de la candidata incluye la procedencia del CLI y la carpeta auxiliar de Burst. Tras excluir ambos, quedan 182.049.775 bytes en 212 archivos. Se volvió a compilar con el código integrado de MIN-70 y MIN-71. El build terminó con código 0, PE AMD64 (0x8664) y el mismo total de bytes y archivos. El binario de QA está en `Logs/MIN-62/Release-final` y su log en `Windows-release-final.log`. Las mediciones comparativas de más abajo corresponden al árbol visual `43d834b`.

Se compiló también la candidata final `a5cb705` con Unity CLI 1.1.0 sobre la copia aislada de MIN-74. Unity registró `Build Finished, Result: Success` y salió con código 0. El encabezado PE confirma AMD64 (0x8664). El inventario final suma 182.292.639 bytes en 214 archivos, un 8,7 % por encima de la referencia. Sin la procedencia del CLI y la carpeta auxiliar de Burst quedan 182.049.684 bytes en 212 archivos. El log contiene un aviso inicial de validación del cliente de licencias y registra la resolución posterior de la licencia. El ejecutable local está en `Logs/MIN-62/Release-a5cb705/Minesweeper.exe` y el registro en `Logs/MIN-62/Windows-release-a5cb705.log`. Las sesiones diagnósticas de rendimiento y retención corresponden a la revisión visual indicada.

La sonda separada corrió tres veces con Mono, D3D11, calidad Ultra, VSync 1 y ventana de 390 × 844. No hubo diferencias en los campos de entorno del comparador. Los números representan medianas. La memoria privada se expresa en MiB y el layout mide la reconstrucción forzada de los Canvas raíz.

| Escena | Carga en ms | Memoria privada en MiB | Draw calls / SetPass | Layout en ms | Inicio de pulso en ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| MainScene | 1.226,8 → 1.259,6 | 583,8 → 599,2 | 5 / 4 → 17 / 9 | 0,0102 → 0,0111 | — |
| Beach | 100,9 → 92,7 | 639,5 → 646,5 | 180 / 8 → 180 / 8 | 0,0105 → 0,0123 | 9,807 → 9,745 |
| Forest | 90,6 → 85,1 | 698,5 → 703,2 | 181 / 10 → 181 / 10 | 0,0112 → 0,0118 | 0,015 → 0,018 |
| Space | 40,1 → 57,6 | 699,8 → 703,1 | 180 / 8 → 180 / 8 | 0,0134 → 0,0117 | 0,019 → 0,018 |

El pulso mantuvo las medianas de draw calls y SetPass del reposo en los tres tableros. La carga de Space subió 17,5 ms en la mediana de tres procesos. MainScene registró 17 texturas más y 7.412.796 bytes adicionales de memoria estimada para texturas. El muestreo de cuatro escenas no mide acumulación tras volver repetidamente al menú.

El inventario del Editor registró entre 18 y 27 rutas temáticas inmediatamente después de volver al menú, frente a 3 en la primera muestra. La medición decisiva se hizo en un Player diagnóstico Windows x64 separado, a 390 × 844, con un perfil QA. Partió de MainScene ya cargada, con 90 texturas vivas incluyendo las nueve miniaturas. La sonda recorrió los nueve tableros tres veces mediante carga de escena en modo Single y comparó los IDs de las texturas después de diez frames de espera por escena. Cada tablero aportó entre 13 y 25 texturas adicionales. Los 27 retornos quedaron en 90 texturas y cero texturas de tablero retenidas. La descarga explícita al final confirmó el mismo resultado. El log del Player emitió un aviso de liberación tardía de ComputeBuffer al salir. La sonda comprobó retención de Texture2D y dejó fuera otros recursos gráficos. Evidencia en `retention/textures.txt`, `retention/build.log` y `retention/player.log`.

En el mosaico `Logs/MIN-62/overdraw-comparison.jpg` se inspeccionaron la calibración y los cuatro paneles de referencia y candidata. La calibración distinguió fondo, una capa y dos capas en ambas versiones. La zona de mayor superposición nueva se concentra en la ilustración superior de MainScene. Los tableros conservaron sus patrones generales, con diferencias locales en adornos y HUD. El Canvas de cámara modificó 318.995 píxeles en MainScene en ambos casos. La paleta de overdraw describe composición y no mide tiempo GPU. Los datos por proceso, PNG, histogramas y comparación están en `Logs/wvp-13cc34f5/resume-1` a `resume-3`, `resumed-results.json` y `Logs/MIN-62/windows-comparison.json`.

El [roadmap](../roadmap.md) registra los pendientes de publicación. La reversión de la documentación se realiza mediante el flujo Git de Scrum Studio sobre el commit de MIN-62.
