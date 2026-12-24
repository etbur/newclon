(function () {
    'use strict';
    if (window.__navWidgetsLoaded) return;
    window.__navWidgetsLoaded = true;

    function esc(s) {
        return String(s || '').replace(/[&<>"']/g, function (c) {
            return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
        });
    }

    function formatDates() {
        var now = new Date();
        var full = now.toLocaleDateString(undefined, { weekday: 'short', month: 'short', day: 'numeric', year: 'numeric' });
        var shortD = now.toLocaleDateString(undefined, { month: 'short', day: 'numeric' });
        return { full: full, short: shortD };
    }

    function injectWidgets() {
        var navUsers = document.querySelectorAll('.dashboard-navbar .nav-user, .mgr-nav .nav-user');
        if (!navUsers.length) return;

        var dates = formatDates();

        navUsers.forEach(function (navUser) {
            if (navUser.querySelector('.nav-notif-wrap')) return;

            // 1. Today's Date Pill
            var datePill = document.createElement('div');
            datePill.className = 'nav-date-pill';
            datePill.title = dates.full;
            datePill.innerHTML =
                '<i class="bi bi-calendar3"></i>' +
                '<span class="nav-date-full">' + esc(dates.full) + '</span>' +
                '<span class="nav-date-short">' + esc(dates.short) + '</span>';

            // 2. Notification Bell Dropdown (Own + Public)
            var notifWrap = document.createElement('div');
            notifWrap.className = 'dropdown nav-notif-wrap';
            notifWrap.innerHTML =
                '<button type="button" class="nav-notif-btn" data-bs-toggle="dropdown" data-bs-auto-close="outside" aria-expanded="false" title="Notifications">' +
                '  <i class="bi bi-bell-fill"></i>' +
                '  <span class="nav-notif-badge d-none">0</span>' +
                '</button>' +
                '<div class="dropdown-menu dropdown-menu-end nav-notif-panel">' +
                '  <div class="nn-header">' +
                '    <div class="nn-title"><i class="bi bi-bell-fill me-1"></i> Notifications</div>' +
                '    <button type="button" class="nn-mark-all" title="Mark all my notifications as read">Mark all read</button>' +
                '  </div>' +
                '  <div class="nn-tabs">' +
                '    <button type="button" class="nn-tab active" data-tab="own">' +
                '      <i class="bi bi-person-check me-1"></i> Alerts <span class="nn-tab-cnt nn-cnt-own">0</span>' +
                '    </button>' +
                '    <button type="button" class="nn-tab" data-tab="approvals">' +
                '      <i class="bi bi-check2-circle me-1"></i> Approvals <span class="nn-tab-cnt nn-cnt-app">0</span>' +
                '    </button>' +
                '    <button type="button" class="nn-tab" data-tab="public">' +
                '      <i class="bi bi-megaphone me-1"></i> Public <span class="nn-tab-cnt nn-cnt-pub">0</span>' +
                '    </button>' +
                '  </div>' +
                '  <div class="nn-body nn-list-own"></div>' +
                '  <div class="nn-body nn-list-approvals d-none"></div>' +
                '  <div class="nn-body nn-list-public d-none"></div>' +
                '</div>';

            var anchor = navUser.querySelector('.gt-nav-wrap') || navUser.querySelector('.dropdown');
            if (anchor) {
                navUser.insertBefore(datePill, anchor);
                navUser.insertBefore(notifWrap, anchor);
            } else {
                navUser.appendChild(datePill);
                navUser.appendChild(notifWrap);
            }

            // Tab switching
            notifWrap.querySelectorAll('.nn-tab').forEach(function (tabBtn) {
                tabBtn.addEventListener('click', function (e) {
                    e.stopPropagation();
                    var target = tabBtn.getAttribute('data-tab');
                    notifWrap.querySelectorAll('.nn-tab').forEach(function (b) { b.classList.remove('active'); });
                    tabBtn.classList.add('active');
                    notifWrap.querySelector('.nn-list-own').classList.toggle('d-none', target !== 'own');
                    notifWrap.querySelector('.nn-list-approvals').classList.toggle('d-none', target !== 'approvals');
                    notifWrap.querySelector('.nn-list-public').classList.toggle('d-none', target !== 'public');
                });
            });

            // Mark all read
            notifWrap.querySelector('.nn-mark-all').addEventListener('click', function (e) {
                e.stopPropagation();
                fetch('/api/navbar-notifications/read-all', { method: 'POST' })
                    .then(function () { loadNotifications(); })
                    .catch(function () {});
            });
        });

        loadNotifications();
        setInterval(function () {
            if (!document.hidden) loadNotifications();
        }, 60000);
    }

    function loadNotifications() {
        fetch('/api/navbar-notifications', { credentials: 'same-origin' })
            .then(function (r) { return r.ok ? r.json() : null; })
            .then(function (data) {
                if (!data || !data.ok) return;
                renderAll(data);
            })
            .catch(function () {});
    }

    function renderAll(data) {
        var unread = data.unreadCount || 0;
        var own = data.own || [];
        var approvals = data.approvals || [];
        var pub = data.public || [];

        document.querySelectorAll('.nav-notif-wrap').forEach(function (wrap) {
            var badge = wrap.querySelector('.nav-notif-badge');
            if (badge) {
                if (unread > 0) {
                    badge.textContent = unread > 99 ? '99+' : String(unread);
                    badge.classList.remove('d-none');
                } else {
                    badge.classList.add('d-none');
                }
            }

            var ownCnt = wrap.querySelector('.nn-cnt-own');
            var appCnt = wrap.querySelector('.nn-cnt-app');
            var pubCnt = wrap.querySelector('.nn-cnt-pub');
            if (ownCnt) ownCnt.textContent = String(unread > 0 ? unread : own.length);
            if (appCnt) appCnt.textContent = String(approvals.length);
            if (pubCnt) pubCnt.textContent = String(pub.length);

            var ownBox = wrap.querySelector('.nn-list-own');
            var appBox = wrap.querySelector('.nn-list-approvals');
            var pubBox = wrap.querySelector('.nn-list-public');

            if (ownBox) {
                if (!own.length) {
                    ownBox.innerHTML = '<div class="nn-empty"><i class="bi bi-bell-slash"></i><div>No personal notifications yet</div></div>';
                } else {
                    ownBox.innerHTML = own.map(function (n) {
                        return '<div class="nn-item ' + (n.isRead ? '' : 'unread') + '" data-id="' + n.id + '">' +
                            '<div class="nn-item-icon nn-ic-own"><i class="bi bi-bell"></i></div>' +
                            '<div class="nn-item-main">' +
                            '  <div class="nn-item-title">' + esc(n.title) + (n.isRead ? '' : '<span class="nn-dot"></span>') + '</div>' +
                            (n.body ? '  <div class="nn-item-desc">' + esc(n.body) + '</div>' : '') +
                            '  <div class="nn-item-time">' + esc(n.createdAt) + (n.requestNumber ? ' · ' + esc(n.requestNumber) : '') + '</div>' +
                            '</div>' +
                            '</div>';
                    }).join('');

                    ownBox.querySelectorAll('.nn-item.unread').forEach(function (item) {
                        item.addEventListener('click', function () {
                            var id = item.getAttribute('data-id');
                            fetch('/api/navbar-notifications/read/' + id, { method: 'POST' })
                                .then(function () { loadNotifications(); })
                                .catch(function () {});
                        });
                    });
                }
            }

            if (appBox) {
                if (!approvals.length) {
                    appBox.innerHTML = '<div class="nn-empty"><i class="bi bi-check2-circle"></i><div>No approval updates</div></div>';
                } else {
                    appBox.innerHTML = approvals.map(function (a) {
                        var st = (a.status || '').toLowerCase();
                        var cls = (st.indexOf('approv') >= 0 || st === 'paid' || st === 'closed' || st.indexOf('verif') >= 0) ? 'nn-st-ok'
                            : (st.indexOf('reject') >= 0) ? 'nn-st-bad' : 'nn-st-pend';
                        return '<a class="nn-item nn-pub-link" href="' + esc(a.url || '/Dashboard/Staff/Approvals') + '">' +
                            '<div class="nn-item-icon nn-ic-app"><i class="bi bi-check2-square"></i></div>' +
                            '<div class="nn-item-main">' +
                            '  <div class="nn-item-title"><span class="nn-tag ' + cls + '">' + esc(a.status) + '</span> ' + esc(a.kind) + ' ' + esc(a.refNo) + '</div>' +
                            (a.detail ? '  <div class="nn-item-desc">' + esc(a.detail) + '</div>' : '') +
                            '  <div class="nn-item-time">' + esc(a.createdAt) + '</div>' +
                            '</div>' +
                            '</a>';
                    }).join('');
                }
            }

            if (pubBox) {
                if (!pub.length) {
                    pubBox.innerHTML = '<div class="nn-empty"><i class="bi bi-megaphone"></i><div>No public announcements</div></div>';
                } else {
                    pubBox.innerHTML = pub.map(function (p) {
                        var badgeHtml = p.isPinned
                            ? '<span class="nn-tag nn-tag-pin">Pinned</span>'
                            : '<span class="nn-tag">' + esc(p.category) + '</span>';
                        return '<a class="nn-item nn-pub-link" href="/BlogPost?id=' + p.id + '">' +
                            '<div class="nn-item-icon nn-ic-pub"><i class="bi bi-megaphone-fill"></i></div>' +
                            '<div class="nn-item-main">' +
                            '  <div class="nn-item-title">' + badgeHtml + ' ' + esc(p.title) + '</div>' +
                            (p.excerpt ? '  <div class="nn-item-desc">' + esc(p.excerpt) + '</div>' : '') +
                            '  <div class="nn-item-time"><i class="bi bi-calendar-event me-1"></i>' + esc(p.createdAt) + '</div>' +
                            '</div>' +
                            '</a>';
                    }).join('');
                }
            }
        });
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', injectWidgets);
    } else {
        injectWidgets();
    }
})();
