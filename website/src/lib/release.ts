/**
 * The latest release, read from GitHub when the site is built. Links built from it go through
 * `releases/latest`, so they keep working until the deploy workflow rebuilds the site after the next
 * release. The download page also asks GitHub again in the visitor's browser (see `parseRelease`).
 * Without network access at build time the links fall back to the latest release's page.
 */
export interface Release {
  tag: string;
  version: string;
  date: string | null;
  url: string;
  files: Record<string, string>;
}

const Repo = 'SaifAqqad/MicMute';
export const RepoUrl = `https://github.com/${Repo}`;
export const ReleasesUrl = `${RepoUrl}/releases`;
export const LatestReleaseUrl = `${ReleasesUrl}/latest`;
/** Downloads the Microsoft Store's own installer for MicMute, as Microsoft's badge does. */
export const StoreInstallUrl = 'https://get.microsoft.com/installer/download/9n4qrr052kgz?referrer=appbadge';
export const LatestReleaseApi = `https://api.github.com/repos/${Repo}/releases/latest`;

/** The fields of GitHub's release JSON this site reads. */
interface ApiRelease {
  tag_name: string;
  draft: boolean;
  published_at: string | null;
  html_url: string;
  assets: Array<{ name: string; browser_download_url: string }>;
}

/**
 * Reads GitHub's answer for the latest release. `links` picks where file links go: `latest` builds
 * `releases/latest/download/<file>` links (for the built site, which may outlive the release), and
 * `direct` uses each file's own URL (for an answer fetched just now).
 */
export function parseRelease(json: unknown, links: 'latest' | 'direct'): Release | undefined {
  const release = json as ApiRelease;
  if (!release?.tag_name || release.draft || !release.assets?.length) {
    return undefined;
  }
  const href = (asset: ApiRelease['assets'][number]) =>
    links === 'latest' ? `${LatestReleaseUrl}/download/${encodeURIComponent(asset.name)}` : asset.browser_download_url;
  return {
    tag: release.tag_name,
    version: release.tag_name.replace(/^v/, ''),
    date: release.published_at,
    url: links === 'latest' ? LatestReleaseUrl : release.html_url,
    files: Object.fromEntries(release.assets.map((a) => [a.name, href(a)])),
  };
}

/** A release date as the download page shows it, e.g. "14 December 2026". */
export function formatDate(date: string): string {
  return new Date(date).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' });
}

let cached: Promise<Release> | undefined;

export function getRelease(): Promise<Release> {
  cached ??= load();
  return cached;
}

async function load(): Promise<Release> {
  const fallback: Release = { tag: '', version: '', date: null, url: LatestReleaseUrl, files: {} };
  try {
    const headers: Record<string, string> = { Accept: 'application/vnd.github+json', 'User-Agent': 'micmute-website-build' };
    if (process.env.GITHUB_TOKEN) {
      headers.Authorization = `Bearer ${process.env.GITHUB_TOKEN}`;
    }
    const response = await fetch(LatestReleaseApi, { headers });
    if (!response.ok) {
      console.warn(`[release] GitHub answered ${response.status}; using the latest release's page for downloads`);
      return fallback;
    }
    return parseRelease(await response.json(), 'latest') ?? fallback;
  } catch (error) {
    console.warn(`[release] ${(error as Error).message}; using the latest release's page for downloads`);
    return fallback;
  }
}

export interface Download {
  id: string;
  os: 'windows' | 'macos' | 'linux' | 'gnome';
  label: string;
  note: string;
  file?: string;
  href: string;
  size?: string;
}

/** Picks each download by the file-name pattern the release workflow uses. */
export function downloads(release: Release): Download[] {
  const names = Object.keys(release.files);
  const find = (test: (name: string) => boolean) => names.find(test);
  const entry = (id: string, os: Download['os'], label: string, note: string, file: string | undefined): Download => ({
    id,
    os,
    label,
    note,
    file,
    href: file ? release.files[file] : release.url,
  });
  return [
    entry('win-setup', 'windows', 'Installer', 'Updates automatically', find((n) => n.endsWith('-win-Setup.exe'))),
    entry('win-zip', 'windows', 'Portable zip', 'Notifies you when there’s a new version', find((n) => /^micmute-.*-win-x64\.zip$/.test(n))),
    entry('mac', 'macos', 'Universal app', 'Intel and Apple silicon', find((n) => /^micmute-.*-osx-universal\.zip$/.test(n))),
    entry('appimage', 'linux', 'AppImage', 'Updates automatically', find((n) => n.endsWith('.AppImage'))),
    entry('deb', 'linux', '.deb', 'Debian, Ubuntu, Mint, Pop!_OS', find((n) => n.endsWith('_amd64.deb'))),
    entry('rpm', 'linux', '.rpm', 'Fedora, openSUSE, RHEL', find((n) => n.endsWith('.x86_64.rpm'))),
    entry('tar', 'linux', 'tar.gz', 'Any distribution', find((n) => /^micmute-.*-linux-x64\.tar\.gz$/.test(n))),
    entry('gnome', 'gnome', 'GNOME Shell extension', 'For GNOME on Wayland', find((n) => n.endsWith('.shell-extension.zip'))),
  ];
}
