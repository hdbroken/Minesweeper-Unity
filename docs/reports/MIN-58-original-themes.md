# MIN-58 · Beach, Forest y Space

Revisión de Codex del 1 de diciembre de 2026 en Unity 6000.3.5f2, sobre la base `235b33e`. Se reutilizaron las escenas, los fondos y los elementos de tablero, HUD, herramientas y decoración ya importados por tema. El rediseño conserva los destinos de escena y los IDs guardados Beach 0, Forest 1 y Space 2.

| Tema | Concepto aprobado | Recursos aprobados | Implementación aprobada en Unity |
| --- | --- | --- | --- |
| Beach | Imagen #3. Playa cálida, arena tallada y motivos costeros. | Fondo costero, HUD de madera, arena, rocas, conchas y herramientas doradas. La concha pasa a ser el objetivo del pulso y el emblema de resultado. Cuatro superficies cubiertas y tres variantes reveladas discretas. | Las capturas muestran tablero denso, pausa y ambos resultados. Se revisó el contraste de los tres rótulos TMP sobre la arena con su material compartido y se confirmó su asignación en el prefab final. |
| Forest | Imagen #2. Bosque húmedo con musgo, vegetación y raíces alrededor del tablero. | Fondo boscoso, suelo continuo de tierra, HUD de tronco y herramientas en tonos cálidos. El hongo pasa a ser el objetivo del pulso y el emblema de resultado. Tres variantes cubiertas por capa y una superficie abierta. | Las capturas muestran la separación entre células de musgo y tierra, la lectura de marcas y números TMP, la pausa y ambos resultados. |
| Space | Estación futurista con pasillo industrial e iluminación tecnológica. | Fondo de estación, placas metálicas, detalles azules de circuito, HUD y herramientas tecnológicos. La celda de energía pasa a ser el objetivo del pulso y el emblema de resultado. Cuatro superficies cubiertas y tres variantes reveladas discretas. | Las capturas muestran la separación entre placas, marcas y números TMP en celdas oscuras, la pausa y ambos resultados. |

Se conservaron las tres variantes de musgo sobre las tres bases de Forest. La combinación de capas y decoraciones ya da variedad perceptible en el tablero denso, mientras el suelo continuo mantiene un fondo uniforme para los números. Una cuarta cubierta exclusiva de Forest añadiría una textura al conjunto importado y aumentaría memoria y tamaño. Beach y Space cubren el objetivo de cuatro con sprites existentes, sin añadir texturas para ampliar el repertorio.

Cada tema usa un sprite de selección de 128 × 256 derivado de su fondo. Los PNG de Beach, Forest y Space ocupan 56.058, 80.673 y 58.635 bytes en disco. Los estilos asignan símbolos propios de interrogación y mina, conservan las banderas temáticas y muestran la mina accionada con un tinte diferenciado. Una bandera incorrecta muestra una X. La detonación es transitoria y el formato de guardado permanece intacto.

## Verificación

- Cuatro pruebas dirigidas pasaron según el resumen de `Logs/MIN-58/CellStyleTests-final.json`. La revisión de `Logs/MIN-58/MarkerReview.png` y las capturas a tamaño real de 390 × 844 cubrió banderas, interrogaciones, minas, marcas incorrectas y los dígitos TMP en tableros de 16 × 16 celdas.
- Las comprobaciones en Play Mode de cada tema cubrieron la apertura protegida, el pulso en el objetivo ambiental o tecnológico, la pausa y el bloqueo de entrada, la conservación del identificador y las marcas al continuar, la derrota y la victoria, y la reutilización de las mismas 256 vistas de celda al jugar otra vez. Las capturas en `Logs/MIN-58/` llevan los sufijos `gameplay`, `dense-states`, `continue`, `pause`, `loss` y `win`. `Review.jpg` agrupa los estados principales y `ReferenceReview.jpg` conserva la comparación de Beach y Forest.
- Beach recibió un recorte final de la miniatura después de su captura de Continue. Se revisó el PNG final y el Editor confirmó que el sprite se importa a 128 × 256. Se revisó el ajuste final de los rótulos en `Beach-gameplay.png`. La consola del Editor mostró cero errores y `git diff --check` pasó.

Los cambios quedan en los HUD y recursos `ArtV2` de Beach, Forest y Space, sus estilos de celda, el catálogo y la presentación de estados de tablero. Para revertir la entrega, usar el flujo Git del proyecto sobre el commit de MIN-58.
