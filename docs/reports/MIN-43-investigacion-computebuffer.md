# MIN-43 · Aviso de ComputeBuffer al cerrar Windows

## Evidencia histórica

El mensaje completo de Unity en los cierres de escritura y reapertura fue `GarbageCollector disposing of ComputeBuffer. Please use ComputeBuffer.Release() or .Dispose() to manually release the buffer.`

| Tarea | Logs recuperados | API observada |
| --- | --- | --- |
| MIN-31 | `Logs/NewMatchDefaults/Windows/write.log:95` y `reopen.log:119`. Ambas pruebas de Settings registraron PASS. | Direct3D 12, feature level 12.2 |
| MIN-34 | `Logs/MIN-34/ReleaseQA/write.log:837` y `reopen.log:829`. También aparece en `Verified` y en el primer `write.log` de MIN-34. | Direct3D 11, feature level 11.1 en ReleaseQA |
| MIN-40 | `Logs/MIN-40/Windows/write.log:246` y `reopen.log:234`. Ambos recorridos Windows emitieron su marcador PASS. | Direct3D 11 forzado, feature level 11.1 |

Los mensajes históricos aparecen durante el apagado de Unity y sin pila de asignación. El proyecto está fijado a Unity 6000.3.5f2, URP/Core 17.3.0 y 2D Animation 13.0.2. Todos los niveles de calidad seleccionan `UniversalRP.asset`, que usa `Renderer2D.asset`. El renderer no tiene features personalizadas serializadas.

## Ruta y propietarios candidatos

Se buscaron asignaciones, liberaciones y materiales en los scripts de juego, temas, escenas, prefabs, shaders y paquetes instalados. Las rutas de presentación del proyecto usan materiales compartidos y `MaterialPropertyBlock`. El `RenderTexture` de capturas es de un fixture de Editor y se devuelve en su `finally`. La revisión no encontró un constructor de `ComputeBuffer` ni `GraphicsBuffer` en el código del proyecto ni una ruta de partículas, shader de cómputo o pool propio que produzca ese objeto. En URP, `ShaderData.cs` tiene asignación y disposal de buffers para rutas de iluminación y no fue necesaria ninguna intervención allí.

En 2D Animation, `GpuDeformationSystem.CreateFallbackBuffer` tiene `RuntimeInitializeOnLoadMethod(AfterSceneLoad)` y crea el `s_FallbackBuffer` estático sin exigir una instancia de `DeformationManager`. El manifiesto de métodos de inicialización del Player MIN-40 contiene esa entrada. En la ruta normal del paquete, `DeformationManager.OnDisable` llama al cleanup de sus sistemas y el cleanup GPU llama a `ClearFallbackBuffer`, que libera y limpia el campo. Si no se crea el manager, esa ruta de cierre no tiene una instancia que la dispare.

## Experimento de atribución

Se compiló una sola build de diagnóstico en Windows x64 con las cuatro escenas y los assets y versiones del checkout. El identificador de producto y compañía del Player se aisló antes de compilar. En cada corrida el probe esperó el primer frame completo de MainScene, comprobó la identidad aislada y reportó la API, pipeline y el campo concreto por reflexión. Finalizó con `Application.Quit` y el launcher verificó la salida de cada proceso mediante un límite observable.

Se activó `NativeLeakDetectionMode.EnabledWithStackTrace` en `SubsystemRegistration` y stack completo para warnings. Las dos corridas control capturaron frames nativos y Mono durante el cierre, incluido `ComputeBuffer.Dispose(bool)` y `ComputeBuffer.Finalize()`. La pila termina en el finalizador y no contiene el constructor original. En la variante experimental, se llamó solo al `ClearFallbackBuffer` del paquete después del primer frame y se comprobó que el campo quedó nulo y el handle anterior inválido. La opción de stack y la emisión de warnings siguieron activadas en ambas variantes. [API de diagnóstico de Unity](https://docs.unity3d.com/ja/6000.0/ScriptReference/Unity.Collections.NativeLeakDetectionMode.html)

| API | Control | Liberación explícita del buffer del paquete |
| --- | --- | --- |
| D3D11 | Manager 0, fallback válido, count/stride 64/64. Salida 0, un aviso. | Manager 0 antes de liberar, cleanup confirmado. Salida 0, cero avisos. |
| D3D12 | Manager 0, fallback válido, count/stride 64/64. Salida 0, un aviso. | Manager 0 antes de liberar, cleanup confirmado. Salida 0, cero avisos. |

Los cuatro casos registraron `MIN43_PROBE_PASS` y el pipeline activo `UniversalRenderPipelineAsset`. Los logs, la build y las fuentes temporales quedaron en `Logs/MIN-43/` y `Builds/MIN-43/Diagnostic/`. Coincidieron inventario, SHA-256 y mtime de archivos de producción y el digest de PlayerPrefs del juego antes y después. El probe se retiró del checkout y se restauraron las reserializaciones automáticas de build.

## Resultado y entrega

El aviso reproducido corresponde al fallback estático de **2D Animation 13.0.2**. El paquete asigna el recurso en el arranque estático y el cierre desde MainScene no crea el manager que normalmente pasa por cleanup. La intervención exclusiva sobre ese recurso eliminó el aviso en ambas APIs. La identificación es directa para el experimento y compatible con los avisos históricos, que carecen de una intervención equivalente. El experimento no mide crecimiento de memoria tras reinicios ni atribuye otras advertencias de GPU.

La reparación pertenece al ciclo de vida del paquete. El experimento usó un método privado solo para demostrar propiedad y no se incorpora a producción. Una corrección upstream debería liberar el fallback aunque no exista el manager. Para verificarla, repetir controles desde MainScene y los cierres de navegación temática en D3D11/D3D12 con la advertencia habilitada y confirmar el cierre normal, la liberación del handle y la ausencia del aviso. El resultado de MIN-43 no requiere modificar el motor, la pipeline o los paquetes instalados.
