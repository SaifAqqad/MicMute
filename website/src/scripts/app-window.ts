/**
 * Wires the settings-window replica (components/AppWindow.astro) to the page's microphone.
 */
import { build, displayName, keyStyle, mouseCode, recordingCaps, type Hotkey, type KeyCode } from './keys';
import { mdiAlert, mdiCheckCircle, mdiInformation } from '@mdi/js';
import { idle, mic, renderOverlay, setIdle, type Settings } from './mic';

const RecordSeconds = 3;

for (const root of document.querySelectorAll<HTMLElement>('[data-mm]')) {
  setup(root);
}

function setup(root: HTMLElement) {
  const $ = <T extends Element = HTMLElement>(selector: string) => root.querySelector<T>(selector);
  const $$ = <T extends Element = HTMLElement>(selector: string) => [...root.querySelectorAll<T>(selector)];

  /* Pages and the profile list */

  let profilePage = 'Default';
  const go = (page: string, profile?: string) => {
    for (const section of $$('[data-mm-page]')) {
      section.hidden = section.dataset.mmPage !== page;
    }
    if (profile) {
      profilePage = profile;
      $('[data-mm-title]')!.textContent = profile;
    }
    for (const item of $$('[data-mm-go]')) {
      const current = item.dataset.mmGo === page && (page !== 'profile' || item.dataset.profile === profilePage);
      item.toggleAttribute('aria-current', current);
      if (current) {
        item.setAttribute('aria-current', 'page');
      }
    }
    renderBadges();
    $('.mm-main')!.scrollTop = 0;
  };
  for (const item of $$('[data-mm-go]')) {
    item.addEventListener('click', () => go(item.dataset.mmGo!, item.dataset.profile));
  }

  const renderBadges = () => {
    $('[data-mm-badge-use]')!.hidden = profilePage !== mic.profile;
    $('[data-mm-badge-default]')!.hidden = profilePage !== 'Default';
    for (const dot of $$('[data-in-use]')) {
      dot.hidden = dot.dataset.inUse !== mic.profile;
    }
  };
  mic.addEventListener('profile', renderBadges);

  /* Tabs: arrow keys move between them, selection follows focus */

  const tabs = $$<HTMLButtonElement>('[role="tab"]');
  const select = (tab: HTMLButtonElement, focus = false) => {
    for (const t of tabs) {
      const on = t === tab;
      t.setAttribute('aria-selected', String(on));
      t.tabIndex = on ? 0 : -1;
      $(`[data-mm-panel="${t.dataset.mmTab}"]`)!.hidden = !on;
    }
    if (focus) {
      tab.focus();
    }
    tab.scrollIntoView({ block: 'nearest', inline: 'nearest', container: 'nearest' } as ScrollIntoViewOptions);
  };
  tabs.forEach((tab, i) => {
    tab.addEventListener('click', () => select(tab));
    tab.addEventListener('keydown', (event) => {
      const rtl = getComputedStyle(tab).direction === 'rtl';
      const step = { ArrowRight: rtl ? -1 : 1, ArrowLeft: rtl ? 1 : -1, Home: -i, End: tabs.length - 1 - i }[event.key];
      if (step !== undefined) {
        event.preventDefault();
        select(tabs[(i + step + tabs.length) % tabs.length], true);
      }
    });
  });
  $('[data-mm-open-hotkeys]')!.addEventListener('click', () => {
    go('profile');
    select(tabs.find((t) => t.dataset.mmTab === 'hotkeys')!);
  });

  /* Status card */

  const status = $<HTMLButtonElement>('[data-mm-status]')!;
  const renderStatus = () => {
    status.setAttribute('aria-pressed', String(mic.muted));
    $('[data-mm-status-title]')!.textContent = mic.muted ? 'Muted' : 'Live';
    $('[data-mm-status-sub]')!.textContent = mic.muted ? 'Click to unmute' : 'Click to mute';
  };
  status.addEventListener('click', () => mic.toggle('click'));
  mic.addEventListener('change', renderStatus);
  renderStatus();

  /* Settings */

  const descFrom = (sel: HTMLSelectElement, target: string) => {
    const desc = $(target);
    if (desc) {
      desc.textContent = sel.selectedOptions[0]?.dataset.desc ?? '';
    }
  };

  const renderMode = () => {
    const { mode, holdAction } = mic.settings;
    for (const row of $$('[data-show-for]')) {
      row.hidden = !row.dataset.showFor!.split(' ').includes(mode);
    }
    const label = { toggle: 'Mute / unmute hotkey', pushToTalk: 'Push-to-talk hotkey', pushToMute: 'Push-to-mute hotkey', auto: 'Mute / unmute hotkey', separate: '' }[mode];
    if (label) {
      $('[data-hotkey-row="main"] [data-hotkey-label]')!.textContent = label;
    }
    const keepsLive = mode === 'pushToTalk' || (mode === 'auto' && holdAction === 'unmute');
    $('[data-delay-desc]')!.textContent = keepsLive
      ? "Keeps the microphone live a moment after you let go of the hotkey, so your last word isn't cut off."
      : 'Keeps the microphone muted a moment after you let go of the hotkey.';
  };

  for (const input of $$<HTMLInputElement | HTMLSelectElement>('[data-setting]')) {
    const key = input.dataset.setting!;
    const apply = () => {
      let value: unknown;
      if (input instanceof HTMLInputElement && input.type === 'checkbox') {
        value = input.checked;
      } else if (input instanceof HTMLInputElement && input.type === 'range') {
        value = key === 'volume' ? Number(input.value) / 100 : Number(input.value);
        syncSlider(input);
        const out = $(`[data-out="${key}"]`);
        if (out) {
          out.textContent = key === 'volume' ? `${input.value}%` : `${input.value} ms`;
        }
        input.setAttribute('aria-valuetext', out?.textContent ?? input.value);
      } else {
        value = input.value;
      }

      if (key === 'wildcard') {
        // Applies to the hotkeys already recorded, as in the app.
        const patch: Partial<Settings> = {};
        for (const name of ['hotkey', 'muteHotkey'] as const) {
          const hotkey = mic.settings[name];
          if (hotkey) {
            patch[name] = { ...hotkey, wildcard: hotkey.keys.length === 2 && !hotkey.keys.some(isModifierLike) ? false : Boolean(value) };
          }
        }
        mic.update(patch);
        // Both rows show the same option.
        for (const other of $$<HTMLInputElement>('[data-setting="wildcard"]')) {
          other.checked = Boolean(value);
        }
        return;
      }
      if (key === 'blockKeys') {
        for (const other of $$<HTMLInputElement>('[data-setting="blockKeys"]')) {
          other.checked = Boolean(value);
        }
      }
      mic.update({ [key]: value } as Partial<Settings>);
      const descTarget = { holdAction: '[data-hold-desc]', mode: '[data-mode-desc]', soundStyle: '[data-style-desc]' }[key as string];
      if (input instanceof HTMLSelectElement && descTarget) {
        descFrom(input, descTarget);
      }
      if (key === 'mode' || key === 'holdAction') {
        renderMode();
      }
    };
    input.addEventListener(input instanceof HTMLInputElement && input.type === 'range' ? 'input' : 'change', apply);
    if (input instanceof HTMLInputElement && input.type === 'range') {
      syncSlider(input);
    }
  }
  renderMode();

  // The mode can also change from the demo further down the page.
  const modeSelect = $<HTMLSelectElement>('[data-setting="mode"]')!;
  mic.addEventListener('settings', () => {
    if (modeSelect.value !== mic.settings.mode) {
      modeSelect.value = mic.settings.mode;
      descFrom(modeSelect, '[data-mode-desc]');
      renderMode();
    }
  });

  const popup = $<HTMLSelectElement>('[data-popup]')!;
  popup.addEventListener('change', () => {
    descFrom(popup, '[data-popup-desc]');
    document.documentElement.dataset.osd = popup.value;
  });

  /* Idle */

  const idleSwitch = $<HTMLInputElement>('[data-idle]')!;
  const idleAfter = $<HTMLInputElement>('[data-idle-after]')!;
  const idleCountdown = $<HTMLInputElement>('[data-idle-countdown]')!;
  const applyIdle = () =>
    setIdle({
      enabled: idleSwitch.checked,
      seconds: Math.max(5, Number(idleAfter.value) || idle.seconds),
      countdown: idleCountdown.checked,
    });
  idleSwitch.addEventListener('change', applyIdle);
  idleAfter.addEventListener('change', applyIdle);
  idleCountdown.addEventListener('change', applyIdle);

  /* Theme of the window itself */

  const theme = $<HTMLSelectElement>('[data-mm-theme]')!;
  theme.addEventListener('change', () => (root.dataset.theme = theme.value));

  /* Chips can be removed */

  for (const button of $$<HTMLButtonElement>('.mm-chip button')) {
    button.addEventListener('click', () => button.closest('.mm-chip')?.remove());
  }

  /* RGB colors */

  for (const group of $$('[data-rgb]')) {
    const state = group.dataset.rgb!;
    const radios = [...group.querySelectorAll<HTMLButtonElement>('[role="radio"]')];
    const pick = (radio: HTMLButtonElement) => {
      for (const r of radios) {
        r.setAttribute('aria-checked', String(r === radio));
        r.tabIndex = r === radio ? 0 : -1;
      }
      group.querySelector('[data-hex]')!.textContent = radio.dataset.color!;
      root.style.setProperty(`--rgb-${state}`, radio.dataset.color!);
      document.documentElement.style.setProperty(`--rgb-${state}`, radio.dataset.color!);
    };
    radios.forEach((radio, i) => {
      radio.tabIndex = radio.getAttribute('aria-checked') === 'true' ? 0 : -1;
      radio.addEventListener('click', () => pick(radio));
      radio.addEventListener('keydown', (event) => {
        const step = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[event.key];
        if (step) {
          event.preventDefault();
          const next = radios[(i + step + radios.length) % radios.length];
          pick(next);
          next.focus();
        }
      });
    });
  }

  /* Hotkey recording: the app's rules, 3 seconds from the last key, Enter saves, Esc cancels */

  for (const row of $$('[data-hotkey-row]')) {
    setupRecorder(row, row.dataset.hotkeyRow as 'main' | 'mute' | 'unmute');
  }
  renderAllHotkeys();

  function renderAllHotkeys() {
    renderHotkey('main', mic.settings.hotkey);
    renderHotkey('mute', mic.settings.muteHotkey);
    renderHotkey('unmute', mic.settings.unmuteHotkey);
  }

  function renderHotkey(id: string, hotkey: Hotkey | null) {
    const caps = $(`[data-hotkey-row="${id}"] [data-caps]`)!;
    renderCaps(caps, hotkey ? hotkey.keys.map((k) => displayName(k)) : null);
  }

  function renderCaps(caps: HTMLElement, names: string[] | null, placeholder = 'Not set') {
    caps.replaceChildren();
    if (!names || names.length === 0) {
      const empty = document.createElement('span');
      empty.className = 'mm-keys-empty';
      empty.textContent = placeholder;
      caps.append(empty);
      return;
    }
    for (const name of names) {
      const kbd = document.createElement('kbd');
      kbd.className = 'mm-kbd';
      kbd.textContent = name;
      caps.append(kbd);
    }
  }

  function setupRecorder(row: HTMLElement, id: 'main' | 'mute' | 'unmute') {
    const button = row.querySelector<HTMLButtonElement>('[data-record]')!;
    const label = row.querySelector('[data-record-label]')!;
    const caps = row.querySelector<HTMLElement>('[data-caps]')!;
    const error = row.querySelector<HTMLElement>('[data-hotkey-error]')!;
    const clear = row.querySelector<HTMLButtonElement>('[data-clear]')!;
    const settingKey = id === 'main' ? 'hotkey' : id === 'mute' ? 'muteHotkey' : 'unmuteHotkey';

    let recorded: KeyCode[] = [];
    let seconds = 0;
    let timer: number | undefined;
    let recording = false;

    const setLabel = () => (label.textContent = recording ? `Stop · ${seconds}` : 'Record');

    const stop = (commit: boolean) => {
      if (!recording) {
        return;
      }
      recording = false;
      mic.recording = false;
      row.removeAttribute('data-recording');
      window.clearInterval(timer);
      window.removeEventListener('keydown', onKey, true);
      window.removeEventListener('keyup', swallow, true);
      window.removeEventListener('pointerdown', onPointer, true);
      setLabel();
      if (!commit || recorded.length === 0) {
        renderHotkey(id, mic.settings[settingKey]);
        return;
      }
      const wildcard = $<HTMLInputElement>('[data-setting="wildcard"]')?.checked ?? false;
      const result = build(recorded, wildcard);
      if ('error' in result) {
        error.textContent = result.error;
        error.hidden = false;
        renderHotkey(id, mic.settings[settingKey]);
        return;
      }
      mic.update({ [settingKey]: result.hotkey } as Partial<Settings>);
      renderHotkey(id, result.hotkey);
    };

    const add = (code: KeyCode) => {
      if (recorded.includes(code) || recorded.length >= 5) {
        return;
      }
      recorded.push(code);
      seconds = RecordSeconds;
      setLabel();
      renderCaps(caps, recordingCaps(recorded).map((k) => displayName(k)));
    };

    const onKey = (event: KeyboardEvent) => {
      event.preventDefault();
      event.stopPropagation();
      if (event.repeat) {
        return;
      }
      if (event.code === 'Enter' || event.code === 'NumpadEnter' || event.code === 'Escape') {
        stop(event.code !== 'Escape');
        return;
      }
      add(event.code);
    };
    const swallow = (event: KeyboardEvent) => {
      event.preventDefault();
      event.stopPropagation();
    };
    const onPointer = (event: PointerEvent) => {
      const code = mouseCode(event.button);
      if (code) {
        event.preventDefault();
        add(code);
      }
    };

    button.addEventListener('click', () => {
      if (recording) {
        stop(true);
        return;
      }
      recording = true;
      mic.recording = true;
      recorded = [];
      seconds = RecordSeconds;
      error.hidden = true;
      row.setAttribute('data-recording', '');
      renderCaps(caps, null, 'Press the keys…');
      setLabel();
      window.addEventListener('keydown', onKey, true);
      window.addEventListener('keyup', swallow, true);
      window.addEventListener('pointerdown', onPointer, true);
      timer = window.setInterval(() => {
        seconds--;
        setLabel();
        if (seconds <= 0) {
          stop(true);
        }
      }, 1000);
    });
    button.addEventListener('blur', () => {
      // Leaving the button (Tab, clicking elsewhere) ends recording like the app's Stop.
      window.setTimeout(() => {
        if (recording && document.activeElement !== button) {
          stop(true);
        }
      }, 0);
    });

    clear.addEventListener('click', () => {
      mic.update({ [settingKey]: null } as Partial<Settings>);
      error.hidden = true;
      renderHotkey(id, null);
    });
  }

  /* Permissions for the visitor's own system */

  const perms = $('[data-perms]')!;
  const style = keyStyle();
  type Status = 'ok' | 'warn' | 'info';
  type Action = [label: string, primary: boolean];
  const getOpenRgb: [Status, string, string, Action[]] = ['info', 'OpenRGB', 'Start OpenRGB with its SDK server enabled to use RGB lighting actions.', [['Get OpenRGB', true]]];
  // The app's own rows and wording (Settings ▸ Permissions), as a typical setup of each system shows them
  const rows: [Status, string, string, Action[]][] =
    style === 'macos'
      ? [
          ['ok', 'Input Monitoring', 'Needed to see hotkeys.', []],
          ['warn', 'Accessibility', 'Needed for hotkeys that block the key from other apps.', [['Open settings', true]]],
          ['info', 'Voice activity indicator', 'Not available on macOS yet (it needs microphone access and shows the orange indicator).', []],
          ['info', 'After updating MicMute', "MicMute isn't notarized, so macOS asks for these permissions again after each update.", []],
          getOpenRgb,
        ]
      : style === 'linux'
        ? [
            ['ok', 'Hotkeys: Desktop shortcuts', "Using your desktop's global shortcuts", []],
            ['warn', 'Direct input access', 'Lets every hotkey work on Wayland, including single modifiers and mouse buttons.', [['Grant access', true]]],
            ['warn', 'MicMute GNOME extension', "Adds GNOME's own OSD, an overlay above fullscreen apps and linked-app detection on Wayland.", [['Install directly', false], ['Install', true]]],
            ['ok', 'Tray icon', "Your panel shows MicMute's tray icon.", []],
            getOpenRgb,
          ]
        : [
            ['ok', 'Hotkeys: Windows hooks', 'Listening for global hotkeys', []],
            ['warn', 'Administrator apps', "Hotkeys don't reach apps running as administrator. Turn on Run as administrator in App settings if you need that.", []],
            ['info', 'Voicemeeter', "Voicemeeter isn't installed.", []],
            ['info', 'ASUS Aura Sync', 'Install Armoury Crate for Aura Sync actions, or use OpenRGB.', []],
            getOpenRgb,
          ];
  const statusIcon: Record<Status, string> = { ok: mdiCheckCircle, warn: mdiAlert, info: mdiInformation };
  for (const [status, title, desc, actions] of rows) {
    const card = document.createElement('div');
    card.className = 'mm-card mm-row';
    card.innerHTML =
      `<svg class="mm-row-icon mm-status-${status}" viewBox="0 0 24 24" aria-hidden="true"><path d="${statusIcon[status]}"/></svg>` +
      '<span class="mm-row-text"><span class="mm-row-title"></span><span class="mm-desc"></span></span>';
    card.querySelector('.mm-row-title')!.textContent = title;
    card.querySelector('.mm-desc')!.textContent = desc;
    if (actions.length > 0) {
      const group = document.createElement('span');
      group.className = 'mm-actions';
      for (const [label, primary] of actions) {
        const button = document.createElement('span');
        button.className = primary ? 'mm-button mm-button-accent' : 'mm-button';
        button.textContent = label;
        group.append(button);
      }
      card.append(group);
    }
    perms.append(card);
  }
  const refresh = $<HTMLButtonElement>('[data-perms-refresh]')!;
  refresh.addEventListener('click', () => {
    perms.animate([{ opacity: 0.4 }, { opacity: 1 }], { duration: 240, easing: 'ease-out' });
  });

  /* About */

  const check = $<HTMLButtonElement>('[data-check-updates]')!;
  const updateText = $('[data-update-text]')!;
  check.addEventListener('click', () => {
    updateText.textContent = 'Checking…';
    window.setTimeout(() => {
      updateText.textContent = `You're on the latest version (${$('[data-version]')?.textContent ?? ''}).`;
    }, 700);
  });
  $('[data-about-os]')!.textContent = ` · ${{ windows: 'Windows', macos: 'macOS', linux: 'Linux' }[style]}`;

  /* The page scrolls first: the window's own panes scroll only once you click or tab into it */
  const engage = (on: boolean) => root.toggleAttribute('data-engaged', on);
  root.addEventListener('pointerdown', () => engage(true));
  root.addEventListener('focusin', () => engage(true));
  for (const type of ['pointerdown', 'focusin']) {
    document.addEventListener(type, (event) => {
      if (!root.contains(event.target as Node)) {
        engage(false);
      }
    });
  }

  renderOverlay();
}

function isModifierLike(code: KeyCode) {
  return /^(Shift|Control|Alt|Meta)/.test(code);
}

function syncSlider(input: HTMLInputElement) {
  input.style.setProperty('--min', input.min || '0');
  input.style.setProperty('--max', input.max || '100');
  input.style.setProperty('--value', input.value);
}
