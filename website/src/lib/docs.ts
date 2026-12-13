import { getCollection, type CollectionEntry } from 'astro:content';

export const Groups = ['Get started', 'Features', 'Reference'] as const;

export async function sortedDocs(): Promise<CollectionEntry<'docs'>[]> {
  const docs = await getCollection('docs');
  return docs.sort((a, b) => Groups.indexOf(a.data.group) - Groups.indexOf(b.data.group) || a.data.order - b.data.order);
}

export const docHref = (id: string) => `/docs/${id}/`;
