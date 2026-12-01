# Frozen · MIN-59

Revisión del 1 de diciembre de 2026 en Unity 6000.3.5f2. Concepto, piezas e integración fueron aprobados mediante inspección interna de Codex. Las tres revisiones se aplican a la escena registrada con ID 3, los sprites del manifiesto y la [hoja de capturas](MIN-59-frozen-review.jpg).

| Etapa | Evidencia y resultado |
| --- | --- |
| Concepto | Comparé Image #1, «Buscaminas helado bajo la aurora.png», con el fondo y el tablero renderizado. Frozen conserva la aurora verde, las montañas nevadas, el lago azul, el farol y los cristales en los márgenes. Se mantuvo el centro del paisaje con detalle moderado para favorecer la lectura del tablero. La composición vertical usa los controles compartidos del juego y el cristal identifica el tema en el HUD, la pausa y los resultados. |
| Piezas | Inspeccioné las exportaciones y contrasté el SHA-256 de la referencia, las cuatro fuentes y los once sprites con el [manifiesto](../../Assets/GeneratedThemes/Sources/Frozen-provenance.json). El manifiesto conserva la procedencia de la generación, los prompts, las regiones de recorte y los límites alfa. Las cuatro tapas mantienen el mismo bisel y luminosidad con fracturas distintas. El suelo mate separa visualmente las celdas abiertas y permite leer los números. El rojo de la bandera y las siluetas de la pala y la mina escarchada distinguen sus funciones. |
| Unity | Abrí la escena guardada y comprobé 72 instancias de celda con el prefab Frozen como origen del pool y sin scripts faltantes. Inspeccioné las capturas reales del selector, partida, pausa, resultados e historial. El tablero 16 × 16 muestra las cuatro tapas y permite leer una muestra de estados con números 1–8, marcas y minas a 390 × 844. En horizontal, el recorte del fondo prioriza el lago y mantiene visibles el tablero, el HUD y las herramientas. |

## Importación y correcciones

- Fondo de 768 × 1536, miniatura de 128 × 256 y 54 340 bytes, cuatro cubiertas y suelo de 128 × 128, y cuatro símbolos de 96 × 96. Cada elemento se importa como Sprite Single con pivote centrado, filtro bilineal, Clamp y sin mipmaps. Los símbolos usan 76 PPU y los demás sprites 100 PPU. Cubiertas y símbolos conservan alfa. La miniatura usa un límite de 256 y compresión de alta calidad en la configuración predeterminada de Unity.
- Se refinaron la escala de las marcas, el marco compartido del HUD y las herramientas, la identificación del cristal en la jerarquía y el horneado de las 72 celdas guardadas. Se volvió a comprobar el origen del pool y las referencias serializadas tras estos ajustes.

## Prueba con perfil aislado

| Ruta | Resultado |
| --- | --- |
| Settings y New Game | Frozen aparece en ambos selectores. El catálogo expone 0, 1, 2 y 3 en ese orden. La tarjeta usa el sprite de 128 × 256. |
| Presets, Custom y Random | Easy 9 × 9/10, Medium 12 × 12/25, Hard 16 × 16/55 y Custom 7 × 11/16 iniciaron con ID 3 y aceptaron la primera jugada. Medium entró por Random con una semilla que selecciona Frozen. |
| Pausa, salida y Continue | La pausa bloqueó la interacción. Al volver al menú, Frozen y sus celdas se descargaron. Continue mostró su miniatura y recuperó el mismo MatchId, la bandera y la duda. |
| Resultados, Play Again e historial | Derrota y victoria mostraron el cristal. Play Again conservó el tema, creó otro MatchId y reutilizó exactamente las 256 celdas. El historial confirmado guardó los dos resultados con ID 3 y la pantalla mostró ambas filas. Volver al menú descargó Frozen. |

La [guía de producción](../../Assets/GeneratedThemes/README.md#revisar-un-tema-antes-de-publicarlo) recoge el flujo reutilizable para los próximos temas. Los guiones y capturas de la sesión local se conservan en `Logs/MIN-59`.
