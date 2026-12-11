// MicMute GNOME Shell companion.
// - Owns io.github.SaifAqqad.MicMute.Shell and draws the native OSD and an always-on-top overlay
//   for the MicMute app (GNOME Wayland offers apps no other way to do either).
// - Reports the focused window and visible windows to MicMute for linked profiles, auto-exit and
//   fullscreen detection.
// - Shows a panel indicator when no StatusNotifierItem host (AppIndicator extension) is running.

import Clutter from 'gi://Clutter';
import Gio from 'gi://Gio';
import GLib from 'gi://GLib';
import Meta from 'gi://Meta';
import St from 'gi://St';

import * as Main from 'resource:///org/gnome/shell/ui/main.js';
import * as PanelMenu from 'resource:///org/gnome/shell/ui/panelMenu.js';
import * as PopupMenu from 'resource:///org/gnome/shell/ui/popupMenu.js';
import {Extension} from 'resource:///org/gnome/shell/extensions/extension.js';

const APP_NAME = 'io.github.SaifAqqad.MicMute';
const APP_PATH = '/io/github/SaifAqqad/MicMute';
const SHELL_NAME = 'io.github.SaifAqqad.MicMute.Shell';
const SHELL_PATH = '/io/github/SaifAqqad/MicMute/Shell';

const SHELL_IFACE = `
<node>
  <interface name="io.github.SaifAqqad.MicMute.Shell">
    <method name="ShowOsd">
      <arg type="s" name="icon" direction="in"/>
      <arg type="s" name="text" direction="in"/>
    </method>
    <method name="SetOverlay">
      <arg type="s" name="state" direction="in"/>
      <arg type="b" name="active" direction="in"/>
      <arg type="i" name="size" direction="in"/>
      <arg type="b" name="light" direction="in"/>
      <arg type="d" name="x" direction="in"/>
      <arg type="d" name="y" direction="in"/>
      <arg type="b" name="locked" direction="in"/>
      <arg type="s" name="muteIcon" direction="in"/>
      <arg type="s" name="unmuteIcon" direction="in"/>
    </method>
    <method name="SetOverlayOverFullscreen">
      <arg type="b" name="overFullscreen" direction="in"/>
    </method>
    <method name="SetOverlayCountdown">
      <arg type="i" name="seconds" direction="in"/>
    </method>
    <signal name="OverlayMoved">
      <arg type="d" name="x"/>
      <arg type="d" name="y"/>
    </signal>
  </interface>
</node>`;

const MUTED_ICON = 'microphone-sensitivity-muted-symbolic';
const ONLINE_ICON = 'audio-input-microphone-symbolic';
const MUTED_COLOR = '#e5484d';
const COUNTDOWN_COLOR = '#ffb224';

// MicMute's own microphone icons (the ones its window and tray use), shipped with the extension.
let iconDir = null;
const micIcon = muted => iconDir
    ? Gio.FileIcon.new(iconDir.get_child(muted ? 'micmute-mic-off-symbolic.svg' : 'micmute-mic-symbolic.svg'))
    : Gio.ThemedIcon.new(muted ? MUTED_ICON : ONLINE_ICON);

// A fullscreen game is soon handed to the display directly (unredirected, or direct scanout on
// Wayland), and from then on the shell's own drawing, the overlay included, isn't shown over it.
// GNOME 46 moved these calls onto the compositor.
const setUnredirect = enabled => {
    if (global.compositor?.disable_unredirect)
        enabled ? global.compositor.enable_unredirect() : global.compositor.disable_unredirect();
    else
        enabled ? Meta.enable_unredirect_for_display(global.display) : Meta.disable_unredirect_for_display(global.display);
};

class Overlay {
    constructor(onMoved) {
        this._onMoved = onMoved;
        // Children are placed at explicit positions: newer shells ignore the dot's alignment in a
        // BinLayout and center it over the icon.
        this._actor = new St.Widget({
            style_class: 'micmute-overlay',
            reactive: false,
            visible: false,
        });
        this._icon = new St.Icon();
        this._dot = new St.Widget({style_class: 'micmute-overlay-activity', opacity: 0});
        // The idle-mute countdown: a small badge on the bottom edge, its digits placed over it.
        this._badge = new St.Widget({visible: false});
        this._badgeLabel = new St.Label({visible: false});
        // The label's font can resolve after it is placed (while hidden, say): place it again then.
        this._badgeLabel.connectObject('style-changed', () => this._placeBadgeLabel(false), this);
        this._key = null;
        this._size = 48;
        this._total = 0;
        this._countdown = 0;
        this._actor.add_child(this._icon);
        this._actor.add_child(this._dot);
        this._actor.add_child(this._badge);
        this._actor.add_child(this._badgeLabel);
        // Fullscreen is followed here rather than with trackFullscreen: the shell would make the
        // overlay visible again on every change, even while MicMute has it hidden.
        Main.layoutManager.addTopChrome(this._actor, {trackFullscreen: false});
        this._shown = false;
        this._overFullscreen = true;
        this._locked = true;
        this._grab = null;
        this._inhibiting = false;
        global.display.connectObject('in-fullscreen-changed', () => this._sync(), this);
        this._actor.connectObject(
            'button-press-event', (_a, event) => this._startDrag(event),
            'motion-event', (_a, event) => this._drag(event),
            'button-release-event', () => this._endDrag(),
            this);
    }

