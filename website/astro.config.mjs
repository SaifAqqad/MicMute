// @ts-check
import { defineConfig, fontProviders } from 'astro/config';
import mdx from '@astrojs/mdx';
import sitemap from '@astrojs/sitemap';

export default defineConfig({
  site: 'https://micmute.app',
  trailingSlash: 'ignore',
  integrations: [mdx(), sitemap()],
  // Fonts come from the installed Fontsource packages. Astro inlines their @font-face rules, preloads
  // the Latin files, and adds a fallback face sized to each font's metrics so the swap doesn't move text.
  fonts: [
    {
      provider: fontProviders.npm({ remote: false }),
      name: 'Inter Variable',
      cssVariable: '--font-inter',
      options: { package: '@fontsource-variable/inter', file: 'wght.css' },
      weights: ['100 900'],
      styles: ['normal'],
      subsets: ['latin', 'latin-ext'],
      fallbacks: ['sans-serif'],
    },
    {
      provider: fontProviders.npm({ remote: false }),
      name: 'JetBrains Mono Variable',
      cssVariable: '--font-mono',
      options: { package: '@fontsource-variable/jetbrains-mono', file: 'wght.css' },
      weights: ['100 800'],
      styles: ['normal'],
      subsets: ['latin', 'latin-ext'],
      fallbacks: ['monospace'],
    },
  ],
  build: { format: 'directory' },
  markdown: {
    shikiConfig: {
      themes: { light: 'github-light', dark: 'github-dark-dimmed' },
      defaultColor: false,
      wrap: false,
    },
  },
  devToolbar: { enabled: false },
  // Class-based scoping passes a page's style scope to child components through their class prop.
  scopedStyleStrategy: 'class',
  prefetch: { prefetchAll: true, defaultStrategy: 'hover' },
});
