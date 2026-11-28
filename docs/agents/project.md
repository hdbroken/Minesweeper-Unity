# Minesweeper

## Goal

Es un buscaminas clasico pero configurable en tamaño y en skins del tablero.

## First milestone

Completa la wiki con todo lo que corresponda del proyecto..

## Acceptance

Es para que vos tengas mejor contexto y mejor uso de cuota.

## Constraints

No

## Estado del proyecto

- [MainScene](../../Assets/Scenes/MainScene.unity) es la única escena habilitada en [EditorBuildSettings](../../ProjectSettings/EditorBuildSettings.asset). Su menú principal inicia la partida mediante `GameManager`.
- Beach, Forest y Space tienen escenas jugables independientes. Para probar un skin, abrir su escena desde Unity. Los temas y sus assets están documentados en la [guía de temas](../../Assets/GeneratedThemes/README.md).
- En las escenas temáticas, el tablero inicial tiene 8 columnas, 9 filas y 10 minas. Cambiar Columns, Rows y Mines en GameSession → GameInitializer. Las dimensiones deben ser positivas y las minas pueden ir de cero a una menos que el total de celdas.
- Las escenas temáticas ofrecen pala para revelar, bandera para marcar minas y duda para colocar interrogaciones. El contador resta las banderas colocadas al total de minas. Las opciones permiten reiniciar o cerrar el panel.
- El [mapa de arquitectura](architecture.md) indica dónde cambiar reglas, entrada y presentación. La [guía de verificación](checks.md) indica cómo reproducir los recorridos y consultar informes previos.
