/**
 * The latest release, read from GitHub when the site is built, so download links point straight at
 * the files. The deploy workflow rebuilds the site after each release. Without network access the
 * links fall back to the releases page.
 */
export interface Release {
  tag: string;
  version: string;
  date: string | null;
  prerelease: boolean;
  url: string;
  files: Record<string, string>;
}

const Repo = 'SaifAqqad/MicMute';
export const RepoUrl = `https://github.com/${Repo}`;
export const ReleasesUrl = `${RepoUrl}/releases`;

let cached: Promise<Release> | undefined;

export function getRelease(): Promise<Release> {
  cached ??= load();
  return cached;
}

async function load(): Promise<Release> {
  const fallback: Release = { tag: '', version: '', date: null, prerelease: false, url: ReleasesUrl, files: {} };
  try {
    const headers: Record<string, string> = { Accept: 'application/vnd.github+json', 'User-Agent': 'micmute-website-build' };
    if (process.env.GITHUB_TOKEN) {
      headers.Authorization = `Bearer ${process.env.GITHUB_TOKEN}`;
    }
    // /releases (not /releases/latest) so a pre-release still counts while 2.0 is in beta.
    const response = await fetch(`https://api.github.com/repos/${Repo}/releases?per_page=5`, { headers });
    if (!response.ok) {
      console.warn(`[release] GitHub answered ${response.status}; using the releases page for downloads`);
      return fallback;
    }
    const releases = (await response.json()) as Array<{
      tag_name: string;
      draft: boolean;
      prerelease: boolean;
      published_at: string | null;
      html_url: string;
      assets: Array<{ name: string; browser_download_url: string }>;
    }>;
    const latest = releases.find((r) => !r.draft && r.assets.length > 0);
    if (!latest) {
      return fallback;
    }
    return {
      tag: latest.tag_name,
      version: latest.tag_name.replace(/^v/, ''),
      date: latest.published_at,
      prerelease: latest.prerelease,
      url: latest.html_url,
      files: Object.fromEntries(latest.assets.map((a) => [a.name, a.browser_download_url])),
    };
  } catch (error) {
    console.warn(`[release] ${(error as Error).message}; using the releases page for downloads`);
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
    entry('mac', 'macos', 'Universal app', 'Intel and Apple silicon, macOS 13 or later', find((n) => /^micmute-.*-osx-universal\.zip$/.test(n))),
    entry('appimage', 'linux', 'AppImage', 'Updates automatically', find((n) => n.endsWith('.AppImage'))),
    entry('deb', 'linux', '.deb', 'Debian, Ubuntu, Mint, Pop!_OS', find((n) => n.endsWith('_amd64.deb'))),
    entry('rpm', 'linux', '.rpm', 'Fedora, openSUSE, RHEL', find((n) => n.endsWith('.x86_64.rpm'))),
    entry('tar', 'linux', 'tar.gz', 'Any distribution', find((n) => /^micmute-.*-linux-x64\.tar\.gz$/.test(n))),
    entry('gnome', 'gnome', 'GNOME Shell extension', 'Optional, for GNOME on Wayland', find((n) => n.endsWith('.shell-extension.zip'))),
  ];
}
