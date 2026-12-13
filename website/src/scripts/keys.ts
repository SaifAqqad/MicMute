/**
 * Hotkeys the way the app records and matches them (Core/Hotkeys/HotkeyRecorder.cs and KeyInfo.cs):
 * a lone key keeps its side ("Right Shift"), modifiers in a combination match either side, and the
 * last key of a hotkey is the one that triggers it.
 */
export type KeyCode = string; // KeyboardEvent.code, a neutral modifier name, or "Mouse3/4/5"

export interface Hotkey {
  keys: KeyCode[];
  wildcard: boolean;
}

export type KeyStyle = 'windows' | 'macos' | 'linux';

const Sides: Record<string, string> = {
  ShiftLeft: 'Shift',
  ShiftRight: 'Shift',
  ControlLeft: 'Control',
  ControlRight: 'Control',
  AltLeft: 'Alt',
  AltRight: 'Alt',
  MetaLeft: 'Meta',
  MetaRight: 'Meta',
};
const Neutral = new Set(['Shift', 'Control', 'Alt', 'Meta']);
const Order = ['Control', 'Alt', 'Shift', 'Meta'];

export const isModifier = (code: KeyCode) => code in Sides || Neutral.has(code);
export const toNeutral = (code: KeyCode) => Sides[code] ?? code;

export function keyStyle(): KeyStyle {
  const platform = ((navigator as Navigator & { userAgentData?: { platform?: string } }).userAgentData?.platform ?? navigator.platform ?? '').toLowerCase();
  if (platform.includes('mac') || /iphone|ipad/.test(platform)) {
    return 'macos';
  }
  if (platform.includes('linux') || platform.includes('x11') || platform.includes('cros')) {
    return 'linux';
  }
  return 'windows';
}

export function displayName(code: KeyCode, style: KeyStyle = keyStyle()): string {
  const mac = style === 'macos';
  const meta = mac ? 'Command' : style === 'linux' ? 'Super' : 'Win';
  const named: Record<string, string> = {
    ShiftLeft: 'Left Shift',
    ShiftRight: 'Right Shift',
    ControlLeft: mac ? 'Left Control' : 'Left Ctrl',
    ControlRight: mac ? 'Right Control' : 'Right Ctrl',
    AltLeft: mac ? 'Left Option' : 'Left Alt',
    AltRight: mac ? 'Right Option' : 'Right Alt',
    MetaLeft: `Left ${meta}`,
    MetaRight: `Right ${meta}`,
    Shift: 'Shift',
    Control: mac ? 'Control' : 'Ctrl',
    Alt: mac ? 'Option' : 'Alt',
    Meta: meta,
    Mouse3: 'Middle Click',
    Mouse4: 'Mouse 4',
    Mouse5: 'Mouse 5',
    Backquote: '`',
    Minus: '-',
    Equal: '=',
    BracketLeft: '[',
    BracketRight: ']',
    Backslash: '\\',
    Semicolon: ';',
    Quote: "'",
    Comma: ',',
    Period: '.',
    Slash: '/',
    ArrowUp: 'Up',
    ArrowDown: 'Down',
    ArrowLeft: 'Left',
    ArrowRight: 'Right',
    PageUp: 'Page Up',
    PageDown: 'Page Down',
    CapsLock: 'Caps Lock',
    ScrollLock: 'Scroll Lock',
    NumLock: 'Num Lock',
    PrintScreen: 'Print Screen',
    ContextMenu: 'Menu',
    NumpadAdd: 'Numpad +',
    NumpadSubtract: 'Numpad -',
    NumpadMultiply: 'Numpad *',
    NumpadDivide: 'Numpad /',
    NumpadDecimal: 'Numpad .',
    MediaPlayPause: 'Play/Pause',
    AudioVolumeMute: 'Mute',
  };
  if (named[code]) {
    return named[code];
  }
  let match = /^Key([A-Z])$/.exec(code) ?? /^Digit(\d)$/.exec(code);
  if (match) {
    return match[1];
  }
  match = /^Numpad(\d)$/.exec(code);
  if (match) {
    return `Numpad ${match[1]}`;
  }
  return code;
}

