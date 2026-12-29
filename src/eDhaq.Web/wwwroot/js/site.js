// Side menu: slides between full width and icons only on computers,
// and opens as a drawer on phones.
(function () {
    'use strict';
    var sidebar = document.getElementById('mainSidebar');
    var toggle = document.getElementById('menuToggle');
    if (!sidebar || !toggle) return;

    var root = document.documentElement;
    var overlay = document.getElementById('sidebarOverlay');
    var wide = window.matchMedia('(min-width: 992px)');
    var closeTimer;

    function iconsOnly() { return wide.matches && root.classList.contains('menu-icons'); }

    function drawer(open) {
        sidebar.classList.toggle('open', open);
        overlay.classList.toggle('show', open);
    }

    // Icons need a name when their text is hidden.
    sidebar.querySelectorAll('.nav-link, .nav-group-toggle, .brand, .sidebar-user').forEach(function (el) {
        var text = el.querySelector('.nav-text, .nav-group-label, .brand-name, .sidebar-user-name');
        if (text) el.dataset.name = text.textContent.trim();
    });
    function refresh() {
        var icons = iconsOnly();
        sidebar.querySelectorAll('[data-name]').forEach(function (el) {
            // Group icons open a named list, so they need no tooltip.
            if (icons && !el.classList.contains('nav-group-toggle')) el.title = el.dataset.name;
            else el.removeAttribute('title');
            if (icons) el.setAttribute('aria-label', el.dataset.name);
            else el.removeAttribute('aria-label');
        });
        toggle.setAttribute('aria-expanded', String(wide.matches ? !icons : sidebar.classList.contains('open')));
        closeFlyouts();
    }

    toggle.addEventListener('click', function () {
        if (wide.matches) {
            var icons = root.classList.toggle('menu-icons');
            try { localStorage.setItem('edhaq.menu', icons ? 'icons' : 'full'); } catch (e) { /* private mode */ }
        } else {
            drawer(!sidebar.classList.contains('open'));
        }
        refresh();
    });
    overlay.addEventListener('click', function () { drawer(false); refresh(); });
    wide.addEventListener('change', function () { drawer(false); refresh(); });

    // ── Groups: expand in place, or open beside the icon ──
    function closeFlyouts(except) {
        clearTimeout(closeTimer);
        sidebar.querySelectorAll('.nav-group.flyout').forEach(function (g) {
            if (g !== except) g.classList.remove('flyout');
        });
    }
    function openFlyout(group) {
        closeFlyouts(group);
        var items = group.querySelector('.nav-group-items');
        var button = group.querySelector('.nav-group-toggle');
        items.dataset.title = button.dataset.name;
        group.classList.add('flyout');
        var top = button.getBoundingClientRect().top;
        items.style.top = Math.max(8, Math.min(top, window.innerHeight - items.offsetHeight - 8)) + 'px';
    }

    sidebar.querySelectorAll('.nav-group').forEach(function (group) {
        var button = group.querySelector('.nav-group-toggle');
        var items = group.querySelector('.nav-group-items');
        button.setAttribute('aria-expanded', String(group.classList.contains('open')));
        button.addEventListener('click', function () {
            if (iconsOnly()) { openFlyout(group); return; }
            var open = !group.classList.contains('open');
            group.classList.toggle('open', open);
            items.classList.toggle('show', open);
            button.setAttribute('aria-expanded', String(open));
        });
        group.addEventListener('mouseenter', function () { if (iconsOnly()) openFlyout(group); });
        group.addEventListener('mouseleave', function () {
            if (iconsOnly()) closeTimer = setTimeout(function () { group.classList.remove('flyout'); }, 180);
        });
        group.addEventListener('focusout', function (e) {
            if (iconsOnly() && !group.contains(e.relatedTarget)) group.classList.remove('flyout');
        });
        if (items.querySelector('.nav-link.active')) group.classList.add('has-active');
    });
    document.addEventListener('keydown', function (e) { if (e.key === 'Escape') closeFlyouts(); });
    sidebar.querySelector('.role-nav').addEventListener('scroll', function () { closeFlyouts(); });

    refresh();
})();
