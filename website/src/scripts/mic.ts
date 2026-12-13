/**
 * The page's pretend microphone. It follows the app's controller rules
 * (Core/Microphones/MicrophoneController.cs) and gives the same feedback: a sound, the on-screen
 * pop-up and the floating indicator. Nothing here touches a real device.
 */
import { Matcher, mouseCode, type Hotkey, type KeyCode } from './keys';

export type Mode = 'toggle' | 'separate' | 'pushToTalk' | 'pushToMute' | 'auto';
export type HoldAction = 'unmute' | 'mute';
export type SoundStyle = 'match' | 'muteUnmute' | 'pushToTalk';
export type OverlayShow = 'always' | 'muted' | 'live';
export type Source = 'hotkey' | 'click' | 'command' | 'profile';

export interface Settings {
  mode: Mode;
  holdAction: HoldAction;
  releaseDelay: number;
  hotkey: Hotkey | null;
  muteHotkey: Hotkey | null;
  unmuteHotkey: Hotkey | null;
  blockKeys: boolean;
  sounds: boolean;
  volume: number;
  soundStyle: SoundStyle;
  osd: boolean;
  overlay: boolean;
  overlayShow: OverlayShow;
}

export interface ChangeDetail {
  muted: boolean;
  source: Source;
}

const TapThresholdMs = 200;

class Microphone extends EventTarget {
  muted = true;
  profile = 'Default';
  /** True once someone has changed the state; the floating indicator waits for that. */
  touched = false;
  recording = false;
  overlayHidden = false;

  settings: Settings = {
    mode: 'auto',
    holdAction: 'unmute',
    releaseDelay: 100,
    hotkey: { keys: ['Slash'], wildcard: false },
    muteHotkey: null,
    unmuteHotkey: null,
    blockKeys: true,
    sounds: true,
    volume: 0.8,
    soundStyle: 'match',
    osd: true,
    overlay: true,
    overlayShow: 'always',
  };

  private pressedAt = 0;
  private autoHolding = false;
  private pendingRelease: number | undefined;

  get idleMuted() {
    const { mode, holdAction } = this.settings;
    return mode === 'pushToMute' ? false : mode === 'auto' ? holdAction === 'unmute' : true;
  }

  update(patch: Partial<Settings>) {
    const modeChanged = patch.mode !== undefined && patch.mode !== this.settings.mode;
    const holdChanged = patch.holdAction !== undefined && patch.holdAction !== this.settings.holdAction;
    Object.assign(this.settings, patch);
    // Like the app: switching to a push mode puts the microphone in that mode's resting state.
    if ((modeChanged || holdChanged) && this.settings.mode !== 'toggle' && this.settings.mode !== 'separate') {
      this.apply(this.idleMuted, 'profile', false);
    }
    this.dispatchEvent(new CustomEvent('settings'));
    renderOverlay();
  }

  toggle(source: Source = 'click') {
    this.setMuted(!this.muted, source);
  }

  setMuted(muted: boolean, source: Source = 'click', feedback = true) {
    window.clearTimeout(this.pendingRelease);
    this.apply(muted, source, feedback);
  }

  /** Hotkey or "micmute ptt press": the push half of every mode but toggle. */
  press() {
    window.clearTimeout(this.pendingRelease);
    this.pressedAt = performance.now();
    if (this.settings.mode !== 'auto') {
      this.apply(!this.idleMuted, 'hotkey');
      return;
    }
    this.apply(!this.muted, 'hotkey');
    this.autoHolding = this.muted !== this.idleMuted;
  }

  release() {
    if (this.settings.mode === 'auto') {
      if (!this.autoHolding) {
        return;
      }
      this.autoHolding = false;
      if (performance.now() - this.pressedAt < TapThresholdMs) {
        return; // a tap: stays toggled
      }
    }
    window.clearTimeout(this.pendingRelease);
    const back = () => this.apply(this.idleMuted, 'hotkey');
    if (this.settings.releaseDelay > 0) {
      this.pendingRelease = window.setTimeout(back, this.settings.releaseDelay);
    } else {
      back();
    }
  }

  setProfile(name: string) {
    if (name === this.profile) {
      return;
    }
    this.profile = name;
    this.dispatchEvent(new CustomEvent('profile', { detail: name }));
    showOsd(`Profile: ${name}`, 'info');
  }

