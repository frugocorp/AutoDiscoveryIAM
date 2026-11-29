import { describe, expect, it } from 'vitest';
import { deriveCasings } from './case-variants.js';

describe('deriveCasings', () => {
  it('desde snake_case, deriva las 4 variantes', () => {
    expect(deriveCasings('mi_mejor_proyecto')).toEqual({
      pascal: 'MiMejorProyecto',
      camel: 'miMejorProyecto',
      kebab: 'mi-mejor-proyecto',
      snake: 'mi_mejor_proyecto',
      raw: 'mi_mejor_proyecto',
      upper: 'MI_MEJOR_PROYECTO',
      constant: 'MI_MEJOR_PROYECTO',
    });
  });

  it('raw devuelve el valor tal cual, sin normalizar (nombre exacto de un repo)', () => {
    const variants = deriveCasings('AutoDiscoveryIAM');
    expect(variants.raw).toBe('AutoDiscoveryIAM');
    expect(variants.kebab).toBe('auto-discovery-iam');
  });

  it('upper = el valor tal cual en MAYUSCULAS; constant = MAYUSCULAS con guion bajo', () => {
    const variants = deriveCasings('servidor-a');
    expect(variants.upper).toBe('SERVIDOR-A');
    expect(variants.constant).toBe('SERVIDOR_A');
    expect(deriveCasings('MiSuperApp').constant).toBe('MI_SUPER_APP');
  });

  it('tambien acepta kebab-case sin romperse', () => {
    expect(deriveCasings('mi-mejor-proyecto').pascal).toBe('MiMejorProyecto');
  });

  it('tambien acepta separadores mixtos ("_" y "-" combinados)', () => {
    expect(deriveCasings('tu-line_mia')).toEqual({
      pascal: 'TuLineMia',
      camel: 'tuLineMia',
      kebab: 'tu-line-mia',
      snake: 'tu_line_mia',
      raw: 'tu-line_mia',
      upper: 'TU-LINE_MIA',
      constant: 'TU_LINE_MIA',
    });
  });

  it('tambien acepta PascalCase/camelCase de entrada (separa por limite de mayuscula)', () => {
    expect(deriveCasings('MiMejorProyecto').snake).toBe('mi_mejor_proyecto');
    expect(deriveCasings('miMejorProyecto').kebab).toBe('mi-mejor-proyecto');
  });

  it('una sola palabra funciona igual en las 4 variantes', () => {
    expect(deriveCasings('proyecto')).toEqual({
      pascal: 'Proyecto',
      camel: 'proyecto',
      kebab: 'proyecto',
      snake: 'proyecto',
      raw: 'proyecto',
      upper: 'PROYECTO',
      constant: 'PROYECTO',
    });
  });

  it('espacios/guiones/guiones bajos repetidos o en los extremos no dejan palabras vacias', () => {
    expect(deriveCasings('  mi__proyecto--nuevo  ').snake).toBe('mi_proyecto_nuevo');
  });

  it('string vacio devuelve las 4 variantes vacias', () => {
    expect(deriveCasings('')).toEqual({ pascal: '', camel: '', kebab: '', snake: '', raw: '', upper: '', constant: '' });
  });
});