/** Codes a mouse button press is recorded as. Left and right clicks can't be hotkeys. */
export function mouseCode(button: number): KeyCode | null {
  return button === 1 ? 'Mouse3' : button === 3 ? 'Mouse4' : button === 4 ? 'Mouse5' : null;
}

/** What the recorder shows while keys come in: sides only for a lone key. */
export function recordingCaps(pressed: KeyCode[]): KeyCode[] {
  return pressed.length === 1 ? pressed : pressed.map(toNeutral);
}

export type BuildResult = { hotkey: Hotkey } | { error: string };

export function build(pressed: KeyCode[], wildcard: boolean): BuildResult {
  const unique = [...new Set(pressed)].slice(0, 5);
  if (unique.length === 0) {
    return { error: 'No keys were pressed.' };
  }
  const keepSides = unique.length === 1;
  const modifiers = [...new Set(unique.filter(isModifier).map((k) => (keepSides ? k : toNeutral(k))))].sort(
    (a, b) => Order.indexOf(toNeutral(a)) - Order.indexOf(toNeutral(b)),
  );
  let keys = unique.filter((k) => !isModifier(k));

  if (modifiers.length <= 1) {
    keys = keys.slice(0, 2 - modifiers.length);
  } else if ((modifiers.length === 2 && keys.length > 1) || (modifiers.length >= 3 && keys.length !== 1)) {
    return { error: modifiers.length >= 3 ? 'Use 3–4 modifiers with exactly one key.' : 'Use two modifiers with at most one key.' };
  }

  if (keys.length === 0) {
    return { hotkey: { keys: modifiers, wildcard } };
  }
  if (modifiers.length === 0 && keys.length === 2) {
    return { hotkey: { keys, wildcard: false } }; // a two-key combination
  }
  return { hotkey: { keys: [...modifiers, ...keys], wildcard } };
}

const covers = (key: KeyCode, code: KeyCode) => key === code || key === toNeutral(code);

/**
 * Tracks held keys and reports when a hotkey goes down or up. Feed it every key and mouse event.
 */
export class Matcher {
  private held = new Set<KeyCode>();
  private active = new Set<string>();

  down(code: KeyCode, hotkeys: Map<string, Hotkey | null>): string[] {
    this.held.add(code);
    const fired: string[] = [];
    for (const [id, hotkey] of hotkeys) {
      if (!hotkey || this.active.has(id)) {
        continue;
      }
      const trigger = hotkey.keys[hotkey.keys.length - 1];
      if (!covers(trigger, code)) {
        continue;
      }
      const othersHeld = hotkey.keys.slice(0, -1).every((key) => [...this.held].some((h) => covers(key, h)));
      const extras = [...this.held].filter((h) => !hotkey.keys.some((key) => covers(key, h)));
      const extraModifiers = extras.some(isModifier);
      if (othersHeld && (hotkey.wildcard || !extraModifiers)) {
        this.active.add(id);
        fired.push(id);
      }
    }
    return fired;
  }

  up(code: KeyCode, hotkeys: Map<string, Hotkey | null>): string[] {
    this.held.delete(code);
    const released: string[] = [];
    for (const id of [...this.active]) {
      const hotkey = hotkeys.get(id);
      if (!hotkey || hotkey.keys.some((key) => covers(key, code))) {
        this.active.delete(id);
        released.push(id);
      }
    }
    return released;
  }

  isActive(id: string) {
    return this.active.has(id);
  }

  /** Window lost focus: keys released elsewhere never reach the page. */
  reset(): string[] {
    this.held.clear();
    const released = [...this.active];
    this.active.clear();
    return released;
  }
}
