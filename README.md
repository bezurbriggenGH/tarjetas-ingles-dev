# Tarjetas Inglés / Dev

Dos tarjetas semitransparentes pegadas al escritorio (las demás ventanas las tapan) que rotan contenido de inglés y de desarrollo cada 60 segundos.

## Uso

- **Arrastrar** una tarjeta: la movés y la posición queda guardada.
- **Doble clic** en una tarjeta: pasa a la siguiente.
- **Clic derecho** en una tarjeta: muestra la respuesta sin esperar.
- **Ícono en la bandeja** (junto al reloj): siguiente tarjeta, pausar, bloquear posición, abrir la carpeta de tarjetas, recargar, editar la configuración, iniciar con Windows y salir.

La respuesta aparece 8 segundos después del término, para que primero intentes recordarla. Se cambia con `revealSeconds` en `config.ini` (0 = mostrarla de entrada).

## Agregar tarjetas

Cualquier archivo `.txt` dentro de `tarjetas/ingles/` o `tarjetas/dev/`, con una tarjeta por línea:

```
FRENTE | RESPUESTA | EJEMPLO O DETALLE (opcional)
```

Las líneas que empiezan con `#` se ignoran. Después de editar: bandeja > *Recargar tarjetas*.

## Compilar

```powershell
.\build.ps1
```

Usa el compilador de C# que viene con Windows (.NET Framework 4.x), así que no hace falta instalar nada.