    // The stage grab keeps motion and release events coming while the pointer outruns the overlay.
    _startDrag(event) {
        if (this._locked)
            return Clutter.EVENT_PROPAGATE;
        const [x, y] = event.get_coords();
        this._grabOffset = [x - this._actor.x, y - this._actor.y];
        this._grab = global.stage.grab(this._actor);
        return Clutter.EVENT_STOP;
    }

    _drag(event) {
        if (!this._grab)
            return Clutter.EVENT_PROPAGATE;
        const [x, y] = event.get_coords();
        this._actor.set_position(x - this._grabOffset[0], y - this._grabOffset[1]);
        return Clutter.EVENT_STOP;
    }

    _endDrag() {
        if (!this._grab)
            return Clutter.EVENT_PROPAGATE;
        this._grab.dismiss();
        this._grab = null;
        const monitor = Main.layoutManager.primaryMonitor;
        this._onMoved((this._actor.x - monitor.x) / monitor.width, (this._actor.y - monitor.y) / monitor.height);
        return Clutter.EVENT_STOP;
    }

    update(state, active, size, light, x, y, locked, muteIcon, unmuteIcon) {
        if (state === 'hidden') {
            this._shown = false;
            this._key = null;
            this._sync();
            return;
        }
        this._locked = locked;
        const muted = state === 'muted';

        // Activity updates arrive many times a second: only touch the icon and layout when they
        // change, or the icon reloads and the dot flickers.
        const key = [state, size, light, locked, muteIcon, unmuteIcon].join('|');
        if (key !== this._key) {
            this._key = key;
            const custom = muted ? muteIcon : unmuteIcon;
            this._icon.gicon = custom ? Gio.FileIcon.new(Gio.File.new_for_path(custom)) : micIcon(muted);
            const scale = St.ThemeContext.get_for_stage(global.stage).scale_factor;
            const padding = Math.round(Math.max(4, size / 6)) * scale;
            const total = size * scale + 2 * padding;
            this._icon.icon_size = size;
            this._icon.set_size(size * scale, size * scale);
            this._icon.set_position(padding, padding);
            // A soft halo in the opposite tone keeps the icon readable on any background: a white
            // icon on a white page, a dark one on a black game. Red reads on both, so it gets the
            // dark halo.
            this._icon.style = `icon-shadow: 0 0 6px ${!muted && light ? 'rgba(255,255,255,0.9)' : 'rgba(0,0,0,0.9)'}`;
            this._actor.set_size(total, total);
            this._actor.style = [
                `border-radius: ${Math.round(total / 4)}px`,
                `background-color: ${locked ? 'transparent' : (light ? 'rgba(246,246,249,0.95)' : 'rgba(28,28,31,0.92)')}`,
                `color: ${muted ? MUTED_COLOR : (light ? '#18181b' : '#ffffff')}`,
            ].join(';');
            const dot = Math.max(6, Math.round(total / 5));
            const inset = Math.round(padding / 2);
            this._dot.set_size(dot, dot);
            this._dot.set_position(total - dot - inset, inset);
            this._dot.style = `border-radius: ${dot / 2}px; background-color: #30a46c; border: ${scale}px solid rgba(0,0,0,0.35);`;
            this._size = size;
            this._total = total;
            this._layoutBadge();
        }

        const showDot = active && !muted;
        this._dot.remove_all_transitions();
        this._dot.ease({opacity: showDot ? 255 : 0, duration: showDot ? 80 : 250, mode: Clutter.AnimationMode.EASE_OUT_QUAD});
        this._actor.reactive = !locked;
        const monitor = Main.layoutManager.primaryMonitor;
        if (!this._grab)
            this._actor.set_position(Math.round(monitor.x + x * monitor.width), Math.round(monitor.y + y * monitor.height));
        this._shown = true;
        this._sync();
    }

    // Seconds left before MicMute's idle mute; 0 removes the badge.
    setCountdown(seconds) {
        this._countdown = seconds;
        this._layoutBadge();
    }

