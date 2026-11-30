# MIN-45 · Regresión técnica final y Release Windows x64

Se retomó la aceptación sobre `64533c604ebb68c2d64066d515b43e4f8dd54f7e`, en `scrum/technical-stabilization-regression`, con Unity 6000.3.5f2, Windows 10.0.22621, Mono y URP 17.3.0 con Renderer2D. El código de la corrida final incluye MIN-46 y se mantuvo fijo durante las suites y la preparación de las Release.

## Evidencia anterior y correcciones

- MIN-41 reprodujo rechazos de publicación `0x80070497` en el historial y el checkpoint. El fallo histórico del fixture Forest sigue sin atribución. [Informe MIN-41](MIN-41-investigacion-escrituras.md)
- MIN-42 reprodujo el rechazo en el reemplazo de preferencias durante Reset. Las reproducciones de MIN-41 y MIN-42 comparten el HRESULT observado. El proceso o filtro asociado sigue indeterminado. [Informe MIN-42](MIN-42-investigacion-preferencias.md)
- MIN-43 reprodujo en D3D11 y D3D12 el aviso de cierre de `ComputeBuffer` y lo aisló al fallback estático de 2D Animation 13.0.2. La sonda diagnóstica usó reflexión y quedó fuera de producción. [Informe MIN-43](MIN-43-investigacion-computebuffer.md)
- MIN-44 aplicó un segundo intento acotado ante errores de compartición con revalidación de base y temporal, preservó los almacenes independientes y endureció el ciclo de vida de las pruebas de escena. [Informe MIN-44](MIN-44-estabilizacion.md)
- MIN-45 conservó los tres XML originales sobre `85eca6f` (177/177, 177/177 y 176/177), el fixture fallido y los diagnósticos en `Logs/MIN-45/`. En la tercera suite, el checkpoint Forest ya estaba en 6×8 y el documento de preferencias seguía en 6×7. Una corrida posterior pasó tras recuperarse de `0x80070497`. La fase y el HRESULT del rechazo histórico siguen sin conocerse.
- MIN-46 corrigió la confirmación prematura de una segunda solicitud Custom idéntica después de un rechazo. El bloqueo controlado reproduce el falso éxito de la segunda solicitud en el código anterior. Tras la corrección, dos solicitudes bajo el bloqueo se rechazan y conservan el archivo confirmado. Una solicitud posterior al cierre del handle guarda 6×8. El fallo original de MIN-45 sigue sin atribución. [Informe MIN-46](MIN-46-guardado-custom-windows.md)

## Cobertura de la suite del commit

El proyecto tiene una asamblea de tests de Editor. Las pruebas de escena en esa asamblea entran en Play Mode, atraviesan las escenas guardadas y salen en su teardown con las raíces aún aisladas. No hay una asamblea PlayMode separada.

| Área | Casos que la cubren |
| --- | --- |
| Reglas, semilla, primer reveal, expansión, marcas, reloj e identidad | `BoardTests`, `GameControllerTerminalTests`, `SavedMatchStateTests`, `SessionLifecycleTests` |
| Menú, New Game, Continue, Play Again, resultado, Statistics y Credits | `MainMenuViewTests`, `SessionLifecycleTests` |
| Fácil, Medio, Difícil, Custom, Beach, Forest, Space y catálogo extensible | `SessionLifecycleTests.BuildMenuRoutesPresetAndCustomGamesWithoutStaleState`, `ThemeCatalogTests` |
| Invitado, récords, deduplicación, checkpoint, descanso/abandono y recuperación | `GuestProfileSessionTests`, `MatchStatisticsTests`, `SessionLifecycleTests`, `AtomicFileReplacementTests` |
| Settings, defaults, reset, preferencias independientes y asociación offline | `PlayerPreferencesTests`, `SettingsViewTests`, `NewMatchDefaultsTests`, `AccountViewTests`, `AccountSessionTests` |
| Estilos de celdas, pool, audio, pulso, silencio en restore y recursos opcionales | `CellStyleTests`, `SceneFeedbackTests`, `SessionLifecycleTests` |

El catálogo de producción contiene tres temas. El fixture de catálogo prueba un ID adicional, paginación, cambios de orden y disponibilidad sin alterar el ID guardado. El proveedor de cuentas simulado solo se utiliza en tests.



## Corridas finales

