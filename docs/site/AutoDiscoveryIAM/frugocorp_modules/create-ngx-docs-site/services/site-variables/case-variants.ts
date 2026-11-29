export interface CasingVariants {
  readonly pascal: string;
  readonly camel: string;
  readonly kebab: string;
  readonly snake: string;
  /** El valor TAL CUAL lo escribio el lector, sin normalizar -- para un dato que tiene que ir exacto
   *  (ej. el nombre real de un repo de GitHub, "AutoDiscoveryIAM") en el mismo grupo que sus
   *  variantes derivadas (ej. snake para un nombre de archivo). */
  readonly raw: string;
  /** El valor tal cual, en MAYUSCULAS ("servidor-a" -> "SERVIDOR-A"). */
  readonly upper: string;
  /** MAYUSCULAS con guion bajo ("servidor-a" -> "SERVIDOR_A") -- variables de entorno, secrets,
   *  constantes. */
  readonly constant: string;
}

// Separa por "_"/"-"/espacios Y por un limite de camelCase/PascalCase -- asi el input queda
// robusto aunque el lector no escriba snake_case exacto, sin necesitar validar/rechazar nada.
function wordsFrom(raw: string): string[] {
  return raw
    .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
    .split(/[\s_-]+/)
    .map((word) => word.toLowerCase())
    .filter(Boolean);
}

function capitalize(word: string): string {
  return word.charAt(0).toUpperCase() + word.slice(1);
}

/** Deriva las 4 variantes (+ el valor crudo, `raw`) de casing de CUALQUIER valor de texto -- usada por cualquier variable
 *  `(--CLAVE:casing--)` de site-variables.ts (ver ese archivo), no solo el nombre de proyecto de
 *  antes. No importa con que casing haya escrito el lector el valor real (snake_case, kebab-case,
 *  PascalCase, camelCase) -- siempre derivamos las 4 desde la misma lista de palabras normalizada. */
export function deriveCasings(raw: string): CasingVariants {
  const words = wordsFrom(raw);
  return {
    pascal: words.map(capitalize).join(''),
    camel: words.length > 0 ? words[0] + words.slice(1).map(capitalize).join('') : '',
    kebab: words.join('-'),
    snake: words.join('_'),
    raw,
    upper: raw.toUpperCase(),
    constant: words.join('_').toUpperCase(),
  };
}
