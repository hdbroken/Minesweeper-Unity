# Volcano · MIN-60

Revisión interna en Unity 6000.3.5f2. ID permanente 4. La [hoja de revisión](MIN-60-volcano-review.jpg) combina las fuentes con capturas de Unity a 390 × 844.

| Revisión | Aprobación y evidencia |
| --- | --- |
| Concepto | Aprobado. La caldera y las corrientes de lava cálida enmarcan una explanada de obsidiana. Las rocas volcánicas quedan en los bordes y el fondo usa luces estáticas y escasas. |
| Piezas | Aprobadas. Las cuatro tapas de obsidiana comparten bisel y tono. Las diferencias se concentran en las vetas de lava, cuya saturación se redujo al revisar el tablero de 16 × 16. El suelo mate de ceniza clara separa casillas abiertas y cerradas. Se separó de la insignia una versión apagada del cristal para las decoraciones. La bandera, la pala, la mina, la insignia de cristal volcánico, la decoración y la miniatura se importan como sprites independientes. El signo de duda y los estados de error, detonación y receso usan la presentación existente. El [manifiesto](../../Assets/GeneratedThemes/Sources/Volcano-provenance.json) registra los prompts del generador integrado de OpenAI, los recortes, los ajustes y los hashes SHA-256 de las fuentes y las exportaciones. |
| Unity | Aprobado. La escena guardada tiene 72 instancias del prefab de celda del tema y ningún script faltante. El HUD, la pausa y los resultados muestran la insignia de cristal volcánico. Las capturas incluyen una muestra de los números 1–8, marcas, victoria y detonación a tamaño de juego. |

El tema tiene sus cinco prefabs en [Prefabs/Volcano](../../Assets/GeneratedThemes/Prefabs/Volcano/), su [estilo de celda](../../Assets/Settings/VolcanoCellStyle.asset) y su [escena guardada](../../Assets/GeneratedThemes/Scenes/Volcano.unity). Se verificó la importación de doce Sprite Single con pivote centrado, filtro bilineal, Clamp y sin mipmaps. El fondo es de 768 × 1536, la miniatura de 128 × 256, las tapas y el suelo de 128 × 128, y los símbolos y la decoración de 96 × 96. Los símbolos y la decoración usan 76 PPU. El resto usa 100 PPU. La decoración se limita al 9 % de las celdas.

## Pruebas en Play Mode

| Ruta | Resultado |
| --- | --- |
| Settings y New Game | Ambos selectores muestran Volcano. New Game utiliza la miniatura y expone la tarjeta al desplazar la lista. Los IDs 0–3 conservan su orden y los nuevos temas aparecen con los IDs 4 y 5. |
| Presets y Random | Easy 9 × 9/10, Medium 12 × 12/25, Hard 16 × 16/55 y Custom 7 × 11/16 cargaron la escena y aceptaron la primera jugada. Una semilla controlada seleccionó Volcano desde Random y abrió Medium. |
| Pausa y Continue | La pausa bloqueó la entrada al tablero. Al volver al menú se descargaron la escena y las celdas. Continue recuperó el mismo MatchId y restauró la bandera y el signo de duda. |
| Resultados y Play Again | Se comprobó la detonación y la victoria. Play Again conservó el ID del tema, creó otro MatchId y reutilizó las mismas 256 instancias de celda. El retorno al menú volvió a descargar la escena y liberar el pool. |

Se usaron perfil y preferencias aislados. Los registros y capturas de la ejecución están en `Logs/MIN-60`.
