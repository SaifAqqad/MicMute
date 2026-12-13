import { defineCollection } from 'astro:content';
import { glob } from 'astro/loaders';
import { z } from 'astro/zod';

const docs = defineCollection({
  loader: glob({ pattern: '**/*.{md,mdx}', base: './src/content/docs' }),
  schema: z.object({
    title: z.string(),
    description: z.string(),
    /** Sidebar group and order. */
    group: z.enum(['Get started', 'Features', 'Reference']),
    order: z.number(),
    /** Shorter name for the sidebar, when the title is long. */
    nav: z.string().optional(),
  }),
});

export const collections = { docs };
