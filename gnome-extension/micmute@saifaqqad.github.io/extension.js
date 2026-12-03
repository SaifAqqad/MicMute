// MicMute GNOME Shell companion.
// - Owns io.github.SaifAqqad.MicMute.Shell and draws the native OSD and an always-on-top overlay
//   for the MicMute app (GNOME Wayland offers apps no other way to do either).
// - Reports the focused window and visible windows to MicMute for linked profiles, auto-exit and
//   fullscreen detection.
// - Shows a panel indicator when no StatusNotifierItem host (AppIndicator extension) is running.

import Clutter from 'gi://Clutter';
import Gio from 'gi://Gio';
import GLib from 'gi://GLib';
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
    <signal name="OverlayMoved">
      <arg type="d" name="x"/>
      <arg type="d" name="y"/>
    </signal>
  </interface>
</node>`;

const MUTED_ICON = 'microphone-sensitivity-muted-symbolic';
const ONLINE_ICON = 'audio-input-microphone-symbolic';

class Overlay {
    constructor(onMoved) {
        this._onMoved = onMoved;
        this._actor = new St.Widget({
            style_class: 'micmute-overlay',
            layout_manager: new Clutter.BinLayout(),
            reactive: false,
            visible: false,
        });
        this._icon = new St.Icon({x_align: Clutter.ActorAlign.CENTER, y_align: Clutter.ActorAlign.CENTER});
        this._dot = new St.Widget({style_class: 'micmute-overlay-activity', visible: false,
            x_align: Clutter.ActorAlign.END, y_align: Clutter.ActorAlign.START});
        this._actor.add_child(this._icon);
        this._actor.add_child(this._dot);
        Main.layoutManager.addTopChrome(this._actor, {affectsInputRegion: true, trackFullscreen: false});
        this._dragging = false;
        this._actor.connect('button-press-event', (_a, event) => {
            if (this._locked)
                return Clutter.EVENT_PROPAGATE;
            this._dragging = true;
            const [x, y] = event.get_coords();
            this._grabOffset = [x - this._actor.x, y - this._actor.y];
            return Clutter.EVENT_STOP;
        });
        this._actor.connect('motion-event', (_a, event) => {
            if (!this._dragging)
                return Clutter.EVENT_PROPAGATE;
            const [x, y] = event.get_coords();
            this._actor.set_position(x - this._grabOffset[0], y - this._grabOffset[1]);
            return Clutter.EVENT_STOP;
        });
        this._actor.connect('button-release-event', () => {
            if (!this._dragging)
                return Clutter.EVENT_PROPAGATE;
            this._dragging = false;
            const monitor = Main.layoutManager.primaryMonitor;
            this._onMoved((this._actor.x - monitor.x) / monitor.width, (this._actor.y - monitor.y) / monitor.height);
            return Clutter.EVENT_STOP;
        });
    }

    update(state, active, size, light, x, y, locked, muteIcon, unmuteIcon) {
        if (state === 'hidden') {
            this._actor.visible = false;
            return;
        }
        this._locked = locked;
        const muted = state === 'muted';
        const custom = muted ? muteIcon : unmuteIcon;
        this._icon.gicon = custom
            ? Gio.FileIcon.new(Gio.File.new_for_path(custom))
            : Gio.ThemedIcon.new(muted ? MUTED_ICON : ONLINE_ICON);
        const scale = St.ThemeContext.get_for_stage(global.stage).scale_factor;
        const padding = 5 * scale;
        const total = size * scale + 2 * padding;
        this._icon.icon_size = size;
        this._actor.set_size(total, total);
        this._actor.style = [
            `border-radius: ${6 * scale}px`,
            `background-color: ${locked ? 'transparent' : (light ? 'rgba(243,243,243,0.94)' : 'rgba(35,35,35,0.94)')}`,
            `color: ${muted ? '#ff5b5b' : (light ? '#202020' : '#ffffff')}`,
        ].join(';');
        const dot = Math.round(total / 6);
        this._dot.set_size(dot, dot);
        this._dot.style = `border-radius: ${dot}px; background-color: #22c55e; margin: ${padding}px;`;
        this._dot.visible = active && !muted;
        this._actor.reactive = !locked;
        const monitor = Main.layoutManager.primaryMonitor;
        if (!this._dragging)
            this._actor.set_position(Math.round(monitor.x + x * monitor.width), Math.round(monitor.y + y * monitor.height));
        this._actor.visible = true;
    }

    destroy() {
        Main.layoutManager.removeChrome(this._actor);
        this._actor.destroy();
    }
}

class Indicator {
    constructor(extension) {
        this._button = new PanelMenu.Button(0.5, 'MicMute', false);
        this._icon = new St.Icon({icon_name: ONLINE_ICON, style_class: 'system-status-icon'});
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
        this._icon.icon_name = state === 'muted' ? MUTED_ICON : ONLINE_ICON;
    }

    destroy() {
        this._button.destroy();
    }
}

export default class MicMuteExtension extends Extension {
    enable() {
        this._overlay = new Overlay((x, y) => this._dbus?.emit_signal('OverlayMoved', new GLib.Variant('(dd)', [x, y])));
        this._dbus = Gio.DBusExportedObject.wrapJSObject(SHELL_IFACE, this);
        this._dbus.export(Gio.DBus.session, SHELL_PATH);
        this._nameId = Gio.bus_own_name_on_connection(Gio.DBus.session, SHELL_NAME, Gio.BusNameOwnerFlags.REPLACE, null, null);

        this._windowSignals = [];
        this._displaySignals = [
            global.display.connect('notify::focus-window', () => this._queueReport()),
            global.display.connect('window-created', (_d, window) => this._watchWindow(window)),
        ];
        this._wmSignals = ['minimize', 'unminimize', 'map', 'destroy'].map(s => global.window_manager.connect(s, () => this._queueReport()));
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
        for (const id of this._displaySignals)
            global.display.disconnect(id);
        for (const id of this._wmSignals)
            global.window_manager.disconnect(id);
        for (const [window, id] of this._windowSignals) {
            try {
                window.disconnect(id);
            } catch (_e) {
                // window already gone
            }
        }
        this._windowSignals = [];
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
    }

    // ---- D-Bus methods (called by the MicMute app)

    ShowOsd(icon, text) {
        const gicon = Gio.ThemedIcon.new(icon || ONLINE_ICON);
        Main.osdWindowManager.showAll
            ? Main.osdWindowManager.showAll(gicon, text, null, null)
            : Main.osdWindowManager.show(-1, gicon, text, null, null);
    }

    SetOverlay(state, active, size, light, x, y, locked, muteIcon, unmuteIcon) {
        this._overlay?.update(state, active, size, light, x, y, locked, muteIcon, unmuteIcon);
    }

    // ---- Focus and window reporting

    callApp(method, params) {
        Gio.DBus.session.call(APP_NAME, APP_PATH, method === 'DesktopUpdate' ? `${APP_NAME}.Desktop` : APP_NAME,
            method, params, null, Gio.DBusCallFlags.NO_AUTO_START, 1000, null, () => {});
    }

    _watchWindow(window) {
        if (!window)
            return;
        for (const signal of ['notify::fullscreen', 'notify::minimized'])
            this._windowSignals.push([window, window.connect(signal, () => this._queueReport())]);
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
