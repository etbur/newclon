(function () {
    'use strict';
    if (window.__spaNavLoaded) return;
    window.__spaNavLoaded = true;

    window.initSpaSidebarNav = function (cfg) {
        if (!cfg || !cfg.mainId) return;
        var mainEl = document.getElementById(cfg.mainId);
        if (!mainEl) return;

        var loader = cfg.loaderId ? document.getElementById(cfg.loaderId) : null;
        var linkSelector = cfg.linkSelector || '.sidebar a.nav-link';
        var loadingClass = cfg.loadingClass || 'spa-loading';
        var stylesStart = cfg.stylesStart || '<!-- spa-page-styles-start -->';
        var stylesEnd = cfg.stylesEnd || '<!-- spa-page-styles-end -->';
        var scriptsStart = cfg.scriptsStart || '<!-- spa-page-scripts-start -->';
        var scriptsEnd = cfg.scriptsEnd || '<!-- spa-page-scripts-end -->';
        var rootPaths = (cfg.rootPaths || []).map(function (p) { return p.toLowerCase(); });

        var navToken = 0;
        var navAbort = null;
        var prefetchCache = new Map();
        var PREFETCH_TTL_MS = 15000;

        function getCachedHtml(url) {
            var entry = prefetchCache.get(url);
            if (!entry) return null;
            if (Date.now() - entry.ts > PREFETCH_TTL_MS) {
                prefetchCache.delete(url);
                return null;
            }
            return entry.html;
        }

        function prefetchUrl(url) {
            if (url && url.toLowerCase().indexOf('/approvals') !== -1) return;
            if (getCachedHtml(url)) return;
            prefetchCache.set(url, { ts: Date.now(), html: null, pending: true });
            fetch(url, {
                headers: { 'X-Requested-With': 'SpaNavPrefetch' },
                credentials: 'same-origin',
                cache: 'no-store'
            }).then(function (res) {
                if (!res.ok || (res.redirected && res.url.toLowerCase().includes('/login'))) {
                    prefetchCache.delete(url);
                    return null;
                }
                return res.text();
            }).then(function (html) {
                if (html) {
                    prefetchCache.set(url, { ts: Date.now(), html: html, pending: false });
                } else {
                    prefetchCache.delete(url);
                }
            }).catch(function () {
                prefetchCache.delete(url);
            });
        }

        function setLoader(pct, active) {
            if (!loader) return;
            loader.classList.toggle('active', !!active);
            loader.style.width = pct + '%';
        }

        function updateSidebarActive(targetUrl) {
            var path = new URL(targetUrl, window.location.origin).pathname.toLowerCase();
            document.querySelectorAll(linkSelector).forEach(function (a) {
                var href = (a.getAttribute('href') || '').split('?')[0].toLowerCase();
                if (!href || href.startsWith('#') || href.startsWith('/login')) return;
                var isRoot = rootPaths.indexOf(href) !== -1;
                var active = isRoot
                    ? (path === href || path === href + '/index')
                    : (path === href || path.startsWith(href + '/') || path.startsWith(href));
                a.classList.toggle('active', active);
            });
            document.querySelectorAll('.sidebar .collapse').forEach(function (col) {
                var hasActive = !!col.querySelector('a.nav-link.active');
                var btn = document.querySelector('[data-bs-target="#' + col.id + '"]');
                if (btn) btn.classList.toggle('active', hasActive);
            });
        }

        function extractBetween(html, startMarker, endMarker) {
            var sIdx = html.indexOf(startMarker);
            var eIdx = html.indexOf(endMarker);
            if (sIdx === -1 || eIdx === -1 || eIdx <= sIdx) return '';
            return html.slice(sIdx + startMarker.length, eIdx);
        }

        function runScriptsSequentially(scriptEls, myToken, done) {
            var idx = 0;
            var domReadyQueue = [];
            var origAdd = document.addEventListener.bind(document);
            var finished = false;

            document.addEventListener = function (type, fn, opts) {
                if (type === 'DOMContentLoaded' && typeof fn === 'function') {
                    domReadyQueue.push(fn);
                    return;
                }
                return origAdd(type, fn, opts);
            };

            function finish() {
                if (finished) return;
                finished = true;
                document.addEventListener = origAdd;
                if (myToken === navToken) {
                    domReadyQueue.forEach(function (fn) { try { fn(); } catch (e) { console.error(e); } });
                }
                if (done) done();
            }

            function next() {
                if (myToken !== navToken) { finish(); return; }
                if (idx >= scriptEls.length) { finish(); return; }
                var srcEl = scriptEls[idx++];
                var s = document.createElement('script');
                if (srcEl.src) {
                    var already = Array.from(document.scripts).some(function (ex) { return ex.src === srcEl.src; });
                    if (already) { next(); return; }
                    var advanced = false;
                    var advanceOnce = function () {
                        if (advanced) return;
                        advanced = true;
                        clearTimeout(srcTimer);
                        next();
                    };
                    var srcTimer = setTimeout(advanceOnce, 3500);
                    s.src = srcEl.src;
                    s.onload = advanceOnce;
                    s.onerror = advanceOnce;
                    document.body.appendChild(s);
                } else {
                    s.className = 'spa-dynamic-script';
                    s.textContent = srcEl.textContent || '';
                    try { document.body.appendChild(s); } catch (e) { console.error(e); }
                    next();
                }
            }

            try { next(); } catch (e) { console.error(e); finish(); }
        }

        async function navigate(url, pushState) {
            var myToken = ++navToken;
            var timedOut = false;
            if (navAbort) {
                try { navAbort.abort(); } catch (e) { }
            }
            navAbort = new AbortController();
            var timeoutId = setTimeout(function () {
                timedOut = true;
                try { navAbort.abort(); } catch (e) { }
            }, 12000);

            setLoader(35, true);
            mainEl.classList.add(loadingClass);

            try {
                var html = getCachedHtml(url);
                prefetchCache.delete(url);
                if (!html) {
                    var res = await fetch(url, {
                        headers: { 'X-Requested-With': 'SpaNav' },
                        signal: navAbort.signal,
                        credentials: 'same-origin',
                        cache: 'no-store'
                    });
                    clearTimeout(timeoutId);
                    if (myToken !== navToken) return;
                    if (!res.ok || (res.redirected && res.url.toLowerCase().includes('/login'))) {
                        window.location.href = url;
                        return;
                    }
                    setLoader(75, true);
                    html = await res.text();
                } else {
                    clearTimeout(timeoutId);
                    setLoader(85, true);
                }
                if (myToken !== navToken) return;

                var doc = new DOMParser().parseFromString(html, 'text/html');
                var newMain = doc.getElementById(cfg.mainId);
                if (!newMain) {
                    window.location.href = url;
                    return;
                }

                // Clean up any open Bootstrap modals/backdrops from previous page
                document.querySelectorAll('.modal.show').forEach(function (m) {
                    try {
                        var inst = window.bootstrap && bootstrap.Modal.getInstance(m);
                        if (inst) inst.dispose();
                    } catch (e) { }
                    m.classList.remove('show');
                });
                document.querySelectorAll('.modal-backdrop').forEach(function (b) { b.remove(); });
                document.body.classList.remove('modal-open');
                document.body.style.overflow = '';
                document.body.style.paddingRight = '';

                // Update dynamic page styles (remove both initial server-rendered section styles & prior SPA styles)
                document.querySelectorAll('style.spa-dynamic-style, link.spa-dynamic-style').forEach(function (el) { el.remove(); });
                if (cfg.stylesContainerId) {
                    var initStyleBox = document.getElementById(cfg.stylesContainerId);
                    if (initStyleBox) initStyleBox.innerHTML = '';
                }
                var secStyleHtml = extractBetween(html, stylesStart, stylesEnd);
                if (secStyleHtml.trim()) {
                    var tmpStyle = document.createElement('div');
                    tmpStyle.innerHTML = secStyleHtml;
                    tmpStyle.querySelectorAll('style, link[rel="stylesheet"]').forEach(function (stEl) {
                        var ns = document.createElement(stEl.tagName.toLowerCase());
                        ns.className = 'spa-dynamic-style';
                        if (stEl.tagName.toLowerCase() === 'link') {
                            ns.rel = 'stylesheet';
                            ns.href = stEl.getAttribute('href');
                        } else {
                            ns.textContent = stEl.textContent || '';
                        }
                        document.head.appendChild(ns);
                    });
                }

                // Swap main content without touching sidebar or navbar
                document.querySelectorAll('script.spa-dynamic-script').forEach(function (el) { el.remove(); });
                document.title = doc.title || document.title;
                mainEl.innerHTML = newMain.innerHTML;
                mainEl.scrollTop = 0;
                window.scrollTo(0, 0);

                if (pushState) history.pushState({ spaNav: true, url: url }, '', url);
                updateSidebarActive(url);

                // Execute scripts inside new main + @section Scripts
                var scripts = Array.from(mainEl.querySelectorAll('script'));
                var secScriptHtml = extractBetween(html, scriptsStart, scriptsEnd);
                if (secScriptHtml.trim()) {
                    var tmpSec = document.createElement('div');
                    tmpSec.innerHTML = secScriptHtml;
                    scripts = scripts.concat(Array.from(tmpSec.querySelectorAll('script')));
                }

                runScriptsSequentially(scripts, myToken, function () {
                    if (myToken !== navToken) return;
                    if (typeof window.applyTranslations === 'function') {
                        try { window.applyTranslations(); } catch (e) { }
                    }
                    setLoader(100, true);
                    setTimeout(function () { if (myToken === navToken) setLoader(0, false); }, 180);
                    mainEl.classList.remove(loadingClass);
                });
            } catch (err) {
                clearTimeout(timeoutId);
                if (myToken !== navToken) return;
                mainEl.classList.remove(loadingClass);
                setLoader(0, false);
                if (err && err.name === 'AbortError' && !timedOut) return;
                window.location.href = url;
            }
        }

        var hoverTimer = null;
        document.addEventListener('pointerenter', function (e) {
            var link = e.target && e.target.closest ? e.target.closest(linkSelector) : null;
            if (!link) return;
            if (link.target === '_blank' || link.getAttribute('data-bs-toggle')) return;
            var href = link.getAttribute('href');
            if (!href || href.startsWith('#') || href.startsWith('javascript:') || href.toLowerCase().startsWith('/login')) return;
            var abs = new URL(href, window.location.origin);
            if (abs.origin !== window.location.origin) return;
            clearTimeout(hoverTimer);
            hoverTimer = setTimeout(function () {
                prefetchUrl(abs.href);
            }, 90);
        }, true);

        document.addEventListener('pointerleave', function (e) {
            var link = e.target && e.target.closest ? e.target.closest(linkSelector) : null;
            if (link) clearTimeout(hoverTimer);
        }, true);

        document.addEventListener('submit', function () {
            prefetchCache.clear();
        }, true);

        document.addEventListener('click', function (e) {
            var link = e.target.closest(linkSelector);
            if (!link) return;
            if (e.metaKey || e.ctrlKey || e.shiftKey || e.altKey || link.target === '_blank' || link.getAttribute('data-bs-toggle')) return;
            var href = link.getAttribute('href');
            if (!href || href.startsWith('#') || href.startsWith('javascript:') || href.toLowerCase().startsWith('/login')) return;

            var abs = new URL(href, window.location.origin);
            if (abs.origin !== window.location.origin) return;

            e.preventDefault();
            navigate(abs.href, true);
        });

        window.addEventListener('popstate', function (e) {
            if (e.state && e.state.spaNav) {
                navigate(window.location.href, false);
            } else {
                navigate(window.location.href, false);
            }
        });
    };
})();