  private apply(muted: boolean, source: Source, feedback = true) {
    if (muted === this.muted) {
      return;
    }
    this.muted = muted;
    this.touched = true;
    this.dispatchEvent(new CustomEvent<ChangeDetail>('change', { detail: { muted, source } }));
    renderOverlay();
    document.documentElement.dataset.mic = muted ? 'muted' : 'live';
    // No sounds on the page: they'd go off on every press. The sound samples play only when clicked.
    if (feedback) {
      // A demo that draws its own pop-up (the call scene) takes over while it's on screen.
      if (this.settings.osd && !document.querySelector('[data-own-osd][data-in-view]')) {
        showOsd(muted ? 'Microphone Muted' : 'Microphone Online', muted ? 'muted' : 'live');
      }
    }
  }
}

export const mic = new Microphone();

/* Sound */

const audio = new Map<string, HTMLAudioElement>();

export function play(name: string, volume = mic.settings.volume) {
  let element = audio.get(name);
  if (!element) {
    element = new Audio(`/sounds/${name}.mp3`);
    audio.set(name, element);
  }
  element.volume = Math.max(0, Math.min(1, volume));
  element.currentTime = 0;
  element.play().catch(() => {
    // Autoplay rules: the first sound may be refused until the page has been interacted with.
  });
}

/* On-screen pop-up: the app's OsdWindow, shown for 1.1 s */

let osdTimer: number | undefined;

export function showOsd(text: string, accent: 'muted' | 'live' | 'info') {
  const osd = document.getElementById('osd');
  if (!osd) {
    return;
  }
  osd.dataset.accent = accent;
  osd.querySelector('[data-osd-text]')!.textContent = text;
  osd.dataset.open = '';
  window.clearTimeout(osdTimer);
  osdTimer = window.setTimeout(() => delete osd.dataset.open, 1100);
}

/* Floating indicator */

export function renderOverlay() {
  const overlay = document.getElementById('overlay');
  if (!overlay) {
    return;
  }
  const { overlay: enabled, overlayShow } = mic.settings;
  const unlocked = overlay.dataset.unlocked !== undefined;
  const wanted = overlayShow === 'always' || (overlayShow === 'muted') === mic.muted;
  overlay.toggleAttribute('hidden', !(mic.touched && enabled && !mic.overlayHidden && (wanted || unlocked)));
  overlay.dataset.state = mic.muted ? 'muted' : 'live';
  overlay.setAttribute('aria-label', mic.muted ? 'Microphone muted' : 'Microphone live');
}

/* Global hotkeys: the hotkey you record in the demo works anywhere on the page */

const matcher = new Matcher();

function hotkeys(): Map<string, Hotkey | null> {
  const { mode, hotkey, muteHotkey, unmuteHotkey } = mic.settings;
  return mode === 'separate'
    ? new Map([
        ['mute', muteHotkey],
        ['unmute', unmuteHotkey],
      ])
    : new Map([['main', hotkey]]);
}

function isTyping(target: EventTarget | null) {
  const element = target as HTMLElement | null;
  return !!element?.closest?.('input:not([type="checkbox"]):not([type="radio"]):not([type="range"]), textarea, [contenteditable=""], [contenteditable="true"]');
}

function onDown(code: KeyCode, event: Event) {
  if (mic.recording) {
    return;
  }
  const fired = matcher.down(code, hotkeys());
  if (fired.length > 0 && mic.settings.blockKeys) {
    event.preventDefault();
  }
  for (const id of fired) {
    const { mode } = mic.settings;
    if (id === 'mute') {
      mic.setMuted(true, 'hotkey');
    } else if (id === 'unmute') {
      mic.setMuted(false, 'hotkey');
    } else if (mode === 'toggle') {
      mic.toggle('hotkey');
    } else {
      mic.press();
    }
  }
}

function onUp(code: KeyCode) {
  const released = matcher.up(code, hotkeys());
  if (released.includes('main') && mic.settings.mode !== 'toggle') {
    mic.release();
  }
}