    _layoutBadge() {
        const seconds = this._countdown;
        this._badge.visible = this._badgeLabel.visible = seconds > 0;
        if (seconds <= 0 || !this._total)
            return;
        const scale = St.ThemeContext.get_for_stage(global.stage).scale_factor;
        // CSS lengths are in logical pixels (St scales them); actor sizes are in physical ones.
        const font = Math.max(9, Math.round(this._size * 0.3));
        const height = Math.round(font * 1.5);
        const width = seconds >= 10 ? Math.round(height * 1.35) : height;
        const urgent = seconds <= 3;
        this._badge.style = [
            `border-radius: ${height / 2}px`,
            `background-color: ${urgent ? MUTED_COLOR : COUNTDOWN_COLOR}`,
            'border: 1px solid rgba(0,0,0,0.35)',
        ].join(';');
        this._badge.set_size(width * scale, height * scale);
        this._badge.set_position(this._total - width * scale, this._total - height * scale);
        this._badgeLabel.text = `${seconds}`;
        this._badgeLabel.style = [
            `color: ${urgent ? '#ffffff' : '#1b1b1f'}`,
            `font-size: ${font}px`,
            'font-weight: bold',
        ].join(';');
        this._placeBadgeLabel();
    }

    // A line of text keeps room above and below for accents and descenders that digits don't have,
    // and can be taller than the badge, so centering the line leaves the digits low. Center their
    // ink on the badge instead.
    _placeBadgeLabel(ensureStyle = true) {
        if (!this._badgeLabel.visible)
            return;
        if (ensureStyle)
            this._badgeLabel.ensure_style();
        // The label's own layout is cut to its last allocation, which may be for fewer digits.
        const layout = this._badgeLabel.clutter_text.get_layout().copy();
        layout.set_width(-1);
        const [ink] = layout.get_pixel_extents();
        this._badgeLabel.set_position(
            Math.round(this._badge.x + (this._badge.width - ink.width) / 2 - ink.x),
            Math.round(this._badge.y + (this._badge.height - ink.height) / 2 - ink.y));
    }

    // Off: the overlay steps aside while a fullscreen window covers its monitor, and the game
    // keeps going straight to the display.
    setOverFullscreen(overFullscreen) {
        this._overFullscreen = overFullscreen;
        this._sync();
    }

    _sync() {
        const fullscreen = global.display.get_monitor_in_fullscreen(Main.layoutManager.primaryIndex);
        const visible = this._shown && (this._overFullscreen || !fullscreen);
        this._actor.visible = visible;
        this._inhibitUnredirect(visible && this._overFullscreen);
    }

    // Keeps fullscreen windows composited while the overlay is up, so it stays on top of them.
    // The calls are counted by the compositor, so they must stay paired.
    _inhibitUnredirect(inhibit) {
        if (inhibit === this._inhibiting)
            return;
        this._inhibiting = inhibit;
        setUnredirect(!inhibit);
    }

    destroy() {
        this._inhibitUnredirect(false);
        global.display.disconnectObject(this);
        this._grab?.dismiss();
        this._grab = null;
        this._actor.disconnectObject(this);
        Main.layoutManager.removeChrome(this._actor);
        this._dot.destroy();
        this._dot = null;
        this._badge.destroy();
        this._badge = null;
        this._badgeLabel.destroy();
        this._badgeLabel = null;
        this._icon.destroy();
        this._icon = null;
        this._actor.destroy();
        this._actor = null;
        this._onMoved = null;
    }
}

class Indicator {
    constructor(extension) {
        this._button = new PanelMenu.Button(0.5, 'MicMute', false);
        this._icon = new St.Icon({gicon: micIcon(false), style_class: 'system-status-icon'});
        this._button.add_child(this._icon);
        const call = (...args) => extension.callApp('Execute', new GLib.Variant('(as)', [args]));
        this._button.menu.addAction('Toggle microphone', () => call('toggle'));
        this._button.menu.addMenuItem(new PopupMenu.PopupSeparatorMenuItem());
        this._button.menu.addAction('Settings…', () => call('settings'));
        this._button.menu.addAction('Pause hotkeys', () => call('hotkeys', 'toggle'));
        this._button.menu.addAction('Quit MicMute', () => call('quit'));
        Main.panel.addToStatusArea('micmute-indicator', this._button);
    }

    setState(state) {
        this._icon.gicon = micIcon(state === 'muted');
    }

    destroy() {
        this._icon.destroy();
        this._icon = null;
        this._button.destroy();
        this._button = null;
    }
}

