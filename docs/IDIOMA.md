# Radio en español (fork DCS-ATC-Overhaul)

El motor de DCS Theatre Control sigue funcionando en inglés. El fork traduce solo en los dos bordes:

- **Lo que dice el piloto** pasa por `lang/es/entrada.jsonc`: cada frase en inglés que entiende el motor tiene su lista de formas de decirla en español («solicito rodaje», «pido rodaje» → `request taxi`). Lo que digas en inglés se sigue entendiendo.
- **Lo que dicen los controladores** pasa por `lang/es/salida.jsonc` antes del texto en pantalla y de la voz. Lo que todavía no tenga regla se dice en inglés.

## Activarlo

En `config.jsonc`:

```jsonc
"RadioLanguage": "es",   // "en" (por defecto) = igual que el original
```

## Cambiar o ampliar las tablas

Las tablas van dentro del programa. Para usar las tuyas, copia `lang\es\entrada.jsonc` o `salida.jsonc` a una carpeta `lang\es\` junto a `DcsTheatreControl.exe` y edítala: tu copia sustituye a la de dentro.

- `salida.jsonc` va por pasadas, en orden: `numeros` (zero → cero, niner → nueve), `frases` y `retoques`. Dentro de una pasada se prueban primero las reglas más largas, y lo ya traducido no se vuelve a tocar. Las claves son expresiones regulares; `$1`, `$2` recogen grupos.
- Con `RadioLanguage` en `es`, las frases que salen con palabras en inglés se apuntan una vez en `idioma-sin-traducir.txt`, junto al programa. Es la lista de lo que falta por traducir.

## Estado

- Fase 1 (hecha): salida de Torre, Rodadura y la parte más común de Aproximación.
- Fase 2: entrada de Torre y Rodadura, Whisper multilingüe y voces Piper `es_ES`.
- Más adelante: autorizaciones IFR, Centro, ATIS; AWACS, cisternas y JTAC con la brevedad OTAN en inglés.
