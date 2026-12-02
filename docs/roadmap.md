# Buscaminas · Roadmap

Estado de la candidata de nueve temas al 1 de diciembre de 2026, revisión `a5cb705`. Este archivo continúa en Git el roadmap externo del 30 de noviembre, que documenta el desarrollo hasta MIN-27.

| Entregas | Estado en esta revisión |
| --- | --- |
| MIN-19–27 | Correcciones de auditoría, modelo versionado y guardado de una partida pendiente por perfil. Continue recupera el último checkpoint confirmado. Reemplazar la partida desde el menú requiere confirmación. [Verificación de historial y persistencia](reports/MIN-51-verificacion-historial-release.md) |
| MIN-28–31 | Preferencias locales, audio y vibración configurable. La respuesta del motor de vibración requiere evidencia física. [Verificación offline](agents/checks.md#verificación-de-ajustes-offline-min-28-a-min-31) |
| MIN-36–40 | Arquitectura de catálogo, destinos por escena, IDs persistentes y ensayo de extensión con Aurora. [Arquitectura visual](agents/visual-theme-architecture.md) |
| MIN-41–46 | Estabilización de escritura y reapertura, regresión Windows y guardado Custom. [Regresión Windows](reports/MIN-45-regresion-final-windows.md) · [Custom](reports/MIN-46-guardado-custom-windows.md) |
| MIN-47–52 | Historial local, récords por configuración y estadísticas. El journal versionado usa `guest.json` como frontera de confirmación. [Verificación](reports/MIN-51-verificacion-historial-release.md) · [Mediciones](reports/MIN-52-checkpoints-unity-windows.md) |
| MIN-53–61, MIN-63 y MIN-64 | Dirección, línea base, kit de interfaz, pausa, selección, paneles secundarios y nueve temas. [Dirección y línea base](reports/MIN-53-direccion-visual-y-linea-base.md) · [Guía de temas](../Assets/GeneratedThemes/README.md) |
| MIN-70–71 | Pruebas adaptadas al catálogo de nueve temas y corrección del reemplazo atómico del perfil en Windows. |
| MIN-74 | Corrección del fallo de almacenamiento en la suite completa, con 89/89 pruebas de persistencia y 195/195 en EditMode. |
| MIN-62 | Matriz visual completa, verificación integrada y build Windows x64. El informe documenta la cobertura móvil simulada y las limitaciones de Android y dispositivo físico. [Informe de release](reports/MIN-62-verificacion-release.md) |

## Pendientes de publicación

- Completar la exportación Android cuando Unity pueda usar un SDK válido dentro del alcance autorizado. ADB no detectó dispositivos durante la verificación.
- Mantener la validación física de precisión táctil y vibración separada de las pruebas en Unity y Windows. MIN-15 sigue requiriendo evidencia física e integración confirmada del toque sobre números, incluido el bloqueo por UI en Beach, Forest y Space.
- Conservar el perfil invitado offline. La integración de Google y la sincronización quedan sujetas a sus tareas y decisiones de dependencias, configuración y pruebas. [Estudio de viabilidad](agents/google-auth-feasibility.md)