export default class MicMuteExtension extends Extension {
    enable() {
        iconDir = this.dir.get_child('icons');
        this._overlay = new Overlay((x, y) => this._dbus?.emit_signal('OverlayMoved', new GLib.Variant('(dd)', [x, y])));
        this._dbus = Gio.DBusExportedObject.wrapJSObject(SHELL_IFACE, this);
        this._dbus.export(Gio.DBus.session, SHELL_PATH);
        this._nameId = Gio.bus_own_name_on_connection(Gio.DBus.session, SHELL_NAME, Gio.BusNameOwnerFlags.REPLACE, null, null);

        this._windows = new Set();
        global.display.connectObject(
            'notify::focus-window', () => this._queueReport(),
            'window-created', (_d, window) => this._watchWindow(window),
            this);
        for (const signal of ['minimize', 'unminimize', 'map', 'destroy'])
            global.window_manager.connectObject(signal, () => this._queueReport(), this);
        for (const actor of global.get_window_actors())
            this._watchWindow(actor.meta_window);

        this._appWatch = Gio.bus_watch_name(Gio.BusType.SESSION, APP_NAME, Gio.BusNameWatcherFlags.NONE,
            () => this._queueReport(), null);
        this._stateSignal = Gio.DBus.session.signal_subscribe(APP_NAME, APP_NAME, 'StateChanged', APP_PATH, null,
            Gio.DBusSignalFlags.NONE, (_c, _s, _p, _i, _n, params) => this._indicator?.setState(params.deep_unpack()[0]));

        // A panel indicator only when no StatusNotifierItem host (AppIndicator extension) is available.
        this._trayWatch = Gio.bus_watch_name(Gio.BusType.SESSION, 'org.kde.StatusNotifierWatcher', Gio.BusNameWatcherFlags.NONE,
            () => { this._indicator?.destroy(); this._indicator = null; },
            () => { if (!this._indicator) this._indicator = new Indicator(this); });
    }

    disable() {
        if (this._reportId)
            GLib.source_remove(this._reportId);
        this._reportId = 0;
        global.display.disconnectObject(this);
        global.window_manager.disconnectObject(this);
        for (const window of this._windows)
            window.disconnectObject(this);
        this._windows.clear();
        this._windows = null;
        Gio.bus_unwatch_name(this._appWatch);
        Gio.bus_unwatch_name(this._trayWatch);
        Gio.DBus.session.signal_unsubscribe(this._stateSignal);
        this._indicator?.destroy();
        this._indicator = null;
        this._overlay?.destroy();
        this._overlay = null;
        this._dbus?.unexport();
        this._dbus = null;
        Gio.bus_unown_name(this._nameId);
        iconDir = null;
    }

    // ---- D-Bus methods (called by the MicMute app)

    ShowOsd(icon, text) {
        // The app names the theme's microphone icons; show MicMute's own instead.
        const gicon = icon === MUTED_ICON || icon === ONLINE_ICON || !icon
            ? micIcon(icon === MUTED_ICON)
            : Gio.ThemedIcon.new(icon);
        Main.osdWindowManager.showAll
            ? Main.osdWindowManager.showAll(gicon, text, null, null)
            : Main.osdWindowManager.show(-1, gicon, text, null, null);
    }

    SetOverlay(state, active, size, light, x, y, locked, muteIcon, unmuteIcon) {
        this._overlay?.update(state, active, size, light, x, y, locked, muteIcon, unmuteIcon);
    }

    SetOverlayOverFullscreen(overFullscreen) {
        this._overlay?.setOverFullscreen(overFullscreen);
    }

    SetOverlayCountdown(seconds) {
        this._overlay?.setCountdown(seconds);
    }

    // ---- Focus and window reporting

    callApp(method, params) {
        Gio.DBus.session.call(APP_NAME, APP_PATH, method === 'DesktopUpdate' ? `${APP_NAME}.Desktop` : APP_NAME,
            method, params, null, Gio.DBusCallFlags.NO_AUTO_START, 1000, null, () => {});
    }

    _watchWindow(window) {
        if (!window || this._windows.has(window))
            return;
        this._windows.add(window);
        window.connectObject(
            'notify::fullscreen', () => this._queueReport(),
            'notify::minimized', () => this._queueReport(),
            'unmanaged', () => {
                window.disconnectObject(this);
                this._windows.delete(window);
            },
            this);
        this._queueReport();
    }

    _queueReport() {
        if (this._reportId)
            return;
        this._reportId = GLib.timeout_add(GLib.PRIORITY_DEFAULT, 150, () => {
            this._reportId = 0;
            this._report();
            return GLib.SOURCE_REMOVE;
        });
    }

    _report() {
        const info = w => ({
            pid: w.get_pid(),
            appId: w.get_sandboxed_app_id?.() || w.get_gtk_application_id?.() || '',
            wmClass: w.get_wm_class() || '',
            title: w.get_title() || '',
            minimized: w.minimized,
            fullscreen: w.is_fullscreen(),
        });
        const focus = global.display.focus_window;
        const windows = global.get_window_actors()
            .map(a => a.meta_window)
            .filter(w => w && !w.skip_taskbar)
            .map(info);
        this.callApp('DesktopUpdate', new GLib.Variant('(s)', [JSON.stringify({focused: focus ? info(focus) : null, windows})]));
    }
}
