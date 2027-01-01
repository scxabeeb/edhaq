// Laundry staff: live notifications, sidebar counts and list refresh.
(function () {
    'use strict';
    var shell = document.getElementById('staffShell');
    if (!shell) return;

    var POLL_MS = 15000;
    var ICONS = { booking: 'bi-bag-plus', pickup: 'bi-truck', delivery: 'bi-bag-check', collect: 'bi-cash-coin' };
    var byId = function (id) { return document.getElementById(id); };
    var refreshBtn = byId('staffRefresh'), toasts = byId('staffToasts');
    var baseTitle = document.title;
    var events = [];

    // ── Per-browser state (read items, announced items, sound) ──
    function load(key) {
        try { return JSON.parse(localStorage.getItem('edhaq.staff.' + key)); } catch (e) { return null; }
    }
    function save(key, value) {
        try { localStorage.setItem('edhaq.staff.' + key, JSON.stringify(value)); } catch (e) { /* private mode */ }
    }
    var memory = { read: load('read'), seen: load('seen') };
    function keys(name) { return load(name) || memory[name]; }
    function setKeys(name, value) { memory[name] = value; save(name, value); }

    // ── Times: stored in UTC, shown in Somalia time (UTC+3) ──
    var clock = new Intl.DateTimeFormat('en-GB', { timeZone: 'Africa/Mogadishu', day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });
    function ago(ms) {
        var min = Math.floor((Date.now() - ms) / 60000);
        if (min < 1) return 'Just now';
        if (min < 60) return min + ' min ago';
        if (min < 1440) return Math.floor(min / 60) + ' h ago';
        return clock.format(ms);
    }
    function paintTimes(root) {
        root.querySelectorAll('time[data-utc]').forEach(function (el) {
            var ms = Number(el.dataset.utc);
            el.textContent = el.hasAttribute('data-ago') ? ago(ms) : clock.format(ms);
            el.title = clock.format(ms);
        });
    }

    // ── Sound ──
    var sound = load('sound') !== false, audio = null;
    var soundBtn = byId('staffSound');
    function paintSound() {
        soundBtn.setAttribute('aria-pressed', String(sound));
        soundBtn.title = sound ? 'Alert sound on' : 'Alert sound off';
        soundBtn.firstElementChild.className = 'bi ' + (sound ? 'bi-volume-up' : 'bi-volume-mute');
    }
    function unlockAudio() {
        try {
            audio = audio || new (window.AudioContext || window.webkitAudioContext)();
            if (audio.state === 'suspended') audio.resume();
        } catch (e) { /* no audio support */ }
    }
    function chime() {
        if (!sound || !audio || audio.state !== 'running') return;
        [660, 880].forEach(function (freq, i) {
            var osc = audio.createOscillator(), gain = audio.createGain(), t = audio.currentTime + i * 0.16;
            osc.frequency.value = freq;
            gain.gain.setValueAtTime(0.0001, t);
            gain.gain.exponentialRampToValueAtTime(0.25, t + 0.02);
            gain.gain.exponentialRampToValueAtTime(0.0001, t + 0.3);
            osc.connect(gain).connect(audio.destination);
            osc.start(t); osc.stop(t + 0.32);
        });
    }
    document.addEventListener('pointerdown', unlockAudio, { once: true });
    soundBtn.addEventListener('click', function () {
        sound = !sound; save('sound', sound); paintSound();
        if (sound) { unlockAudio(); setTimeout(chime, 60); }
    });
    paintSound();

    // ── Rendering (textContent only: names come from customers) ──
    function item(ev, unread) {
        var a = document.createElement('a');
        a.className = 'staff-feed-item is-' + ev.type + (unread ? ' is-unread' : '');
        a.href = ev.url;
        a.dataset.key = ev.key;
        var icon = document.createElement('span');
        icon.className = 'staff-feed-icon';
        icon.innerHTML = '<i class="bi ' + (ICONS[ev.type] || 'bi-bell') + '"></i>';
        var body = document.createElement('span');
        body.className = 'staff-feed-body';
        var title = document.createElement('strong');
        title.textContent = ev.title;
        var text = document.createElement('span');
        text.textContent = ev.text;
        var time = document.createElement('time');
        time.textContent = ago(ev.at);
        body.append(title, text);
        a.append(icon, body, time);
        a.addEventListener('click', function () { markRead([ev.key]); });
        return a;
    }
    function render() {
        var read = keys('read') || [];
        var unread = events.filter(function (e) { return read.indexOf(e.key) < 0; }).length;
        document.querySelectorAll('.staff-feed').forEach(function (list) {
            var nodes = events.map(function (e) { return item(e, read.indexOf(e.key) < 0); });
            if (!nodes.length) {
                var p = document.createElement('p');
                p.className = 'staff-empty';
                p.textContent = 'No activity in the last 2 days.';
                nodes = [p];
            }
            list.replaceChildren.apply(list, nodes);
        });
        var badge = byId('staffBellCount');
        badge.hidden = unread === 0;
        badge.textContent = unread > 99 ? '99+' : unread;
        document.title = unread ? '(' + unread + ') ' + baseTitle : baseTitle;
    }
    function markRead(list) {
        setKeys('read', Array.from(new Set((keys('read') || []).concat(list))));
        render();
    }
    byId('staffMarkRead').addEventListener('click', function () {
        markRead(events.map(function (e) { return e.key; }));
    });

    function toast(ev) {
        var box = document.createElement('div');
        box.className = 'staff-toast is-' + ev.type;
        var close = document.createElement('button');
        close.type = 'button';
        close.className = 'btn-close';
        close.setAttribute('aria-label', 'Dismiss');
        close.addEventListener('click', function () { box.remove(); });
        box.append(item(ev, false), close);
        toasts.prepend(box);
        while (toasts.children.length > 4) toasts.lastElementChild.remove();
        // New bookings need action, so they stay longer.
        setTimeout(function () { box.remove(); }, ev.type === 'booking' ? 20000 : 9000);
    }

    // ── Refresh the visible list, but never while someone is working in it ──
    function live() { return document.querySelector('[data-live]'); }
    function busy(root) {
        return root.contains(document.activeElement) && /^(INPUT|SELECT|TEXTAREA)$/.test(document.activeElement.tagName)
            || root.querySelector('.collapse.show, .collapsing, .dropdown-menu.show, .order-select:checked, [data-dirty]');
    }
    document.addEventListener('input', function (e) {
        var root = live();
        var form = e.target.closest && e.target.closest('form');
        if (root && form && root.contains(form)) form.setAttribute('data-dirty', '');
    });
    function refresh(force) {
        var root = live();
        if (!root) return;
        if (!force && busy(root)) { refreshBtn.hidden = false; return; }
        fetch(location.href, { credentials: 'same-origin' }).then(function (res) {
            if (!res.ok || res.redirected) throw new Error('refresh');
            return res.text();
        }).then(function (html) {
            var next = new DOMParser().parseFromString(html, 'text/html').querySelector('[data-live]');
            root = live();
            if (!next || !root) return;
            if (!force && busy(root)) { refreshBtn.hidden = false; return; }
            var spots = Array.from(root.querySelectorAll('.staff-scroll')).map(function (el) { return el.scrollTop; });
            root.replaceWith(document.adoptNode(next));
            next.querySelectorAll('.staff-scroll').forEach(function (el, i) { el.scrollTop = spots[i] || 0; });
            refreshBtn.hidden = true;
            paintTimes(next);
            render();
        }).catch(function () { refreshBtn.hidden = false; });
    }
    refreshBtn.addEventListener('click', function () { refresh(true); });

    // ── Select all (delegated, so it survives a refresh) ──
    document.addEventListener('change', function (e) {
        if (e.target.id !== 'selectAllOrders') return;
        document.querySelectorAll('.order-select').forEach(function (cb) { cb.checked = e.target.checked; });
    });

    // ── Polling ──
    var lastCounts = '';
    function poll() {
        fetch(shell.dataset.feedUrl, { credentials: 'same-origin', headers: { Accept: 'application/json' } })
            .then(function (res) {
                if (!res.ok || res.redirected) throw new Error('feed');
                return res.json();
            })
            .then(function (data) {
                events = data.events;
                var current = events.map(function (e) { return e.key; });
                var seen = keys('seen');
                var fresh = [];
                if (seen === null) {
                    // First visit on this browser: do not announce old activity.
                    setKeys('read', current);
                } else {
                    fresh = events.filter(function (e) { return seen.indexOf(e.key) < 0; });
                    setKeys('read', (keys('read') || []).filter(function (k) { return current.indexOf(k) >= 0; }));
                }
                setKeys('seen', current);

                Object.keys(data.counts).forEach(function (name) {
                    document.querySelectorAll('[data-staff-count="' + name + '"]').forEach(function (el) {
                        el.textContent = data.counts[name];
                        el.hidden = !data.counts[name];
                    });
                });

                render();
                fresh.slice(0, 4).reverse().forEach(toast);
                if (fresh.length) chime();

                var counts = JSON.stringify(data.counts);
                if (fresh.length || (lastCounts && counts !== lastCounts)) refresh(false);
                lastCounts = counts;
                paintTimes(document);
            })
            .catch(function () { /* offline or signed out: try again on the next poll */ })
            .finally(function () { setTimeout(poll, POLL_MS); });
    }

    paintTimes(document);
    poll();
})();
