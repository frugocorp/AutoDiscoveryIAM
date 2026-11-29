import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { JsonLdService, PageSeoService, SeoConfigService } from '@ngx-docs-markdown-kit/parser-md-seo';

/**
 * Ejemplo de ruta 100% del equipo dev, fuera del sistema de contenido -- demuestra que
 * "app.routes.ts" no es 100% generado desde el manifiesto: agregar una ruta como esta (o cualquier
 * feature/bounded-context propio) convive sin tocar nada de "content-parser-md/" ni de las 3
 * barras, que solo conocen secciones REALES del manifiesto (ver nav-bar-primary.ts). Vive en
 * "src/app/shared/" (lienzo limpio), nunca dentro de "content-parser-md/", que es zona de la
 * libreria/CLI.
 *
 * SEO: es una pagina tecnica, no contenido -- se prerenderiza (app.routes.server.ts) y queda fuera
 * del sitemap, pero un crawler igual puede llegar a ella. Por eso pide "noindex, nofollow" de forma
 * explicita (sale en el HTML prerenderizado) en vez de heredar el robots del sitio. NO se bloquea en
 * robots.txt a proposito: un "Disallow" impide que el crawler lea la pagina, y entonces nunca ve el
 * "noindex" -- la URL podria seguir indexada por enlaces externos.
 */
@Component({
  selector: 'app-status-page',
  templateUrl: './status-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StatusPage {
  private readonly pageSeo = inject(PageSeoService);
  private readonly jsonLd = inject(JsonLdService);
  private readonly seoConfig = inject(SeoConfigService).config;

  constructor() {
    this.pageSeo.apply({
      title: 'Estado',
      description: 'Página técnica de estado del sitio.',
      robots: 'noindex, nofollow',
      siteUrl: this.seoConfig().siteUrl,
      slug: 'status',
    });
    // Sin canonicalUrl, JsonLdService quita el <script> JSON-LD (si una pagina anterior lo dejo, en
    // una navegacion del lado del cliente) -- una pagina noindex no debe declarar un WebPage.
    this.jsonLd.apply({ title: 'Estado', breadcrumb: [] });
  }
}
