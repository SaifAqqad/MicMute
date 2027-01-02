/** Copy buttons for code: the docs' code blocks and the download page's commands. Styles are in copy.css. */
let lastMessage = '';
const timers = new WeakMap<HTMLElement, number>();

/** A button that copies what `code` shows, which needs an id. */
export function copyButton(code: HTMLElement, label: string): HTMLElement {
  const wrap = document.createElement('span');
  wrap.className = 'copy';
  wrap.innerHTML = `<button type="button" class="copy-button" command="--copy" commandfor="${code.id}" aria-label="${label}"><svg viewBox="0 0 24 24" aria-hidden="true"><path class="i-copy" d="M19,21H8V7H19M19,5H8A2,2 0 0,0 6,7V21A2,2 0 0,0 8,23H19A2,2 0 0,0 21,21V7A2,2 0 0,0 19,5M16,1H4A2,2 0 0,0 2,3V17H4V3H16V1Z"/><path class="i-check" d="M21,7L9,19L3.5,13.5L4.91,12.09L9,16.17L19.59,5.59L21,7Z"/></svg></button><span class="tip" role="status"></span>`;
  return wrap;
}

async function copy(button: HTMLElement, target: HTMLElement) {
  const text = target.innerText.trim();
  let ok = true;
  try {
    await navigator.clipboard.writeText(text);
  } catch {
    ok = false;
  }
  const tip = button.nextElementSibling as HTMLElement;
  window.clearTimeout(timers.get(button));
  button.removeAttribute('data-copied');
  button.removeAttribute('data-failed');
  let message = ok ? 'Copied' : 'Copy failed';
  if (message === lastMessage) {
    message += ' ';
  }
  lastMessage = message;
  tip.textContent = '';
  button.setAttribute(ok ? 'data-copied' : 'data-failed', '');
  requestAnimationFrame(() => (tip.textContent = message));
  timers.set(
    button,
    window.setTimeout(() => {
      button.removeAttribute('data-copied');
      button.removeAttribute('data-failed');
      tip.textContent = '';
    }, 2000),
  );
}

if ('CommandEvent' in window) {
  document.addEventListener(
    'command',
    (event) => {
      const e = event as Event & { command: string; source: HTMLElement };
      if (e.command === '--copy') {
        copy(e.source, e.target as HTMLElement);
      }
    },
    true,
  );
} else {
  document.addEventListener('click', (event) => {
    if (event.defaultPrevented) {
      return;
    }
    const button = (event.target as HTMLElement).closest<HTMLButtonElement>('button[command="--copy"]');
    const target = button && document.getElementById(button.getAttribute('commandfor') ?? '');
    if (button && target) {
      copy(button, target);
    }
  });
}