| Artefacto | PID | Tiempo real | Resultado | Omitidas | Salida |
| --- | ---: | ---: | ---: | ---: | ---: |
| `full-1.xml` | 35768 | 197,802 s | 178/178 | 0 | 0 |
| `full-2.xml` | 99808 | 196,523 s | 178/178 | 0 | 0 |
| `full-3.xml` | 48060 | 198,585 s | 178/178 | 0 | 0 |
| `order-4101.xml` | 97936 | 28,044 s | 77/77 | 0 | 0 |
| `order-4202.xml` | 99052 | 28,258 s | 77/77 | 0 | 0 |

Las tres suites se ejecutaron en procesos independientes y mantuvieron 32 configuraciones aisladas de escena por corrida. En las tres pasaron el recorrido Custom original y la regresión con bloqueo. La matriz usa la asamblea EditMode y sus pruebas de escena ejecutan Play Mode en Unity. Las variaciones 4101 y 4202 reordenaron las pruebas de almacenamiento. Son adicionales a las suites completas. Se conservaron los XML, logs, resúmenes UTC, SHA y huellas en `Logs/MIN-45-final/`.

## Release Windows x64

Unity generó `Builds/MIN-45-final/Release/Minesweeper.exe` y `Builds/MIN-45-final/IsolatedRelease/Minesweeper.exe` con cuatro escenas, `BuildOptions.None`, cero errores y cero advertencias según BuildReport. El ejecutable, UnityPlayer y las dos asambleas del juego coinciden por SHA-256 entre variantes. El SHA-256 de `Assembly-CSharp.dll` es `E759AE95EA04D3A7E059A8C8A2BA30EBC57913878CB824F22D45C391C2A6F9E0`. La auditoría de asambleas e inicializadores no encontró código de pruebas, proveedores simulados ni la herramienta de build. Las variantes tienen distinto GUID de build e identidad del producto. Solo se abrió la variante aislada. El control de QA operó desde fuera del Player.

| Proceso D3D11 | Verificación |
| --- | --- |
| Nuevo, PID 99712 | Invitado nuevo. Guardó música en 40 %. Abrió Beach / Easy, utilizó bandera y duda, hizo la primera revelación protegida y confirmó el checkpoint al cerrar. |
| Reapertura, PID 73492 | Recuperó el mismo invitado, música, tablero y marcas. Registró una derrota y, tras Play Again, una victoria. Statistics mostró 2 inicios, 1 victoria, 1 derrota y 50 %. Cambió los defaults a Forest / Medium, reinició con una identidad nueva, guardó una bandera, regresó al menú y cerró. |
| Verificación en frío, PID 100524 | Continue mostró Forest / Medium. Se revisaron Account offline y Credits. Conservó el mismo invitado y tablero, una bandera, música al 40 % y totales de 3 inicios, 1 victoria, 1 derrota y 0 abandonos. |

Los tres procesos cerraron con código 0. La evidencia incluye `player-runner.log`, `player-smoke.json`, los tres logs del Player, `release-binary-audit.json` y capturas en `Logs/MIN-45-final/`. Se revisaron visualmente Statistics, Account offline y Continue restaurado.

**Errores.** Ninguna de las cinco corridas finales registró pruebas fallidas. El Editor registró el aviso de token de licencia durante el inicio y completó las corridas y las builds. Los tres Player no registraron errores ni excepciones del juego.

**Advertencias.** Cada Player registró una vez en el cierre el aviso de `ComputeBuffer` atribuido a 2D Animation en MIN-43. Las pruebas de error inducido conservaron sus avisos previstos. Pillow registró una advertencia de API obsoleta en el controlador externo.

El inventario, SHA-256 y mtime de los archivos de producción y el digest de PlayerPrefs del Player coincidieron entre el inicio de la primera suite y el cierre del último Player. Los metadatos del Editor se registraron aparte. El almacenamiento de prueba quedó bajo una identidad de compañía y producto distinta antes del arranque. No se hizo QA físico en móvil ni se activó autenticación real.

## Límites del resultado

Se completó la serie exigida de tres suites consecutivas y la verificación de la Release Windows x64. El rechazo Custom original y el fallo histórico del fixture Forest siguen sin causa atribuida, y el aviso de cierre de 2D Animation sigue presente. La serie pasada acredita esas corridas y no permite concluir que desapareció el fallo intermitente. El cambio de código y su regresión están juntos en el commit `64533c6` para poder revertirlos como unidad si se requiere.
