(function () {
    'use strict';
    if (window.__sbResponsiveLoaded) return;
    window.__sbResponsiveLoaded = true;

    // ── 1. Floating Tooltip for Collapsed Desktop Sidebar ──────────────────────
    var tip = null;
    function getTip() {
        if (!tip) {
            tip = document.createElement('div');
            tip.className = 'sb-hover-tooltip';
            tip.setAttribute('role', 'tooltip');
            document.body.appendChild(tip);
        }
        return tip;
    }

    function isCollapsed() {
        return document.body.classList.contains('sidebar-collapsed') ||
               document.body.classList.contains('sb-collapsed');
    }

    function getLinkLabel(el) {
        if (!el) return '';
        var cached = el.getAttribute('data-sb-title');
        if (cached) return cached;
        var t = el.getAttribute('title');
        if (t && t.trim()) {
            el.setAttribute('data-sb-title', t.trim());
            return t.trim();
        }
        var lbl = el.querySelector('.nav-label');
        if (lbl && lbl.textContent.trim()) {
            var txt = lbl.textContent.trim();
            el.setAttribute('data-sb-title', txt);
            return txt;
        }
        var fallback = (el.textContent || '').replace(/\s+/g, ' ').trim();
        if (fallback) {
            el.setAttribute('data-sb-title', fallback);
            return fallback;
        }
        return '';
    }

    function showTip(el) {
        if (!isCollapsed()) return;
        var label = getLinkLabel(el);
        if (!label) return;
        // Suppress native browser tooltip while collapsed so only our crisp pill shows
        if (el.hasAttribute('title')) {
            el.setAttribute('data-sb-title', el.getAttribute('title'));
            el.removeAttribute('title');
        }
        var t = getTip();
        t.textContent = label;
        var rect = el.getBoundingClientRect();
        t.style.left = (rect.right + 10) + 'px';
        t.style.top = (rect.top + rect.height / 2) + 'px';
        t.classList.add('show');
    }

    function hideTip() {
        if (tip) tip.classList.remove('show');
    }

    document.addEventListener('mouseover', function (e) {
        var link = e.target.closest('.sidebar .nav-link, .mgr-sidebar .nav-link');
        if (link) showTip(link);
    });
    document.addEventListener('mouseout', function (e) {
        var link = e.target.closest('.sidebar .nav-link, .mgr-sidebar .nav-link');
        if (link && !link.contains(e.relatedTarget)) hideTip();
    });
    document.addEventListener('focusin', function (e) {
        var link = e.target.closest('.sidebar .nav-link, .mgr-sidebar .nav-link');
        if (link) showTip(link);
    });
    document.addEventListener('focusout', function (e) {
        var link = e.target.closest('.sidebar .nav-link, .mgr-sidebar .nav-link');
        if (link) hideTip();
    });
    window.addEventListener('scroll', hideTip, true);

    // ── 2. Default Sidebar Collapse Handler (if not already defined) ───────────
    document.addEventListener('DOMContentLoaded', function () {
        if (typeof window.toggleSidebarCollapse !== 'function') {
            var saved = localStorage.getItem('sidebarCollapsed') === '1';
            if (saved) document.body.classList.add('sidebar-collapsed');
            var ic = document.getElementById('sidebarToggleIcon');
            if (ic) ic.className = saved ? 'bi bi-chevron-right' : 'bi bi-chevron-left';

            window.toggleSidebarCollapse = function () {
                var c = document.body.classList.toggle('sidebar-collapsed');
                localStorage.setItem('sidebarCollapsed', c ? '1' : '0');
                var icon = document.getElementById('sidebarToggleIcon');
                if (icon) icon.className = c ? 'bi bi-chevron-right' : 'bi bi-chevron-left';
                hideTip();
            };
        }

        // Auto-expand sidebar when clicking a collapse dropdown while collapsed
        document.querySelectorAll('.sidebar [data-bs-toggle="collapse"]').forEach(function (btn) {
            btn.addEventListener('click', function () {
                if (document.body.classList.contains('sidebar-collapsed') && typeof window.toggleSidebarCollapse === 'function') {
                    window.toggleSidebarCollapse();
                }
            });
        });

        // Auto-close mobile sidebar when a nav link is clicked
        document.querySelectorAll('#sidebarMenu .nav-link, .mgr-sidebar .nav-link').forEach(function (link) {
            link.addEventListener('click', function () {
                if (window.innerWidth < 768) {
                    var menu = document.getElementById('sidebarMenu');
                    var backdrop = document.getElementById('sidebarBackdrop');
                    if (menu && menu.classList.contains('show')) {
                        menu.classList.remove('show');
                        if (backdrop) backdrop.classList.remove('show');
                    }
                }
                if (window.innerWidth < 992) {
                    var mgrSb = document.getElementById('mgrSidebar');
                    var sOv = document.getElementById('sOverlay');
                    if (mgrSb && mgrSb.classList.contains('open')) {
                        mgrSb.classList.remove('open');
                        if (sOv) sOv.classList.remove('open');
                    }
                }
            });
        });
    });

    // Close mobile sidebar on Escape key
    document.addEventListener('keydown', function (e) {
        if (e.key === 'Escape') {
            var menu = document.getElementById('sidebarMenu');
            var backdrop = document.getElementById('sidebarBackdrop');
            if (menu && menu.classList.contains('show')) {
                menu.classList.remove('show');
                if (backdrop) backdrop.classList.remove('show');
            }
            var mgrSb = document.getElementById('mgrSidebar');
            var sOv = document.getElementById('sOverlay');
            if (mgrSb && mgrSb.classList.contains('open')) {
                mgrSb.classList.remove('open');
                if (sOv) sOv.classList.remove('open');
            }
        }
    });

    // Load navbar date & notification widgets on all dashboard pages
    if (!window.__navWidgetsLoaded && !document.querySelector('script[src*="navbar-widgets.js"]')) {
        var nw = document.createElement('script');
        nw.src = '/js/navbar-widgets.js';
        nw.defer = true;
        document.head.appendChild(nw);
    }
})();