function overlayShortcuts(event: KeyboardEvent) {
  if (!(event.ctrlKey && event.altKey) || event.repeat) {
    return false;
  }
  const overlay = document.getElementById('overlay');
  if (event.code === 'F9') {
    mic.overlayHidden = !mic.overlayHidden;
  } else if (event.code === 'F10' && overlay) {
    overlay.toggleAttribute('data-unlocked');
  } else {
    return false;
  }
  event.preventDefault();
  renderOverlay();
  return true;
}

let started = false;

export function startHotkeys() {
  if (started) {
    return;
  }
  started = true;
  window.addEventListener('keydown', (event) => {
    if (event.repeat || isTyping(event.target) || overlayShortcuts(event)) {
      return;
    }
    onDown(event.code, event);
  });
  window.addEventListener('keyup', (event) => onUp(event.code));
  window.addEventListener('pointerdown', (event) => {
    const code = mouseCode(event.button);
    if (code) {
      onDown(code, event);
    }
  });
  window.addEventListener('pointerup', (event) => {
    const code = mouseCode(event.button);
    if (code) {
      onUp(code);
    }
  });
  window.addEventListener('blur', () => {
    if (matcher.reset().includes('main') && mic.settings.mode !== 'toggle') {
      mic.release();
    }
  });
  // Side mouse buttons also mean back/forward: keep them for the hotkey when one is set to them.
  window.addEventListener('mouseup', (event) => {
    const code = mouseCode(event.button);
    const all = [...hotkeys().values()].flatMap((h) => h?.keys ?? []);
    if (code && (mic.recording || all.includes(code))) {
      event.preventDefault();
    }
  });
  setupOverlayDrag();
  document.documentElement.dataset.mic = mic.muted ? 'muted' : 'live';
}

function setupOverlayDrag() {
  const overlay = document.getElementById('overlay');
  if (!overlay) {
    return;
  }
  overlay.addEventListener('pointerdown', (event) => {
    if (overlay.dataset.unlocked === undefined || event.button !== 0) {
      return;
    }
    const rect = overlay.getBoundingClientRect();
    const dx = event.clientX - rect.left;
    const dy = event.clientY - rect.top;
    overlay.setPointerCapture(event.pointerId);
    const move = (e: PointerEvent) => {
      const x = Math.max(4, Math.min(window.innerWidth - rect.width - 4, e.clientX - dx));
      const y = Math.max(4, Math.min(window.innerHeight - rect.height - 4, e.clientY - dy));
      overlay.style.insetInlineStart = `${x}px`;
      overlay.style.insetBlockStart = `${y}px`;
      overlay.style.insetInlineEnd = 'auto';
    };
    const up = () => {
      overlay.removeEventListener('pointermove', move);
      overlay.removeEventListener('pointerup', up);
    };
    overlay.addEventListener('pointermove', move);
    overlay.addEventListener('pointerup', up);
  });
}

/* Mute automatically on idle, with the floating indicator's 10-second countdown */

export const idle = { enabled: false, seconds: 20, countdown: true };
let lastActivity = performance.now();
let idleTimer: number | undefined;

function markActive() {
  lastActivity = performance.now();
}

function tickIdle() {
  const overlay = document.getElementById('overlay');
  const count = overlay?.querySelector<HTMLElement>('.overlay-count');
  const left = Math.ceil(idle.seconds - (performance.now() - lastActivity) / 1000);
  const counting = idle.enabled && !mic.muted && idle.countdown && left <= 10 && left > 0;
  if (count) {
    count.hidden = !counting;
    count.textContent = String(left);
  }
  if (overlay && counting && mic.settings.overlay) {
    overlay.removeAttribute('hidden'); // the countdown shows even when the indicator would hide
  } else {
    renderOverlay();
  }
  if (idle.enabled && !mic.muted && left <= 0) {
    mic.setMuted(true, 'click');
  }
}

export function setIdle(patch: Partial<typeof idle>) {
  Object.assign(idle, patch);
  markActive();
  window.clearInterval(idleTimer);
  if (idle.enabled) {
    idleTimer = window.setInterval(tickIdle, 250);
  }
  tickIdle();
}

for (const type of ['keydown', 'pointerdown', 'pointermove', 'wheel', 'touchstart']) {
  window.addEventListener(type, markActive, { passive: true, capture: true });
}
