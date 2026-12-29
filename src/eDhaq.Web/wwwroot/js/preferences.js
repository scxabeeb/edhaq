// Theme (light/dark) and language (English/Somali), remembered in this browser.
// The page is written in English; Somali comes from wwwroot/lang/so.js.
(function () {
    'use strict';
    var root = document.documentElement;
    function save(key, value) {
        try { localStorage.setItem(key, value); } catch (e) { /* private mode */ }
    }

    // ── Theme ──
    var themeBtn = document.getElementById('themeToggle');
    function setTheme(theme) {
        root.setAttribute('data-bs-theme', theme);
        document.dispatchEvent(new CustomEvent('edhaq:theme'));
        if (!themeBtn) return;
        var label = theme === 'dark' ? 'Light mode' : 'Dark mode';
        themeBtn.firstElementChild.className = 'bi ' + (theme === 'dark' ? 'bi-sun' : 'bi-moon-stars');
        themeBtn.title = translate(label);
        themeBtn.setAttribute('aria-label', translate(label));
    }
    function currentTheme() { return root.getAttribute('data-bs-theme') === 'dark' ? 'dark' : 'light'; }

    // ── Language ──
    var somali = root.lang === 'so' && window.EDHAQ_SO;
    var words = somali ? window.EDHAQ_SO.words : {};
    var patterns = somali ? window.EDHAQ_SO.patterns.map(function (p) { return [new RegExp('^' + p[0] + '$'), p[1]]; }) : [];

    // {1} keeps the matched part as it is (names, numbers); {t1} translates it too.
    function translate(text) {
        if (!somali || !text) return text;
        var clean = text.replace(/\s+/g, ' ').trim();
        if (!clean) return text;
        var out = Object.prototype.hasOwnProperty.call(words, clean) ? words[clean] : null;
        for (var i = 0; out === null && i < patterns.length; i++) {
            var m = patterns[i][0].exec(clean);
            if (m) out = patterns[i][1].replace(/\{(t?)(\d)\}/g, function (_, t, n) { return t ? translate(m[n]) : m[n] || ''; });
        }
        if (out === null) return text;
        return /^\s*/.exec(text)[0] + out + /\s*$/.exec(text)[0];
    }
    window.edhaqT = translate;

    var ATTRIBUTES = ['placeholder', 'title', 'aria-label', 'data-title'];
    var SKIP = 'script, style, textarea, code, [translate="no"]';
    function set(node) {
        var next = translate(node.nodeValue);
        if (next === node.nodeValue) return;
        // An option without a value attribute submits its text, so keep the original.
        var option = node.parentElement && node.parentElement.closest('option');
        if (option && !option.hasAttribute('value')) option.setAttribute('value', option.text);
        node.nodeValue = next;
    }
    function attributes(el) {
        ATTRIBUTES.forEach(function (name) {
            var value = el.getAttribute(name);
            if (!value) return;
            var next = translate(value);
            if (next !== value) el.setAttribute(name, next);
        });
        if (el.matches('optgroup[label]')) el.label = translate(el.label);
    }
    function walk(node) {
        if (node.nodeType === 3) {
            if (node.parentElement && !node.parentElement.closest(SKIP)) set(node);
            return;
        }
        if (node.nodeType !== 1 || node.closest(SKIP)) return;
        attributes(node);
        node.querySelectorAll('[placeholder], [title], [aria-label], optgroup[label]').forEach(function (el) {
            if (!el.closest(SKIP)) attributes(el);
        });
        var texts = document.createTreeWalker(node, NodeFilter.SHOW_TEXT), t;
        while ((t = texts.nextNode())) if (!t.parentElement.closest(SKIP)) set(t);
    }

    if (somali) {
        document.title = translate(document.title);
        walk(document.body);
        new MutationObserver(function (changes) {
            changes.forEach(function (c) {
                if (c.type === 'childList') c.addedNodes.forEach(walk);
                else if (c.type === 'characterData') walk(c.target);
                else if (!c.target.closest(SKIP)) attributes(c.target);
            });
        }).observe(document.body, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ATTRIBUTES });
        var ask = window.confirm;
        window.confirm = function (message) { return ask.call(window, translate(String(message))); };
    }
    root.classList.remove('lang-wait');

    var langBtn = document.getElementById('langToggle');
    if (langBtn) {
        if (root.lang === 'so') {
            langBtn.lang = 'en';
            langBtn.title = 'English';
            langBtn.setAttribute('aria-label', 'English');
            langBtn.querySelector('.pref-long').textContent = 'English';
            langBtn.querySelector('.pref-short').textContent = 'EN';
        }
        langBtn.addEventListener('click', function () {
            save('edhaq.lang', root.lang === 'so' ? 'en' : 'so');
            location.reload();
        });
    }

    setTheme(currentTheme());
    if (themeBtn) themeBtn.addEventListener('click', function () {
        var next = currentTheme() === 'dark' ? 'light' : 'dark';
        save('edhaq.theme', next);
        setTheme(next);
    });
    // Paper is white: print invoices and reports in the light theme.
    var printed;
    window.addEventListener('beforeprint', function () { printed = currentTheme(); root.setAttribute('data-bs-theme', 'light'); });
    window.addEventListener('afterprint', function () { root.setAttribute('data-bs-theme', printed || 'light'); });
})();
