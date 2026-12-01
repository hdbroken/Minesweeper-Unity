# MIN-50 · History y Personal Records en Statistics

Statistics conserva su ruta, el botón Back y los totales oficiales. La pantalla guardada ofrece Totals, Match History y Personal Records. Los filtros de dificultad y resultado se combinan en History. Records permite recorrer las configuraciones exactas por filas, columnas y minas. El orden de la consulta se mantiene al paginar y el rango continúa en las páginas sucesivas.

MainScene guarda los controles, las referencias TMP y cuatro instancias vinculadas de `StatisticsResultRow.prefab`. La vista reutiliza esos cuatro espacios y consulta el snapshot que ya presenta Statistics. Los botones de comparación con el perfil guardado y de recuperación se mantienen disponibles cuando corresponde. Las filas en memoria se marcan como Temporary y desaparecen al elegir el perfil guardado. Los paneles vacíos no muestran controles de paginación.

## Verificación

Unity 6000.3.5f2 abrió MainScene y el prefab guardado. La prueba de Editor comprobó las cuatro referencias, su origen y la fuente y el material TMP. En Play Mode se recorrieron dos páginas, filtros combinados con resultado vacío, dos configuraciones, ranking, una escritura interrumpida, comparación con el perfil guardado, Totals y Back.

Se inspeccionaron capturas de 390 × 844, 320 × 568 y 960 × 600 para historial vacío, historial paginado, historial temporal, récords paginados y una configuración sin victorias. Unity comprobó desbordamiento de texto en la ruta. Los renders, resultados, huellas, autoría y error de la primera prueba quedaron en `Logs/MIN-50/`. La primera prueba consultó el origen del prefab durante Play Mode. La verificación del vínculo se trasladó a la escena guardada en modo de previsualización de Editor.

Las siete pruebas de Statistics pasaron en la captura final. La regresión del menú general pasó por separado al restaurar tres literales preexistentes afectados por la codificación de la edición intermedia. El producto aislado preservó el inventario, SHA-256, mtime y ambas huellas PlayerPrefs del producto real.
