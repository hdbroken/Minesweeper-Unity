# Crystal Cave · MIN-61

ID permanente 7. La [hoja de revisión](MIN-61-crystalcave-review.jpg) reúne las piezas y capturas de Unity 6000.3.5f2 a 390 × 844.

| Revisión | Aprobación interna y evidencia |
| --- | --- |
| Concepto | Aprobado. Caverna subterránea malva con vetas y grupos minerales verdes y magenta. Los focos de luz salen de los minerales y quedan en el perímetro. |
| Piezas | Aprobadas. Cuatro tapas de pizarra mineral ciruela comparten silueta y bisel para mantener legible la cuadrícula. Las diferencias se limitan a marcas del material, con saturación moderada. Se aclaró y suavizó el suelo revelado para los números. Una versión atenuada de la insignia limita la competencia visual en las decoraciones, configuradas al 9 %. La bandera roja, el signo de duda y la mina conservan sus siluetas funcionales. El [manifiesto de procedencia](../../Assets/GeneratedThemes/Sources/CrystalCave-provenance.json) registra los prompts, recortes, transformaciones y hashes SHA-256. |
| Unity | Aprobado. La escena guardada tiene 72 instancias del prefab de celda y ningún script faltante. HUD, pausa y resultados usan grupo mineral de esmeralda y amatista como insignia. Las capturas muestran los números 1–8, marcas y estados de error, detonación y victoria. |

La [escena](../../Assets/GeneratedThemes/Scenes/CrystalCave.unity) referencia los cinco [prefabs](../../Assets/GeneratedThemes/Prefabs/CrystalCave/) y su [estilo de celda](../../Assets/Settings/CrystalCaveCellStyle.asset). Los doce sprites usan Sprite Single, pivote centrado, filtro bilineal, Clamp y sin mipmaps. El fondo mide 768 × 1536, la miniatura 128 × 256, las tapas y el suelo 128 × 128 y los símbolos y decoraciones 96 × 96. Símbolos y decoraciones usan 76 PPU. El resto usa 100 PPU. El engranaje y el reloj reutilizan los iconos comunes del flujo de Frozen.

## Play Mode

| Ruta | Resultado |
| --- | --- |
| Settings y New Game | Ambos selectores muestran Crystal Cave. Se recortó la miniatura alrededor de un rasgo del paisaje tras revisar el primer render del selector. New Game permite llegar a la tarjeta desplazando la lista. El catálogo conserva el orden e identidad de los IDs 0–8. |
| Presets, Custom y Random | Easy 9 × 9/10, Medium 12 × 12/25, Hard 16 × 16/55 y Custom 7 × 11/16 cargaron la escena y aceptaron la primera jugada. Con una semilla controlada, Random seleccionó el tema y cargó Medium. |
| Pausa y Continue | La pausa bloqueó la entrada al tablero. El retorno al menú descargó la escena y las celdas. Continue recuperó el mismo MatchId, la bandera y el signo de duda. |
| Resultados y Play Again | Se comprobó la detonación y la victoria. Play Again conservó el ID del tema, creó otro MatchId y reutilizó las 256 instancias de celda. Volver al menú descargó la escena y liberó el pool. |

La captura de Continue corresponde a la primera pasada. La captura de New Game corresponde a la revisión posterior del recorte de la miniatura. Pruebas con perfil y preferencias aislados. Los registros y las capturas originales están en `Logs/MIN-61`.
